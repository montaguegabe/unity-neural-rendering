// Blends the network output of this frame with the accumulated output of the
// frames before it, looked up where each pixel was a frame ago. Driven by
// Assets/Scripts/TemporalReprojection.cs.
Shader "Hidden/TemporalReprojection"
{
    Properties
    {
        _MainTex ("Image", 2D) = "black" {}
    }

    CGINCLUDE

    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _Depth;         // metres in front of the camera, 0 where there is no geometry
    sampler2D _PreviousDepth;
    float4 _DepthSize;        // 1 / width, 1 / height, width, height
    float4x4 _ViewToPreviousView;
    float4 _Projection;       // xy: projection scale of this frame, zw: of the previous one
    float _DepthTolerance;
    float _Bicubic;
    float _HasHistory;

    // Pixels without geometry (sky seen through a window) are treated as very
    // far away, so that they follow the camera's rotation.
    static const float farAway = 10000.0f;

    // Where the surface point seen at uv was on screen in the previous frame.
    // Returns false if that says nothing about it: if it was off screen then
    // (taken as outside the centers of the outermost texels: beyond them a
    // lookup would repeat the edge texel and smear it along with the camera),
    // or was not what the camera saw there. In that case something nearer
    // was in front of it, or the lookup lands on another surface, and the
    // depth stored for the previous frame disagrees.
    bool PreviousPosition (float2 uv, out float2 previousUV)
    {
        float depth = tex2D(_Depth, uv).r;
        depth = depth > 0.0f ? depth : farAway;
        float2 ndc = uv * 2.0f - 1.0f;
        float3 view = float3(ndc / _Projection.xy * depth, -depth);
        float3 previousView = mul(_ViewToPreviousView, float4(view, 1.0f)).xyz;
        float expectedDepth = -previousView.z;
        previousUV = previousView.xy * _Projection.zw / expectedDepth * 0.5f + 0.5f;

        float storedDepth = tex2D(_PreviousDepth, previousUV).r;
        storedDepth = storedDepth > 0.05f ? storedDepth : farAway;
        return _HasHistory > 0.5f
            && expectedDepth > 0.05f
            && all(abs(previousUV - 0.5f) < 0.5f - 0.5f * _DepthSize.xy)
            && abs(storedDepth - expectedDepth) < _DepthTolerance * expectedDepth;
    }

    float4 CatmullRom (float f)
    {
        float f2 = f * f;
        float f3 = f2 * f;
        return float4(
            -0.5f * f3 + f2 - 0.5f * f,
            1.5f * f3 - 2.5f * f2 + 1.0f,
            -1.5f * f3 + 2.0f * f2 + 0.5f * f,
            0.5f * f3 - 0.5f * f2);
    }

    // Catmull-Rom over 4x4 texels in rgb, with its overshoot clamped to the
    // range of the four nearest texels so that it cannot ring, and plain
    // bilinear in alpha. size: 1 / width, 1 / height, width, height.
    //
    // History is resampled every frame, and resampling blurs a little each
    // time, which adds up to a soft image. Catmull-Rom loses less than
    // bilinear. It also helps that the history has several times the
    // resolution of the image (see TemporalReprojection.cs): what it holds is
    // then far below its own resolution limit, where resampling loses next
    // to nothing.
    float4 SampleSharp (sampler2D tex, float4 size, float2 uv)
    {
        float2 position = uv * size.zw - 0.5f;
        float2 corner = floor(position);
        float2 f = position - corner;
        float4 wx = CatmullRom(f.x);
        float4 wy = CatmullRom(f.y);

        float3 cubic = 0.0f;
        float4 bilinear = 0.0f;
        float3 low = 1e6f;
        float3 high = -1e6f;
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                float2 tapUV = (corner + float2(x, y) - 0.5f) * size.xy;
                float4 tap = tex2Dlod(tex, float4(tapUV, 0.0f, 0.0f));
                cubic += tap.rgb * wx[x] * wy[y];
                if (x >= 1 && x <= 2 && y >= 1 && y <= 2)
                {
                    bilinear += tap * (x == 1 ? 1.0f - f.x : f.x) * (y == 1 ? 1.0f - f.y : f.y);
                    low = min(low, tap.rgb);
                    high = max(high, tap.rgb);
                }
            }
        }
        return float4(_Bicubic > 0.5f ? clamp(cubic, low, high) : bilinear.rgb, bilinear.a);
    }

    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // 0: accumulate. _MainTex is the network output of this frame.
        // Writes the blended color, and in alpha the number of frames that
        // went into it.
        Pass
        {
            CGPROGRAM

            #pragma vertex vert_img
            #pragma fragment frag

            sampler2D _History;       // rgb: accumulated image, a: frames accumulated
            float4 _HistorySize;
            float _HistoryWeight;

            static const float maxCount = 64.0f;

            float4 frag (v2f_img i) : SV_Target
            {
                // The history is larger than the image, so this enlarges it.
                // At the center texel of each image pixel it is that pixel.
                float3 current = SampleSharp(_MainTex, _MainTex_TexelSize, i.uv).rgb;

                float2 previousUV;
                if (!PreviousPosition(i.uv, previousUV))
                {
                    return float4(current, 1.0f);
                }

                // A running average until enough frames are in, then an
                // exponential one, so that newly revealed pixels settle fast.
                float4 history = SampleSharp(_History, _HistorySize, previousUV);
                float weight = min(_HistoryWeight, history.a / (history.a + 1.0f));
                return float4(lerp(current, history.rgb, weight), min(history.a + 1.0f, maxCount));
            }
            ENDCG
        }

        // 1: the accumulated image without the count, for display. Drawn at
        // the size of the image, each pixel takes the center texel of its
        // block of history texels.
        Pass
        {
            CGPROGRAM

            #pragma vertex vert_img
            #pragma fragment frag

            float4 frag (v2f_img i) : SV_Target
            {
                return float4(tex2D(_MainTex, i.uv).rgb, 1.0f);
            }
            ENDCG
        }

        // 2: for measuring only. _MainTex is any image of the previous
        // frame; draws it as this frame's camera would see it. Pixels with
        // no valid history take _Current's.
        Pass
        {
            CGPROGRAM

            #pragma vertex vert_img
            #pragma fragment frag

            sampler2D _Current;

            float4 frag (v2f_img i) : SV_Target
            {
                float2 previousUV;
                if (!PreviousPosition(i.uv, previousUV))
                {
                    return float4(tex2D(_Current, i.uv).rgb, 1.0f);
                }
                return float4(SampleSharp(_MainTex, _MainTex_TexelSize, previousUV).rgb, 1.0f);
            }
            ENDCG
        }
    }
}
