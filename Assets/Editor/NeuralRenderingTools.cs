using System.IO;
using SUNCGLoader;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu items, which are also the command line entry points used by
// tools/unity.sh (-executeMethod NeuralRenderingTools.<name>).
public static class NeuralRenderingTools
{
    const string demoScene = "Assets/RealtimeDemo.unity";
    const string exporterScene = "Assets/SampleScene.unity";

    // Renders the house (see RealtimeDemo.cs for which one) from each of its
    // cameras, without entering play mode, and writes the three buffers and
    // the network output as PNGs. Output folder: <project>/Output, or the
    // command line argument -outputPath <dir>.
    [MenuItem("Neural Rendering/Render Sample Frames")]
    public static void RenderSampleFrames()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        ModelDownloader.EnsureModel();

        string output = Config.CommandLineValue("-outputPath") ?? Config.LocalOutputPath;
        Directory.CreateDirectory(output);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CameraPose[] poses = SUNCGScene.Load(Config.CommandLineValue("-house") ?? SUNCGScene.DefaultHouseID());

        RenderTexture[] buffers = new RenderTexture[Config.modelBufferIDs.Length];
        for (int i = 0; i < buffers.Length; i++)
        {
            buffers[i] = BufferCamera.CreateTarget(8);
        }

        using (NeuralRenderer neuralRenderer = new NeuralRenderer(buffers))
        {
            for (int view = 0; view < poses.Length; view++)
            {
                Camera camera = BufferCamera.Create($"Camera_{view}", poses[view]);
                for (int i = 0; i < buffers.Length; i++)
                {
                    BufferCamera.Render(camera, Config.modelBufferIDs[i], buffers[i]);
                    BufferCamera.SavePng(buffers[i], Path.Combine(output, $"sample_{view}_{Config.modelBufferIDs[i]}.png"));
                }
                neuralRenderer.Render();
                BufferCamera.SavePng(neuralRenderer.Output, Path.Combine(output, $"sample_{view}_neural.png"));
            }
            Debug.Log($"Neural Rendering: wrote {poses.Length} sample frames to {output} (backend {neuralRenderer.Backend}).");
        }

        foreach (RenderTexture buffer in buffers)
        {
            buffer.Release();
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    // Renders a short scripted camera move (a slow turn while walking
    // forward) from each camera of the house and writes the three buffers of
    // every frame, for measuring how much a generator flickers in motion
    // (training/flicker.py). Arguments: -outputPath <dir>, -house <id>,
    // -frames <count>, -turn <degrees per frame> (default 1, which is 30 a
    // second at 30 frames a second), -step <metres per frame> (default 0.03,
    // a slow walk). Files: move_<house>_<camera>_<frame>_<buffer>.png.
    [MenuItem("Neural Rendering/Render Camera Moves")]
    public static void RenderCameraMoves()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        float turnPerFrame = float.Parse(Config.CommandLineValue("-turn") ?? "1", invariant);
        float stepPerFrame = float.Parse(Config.CommandLineValue("-step") ?? "0.03", invariant);

        string output = Config.CommandLineValue("-outputPath") ?? Config.LocalOutputPath;
        Directory.CreateDirectory(output);
        int frames = int.Parse(Config.CommandLineValue("-frames") ?? "12");
        string house = Config.CommandLineValue("-house") ?? SUNCGScene.DefaultHouseID();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CameraPose[] poses = SUNCGScene.Load(house);
        RenderTexture target = BufferCamera.CreateTarget(8);
        for (int view = 0; view < poses.Length; view++)
        {
            Camera camera = BufferCamera.Create($"Camera_{view}", poses[view]);
            Vector3 walk = camera.transform.forward;
            for (int frame = 0; frame < frames; frame++)
            {
                foreach (string bufferID in Config.modelBufferIDs)
                {
                    BufferCamera.Render(camera, bufferID, target);
                    BufferCamera.SavePng(target, Path.Combine(output, $"move_{house}_{view:00}_{frame:00}_{bufferID}.png"));
                }
                camera.transform.Rotate(Vector3.up, turnPerFrame, Space.World);
                camera.transform.position += walk * stepPerFrame;
            }
        }
        target.Release();
        Debug.Log($"Neural Rendering: wrote {frames} frames for each of {poses.Length} cameras of {house} to {output}.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    [MenuItem("Neural Rendering/Build Realtime Demo")]
    public static void BuildDemo()
    {
        ModelDownloader.EnsureModel();
        Build(demoScene, "RealtimeDemo");
    }

    // The standalone exporter that bulk.py launches
    [MenuItem("Neural Rendering/Build Data Exporter")]
    public static void BuildExporter()
    {
        Build(exporterScene, "SUNCGGen");
    }

    // Builds into <project>/Builds, or the folder given by -buildPath <dir>
    static void Build(string scene, string name)
    {
        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
        string extension = target == BuildTarget.StandaloneOSX ? ".app"
            : target == BuildTarget.StandaloneWindows64 || target == BuildTarget.StandaloneWindows ? ".exe"
            : "";
        string folder = Config.CommandLineValue("-buildPath") ?? Path.Combine(Config.ProjectRoot, "Builds");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scene },
            locationPathName = Path.Combine(folder, name + extension),
            target = target,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new System.Exception($"Build of {name} failed: {report.summary.result}");
        }
        Debug.Log($"Neural Rendering: built {report.summary.outputPath}");
    }
}
