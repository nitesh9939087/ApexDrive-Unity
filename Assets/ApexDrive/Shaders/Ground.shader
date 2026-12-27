// The land beside the road (Ground.apx). colour: shade, mix, the two tiles; uv: metres along and across.
Shader "Apex/Ground"
{
    Properties { [NoScaleOffset] _Tiles ("Paving, slabs, concrete, sand, grass, rock, scrub, tarmac", 2DArray) = "" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+40" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D_ARRAY(_Tiles); SAMPLER(sampler_Tiles);
        CBUFFER_START(UnityPerMaterial)
            float4 _Spare;
        CBUFFER_END
        struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; };   // n.w: light of the lamps in the city
        static const float2 SIZES[8] = { float2(0.33333, 0.33333), float2(0.26667, 0.26667), float2(0.20833, 0.20833), float2(0.25, 0.16), float2(0.2, 0.13333), float2(0.078125, 0.053333), float2(0.033333, 0.023333), float2(0.25, 0.25) };
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; float2 shade : TEXCOORD1; float4 n : TEXCOORD2; float3 world : TEXCOORD3; float flood : TEXCOORD4; float4 air : TEXCOORD5; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = float4(TransformObjectToWorldNormal(v.n.xyz), max(0.0, v.n.w)); o.uv = float4(v.uv, v.colour.ba * 15.0); o.shade = float2(v.colour.r / 0.7, v.colour.g);
                o.flood = ApexFlood(ApexSpot(o.world), o.world.y); o.air = ApexFogAt(o.world); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                int a = (int)(i.uv.z + 0.5), b = (int)(i.uv.w + 0.5); float2 at = i.uv.xy; if (a == 5) at.x *= 0.5;
                float3 one = SAMPLE_TEXTURE2D_ARRAY(_Tiles, sampler_Tiles, at * SIZES[a].x, a).rgb;
                float3 two = SAMPLE_TEXTURE2D_ARRAY(_Tiles, sampler_Tiles, (b > 2 && b < 7 ? at.yx + float2(3.7, 1.9) : at) * SIZES[b].y, b).rgb;
                // The brighter one of both comes through first, with a torn edge.
                float3 c = lerp(one, two, smoothstep(0.32, 0.68, i.shade.y + (two.g - one.g) * 0.55));
                if (a == 4) c *= 0.94 + 0.12 * smoothstep(-0.12, 0.12, sin((i.uv.x + i.uv.y * 0.5) * 0.5236)); if (a == 5) c *= float3(0.62, 0.60, 0.60);
                // Damp and dark where waves reach, and in the rain.
                float damp = 1.0 - smoothstep(0.06, 0.55, i.world.y + 1.6 + (one.g - 0.3) * 0.5); c *= lerp(1.0, float3(0.5, 0.52, 0.5), max(damp, 0.55 * _ApexMood.z)); c *= i.shade.x;
                float3 n = normalize(i.n.xyz); float3 light = ApexMatt(c, n, ApexShadow(i.world), i.flood) + c * _ApexBounce.rgb * (1.0 - max(0.0, n.y)) + c * (_ApexCity.rgb * i.n.w + ApexBeam(i.world, n));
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
            float4 vert(In v) : SV_POSITION { return ApexShadowPlace(TransformObjectToWorld(v.at.xyz), TransformObjectToWorldNormal(v.n.xyz)); }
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
