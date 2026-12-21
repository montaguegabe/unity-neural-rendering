using SUNCGLoader;
using UnityEngine;

// Creates the off-screen cameras the shader buffers are rendered with, and
// renders one buffer. Shared by the data exporter and the realtime demo so
// that both produce exactly the same images.
public static class BufferCamera
{
    public static Camera Create(string name, CameraPose pose)
    {
        GameObject cameraObject = new GameObject(name);
        cameraObject.transform.position = pose.position;
        cameraObject.transform.LookAt(pose.position + pose.towards, pose.up);

        Camera camera = cameraObject.AddComponent<Camera>();
        camera.enabled = false; // only ever rendered by hand
        camera.aspect = 1.0f;
        camera.allowMSAA = true;
        camera.fieldOfView = pose.fieldOfView;
        // Each buffer has its own background color (see BufferType). Clear to
        // it even when the scene has a skybox.
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100.0f;
        return camera;
    }

    public static RenderTexture CreateTarget(int antiAliasing)
    {
        RenderTexture target = new RenderTexture(Config.exportDim, Config.exportDim, 24, RenderTextureFormat.ARGB32);
        target.antiAliasing = antiAliasing;
        target.Create();
        return target;
    }

    // https://docs.unity3d.com/ScriptReference/Camera.RenderWithShader.html
    public static void Render(Camera camera, string bufferID, RenderTexture target)
    {
        BufferType bufferType = BufferType.BufferTypeWithID(bufferID);
        Shader shader = bufferType.shaderName != "" ? Shader.Find(bufferType.shaderName) : null;
        Render(camera, shader, bufferType.backgroundColor, target);
    }

    // shader: drawn in place of every material's own, or null to draw the
    // scene as it is
    public static void Render(Camera camera, Shader shader, Color backgroundColor, RenderTexture target)
    {
        camera.targetTexture = target;
        camera.backgroundColor = backgroundColor;
        if (shader != null)
        {
            camera.RenderWithShader(shader, null);
        }
        else
        {
            camera.Render();
        }
        camera.targetTexture = null;
    }

    // Reads a render texture back and writes it as an 8 bit/channel PNG
    public static void SavePng(RenderTexture source, string path)
    {
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = source;
        Texture2D texture = new Texture2D(source.width, source.height, TextureFormat.RGB24, false, true);
        texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        RenderTexture.active = previous;

        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        if (Application.isPlaying)
        {
            Object.Destroy(texture);
        }
        else
        {
            Object.DestroyImmediate(texture);
        }
    }
}
