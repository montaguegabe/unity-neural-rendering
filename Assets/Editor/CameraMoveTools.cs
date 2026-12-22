using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SUNCGLoader;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The entry points that play short scripted camera moves, for measuring how
// much the output flickers in motion (training/flicker.py).
public static partial class NeuralRenderingTools
{
    // A slow turn while walking forward, started from each camera of each
    // house. Arguments: -outputPath <dir>, -house <id>[,<id>...], -frames
    // <count>, -turn <degrees per frame> (default 1, which is 30 a second at
    // 30 frames a second), -step <metres per frame> (default 0.03, a slow
    // walk).
    sealed class CameraMoves
    {
        public readonly string output = Config.CommandLineValue("-outputPath") ?? Config.LocalOutputPath;
        public readonly string[] houses = (Config.CommandLineValue("-house") ?? SUNCGScene.DefaultHouseID()).Split(',');
        public readonly int frames = int.Parse(Config.CommandLineValue("-frames") ?? "12");
        readonly float turnPerFrame = float.Parse(Config.CommandLineValue("-turn") ?? "1", CultureInfo.InvariantCulture);
        readonly float stepPerFrame = float.Parse(Config.CommandLineValue("-step") ?? "0.03", CultureInfo.InvariantCulture);

        // Moves the camera on by a number of frames (back, if negative).
        // walk: the direction the camera faced at the start of the move.
        public void Advance(Camera camera, Vector3 walk, int count = 1)
        {
            camera.transform.Rotate(Vector3.up, turnPerFrame * count, Space.World);
            camera.transform.position += walk * (stepPerFrame * count);
        }
    }

    // Replaces what is in the scene by a house. Not through a new scene,
    // which would also destroy the render textures in use.
    static CameraPose[] LoadHouse(string house)
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            Object.DestroyImmediate(root);
        }
        return SUNCGScene.Load(house);
    }

    // Writes the three buffers of every frame of the moves. Arguments: see
    // CameraMoves. Files: move_<house>_<camera>_<frame>_<buffer>.png.
    [MenuItem("Neural Rendering/Render Camera Moves")]
    public static void RenderCameraMoves()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        CameraMoves moves = new CameraMoves();
        Directory.CreateDirectory(moves.output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderTexture target = BufferCamera.CreateTarget(8);
        foreach (string house in moves.houses)
        {
            CameraPose[] poses = LoadHouse(house);
            for (int view = 0; view < poses.Length; view++)
            {
                Camera camera = BufferCamera.Create($"Camera_{view}", poses[view]);
                Vector3 walk = camera.transform.forward;
                for (int frame = 0; frame < moves.frames; frame++)
                {
                    foreach (string bufferID in Config.modelBufferIDs)
                    {
                        BufferCamera.Render(camera, bufferID, target);
                        BufferCamera.SavePng(target, Path.Combine(moves.output, $"move_{house}_{view:00}_{frame:00}_{bufferID}.png"));
                    }
                    moves.Advance(camera, walk);
                }
            }
            Debug.Log($"Neural Rendering: wrote {moves.frames} frames for each of {poses.Length} cameras of {house} to {moves.output}.");
        }
        target.Release();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    // Plays the moves through the real pipeline (buffers, network, temporal
    // reprojection) and writes the output of every frame, without
    // reprojection and at each of several history weights, for
    // training/flicker.py --rendered. Arguments: see CameraMoves, and
    //   -weights <w>[,<w>...]   history weights (default 0.5,0.8,0.9,0.95)
    //   -warmup <frames>        frames played before the first written one,
    //                           along the same path, so that the history is
    //                           what it would be in the middle of a move
    //                           (default 24)
    //   -models <name>[,...]    only these generators (default: all of them)
    //   -historyFilter bilinear resample history bilinearly, to see how much
    //                           the default Catmull-Rom filter helps
    //   -historyScale <n>       history resolution as a multiple of the
    //                           image's, to see how much the default helps
    // Files: <model>/<variant>/move_<house>_<camera>_<frame>.png, where the
    // variant is off or the weight (w0.90), followed by -bilinear or the
    // scale (-x1) when those are not the defaults. Next to them, in warped/,
    // is the frame before each one as the camera's motion alone would have
    // changed it (TemporalReprojection.Warp); what differs between the two
    // is flicker. The model "albedo" is the albedo buffer in place of a
    // network output: the reference for flicker, and a picture that is
    // steady to begin with, so any sharpness it loses is lost to resampling.
    [MenuItem("Neural Rendering/Render Reprojected Moves")]
    public static void RenderReprojectedMoves()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        ModelDownloader.EnsureModel();
        CameraMoves moves = new CameraMoves();
        int warmup = int.Parse(Config.CommandLineValue("-warmup") ?? "24");
        bool bilinear = Config.CommandLineValue("-historyFilter") == "bilinear";
        int historyScale = int.Parse(Config.CommandLineValue("-historyScale") ?? TemporalReprojection.defaultHistoryScale.ToString());
        string suffix = (bilinear ? "-bilinear" : "") + (historyScale != TemporalReprojection.defaultHistoryScale ? $"-x{historyScale}" : "");
        string[] wanted = Config.CommandLineValue("-models")?.Split(',');
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderTexture[] buffers = new RenderTexture[Config.modelBufferIDs.Length];
        for (int i = 0; i < buffers.Length; i++)
        {
            buffers[i] = BufferCamera.CreateTarget(8);
        }
        RenderTexture albedo = buffers[System.Array.IndexOf(Config.modelBufferIDs, "albedo")];
        RenderTexture warped = BufferCamera.CreateTarget(1);

        // What is written for every frame: the image as it is ("off"), and
        // reprojected at each weight. previous: its last frame, for warped/.
        var variants = new List<(string name, TemporalReprojection reprojection, RenderTexture previous)> { ("off", null, BufferCamera.CreateTarget(1)) };
        foreach (string weight in (Config.CommandLineValue("-weights") ?? "0.5,0.8,0.9,0.95").Split(','))
        {
            float historyWeight = float.Parse(weight, CultureInfo.InvariantCulture);
            string name = "w" + historyWeight.ToString("0.00", CultureInfo.InvariantCulture) + suffix;
            variants.Add((name, new TemporalReprojection(historyScale) { historyWeight = historyWeight, bicubic = !bilinear }, BufferCamera.CreateTarget(1)));
        }
        // Only used for warped/, and the same whatever the arguments, so
        // that those frames can be compared between runs
        TemporalReprojection warper = new TemporalReprojection();

        // null: the albedo buffer
        var sources = new List<ModelAsset> { null };
        sources.AddRange(NeuralRenderer.AvailableModels());
        foreach (ModelAsset source in sources.Where(source => wanted == null || wanted.Contains(source?.name ?? "albedo")))
        {
            string model = source?.name ?? "albedo";
            foreach (var variant in variants)
            {
                Directory.CreateDirectory(Path.Combine(moves.output, model, variant.name, "warped"));
            }
            NeuralRenderer neuralRenderer = source != null ? new NeuralRenderer(buffers, source) : null;
            RenderTexture image = neuralRenderer != null ? neuralRenderer.Output : albedo;
            foreach (string house in moves.houses)
            {
                CameraPose[] poses = LoadHouse(house);
                for (int view = 0; view < poses.Length; view++)
                {
                    Camera camera = BufferCamera.Create($"Camera_{view}", poses[view]);
                    Vector3 walk = camera.transform.forward;
                    moves.Advance(camera, walk, -warmup);
                    warper.Reset();
                    foreach (var variant in variants)
                    {
                        variant.reprojection?.Reset();
                    }
                    for (int frame = -warmup; frame < moves.frames; frame++)
                    {
                        for (int i = 0; i < buffers.Length; i++)
                        {
                            BufferCamera.Render(camera, Config.modelBufferIDs[i], buffers[i]);
                        }
                        neuralRenderer?.Render();
                        warper.Render(camera, image);
                        foreach (var variant in variants)
                        {
                            variant.reprojection?.Render(camera, image);
                        }
                        foreach (var variant in variants.Where(variant => frame >= 0))
                        {
                            RenderTexture output = variant.reprojection != null ? variant.reprojection.Output : image;
                            string folder = Path.Combine(moves.output, model, variant.name);
                            string file = $"move_{house}_{view:00}_{frame:00}.png";
                            BufferCamera.SavePng(output, Path.Combine(folder, file));
                            if (frame >= 1)
                            {
                                warper.Warp(variant.previous, output, warped);
                                BufferCamera.SavePng(warped, Path.Combine(folder, "warped", file));
                            }
                            Graphics.Blit(output, variant.previous);
                        }
                        moves.Advance(camera, walk);
                    }
                }
            }
            neuralRenderer?.Dispose();
            Debug.Log($"Neural Rendering: wrote {moves.frames} frames of each move of {moves.houses.Length} houses for {model} to {moves.output}.");
        }

        RenderTexture.active = null;
        warper.Dispose();
        foreach (var variant in variants)
        {
            variant.reprojection?.Dispose();
            variant.previous.Release();
        }
        warped.Release();
        foreach (RenderTexture buffer in buffers)
        {
            buffer.Release();
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }
}
