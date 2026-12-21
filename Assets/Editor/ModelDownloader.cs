using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using SUNCGLoader;
using UnityEditor;
using UnityEngine;

// Downloads the trained network, which is too large for git. Where it comes
// from, its checksum and where it goes are in model.json in the project root
// (python/run_model.py reads the same file).
public static class ModelDownloader
{
    [Serializable]
    class ModelInfo
    {
        public string url;
        public string sha256;
        public long bytes;
        public string path;
    }

    const string offeredKey = "NeuralRendering.DownloadOffered";

    static ModelInfo ReadInfo()
    {
        return JsonUtility.FromJson<ModelInfo>(File.ReadAllText(Path.Combine(Config.ProjectRoot, "model.json")));
    }

    // Offer the download once per editor session when the file is missing.
    // Command line entry points call EnsureModel themselves.
    [InitializeOnLoadMethod]
    static void OfferOnLoad()
    {
        if (Application.isBatchMode || SessionState.GetBool(offeredKey, false))
        {
            return;
        }
        SessionState.SetBool(offeredKey, true);
        EditorApplication.delayCall += () =>
        {
            ModelInfo info = ReadInfo();
            if (File.Exists(Path.Combine(Config.ProjectRoot, info.path)))
            {
                return;
            }
            bool download = EditorUtility.DisplayDialog(
                "Neural Rendering",
                $"The trained network ({info.bytes / 1000000} MB) is not stored in git. Download it now?\n\n{info.url}",
                "Download", "Not now");
            if (download)
            {
                EnsureModel();
            }
        };
    }

    [MenuItem("Neural Rendering/Download Model")]
    public static void EnsureModel()
    {
        ModelInfo info = ReadInfo();
        string target = Path.Combine(Config.ProjectRoot, info.path);
        if (File.Exists(target) && Sha256(target) == info.sha256)
        {
            Debug.Log($"Neural Rendering: {info.path} is already downloaded.");
            return;
        }

        string partial = target + ".download";
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        try
        {
            using (HttpClient client = new HttpClient())
            using (HttpResponseMessage response = client.GetAsync(info.url, HttpCompletionOption.ResponseHeadersRead).Result)
            {
                response.EnsureSuccessStatusCode();
                using (Stream source = response.Content.ReadAsStreamAsync().Result)
                using (FileStream destination = File.Create(partial))
                {
                    byte[] chunk = new byte[1 << 20];
                    long total = 0;
                    int read;
                    while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
                    {
                        destination.Write(chunk, 0, read);
                        total += read;
                        EditorUtility.DisplayProgressBar("Neural Rendering", "Downloading the trained network", (float)total / info.bytes);
                    }
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        string actual = Sha256(partial);
        if (actual != info.sha256)
        {
            File.Delete(partial);
            throw new InvalidDataException($"Downloaded network has SHA-256 {actual}, expected {info.sha256}. Nothing was installed.");
        }

        File.Delete(target);
        File.Move(partial, target);
        AssetDatabase.ImportAsset(info.path);
        Debug.Log($"Neural Rendering: downloaded {info.path}.");
    }

    static string Sha256(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream stream = File.OpenRead(path))
        {
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
