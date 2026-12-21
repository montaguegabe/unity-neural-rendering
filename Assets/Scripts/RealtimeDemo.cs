using System.IO;
using SUNCGLoader;
using Unity.InferenceEngine;
using UnityEngine;

// Realtime neural rendering (RealtimeDemo scene). Every frame the camera view
// is rendered as albedo, depth and normals, and the network turns those three
// buffers into a photographic-looking image.
//
// Controls: W A S D Q E to move, mouse or arrow keys to look, 1 2 3 for the
// input buffers, 4 for the network output, 5 for all four, V for the next
// viewpoint, Escape to quit. When more than one generator is present (see
// NeuralRenderer.candidatesFolder), M switches to the next one and its name
// is shown on the output; -model <name> picks the one to start with. T turns
// temporal reprojection (see TemporalReprojection.cs) on and off, and [ and ]
// lower and raise its history weight; -reproject <weight> sets it at the
// start, 0 for off.
//
// Shows the SUNCG house at the start index in range.txt, or the one named by
// the command line argument -house <id>. Without a SUNCG copy configured (see
// Config.cs) that is the one house that ships with the project. V steps
// through the cameras in the house's camera file, and -camera <index> picks
// the one to start at.
public class RealtimeDemo : MonoBehaviour
{
    Camera bufferCamera;
    RenderTexture[] buffers;
    NeuralRenderer neuralRenderer;
    ModelAsset[] models;
    int model = 0;
    string modelProblem;
    TemporalReprojection reprojection;
    bool reproject = true;

    CameraPose[] viewpoints;
    int viewpoint = 0;
    int viewMode = 5;
    float lat;
    float lng;

    const float lookSpeed = 2.2f;
    const float keyLookSpeed = 90.0f; // degrees per second
    const float moveSpeed = 2.5f;
    const float weightStep = 0.05f;

    // Set by the command line argument -selftest <dir>: write the buffers and
    // the network output of the first frames as PNGs, then quit.
    string selfTestPath;

    void Start()
    {
        viewpoints = SUNCGScene.Load(Config.CommandLineValue("-house") ?? SUNCGScene.DefaultHouseID());
        viewpoint = int.Parse(Config.CommandLineValue("-camera") ?? "0") % viewpoints.Length;
        bufferCamera = BufferCamera.Create("BufferCamera", viewpoints[viewpoint]);
        LookFrom(viewpoints[viewpoint]);

        buffers = new RenderTexture[Config.modelBufferIDs.Length];
        for (int i = 0; i < buffers.Length; i++)
        {
            buffers[i] = BufferCamera.CreateTarget(8);
        }

        models = NeuralRenderer.AvailableModels();
        if (models.Length > 0)
        {
            string wanted = Config.CommandLineValue("-model");
            model = Mathf.Max(0, System.Array.FindIndex(models, candidate => candidate.name == wanted));
            neuralRenderer = new NeuralRenderer(buffers, models[model]);
            Debug.Log($"Neural renderer running {models[model].name} on {neuralRenderer.Backend}.");

            reprojection = new TemporalReprojection();
            string wantedWeight = Config.CommandLineValue("-reproject");
            if (wantedWeight != null)
            {
                float weight = float.Parse(wantedWeight, System.Globalization.CultureInfo.InvariantCulture);
                reproject = weight > 0.0f;
                reprojection.historyWeight = reproject ? Mathf.Min(weight, 1.0f - weightStep) : reprojection.historyWeight;
            }
        }
        else
        {
            modelProblem = "The network has not been downloaded yet.\nStop, choose Neural Rendering > Download Model in the menu bar, then press Play again.";
            Debug.LogWarning(modelProblem);
        }

        selfTestPath = Config.CommandLineValue("-selftest");
        if (selfTestPath == null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void LookFrom(CameraPose pose)
    {
        bufferCamera.transform.position = pose.position;
        bufferCamera.fieldOfView = pose.fieldOfView;
        lat = -Mathf.Asin(pose.towards.y) * Mathf.Rad2Deg;
        lng = Mathf.Atan2(pose.towards.x, pose.towards.z) * Mathf.Rad2Deg;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Application.Quit();
        }

        for (int mode = 1; mode <= 5; mode++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha0 + mode))
            {
                viewMode = mode;
            }
        }

        if (Input.GetKeyDown(KeyCode.M) && models.Length > 1)
        {
            model = (model + 1) % models.Length;
            neuralRenderer.Dispose();
            neuralRenderer = new NeuralRenderer(buffers, models[model]);
            reprojection.Reset();
        }

        if (reprojection != null)
        {
            if (Input.GetKeyDown(KeyCode.T))
            {
                reproject = !reproject;
                reprojection.Reset();
            }
            float step = (Input.GetKeyDown(KeyCode.RightBracket) ? weightStep : 0.0f) - (Input.GetKeyDown(KeyCode.LeftBracket) ? weightStep : 0.0f);
            reprojection.historyWeight = Mathf.Clamp(reprojection.historyWeight + step, weightStep, 1.0f - weightStep);
        }

        if (Input.GetKeyDown(KeyCode.V))
        {
            viewpoint = (viewpoint + 1) % viewpoints.Length;
            LookFrom(viewpoints[viewpoint]);
            reprojection?.Reset();
        }

        // Move
        Transform view = bufferCamera.transform;
        Vector3 move = Vector3.zero;
        if (Input.GetKey(KeyCode.W)) move += view.forward;
        if (Input.GetKey(KeyCode.S)) move -= view.forward;
        if (Input.GetKey(KeyCode.A)) move -= view.right;
        if (Input.GetKey(KeyCode.D)) move += view.right;
        if (Input.GetKey(KeyCode.Q)) move += Vector3.down;
        if (Input.GetKey(KeyCode.E)) move += Vector3.up;
        view.position += move.normalized * moveSpeed * Time.deltaTime;

        // Look. The arrow keys are for sessions where the pointer cannot be
        // captured, such as remote desktop. Clicking captures it again after
        // the window lost focus.
        if (selfTestPath == null)
        {
            if (Input.GetMouseButtonDown(0))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            float keyTurn = keyLookSpeed * Time.deltaTime;
            if (Input.GetKey(KeyCode.LeftArrow)) lng -= keyTurn;
            if (Input.GetKey(KeyCode.RightArrow)) lng += keyTurn;
            if (Input.GetKey(KeyCode.UpArrow)) lat -= keyTurn;
            if (Input.GetKey(KeyCode.DownArrow)) lat += keyTurn;
            lng += lookSpeed * Input.GetAxis("Mouse X");
            lat = Mathf.Clamp(lat - lookSpeed * Input.GetAxis("Mouse Y"), -89.0f, 89.0f);
        }
        view.rotation = Quaternion.Euler(lat, lng, 0.0f);

        // Render the buffers, then the network on top of them
        for (int i = 0; i < buffers.Length; i++)
        {
            BufferCamera.Render(bufferCamera, Config.modelBufferIDs[i], buffers[i]);
        }
        if (neuralRenderer != null && (viewMode >= 4 || selfTestPath != null))
        {
            neuralRenderer.Render();
            if (reproject)
            {
                reprojection.Render(bufferCamera, neuralRenderer.Output);
            }
        }

        if (selfTestPath != null && Time.frameCount >= 3)
        {
            SaveFrame(selfTestPath);
            Debug.Log($"Self test frame written to {selfTestPath}");
            Application.Quit();
            enabled = false;
        }
    }

    void SaveFrame(string directory)
    {
        Directory.CreateDirectory(directory);
        for (int i = 0; i < buffers.Length; i++)
        {
            BufferCamera.SavePng(buffers[i], Path.Combine(directory, $"{Config.modelBufferIDs[i]}.png"));
        }
        if (neuralRenderer != null)
        {
            BufferCamera.SavePng(neuralRenderer.Output, Path.Combine(directory, "neural.png"));
            if (reproject)
            {
                BufferCamera.SavePng(reprojection.Output, Path.Combine(directory, "reprojected.png"));
            }
        }
    }

    void OnGUI()
    {
        if (!Event.current.type.Equals(EventType.Repaint))
        {
            return;
        }

        float dim = Mathf.Min(Screen.width, Screen.height);
        float left = (Screen.width - dim) / 2.0f;
        float top = (Screen.height - dim) / 2.0f;
        if (viewMode <= 3)
        {
            Graphics.DrawTexture(new Rect(left, top, dim, dim), buffers[viewMode - 1]);
        }
        else if (viewMode == 4)
        {
            DrawOutput(new Rect(left, top, dim, dim));
        }
        else
        {
            float half = dim * 0.5f;
            Graphics.DrawTexture(new Rect(left, top, half, half), buffers[0]);
            Graphics.DrawTexture(new Rect(left + half, top, half, half), buffers[1]);
            Graphics.DrawTexture(new Rect(left, top + half, half, half), buffers[2]);
            DrawOutput(new Rect(left + half, top + half, half, half));
        }
    }

    void DrawOutput(Rect rect)
    {
        if (neuralRenderer != null)
        {
            Graphics.DrawTexture(rect, reproject ? reprojection.Output : neuralRenderer.Output);
            string label = reproject
                ? $"Reprojection on, weight {reprojection.historyWeight:0.00}  (T for off, [ ] to change)"
                : "Reprojection off  (T for on)";
            GUI.Box(new Rect(rect.x + 8, rect.yMax - 32, 12 + 7.5f * label.Length, 24), label);
            if (models.Length > 1)
            {
                label = $"{models[model].name}  ({model + 1} of {models.Length}, M for next)";
                GUI.Box(new Rect(rect.x + 8, rect.yMax - 60, 12 + 7.5f * label.Length, 24), label);
            }
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12, rect.y + 12, rect.width - 24, rect.height - 24), modelProblem);
        }
    }

    void OnDestroy()
    {
        neuralRenderer?.Dispose();
        reprojection?.Dispose();
        if (buffers != null)
        {
            foreach (RenderTexture buffer in buffers)
            {
                buffer.Release();
            }
        }
    }
}
