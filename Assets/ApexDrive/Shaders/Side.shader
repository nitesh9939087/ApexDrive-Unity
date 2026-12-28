// Walls, rails, boards, masts, bridges (Roadside.apx), boats and beach (Coast.apx).
Shader "Apex/Side"
{
    Properties
    {
        [NoScaleOffset] _Main ("Picture", 2D) = "white" {}
        [NoScaleOffset] _Relief ("Lean, roughness, metal", 2D) = "grey" {}
        _Lit ("Prints, lamps, screens, start lights", Vector) = (0.1, 0.12, 1.5, 0)
        _Flag ("Colour of the flag", Color) = (0.05, 0.95, 0.22, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Main); SAMPLER(sampler_Main); TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
        CBUFFER_START(UnityPerMaterial)
            float4 _Lit; float4 _Flag;
        CBUFFER_END
        struct In { float4 at : POSITION; float3 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; };
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; half4 colour : TEXCOORD1; half3 n : TEXCOORD2; float3 world : TEXCOORD3; float4 spot : TEXCOORD4; float4 air : TEXCOORD5; half2 night : TEXCOORD6; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.uv = v.uv; o.n = TransformObjectToWorldNormal(v.n); o.colour = float4(v.colour.rgb, 0);
                float kind = floor(v.own.w * 16.0 + 0.5); float glow = v.own.x * _Lit.x + v.own.y * _Lit.y + v.own.z * _Lit.z;
                if (kind == 4.0) o.colour.rgb = _Flag.rgb;
                else if (kind > 7.0) { float on = step(kind - 7.5, _Lit.w); o.colour.rgb = lerp(float3(0.12, 0.006, 0.006), float3(1.0, 0.02, 0.015), on); glow = on * 6.0; }
                o.colour.a = glow; o.spot = ApexSpot(o.world); o.air = ApexFogAt(o.world); o.night = float2(ApexFlood(o.spot, o.world.y), ApexInside(o.spot, o.world.y)); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D_BIAS(_Main, sampler_Main, i.uv, -0.4).rgb; c *= (half3)i.colour.rgb; half3 n = normalize((half3)i.n);
                half3 light; half shadow = ApexShadow(i.world);
                if (_ApexFine > 0.5) { half4 r = SAMPLE_TEXTURE2D(_Relief, sampler_Relief, i.uv); n = ApexLean(n, i.world, i.uv, (r.rg - 0.5h) * 2.4h); c *= 1.0h + 0.6h * r.a; light = ApexLit(c, n, normalize(_WorldSpaceCameraPos - i.world), lerp(r.b, 0.12h, 0.6h * (half)_ApexMood.z), r.a, 1.0h, shadow, i.night.x); }
                else light = ApexMatt(c, n, shadow, i.night.x);
                if (i.night.y > 0.003) light = lerp(light, c * ApexDen(float3(i.spot.x, i.world.y - i.spot.y, i.spot.w), n), i.night.y);
                return half4(ApexThrough(light + c * (half)i.colour.a, i.air), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shadow" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(In v) : SV_POSITION { return ApexShadowPlace(TransformObjectToWorld(v.at.xyz), TransformObjectToWorldNormal(v.n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(In v) : SV_POSITION { return TransformObjectToHClip(v.at.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
