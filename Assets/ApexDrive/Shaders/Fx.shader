// Smoke, dust and spray (soft, lit) and sparks (light of their own). Drawn by the particles of Effects.cs.
Shader "Apex/Fx"
{
    Properties
    {
        [NoScaleOffset] _Main ("Picture", 2D) = "white" {}
        [Toggle(APEX_GLOW)] _IsGlow ("Light of its own", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha [_Dst]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_GLOW
            #include "Apex.hlsl"
            TEXTURE2D(_Main); SAMPLER(sampler_Main);
            CBUFFER_START(UnityPerMaterial)
                float _IsGlow, _Dst;
            CBUFFER_END
            struct In { float4 at : POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float4 colour : TEXCOORD1; float4 air : TEXCOORD2; };
            Mid vert(In v)
            {
                Mid o; float3 w = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(w); o.uv = v.uv; o.colour = v.colour; o.air = ApexFogAt(w);
                #if !defined(APEX_GLOW)
                float4 spot = ApexSpot(w); float in_ = ApexInside(spot, w.y); float3 light = (_ApexSun.rgb * (0.45 * INV_PI) + ApexRound(float3(0, 1, 0)) + _ApexHemiHigh.rgb * INV_PI) * ApexFlood(spot, w.y) + float3(1.0, 0.95, 0.86) * (_ApexMood.y * 0.5); o.colour.rgb *= lerp(light, _ApexDenLamps.rgb + _ApexDenSky.rgb * 0.3, in_);
                #endif
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0; float r = dot(p, p);
                #if defined(APEX_GLOW)
                return half4(i.colour.rgb * exp(-r * 4.0) * (1.0 - smoothstep(0.7, 1.0, r)) * (1.0 - ApexThick(i.air.w)), i.colour.a);
                #else
                float t = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).r; return half4(ApexThrough(i.colour.rgb, i.air), i.colour.a * t * (1.0 - smoothstep(0.55, 1.0, r)));
                #endif
            }
            ENDHLSL
        }
    }
}
