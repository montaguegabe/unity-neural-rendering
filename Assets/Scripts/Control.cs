using System.Collections.Generic;
using System.IO;
using SUNCGLoader;
using UnityEngine;
using UnityEngine.SceneManagement;

// Training data exporter (SampleScene). Loads SUNCG houses one at a time and
// writes every shader buffer of every camera in the house to a PNG. Needs a
// SUNCG copy, see Config.cs and the README.
public class Control : MonoBehaviour
{
    private List<Camera> cameras = new List<Camera>();

    static int houseInd = 0;
    static int startHouseInd = 0;
    static int endHouseInd = 100;
    static List<string> houseIds = new List<string>();
    static bool hasFinished = false;

    void LoadCameras(string path)
    {
        cameras.Clear();
        int idx = 0;
        foreach (CameraPose pose in SUNCGCameras.Load(path))
        {
            Camera camera = BufferCamera.Create($"Camera_{idx}", pose);
            camera.gameObject.tag = "RT";
            cameras.Add(camera);
            idx += 1;
        }
    }

    void RenderCameras(string houseID)
    {
        RenderTexture target = BufferCamera.CreateTarget(8);
        int idx = 0;
        foreach (Camera camera in cameras)
        {
            // Render with each type of shader
            foreach (string bufferID in Config.exportBufferIDs)
            {
                BufferCamera.Render(camera, bufferID, target);
                BufferCamera.SavePng(target, $"{Config.exportPath}{houseID}_{idx}_{bufferID}.png");
            }
            idx += 1;
        }
        target.Release();
    }

    private void LoadRender(string houseID)
    {
        string houseJsonPath = $"{Config.SUNCGDataPath}house/{houseID}/house.json";
        string houseCameraPath = $"{Config.SUNCGDataPath}cameras/{houseID}/room_camera.txt";

        if (!File.Exists(houseJsonPath))
        {
            Debug.LogWarning($"No house.json found for house {houseID}... skipping.");
            return;
        }
        if (!File.Exists(houseCameraPath))
        {
            // Don't bother with a warning as this is more common
            return;
        }

        House h = House.LoadFromJson(houseJsonPath);
        Loader l = new Loader();
        l.HouseToScene(h);
        LoadCameras(houseCameraPath);
        RenderCameras(houseID);
    }

    // This method is called for every house!
    void Start()
    {
        if (!Config.HasSUNCG)
        {
            Debug.LogError("The exporter needs a SUNCG copy. Pass -suncgPath <dir>, set SUNCG_PATH, or put the path in suncg_path.txt in the project root. To try the project without SUNCG, open the RealtimeDemo scene instead.");
            enabled = false;
            return;
        }

        // Get houses
        if (houseIds.Count == 0)
        {
            Debug.Log("Fetching big list of house IDs...");
            houseIds = Config.GetHouses();
            Debug.Log("House IDs loaded.");
            int start;
            int end;
            Config.GetRange(out start, out end);
            houseInd = start;
            startHouseInd = start;
            endHouseInd = end;
            Directory.CreateDirectory(Config.exportPath);
            Debug.Log($"Starting at index {houseInd}.");
            Debug.Log($"Going until index {end}.");
        }

        if (houseInd >= houseIds.Count || houseInd >= endHouseInd)
        {
            if (!hasFinished)
            {
                Debug.Log("EXPORT COMPLETE!!");

                // Write to a file indicating completion
                string output = $"Completed {startHouseInd} through {endHouseInd}{System.Environment.NewLine}";
                File.AppendAllText($"{Config.SUNCGDataPath}completed.txt", output);
                Application.Quit();

                hasFinished = true;
            }
            return;
        }

        if (houseInd % Config.logEvery == 0)
        {
            Debug.Log($"Rendering house {houseInd}/{houseIds.Count} ({houseInd})");
        }

        // Get the next house
        string houseID = houseIds[houseInd];
        LoadRender(houseID);
        houseInd += 1;

        // Reloading the scene clears the house
        SceneManager.LoadScene("SampleScene");
    }
}
