// Grandstands, pit building and their people (Stands.apx), lawn, hedges and leaves.
// own: light from lamps at night, light of its own, glass that mirrors the sky, movement.
Shader "Apex/Stands"
{
    Properties
    {
        [NoScaleOffset] _Main ("Picture", 2D) = "white" {}
        _Cut ("Cut out below this alpha", Range(0, 1)) = 0
        _People ("People", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Main); SAMPLER(sampler_Main);
        CBUFFER_START(UnityPerMaterial)
            float _Cut, _People, _Cull;
        CBUFFER_END
        struct In { float4 at : POSITION; float3 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; };
        float3 Moved(float3 p, float4 own)
        {
            if (own.w <= 0.0) return p;
            float t = _ApexTime.x;
            if (_People > 0.5)
            {
                // A wave runs through the stand, and nobody sits quite still.
                float a = sin((p.x + p.z) * 0.052 + t * 1.15); p.y += own.w * (smoothstep(0.86, 1.0, a) * 0.34 + 0.03 * sin(t * 7.0 + p.y * 9.0 + p.z + p.x)); return p;
            }
            float f = t * 5.2 - own.w * 5.0 + (p.x + p.z) * 1.7 + p.y; p.xz += sin(f) * 0.24 * own.w; p.y += (cos(f * 0.7) * 0.12 - 0.22 * own.w) * own.w; return p;
        }
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 colour : TEXCOORD1; float3 n : TEXCOORD2; float3 world : TEXCOORD3; float4 own : TEXCOORD4; float4 air : TEXCOORD5; };
            Mid vert(In v)
            {
                Mid o; o.world = Moved(TransformObjectToWorld(v.at.xyz), v.own); o.clip = TransformWorldToHClip(o.world); o.uv = v.uv; o.n = TransformObjectToWorldNormal(v.n);
                o.colour = v.colour.rgb; o.air = ApexFogAt(o.world); o.own = float4(v.own.xyz, ApexFlood(ApexSpot(o.world), o.world.y)); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv); clip(t.a - _Cut);
                float3 c = t.rgb * i.colour, n = normalize(i.n), light = ApexMatt(c, n, ApexShadow(i.world), i.own.w) + c * _ApexBounce.rgb;
                light += t.rgb * (float3(1.0, 0.92, 0.79) * (i.own.x * i.own.x * 1.15 * _ApexNight.y) + i.own.y * _ApexNight.z * 1.6);
                if (_People < 0.5 && i.own.z > 0.02)
                {
                    // Lit rooms: warm lamps in the evening. By day the glass shows the sky.
                    light += t.rgb * float3(1.0, 0.62, 0.27) * (_ApexNight.y * (0.75 + 0.5 * i.own.z)); float3 to = normalize(i.world - _WorldSpaceCameraPos); float edge = 1.0 - abs(dot(to, n));
                    light += ApexSkyAt(reflect(to, n), 0.3) * float3(0.8, 0.92, 1.0) * (i.own.z * (0.05 + 0.35 * edge * edge * edge));
                }
                return half4(ApexThrough(light, i.air), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shadow" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
            Mid vert(In v) { Mid o; o.clip = ApexShadowPlace(TransformObjectToWorld(v.at.xyz), TransformObjectToWorldNormal(v.n)); o.uv = v.uv; return o; }
            half4 frag(Mid i) : SV_Target { clip(SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).a - _Cut); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
            Mid vert(In v) { Mid o; o.clip = TransformWorldToHClip(Moved(TransformObjectToWorld(v.at.xyz), v.own)); o.uv = v.uv; return o; }
            half4 frag(Mid i) : SV_Target { clip(SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).a - _Cut); return 0; }
            ENDHLSL
        }
    }
}
