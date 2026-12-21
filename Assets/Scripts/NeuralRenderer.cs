using System;
using SUNCGLoader;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.Rendering;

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
    readonly Texture[] bufferTextures;

    // On the GPU the whole frame (buffers to tensors, the network, tensor to
    // Output) is recorded once and replayed every frame, so that rendering a
    // frame allocates nothing.
    readonly CommandBuffer commands;

    public static bool ModelAvailable => Resources.Load<ModelAsset>(modelResource) != null;

    // bufferTextures: one texture per entry of Config.modelBufferIDs, in that
    // order. Render() reads whatever they contain at that moment.
    public NeuralRenderer(Texture[] bufferTextures)
    {
        this.bufferTextures = bufferTextures;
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

        if (Backend == BackendType.GPUCompute)
        {
            commands = new CommandBuffer { name = "NeuralRenderer" };
            for (int i = 0; i < inputs.Length; i++)
            {
                commands.ToTensor(bufferTextures[i], inputs[i]);
            }
            commands.ScheduleWorker(worker, inputs);
            commands.RenderToTexture(worker.PeekOutput() as Tensor<float>, Output);
        }
    }

    public void Render()
    {
        if (commands != null)
        {
            Graphics.ExecuteCommandBuffer(commands);
            return;
        }

        for (int i = 0; i < inputs.Length; i++)
        {
            TextureConverter.ToTensor(bufferTextures[i], inputs[i]);
        }
        worker.Schedule(inputs);
        TextureConverter.RenderToTexture(worker.PeekOutput() as Tensor<float>, Output);
    }

    public void Dispose()
    {
        commands?.Release();
        worker.Dispose();
        foreach (Tensor<float> input in inputs)
        {
            input.Dispose();
        }
        Output.Release();
    }
}
