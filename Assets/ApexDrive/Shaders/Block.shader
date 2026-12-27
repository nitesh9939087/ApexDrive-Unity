// Houses, street furniture and trees of San Francisco (Houses.apx, CityThings.apx): one set of pictures for all of a kind, chosen by the point.
// colour: tint, number of the picture; n.w: for houses 1 on windows and doors, for trees the light between the leaves.
Shader "Apex/Block"
{
    Properties
    {
        [NoScaleOffset] _Day ("Pictures", 2DArray) = "" {}
        [NoScaleOffset] _Shape ("Directions, glass", 2DArray) = "" {}
        [NoScaleOffset] _Place ("Lamps and sky at a place of the city", 2D) = "black" {}
        _Field ("Corner of the city, 1 / size", Vector) = (0, 0, 1, 1)
        _Uv ("Size and start of the picture's place", Vector) = (1, 0, 0, 0)
        _Rooms ("Strength of the rooms, share that is lit, dullness", Vector) = (0, 0, 1, 0)
        _Cull ("Cull", Float) = 2
        _Mask ("Holes", Float) = 0
        [HideInInspector] _Dim ("Light", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D_ARRAY(_Day); SAMPLER(sampler_Day); TEXTURE2D_ARRAY(_Shape); SAMPLER(sampler_Shape); TEXTURE2D(_Place); SAMPLER(sampler_Place);
        CBUFFER_START(UnityPerMaterial)
            float4 _Field, _Uv, _Rooms; float _Cull, _Mask, _Dim;
        CBUFFER_END
        struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        float2 Placed(float3 world, float3 n) { return SAMPLE_TEXTURE2D_LOD(_Place, sampler_Place, (world.xz + n.xz * 1.8 - _Field.xy) * _Field.zw, 0).rg; }
        // Leaves move a little in the wind.
        float3 Blown(float3 p, float3 world, float layer) { float a = _ApexTime.x * 1.3 + world.x * 0.21 + world.z * 0.17; return world + float3(sin(a + p.y), 0.0, cos(a * 0.8 + p.y)) * (step(0.5, layer) * saturate(p.y * 0.08) * 0.06); }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            AlphaToMask [_Mask]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ _HOUSE _LEAVES
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            struct Mid { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; float4 n : TEXCOORD1; float3 world : TEXCOORD2; float4 tint : TEXCOORD3; float3 sky : TEXCOORD4; float4 air : TEXCOORD5; nointerpolation float own : TEXCOORD6; };
            Mid vert(In v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); o.world = TransformObjectToWorld(v.at.xyz); float layer = floor(v.colour.a * 255.0 + 0.5); o.n = float4(TransformObjectToWorldNormal(v.n.xyz), v.n.w); o.uv = float4(v.uv * _Uv.x + _Uv.y, layer, 0);
            #if defined(_LEAVES)
                o.world = Blown(v.at.xyz, o.world, layer);
            #endif
                o.clip = TransformWorldToHClip(o.world); float2 place = Placed(o.world, o.n.xyz); float y = o.world.y; o.tint = float4(v.colour.rgb * v.colour.rgb, place.r * exp(-max(0.0, y - 4.5) * 0.16)); o.uv.w = lerp(place.g, 1.0, smoothstep(0.0, 42.0, y)) * 0.56 + 0.44;
            #if defined(_HOUSE)
                float3 here = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23); float own = frac(dot(here.xz, float2(0.137, 0.211)));
            #else
                float own = 0.0;
            #endif
                o.own = own; o.sky = ApexRound(o.n.xyz) + lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, o.n.y * 0.5 + 0.5) * INV_PI + _ApexSun.rgb * (INV_PI * max(0.0, _ApexSunWay.y) * (0.19 - 0.15 * o.n.y)); o.air = ApexFogAt(o.world); return o;
            }
            half4 frag(Mid i, float side : VFACE) : SV_Target
            {
                float layer = floor(i.uv.z + 0.5); float2 uv = i.uv.xy; float3 n = normalize(i.n.xyz); float4 pic = SAMPLE_TEXTURE2D_ARRAY(_Day, sampler_Day, uv, layer);
            #if defined(_LEAVES)
                float edge = saturate((pic.a - 0.42) / max(fwidth(pic.a), 0.0001) + 0.5); clip(edge - 0.02);
            #else
                float edge = 1.0; if (_Cull < 0.5 && side < 0.0) n = -n;
            #endif
                float3 tone = pic.rgb * i.tint.rgb * _Dim; float open = i.uv.w, glass = 0.0; float3 V = normalize(_WorldSpaceCameraPos - i.world), flat_ = n;
            #if defined(_HOUSE)
                float3 shape = SAMPLE_TEXTURE2D_ARRAY(_Shape, sampler_Shape, uv, layer).xyz; glass = shape.z; float near = 1.0 - smoothstep(45.0, 80.0, i.air.w);
                if (near > 0.0)
                {
                    // The directions of the picture, from how it lies on the wall.
                    float3 px = ddx(i.world), py = ddy(i.world); float2 ux = ddx(uv), uy = ddy(uv); float3 a = cross(py, n), b = cross(n, px), t = a * ux.x + b * uy.x, u = a * ux.y + b * uy.y; float big = rsqrt(max(max(dot(t, t), dot(u, u)), 1e-12)); float2 lean = (shape.xy * 2.0 - 1.0) * (near * 0.9); n = normalize(n + (t * lean.x + u * lean.y) * big);
                }
            #endif
                float shadow = 0.0, nl = dot(n, _ApexSunWay.xyz);
            #if defined(_LEAVES)
                float through = saturate(-dot(flat_, _ApexSunWay.xyz) * 0.5 + 0.2) * step(0.5, layer); nl = saturate(nl * 0.75 + 0.25); open *= 0.45 + 0.55 * i.n.w; tone = lerp(dot(tone, float3(0.30, 0.56, 0.14)), tone, 0.78) * float3(1.04, 0.90, 0.95);
                if (_ApexSun.r > 0.0) shadow = ApexShadow(i.world); float3 sun = _ApexSun.rgb * (INV_PI * shadow * i.n.w * (nl + through * 0.6));
            #else
                nl = saturate(nl); if (nl > 0.0 && _ApexSun.r > 0.0) shadow = ApexShadow(i.world); float3 sun = _ApexSun.rgb * (INV_PI * nl * shadow);
            #endif
                float bent = 1.0 + dot(n - flat_, float3(0, 0.6, 0)); float3 lamps = _ApexCity.rgb * (INV_PI * 1.5 * i.tint.a);
                float3 c = tone * _Rooms.z * (i.sky * (open * bent) + sun + lamps + ApexBeam(i.world, n) * INV_PI);
            #if defined(_HOUSE)
                if (glass > 0.02)
                {
                    // Panes: each a little askew, high up the sky in them, low down the other side of the street.
                    float2 pane = floor(uv * float2(6.0, 4.0)); float skew = frac(sin(dot(pane, float2(12.9898, 78.233)) + i.own * 43.0) * 43758.5); float3 R = reflect(-V, normalize(flat_ + float3(skew - 0.5, 0, frac(skew * 7.3) - 0.5) * 0.05)); R.y = abs(R.y) + 0.02; float slant = 1.0 - saturate(dot(V, flat_)); slant *= slant; float over = smoothstep(0.02, 0.4, R.y + i.world.y * 0.012);
                    c = lerp(c, min(ApexSkyAt(R, 0.10), 2.5) * lerp(0.22, 1.0, over) * lerp(0.6, 1.0, open), glass * lerp(0.34, 0.95, slant * slant)); if (nl > 0.0) { float3 H = normalize(V + _ApexSunWay.xyz); float g = saturate(dot(flat_, H)); g *= g; g *= g; g *= g; g *= g; g *= g; g *= g; c += _ApexSun.rgb * (g * g * shadow * glass * 1.6); }
                    if (_Rooms.x > 0.0)
                    {
                        // Rooms at night: a window is one room, a wall of glass has many. Far away their mean.
                        // Each window has a number of its own in n.w.
                        float window = step(0.5, i.n.w); float2 many = uv * float2(5.0, 4.0), cell = window > 0.5 ? float2(floor(i.n.w * 127.0 + 0.5), 3.0) : floor(many), in_ = frac(many); float dice = frac(sin(dot(cell, float2(39.35, 11.13)) + i.own * 97.0) * 43758.5453), low = 1.0 - smoothstep(4.0, 6.0, i.world.y), share = lerp(_Rooms.y, min(0.8, _Rooms.y * 1.7), low), far = smoothstep(120.0, 420.0, i.air.w) * (1.0 - window), on = lerp(step(1.0 - share, dice), share * 0.8, far);
                        // Behind a wall of glass one sees the lamps at the ceiling and the dark floor.
                        float room = lerp(lerp(0.10 + 0.55 * in_.y * in_.y * in_.y + 0.25 * step(0.86, in_.y) * step(abs(frac(in_.x * 3.0) - 0.5), 0.3), 0.3, max(far, smoothstep(40.0, 120.0, i.air.w))), 1.0, window);
                        float3 warm = lerp(float3(1.0, 0.62, 0.30), float3(0.75, 0.86, 1.0), step(0.72, frac(dice * 53.0))); c += warm * (dot(pic.rgb, float3(0.3, 0.5, 0.2)) * 1.5 + 0.12) * (glass * on * room * _Rooms.x * (0.35 + 0.65 * frac(dice * 17.0)) * (1.0 - 0.45 * slant));
                    }
                }
            #endif
                return half4(ApexThrough(c, i.air), edge);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shadow" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ _HOUSE _LEAVES
            struct Mid { float4 clip : SV_POSITION; float3 uv : TEXCOORD0; };
            Mid vert(In v) { Mid o; UNITY_SETUP_INSTANCE_ID(v); o.clip = ApexShadowPlace(TransformObjectToWorld(v.at.xyz), TransformObjectToWorldNormal(v.n.xyz)); o.uv = float3(v.uv, v.colour.a * 255.0); return o; }
            half4 frag(Mid i) : SV_Target
            {
            #if defined(_LEAVES)
                clip(SAMPLE_TEXTURE2D_ARRAY(_Day, sampler_Day, i.uv.xy, floor(i.uv.z + 0.5)).a - 0.4);
            #endif
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 vert(In v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.at.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
