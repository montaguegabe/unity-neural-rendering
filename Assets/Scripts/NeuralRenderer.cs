using System;
using SUNCGLoader;
using Unity.InferenceEngine;
using UnityEngine;

// Runs the CycleGAN generator on the three shader buffers with Unity's
// inference package. This replaces the native TensorFlow plugin of the 2019
// version (see legacy/README.md).
//
// The network file is not in git. The editor downloads it on first open, see
// Assets/Editor/ModelDownloader.cs.
public sealed class NeuralRenderer : IDisposable
{
    // Assets/Resources/generator_a2b.onnx
    public const string modelResource = "generator_a2b";

    public RenderTexture Output { get; private set; }
    public BackendType Backend { get; private set; }

    readonly Worker worker;
    readonly Tensor<float>[] inputs;

    public static bool ModelAvailable => Resources.Load<ModelAsset>(modelResource) != null;

    public NeuralRenderer()
    {
        ModelAsset asset = Resources.Load<ModelAsset>(modelResource);
        if (asset == null)
        {
            throw new InvalidOperationException($"The network file Assets/Resources/{modelResource}.onnx is missing.");
        }
        Model generator = ModelLoader.Load(asset);

        // The generator takes one 9 channel tensor in [-1, 1] and returns RGB
        // in [-1, 1]. Wrap it so that it takes the three buffers as [0, 1]
        // color images and returns a [0, 1] color image, which is what the
        // texture conversions below work with.
        int dim = Config.exportDim;
        TensorShape bufferShape = new TensorShape(1, 3, dim, dim);
        FunctionalGraph graph = new FunctionalGraph();
        FunctionalTensor[] buffers = new FunctionalTensor[Config.modelBufferIDs.Length];
        for (int i = 0; i < buffers.Length; i++)
        {
            buffers[i] = graph.AddInput<float>(bufferShape, Config.modelBufferIDs[i]);
        }
        FunctionalTensor stacked = Functional.Concat(buffers, 1) * 2.0f - 1.0f;
        FunctionalTensor image = Functional.Forward(generator, stacked)[0];
        graph.AddOutput((image + 1.0f) * 0.5f, "image");
        Model model = graph.Compile();

        Backend = SystemInfo.supportsComputeShaders ? BackendType.GPUCompute : BackendType.CPU;
        worker = new Worker(model, Backend);

        inputs = new Tensor<float>[buffers.Length];
        for (int i = 0; i < inputs.Length; i++)
        {
            inputs[i] = new Tensor<float>(bufferShape);
        }

        Output = new RenderTexture(dim, dim, 0, RenderTextureFormat.ARGB32);
        Output.Create();
    }

    // buffers: one texture per entry of Config.modelBufferIDs, in that order
    public void Render(Texture[] buffers)
    {
        for (int i = 0; i < inputs.Length; i++)
        {
            TextureConverter.ToTensor(buffers[i], inputs[i]);
        }
        worker.Schedule(inputs);
        Tensor<float> image = worker.PeekOutput() as Tensor<float>;
        TextureConverter.RenderToTexture(image, Output);
    }

    public void Dispose()
    {
        worker.Dispose();
        foreach (Tensor<float> input in inputs)
        {
            input.Dispose();
        }
        Output.Release();
    }
}
