// The land beside the road (Ground.apx). colour: shade, mix, the two tiles; uv: metres along and across.
Shader "Apex/Ground"
{
    Properties { [NoScaleOffset] _Tiles ("Paving, slabs, concrete, sand, grass, rock, scrub, tarmac, soil, wild grass", 2DArray) = "" {} [NoScaleOffset] _Relief ("Lean and hollows of the same", 2DArray) = "" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+40" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D_ARRAY(_Tiles); SAMPLER(sampler_Tiles); TEXTURE2D_ARRAY(_Relief); SAMPLER(sampler_Relief);
        CBUFFER_START(UnityPerMaterial)
            float4 _Spare;
        CBUFFER_END
        struct In { float4 at : POSITION; float3 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; };
        static const float2 SIZES[10] = { float2(0.33333, 0.33333), float2(0.26667, 0.26667), float2(0.20833, 0.20833), float2(0.25, 0.16), float2(0.2, 0.13333), float2(0.078125, 0.053333), float2(0.033333, 0.023333), float2(0.25, 0.25), float2(0.22, 0.15), float2(0.17, 0.12) };
        static const float ROUGH[10] = { 0.72, 0.7, 0.72, 0.95, 0.85, 0.95, 1.0, 0.86, 0.95, 0.95 };
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; half2 shade : TEXCOORD1; half3 n : TEXCOORD2; float3 world : TEXCOORD3; half flood : TEXCOORD4; float4 air : TEXCOORD5; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); o.uv = float4(v.uv, v.colour.ba * 15.0); o.shade = float2(v.colour.r / 0.7, v.colour.g);
                o.flood = ApexFlood(ApexSpot(o.world), o.world.y); o.air = ApexFogAt(o.world); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                int a = (int)(i.uv.z + 0.5), b = (int)(i.uv.w + 0.5); float2 at = i.uv.xy; if (a == 5) at.x *= 0.5; float2 at1 = at * SIZES[a].x, at2 = (b > 2 && b < 7 ? at.yx + float2(3.7, 1.9) : at) * SIZES[b].y;
                half3 one = SAMPLE_TEXTURE2D_ARRAY(_Tiles, sampler_Tiles, at1, a).rgb, two = SAMPLE_TEXTURE2D_ARRAY(_Tiles, sampler_Tiles, at2, b).rgb;
                // The brighter one of both comes through first, with a torn edge.
                half mix_ = smoothstep(0.32h, 0.68h, (half)i.shade.y + (two.g - one.g) * 0.55h); half3 c = lerp(one, two, mix_); bool over = mix_ > 0.5; int top = over ? b : a;
                // Grass: mown in stripes, and never the same green for long.
                if (top == 9) c *= 1.0h + half3(0.16, 0.09, 0.05) * (half)sin(i.uv.x * 0.31 + 1.7 * sin(i.uv.y * 0.23)); else if (top == 4) { float2 m = i.uv.xy; float far = 0.5 * sin(m.x * 0.113 + 1.7 * sin(m.y * 0.071)) + 0.5 * sin(m.y * 0.157 + 1.3 * sin(m.x * 0.047 + 2.0)); c *= (1.03h + 0.16h * smoothstep(-0.12h, 0.12h, (half)sin((m.x + m.y * 0.5) * 0.5236))) * (1.0h + half3(0.16, 0.09, 0.05) * (half)far); }
                if (a == 5) c *= half3(0.80, 0.77, 0.76);
                // Damp and dark where waves reach, and in the rain.
                half damp = 1.0 - smoothstep(0.06, 0.55, i.world.y + 1.6 + (one.g - 0.3) * 0.5), wet = max(damp, 0.55 * _ApexMood.z); c *= lerp(1.0h, half3(0.5, 0.52, 0.5), wet); c *= (half)i.shade.x;
                half3 n = normalize((half3)i.n), light; half shadow = ApexShadow(i.world);
                if (_ApexFine > 0.5)
                {
                    float2 uv = over ? at2 : at1; half3 r = SAMPLE_TEXTURE2D_ARRAY(_Relief, sampler_Relief, uv, top).rgb; if (over && b > 2 && b < 7) { r.xy = r.yx; uv = uv.yx; }
                    n = ApexLean(n, i.world, uv, (r.rg - 0.5h) * 2.0h); light = ApexChalk(c, n, normalize(_WorldSpaceCameraPos - i.world), (half)ROUGH[top] * (1.0h - 0.45h * wet), r.b, shadow, i.flood);
                }
                else light = ApexMatt(c, n, shadow, i.flood);
                light += c * _ApexBounce.rgb * (1.0h - max(0.0h, n.y));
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
