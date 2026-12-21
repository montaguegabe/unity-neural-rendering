using System.IO;
using SUNCGLoader;
using UnityEngine;

// Realtime neural rendering (RealtimeDemo scene). Every frame the camera view
// is rendered as albedo, depth and normals, and the network turns those three
// buffers into a photographic-looking image.
//
// Controls: W A S D Q E to move, mouse to look, 1 2 3 for the input buffers,
// 4 for the network output, 5 for all four, V for the next viewpoint, Escape
// to quit.
//
// Shows the built-in sample room, or a SUNCG house when a SUNCG copy is
// configured (see Config.cs): the house at the start index in range.txt, or
// the one named by the command line argument -house <id>.
public class RealtimeDemo : MonoBehaviour
{
    Camera bufferCamera;
    RenderTexture[] buffers;
    NeuralRenderer neuralRenderer;
    string modelProblem;

    CameraPose[] viewpoints;
    int viewpoint = 0;
    int viewMode = 5;
    float lat;
    float lng;

    const float lookSpeed = 2.2f;
    const float moveSpeed = 2.5f;

    // Set by the command line argument -selftest <dir>: write the buffers and
    // the network output of the first frames as PNGs, then quit.
    string selfTestPath;

    void Start()
    {
        viewpoints = Config.HasSUNCG ? LoadHouse() : null;
        if (viewpoints == null)
        {
            SampleRoom.Build();
            viewpoints = SampleRoom.viewpoints;
        }

        bufferCamera = BufferCamera.Create("BufferCamera", viewpoints[0]);
        LookFrom(viewpoints[0]);

        buffers = new RenderTexture[Config.modelBufferIDs.Length];
        for (int i = 0; i < buffers.Length; i++)
        {
            buffers[i] = BufferCamera.CreateTarget(8);
        }

        if (NeuralRenderer.ModelAvailable)
        {
            neuralRenderer = new NeuralRenderer();
            Debug.Log($"Neural renderer running on {neuralRenderer.Backend}.");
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

    // Returns the camera poses of the configured SUNCG house, or null when it
    // cannot be loaded
    CameraPose[] LoadHouse()
    {
        string houseID = Config.CommandLineValue("-house");
        if (houseID == null)
        {
            Config.GetRange(out int start, out int _);
            houseID = Config.GetHouses()[start];
        }

        string houseJsonPath = $"{Config.SUNCGDataPath}house/{houseID}/house.json";
        string houseCameraPath = $"{Config.SUNCGDataPath}cameras/{houseID}/room_camera.txt";
        if (!File.Exists(houseJsonPath) || !File.Exists(houseCameraPath))
        {
            Debug.LogWarning($"SUNCG house {houseID} has no house.json or no room_camera.txt. Showing the sample room instead.");
            return null;
        }

        new Loader().HouseToScene(House.LoadFromJson(houseJsonPath));
        CameraPose[] poses = SUNCGCameras.Load(houseCameraPath).ToArray();
        return poses.Length > 0 ? poses : null;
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

        if (Input.GetKeyDown(KeyCode.V))
        {
            viewpoint = (viewpoint + 1) % viewpoints.Length;
            LookFrom(viewpoints[viewpoint]);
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

        // Look
        if (selfTestPath == null)
        {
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
            neuralRenderer.Render(buffers);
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
            Graphics.DrawTexture(rect, neuralRenderer.Output);
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12, rect.y + 12, rect.width - 24, rect.height - 24), modelProblem);
        }
    }

    void OnDestroy()
    {
        neuralRenderer?.Dispose();
        if (buffers != null)
        {
            foreach (RenderTexture buffer in buffers)
            {
                buffer.Release();
            }
        }
    }
}
