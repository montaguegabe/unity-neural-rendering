using System.IO;
using UnityEngine;

namespace SUNCGLoader
{
    // Loads one house into the current scene, for the realtime demo and the
    // sample render
    public static class SUNCGScene
    {
        // The house at the start index of range.txt
        public static string DefaultHouseID()
        {
            Config.GetRange(out int start, out int _);
            return Config.GetHouses()[start];
        }

        // Builds the house and returns its camera poses
        public static CameraPose[] Load(string houseID)
        {
            string houseJsonPath = $"{Config.SUNCGDataPath}house/{houseID}/house.json";
            string houseCameraPath = $"{Config.SUNCGDataPath}cameras/{houseID}/room_camera.txt";
            new Loader().HouseToScene(House.LoadFromJson(houseJsonPath));
            CameraPose[] poses = SUNCGCameras.Load(houseCameraPath).ToArray();
            if (poses.Length == 0)
            {
                throw new InvalidDataException($"{houseCameraPath} has no cameras.");
            }
            return poses;
        }
    }
}
