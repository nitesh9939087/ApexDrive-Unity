// Trees and shrubs as pictures that turn to the viewer, and palms with real leaves (Plants.apx).
// The picture holds no colours: red is light of the sky, green light of the sun, blue what it is (bark, leaf, bloom).
Shader "Apex/Plants"
{
    Properties
    {
        [NoScaleOffset] _Main ("Picture", 2D) = "white" {}
        [Toggle(APEX_PALM)] _IsPalm ("Real leaves", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Main); SAMPLER(sampler_Main);
        CBUFFER_START(UnityPerMaterial)
            float _IsPalm;
        CBUFFER_END
        float _ApexPalmFar;                           // nearer than this a palm has real leaves, and its picture is left out
        float4 _ApexLeaf[32]; float4 _ApexBark[32]; float4 _ApexBloom[8];
        #if defined(APEX_PALM)
        struct In { float4 at : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 kit : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        UNITY_INSTANCING_BUFFER_START(Palm)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Look)   // kind, shade, own number, -
        UNITY_INSTANCING_BUFFER_END(Palm)
        #else
        struct In { float4 at : POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; };
        #endif
        float wind(float own, float z) { return sin(_ApexTime.x * 1.15 + own * 40.0 + z * 0.05) * 0.6 + sin(_ApexTime.x * 2.3 + own * 70.0) * 0.28 + 0.35; }

        // see: open sky, sunny: how the sun falls on it, high: metres above the ground, to: way to the viewer.
        void Lit(float3 base, float see, float sunny, float high, float2 to, out float3 sky, out float3 sun)
        {
            float3 air = lerp(ApexRound(float3(0, 1, 0)), ApexRound(normalize(float3(to.x, 0.35, to.y))), 0.42) + lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, 0.74) * 0.3183;
            air += _ApexSun.rgb * (0.3183 * 0.24 * max(0.0, _ApexSunWay.y) * exp(-max(0.0, high) * 0.04));
            float2 flat_ = normalize(_ApexSunWay.xz + 1e-4); float behind = max(0.0, -dot(flat_, to)), glow = 1.0 + 0.55 * behind * behind * (1.0 - _ApexSunWay.y * 0.6); float4 spot = ApexSpot(base); float night = step(0.9, _ApexMood.y);
            float lamp = exp(-max(0.0, abs(spot.x) - 9.0) * 0.05 - max(0.0, high - 3.0) * 0.085); float2 off = smoothstep(float2(13.0, 6.0), float2(46.0, 24.0), float2(abs(spot.x), high)); float lit = 1.0 - _ApexMood.y * (1.0 - (1.0 - off.x) * (1.0 - off.y * 0.85));
            sky = (air * see * (0.35 + 0.65 * lit) + float3(1.0, 0.95, 0.84) * (0.5 * night * lamp * (0.35 + 0.65 * see))) * 1.25; sun = _ApexSun.rgb * (0.3183 * 1.25 * glow * sunny * lit);
        }
        float Edge(float a, float2 uv, float2 size)
        {
            // Small pictures of thin leaves fade away. This keeps them as full as they are nearby.
            float2 dx = ddx(uv) * size, dy = ddy(uv) * size; return a * (1.0 + 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1.0)) * 0.22);
        }
        #if defined(APEX_PALM)
        void Place(In v, out float3 world, out float3 n, out float3 base, out float high)
        {
            float4 look = UNITY_ACCESS_INSTANCED_PROP(Palm, _Look); base = TransformObjectToWorld(float3(0, 0, 0)); world = TransformObjectToWorld(v.at.xyz); n = TransformObjectToWorldDir(v.n); high = world.y - base.y;
            float loose = v.kit.y * v.kit.y; world.y += sin(_ApexTime.x * 2.7 + v.kit.w * 37.0 + look.z * 9.0) * loose * 0.13; world.xz += float2(sin(_ApexTime.x * 2.1 + v.kit.w * 53.0), cos(_ApexTime.x * 1.8 + v.kit.w * 29.0)) * loose * 0.07; world.x += wind(look.z, base.z) * 0.09 * high * high / 110.0;
        }
        #else
        void Place(In v, float2 to, out float3 world)
        {
            float2 m = v.own.xy; m.x += wind(v.own.w, v.at.z) * v.own.z; float3 base = TransformObjectToWorld(v.at.xyz); if (v.colour.a > 0.5 && distance(base, _WorldSpaceCameraPos) < _ApexPalmFar) m = 0; world = base + float3(to.y * m.x, m.y, -to.x * m.x);
        }
        #endif
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_PALM
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 sky : TEXCOORD1; float3 sun : TEXCOORD2; float3 leaf : TEXCOORD3; float3 bark : TEXCOORD4; float3 bloom : TEXCOORD5; float3 world : TEXCOORD6; float4 air : TEXCOORD7; };
            Mid vert(In v)
            {
                Mid o; o.uv = v.uv;
                #if defined(APEX_PALM)
                UNITY_SETUP_INSTANCE_ID(v);
                float4 look = UNITY_ACCESS_INSTANCED_PROP(Palm, _Look); float3 n, base; float high; Place(v, o.world, n, base, high); int kind = (int)look.x; float shade = look.y; int bloom = 0; float2 to = _WorldSpaceCameraPos.xz - base.xz; to /= max(length(to), 0.01);
                float facing = dot(n, _ApexSunWay.xyz), seen = dot(n, normalize(float3(to.x, 0.12, to.y))), leaf = 0.2 + 0.8 * abs(facing); leaf *= (facing * seen > 0.0 ? 1.0 : 0.8) * (0.08 + 0.92 * smoothstep(0.12, 1.0, v.kit.x));
                Lit(base, lerp(v.kit.x, v.kit.x * v.kit.x, 0.6 * v.kit.z), lerp(max(0.0, facing), leaf, v.kit.z), high, to, o.sky, o.sun);
                #else
                float3 base = TransformObjectToWorld(v.at.xyz); float2 to = _WorldSpaceCameraPos.xz - base.xz; to /= max(length(to), 0.01); Place(v, to, o.world); int kind = (int)(v.colour.r * 32.0); float shade = v.colour.g * 2.0 - 1.0; int bloom = (int)(v.colour.b * 8.0); Lit(base, 1.0, 1.0, v.own.y, to, o.sky, o.sun);
                #endif
                o.leaf = _ApexLeaf[kind].rgb * (1.0 + shade * 0.17) * float3(1.0 + shade * 0.09, 1.0, 1.0 - shade * 0.07); o.bark = _ApexBark[kind].rgb * (1.0 + shade * 0.2); o.bloom = _ApexBloom[bloom].rgb * (1.0 + shade * 0.2);
                o.clip = TransformWorldToHClip(o.world); o.air = ApexFogAt(o.world); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv); float cut = Edge(t.a, i.uv, float2(2048, 1024)); float edge = clamp((cut - 0.5) / max(fwidth(cut), 0.08) + 0.5, 0.0, 1.0); clip(edge - 0.05);
                float3 k = t.rgb; float sky = k.r * k.r * 0.95 + 0.13, sun = k.g * (0.35 + 0.72 * k.g); float3 c = lerp(i.bark, i.leaf * float3(1.04, 0.93, 0.95), smoothstep(0.2, 0.4, k.b)); c *= 1.0 + clamp((k.b - 0.5) * 4.0, 0.0, 0.6) * float3(1.0, 0.72, -0.3) * step(k.b, 0.68); c = lerp(c, i.bloom, smoothstep(0.68, 0.86, k.b));
                #if defined(APEX_PALM)
                float shadow = 1.0;
                #else
                float shadow = 1.0;
                #endif
                return half4(ApexThrough(c * (i.sky * sky + i.sun * sun * shadow), i.air), edge);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shadow" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_PALM
            #pragma multi_compile_instancing
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
            Mid vert(In v)
            {
                Mid o; o.uv = v.uv; float3 world;
                #if defined(APEX_PALM)
                UNITY_SETUP_INSTANCE_ID(v); float3 n, base; float high; Place(v, world, n, base, high);
                #else
                Place(v, normalize(_LightDirection.xz + 1e-4), world);
                #endif
                o.clip = ApexShadowPlace(world, float3(0, 1, 0)); return o;
            }
            half4 frag(Mid i) : SV_Target { clip(SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).a - 0.45); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_PALM
            #pragma multi_compile_instancing
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
            Mid vert(In v)
            {
                Mid o; o.uv = v.uv; float3 world;
                #if defined(APEX_PALM)
                UNITY_SETUP_INSTANCE_ID(v); float3 n, base; float high; Place(v, world, n, base, high);
                #else
                float2 to = _WorldSpaceCameraPos.xz - TransformObjectToWorld(v.at.xyz).xz; Place(v, to / max(length(to), 0.01), world);
                #endif
                o.clip = TransformWorldToHClip(world); return o;
            }
            half4 frag(Mid i) : SV_Target { clip(SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).a - 0.45); return 0; }
            ENDHLSL
        }
    }
}
