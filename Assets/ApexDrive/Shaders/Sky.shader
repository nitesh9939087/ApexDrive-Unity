// The sky: a ring with a cap around the camera (Sky.apx), drawn last. Its picture holds finished screen values.
Shader "Apex/Sky"
{
    Properties { [NoScaleOffset] _Main ("Picture", 2D) = "grey" {} [NoScaleOffset] _Next ("The picture that comes", 2D) = "grey" {} _Mix ("How much of it", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+90" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Apex.hlsl"
            #include "ApexFilm.hlsl"
            TEXTURE2D(_Main); SAMPLER(sampler_Main); TEXTURE2D(_Next);
            CBUFFER_START(UnityPerMaterial)
                float _Mix;
            CBUFFER_END
            struct In { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float4 haze : TEXCOORD1; };
            Mid vert(In v)
            {
                Mid o; o.clip = mul(GetViewToHClipMatrix(), float4(mul((float3x3)GetWorldToViewMatrix(), v.at.xyz), 1.0));
                #if UNITY_REVERSED_Z
                o.clip.z = o.clip.w * 1e-7;
                #else
                o.clip.z = o.clip.w * 0.9999999;
                #endif
                o.uv = v.uv; o.haze = float4(ApexAirAt(v.at.xyz), 1.0 - smoothstep(0.0, 0.07, v.at.y)); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                // Back to light, so that the film curve gives the same values again.
                float3 c = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).rgb; if (_Mix > 0.0) c = lerp(c, SAMPLE_TEXTURE2D_LOD(_Next, sampler_Main, i.uv, 0).rgb, _Mix); return half4(lerp(ApexUncurve(c) / _ApexGrade[3].x, i.haze.rgb, i.haze.a), 1);
            }
            ENDHLSL
        }
    }
}
