// Thin things that let the world shine through: the catch fence, leaves on ledges, the mountains far away.
Shader "Apex/Veil"
{
    Properties
    {
        [NoScaleOffset] _Main ("Picture", 2D) = "white" {}
        [NoScaleOffset] _Edge ("How solid", 2D) = "white" {}
        _Tint ("Colour", Color) = (1, 1, 1, 1)
        [KeywordEnum(Net, Lace, Far)] _Kind ("Kind", Float) = 0
        _FarHaze ("Haze, solid, lamps", Vector) = (0.06, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _KIND_NET _KIND_LACE _KIND_FAR
            #include "Apex.hlsl"
            TEXTURE2D(_Main); SAMPLER(sampler_Main); TEXTURE2D(_Edge); SAMPLER(sampler_Edge);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _FarHaze; float _Kind;
            CBUFFER_END
            struct In { float4 at : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 light : TEXCOORD1; float4 air : TEXCOORD2; };
            Mid vert(In v)
            {
                Mid o; float3 w = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(w); o.uv = v.uv; o.air = ApexFogAt(w); float3 n = TransformObjectToWorldNormal(v.n);
                #if defined(_KIND_FAR)
                o.light = (_ApexSun.rgb * (0.35 * INV_PI) + ApexRound(float3(0, 1, 0))) * (1.0 - 0.8 * _ApexMood.y);
                #else
                float flood = ApexFlood(ApexSpot(w), w.y);
                #if defined(_KIND_LACE)
                n = normalize(float3(0.25, 1.0, 0.35));
                #endif
                o.light = ApexMatt(1.0, n, 1.0, flood);
                #endif
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv);
                #if defined(_KIND_NET)
                return half4(ApexThrough(_Tint.rgb * i.light, i.air), t.r);
                #elif defined(_KIND_LACE)
                return half4(ApexThrough(t.rgb * float3(0.60, 0.53, 0.60) * i.light, i.air), t.a * (1.0 - smoothstep(420.0, 520.0, i.air.w)));
                #else
                float thin = SAMPLE_TEXTURE2D(_Edge, sampler_Edge, float2(i.uv.x, i.uv.y * 0.5 + 0.5)).r; float3 c = lerp(i.air.rgb, t.rgb * t.rgb * 0.35 * i.light + t.rgb * i.light * 0.62, (1.0 - _FarHaze.x) * min(1.0, thin * 1.15));
                float lamp = SAMPLE_TEXTURE2D(_Edge, sampler_Edge, float2(i.uv.x, i.uv.y * 0.5)).r; c += lerp(float3(1.0, 0.66, 0.34), float3(0.95, 0.95, 1.0), frac(i.uv.x * 61.0)) * (lamp * lamp * lamp * _FarHaze.z * 2.4 * (1.0 - _FarHaze.x * 0.6)); return half4(c, min(1.0, thin * 2.6) * _FarHaze.y);
                #endif
            }
            ENDHLSL
        }
    }
}
