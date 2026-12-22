using System;
using UnityEngine;

// Steadies the network output over time. The generator invents detail that is
// not tied to surfaces, so its output shimmers while the camera moves. Here
// every frame is blended with the accumulated output of the frames before it,
// looked up where each pixel was a frame ago. The scene is static, so that
// position follows exactly from the pixel's depth and the two camera poses.
// History is dropped where the pixel was off screen or hidden a frame ago.
//
// The work is done by Resources/Shaders/TemporalReprojection.shader.
public sealed class TemporalReprojection : IDisposable
{
    // Share of the accumulated history in each new frame. See the README for
    // the measurements behind the default.
    public const float defaultHistoryWeight = 0.8f;

    public float historyWeight = defaultHistoryWeight;

    // The accumulated image is kept at this many times the resolution of the
    // network output, so that resampling it every frame does not blur it (see
    // the shader). Odd, so that every output pixel has a history texel at its
    // center and the output with no history is exactly the input.
    public const int defaultHistoryScale = 3;

    // How history is resampled: Catmull-Rom (sharper), or bilinear
    public bool bicubic = true;

    // History is dropped where its depth is off by more than this fraction
    public float depthTolerance = 0.02f;

    public RenderTexture Output { get; private set; }

    readonly Material material;
    readonly Shader depthShader;

    // This frame's and the previous frame's, swapped every frame
    readonly RenderTexture[] history = new RenderTexture[2];
    readonly RenderTexture[] depth = new RenderTexture[2];
    int now = 0;

    bool hasHistory;
    Matrix4x4 previousWorldToCamera;
    Vector2 previousProjection;

    public TemporalReprojection(int historyScale = defaultHistoryScale)
    {
        if (historyScale % 2 == 0)
        {
            throw new ArgumentException("The history scale must be odd.");
        }
        int dim = SUNCGLoader.Config.exportDim;
        int historyDim = dim * historyScale;
        material = new Material(Shader.Find("Hidden/TemporalReprojection")) { hideFlags = HideFlags.HideAndDontSave };
        depthShader = Shader.Find("Hidden/ReprojectionDepth");
        for (int i = 0; i < 2; i++)
        {
            // Half floats: with 8 bits, small changes would be rounded away
            // at high history weights and the image would never settle.
            history[i] = new RenderTexture(historyDim, historyDim, 0, RenderTextureFormat.ARGBHalf) { wrapMode = TextureWrapMode.Clamp };
            history[i].Create();
            depth[i] = new RenderTexture(historyDim, historyDim, 24, RenderTextureFormat.RFloat) { wrapMode = TextureWrapMode.Clamp };
            depth[i].Create();
        }
        Output = new RenderTexture(dim, dim, 0, RenderTextureFormat.ARGB32);
        Output.Create();
    }

    // Forget the accumulated image, for example after switching generators
    public void Reset()
    {
        hasHistory = false;
    }

    // camera: the camera `current` was rendered with, unmoved since.
    // current: the network output of this frame.
    public void Render(Camera camera, Texture current)
    {
        int before = 1 - now;
        BufferCamera.Render(camera, depthShader, Color.clear, depth[now]);

        Vector2 projection = new Vector2(camera.projectionMatrix.m00, camera.projectionMatrix.m11);
        material.SetTexture("_History", history[before]);
        material.SetVector("_HistorySize", new Vector4(1.0f / history[before].width, 1.0f / history[before].height, history[before].width, history[before].height));
        material.SetVector("_DepthSize", new Vector4(1.0f / depth[now].width, 1.0f / depth[now].height, depth[now].width, depth[now].height));
        material.SetTexture("_Depth", depth[now]);
        material.SetTexture("_PreviousDepth", depth[before]);
        material.SetMatrix("_ViewToPreviousView", previousWorldToCamera * camera.cameraToWorldMatrix);
        material.SetVector("_Projection", new Vector4(projection.x, projection.y, previousProjection.x, previousProjection.y));
        material.SetFloat("_HistoryWeight", historyWeight);
        material.SetFloat("_DepthTolerance", depthTolerance);
        material.SetFloat("_Bicubic", bicubic ? 1.0f : 0.0f);
        material.SetFloat("_HasHistory", hasHistory ? 1.0f : 0.0f);

        RenderTexture active = RenderTexture.active;
        Graphics.Blit(current, history[now], material, 0);
        Graphics.Blit(history[now], Output, material, 1);
        RenderTexture.active = active;

        hasHistory = true;
        previousWorldToCamera = camera.worldToCameraMatrix;
        previousProjection = projection;
        now = before;
    }

    // For measuring flicker: draws `previous`, any image of the frame before
    // the last Render call, as the camera of that call saw the scene. What
    // then still differs from that frame's own image is change that the
    // camera's motion does not explain. Pixels with no valid history are
    // copied from `current`.
    public void Warp(Texture previous, Texture current, RenderTexture destination)
    {
        material.SetTexture("_Current", current);
        material.SetFloat("_Bicubic", 1.0f);
        RenderTexture active = RenderTexture.active;
        Graphics.Blit(previous, destination, material, 2);
        RenderTexture.active = active;
    }

    public void Dispose()
    {
        foreach (RenderTexture texture in history) texture.Release();
        foreach (RenderTexture texture in depth) texture.Release();
        Output.Release();
        if (Application.isPlaying)
        {
            UnityEngine.Object.Destroy(material);
        }
        else
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
