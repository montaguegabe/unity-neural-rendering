using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace SUNCGLoader
{
    // One line of a SUNCG toolbox camera file (cameras/<house>/room_camera.txt)
    public struct CameraPose
    {
        public Vector3 position;
        public Vector3 towards;
        public Vector3 up;
        public float fieldOfView; // vertical, in degrees
    }

    public static class SUNCGCameras
    {
        // See: https://github.com/shurans/SUNCGtoolbox/blob/4322dcf88c6ac82ef7471e76eea5ebd9db4e4f04/gaps/apps/scn2img/scn2img.cpp#L235
        public static List<CameraPose> Load(string path)
        {
            var poses = new List<CameraPose>();
            foreach (string line in File.ReadLines(path))
            {
                string[] parts = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 12)
                {
                    continue;
                }
                float[] v = new float[12];
                for (int i = 0; i < 12; i++)
                {
                    v[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
                }

                // v[9] is the half angle in x. v[10], the half angle in y, is
                // discarded to match the toolbox. v[11] scores how good the
                // view is. Assumes square rendering.
                poses.Add(new CameraPose
                {
                    position = new Vector3(v[0], v[1], v[2]),
                    towards = new Vector3(v[3], v[4], v[5]).normalized,
                    up = new Vector3(v[6], v[7], v[8]).normalized,
                    fieldOfView = v[9] * Mathf.Rad2Deg * 2.0f
                });
            }
            return poses;
        }
    }
}
