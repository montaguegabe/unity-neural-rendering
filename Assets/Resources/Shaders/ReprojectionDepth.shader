// Distance in front of the camera, in metres, as a float. TemporalReprojection
// renders the scene with this to find where each pixel was a frame ago. The
// depth buffer the network sees (Depth.shader) is an 8 bit picture and too
// coarse for that.
Shader "Hidden/ReprojectionDepth"
{
    SubShader
    {
        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float depth : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.depth = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                return float4(i.depth, 0.0f, 0.0f, 1.0f);
            }
            ENDCG
        }
    }
}
