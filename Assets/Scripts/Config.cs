using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace SUNCGLoader
{
    // Settings shared by the data exporter and the realtime demo.
    //
    // Nothing here is machine specific. The SUNCG folder is looked up at run
    // time, first match wins:
    //   1. the command line argument  -suncgPath <dir>
    //   2. the environment variable   SUNCG_PATH
    //   3. the first line of          suncg_path.txt  in the project root
    //   4. the one house that ships with the project, in
    //      Assets/StreamingAssets/SUNCG
    public static class Config
    {
        // This shader is used for "OpenGL" rendering
        public const string defaultShader = "Legacy Shaders/Diffuse Fast"; // Simple look no shadow

        public const int exportDim = 256;

        // Buffers written by the data exporter. Override with the command line
        // argument -buffers, for example -buffers albedo,depth,normals
        public static readonly string[] exportBufferIDs =
            CommandLineValue("-buffers")?.Split(',') ?? new[] {
                "depth",
                "depthb",
                "normals",
                "ndotv",
                "albedo",
                "opengl"
            };

        // Buffers the published network takes as input, in channel order
        public static readonly string[] modelBufferIDs = {
            "albedo",
            "depth",
            "normals"
        };

        // How many houses between Debug.Log'ing the status
        public const int logEvery = 10;

        // The folder that holds Assets/ in the editor
        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        static readonly Lazy<string> suncgDataPath = new Lazy<string>(ResolveSUNCGDataPath);

        // The folder with the one house that ships with the project
        public static string BundledDataPath => WithTrailingSlash(Path.Combine(Application.streamingAssetsPath, "SUNCG"));

        // Ends in a slash
        public static string SUNCGDataPath => suncgDataPath.Value;

        public static bool UsingBundledHouse => SUNCGDataPath == BundledDataPath;

        // Where the exporter writes its images. Ends in a slash. Override with
        // the command line argument -exportPath <dir>. Nothing is ever written
        // into the bundled folder.
        public static string exportPath =>
            WithTrailingSlash(CommandLineValue("-exportPath") ?? (UsingBundledHouse ? LocalOutputPath : SUNCGDataPath + "output"));

        // The exporter appends a line here when it is done (bulk.py waits for it)
        public static string completedLogPath => (UsingBundledHouse ? exportPath : SUNCGDataPath) + "completed.txt";

        // Output/ in the project root in the editor, in the user data folder in a player
        public static string LocalOutputPath =>
            Path.Combine(Application.isEditor ? ProjectRoot : Application.persistentDataPath, "Output");

        // Returns the value following a command line flag, or null
        public static string CommandLineValue(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, flag);
            return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
        }

        static string ResolveSUNCGDataPath()
        {
            string path = CommandLineValue("-suncgPath") ?? Environment.GetEnvironmentVariable("SUNCG_PATH");
            string pathFile = Path.Combine(ProjectRoot, "suncg_path.txt");
            if (string.IsNullOrEmpty(path) && File.Exists(pathFile))
            {
                path = File.ReadLines(pathFile).FirstOrDefault()?.Trim();
            }
            return string.IsNullOrEmpty(path) ? BundledDataPath : WithTrailingSlash(path);
        }

        static string WithTrailingSlash(string path)
        {
            return path.EndsWith("/") || path.EndsWith("\\") ? path : path + "/";
        }

        // houses.txt and range.txt are read from the SUNCG folder when they
        // have been copied there, otherwise from the project root.
        static string ListFile(string name)
        {
            string inData = SUNCGDataPath + name;
            return File.Exists(inData) ? inData : Path.Combine(ProjectRoot, name);
        }

        // Fetch a list of houseIDs to render
        public static List<string> GetHouses()
        {
            return File.ReadLines(ListFile("houses.txt")).ToList();
        }

        // End is not inclusive
        public static void GetRange(out int start, out int end)
        {
            List<string> lines = File.ReadLines(ListFile("range.txt")).ToList();
            Debug.Assert(lines.Count >= 2);
            start = Convert.ToInt32(lines[0]);
            end = Convert.ToInt32(lines[1]);
        }
    }
}
