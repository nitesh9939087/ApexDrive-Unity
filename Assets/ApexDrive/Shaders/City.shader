// Houses and towers of the free city (City.apx). Their fronts are pictures of 16 x 16 metres made of real pieces: a ground floor,
// two floors that repeat, a top floor with its cornice. A pixel finds its place in them from its height above the pavement.
Shader "Apex/City"
{
    Properties
    {
        [NoScaleOffset] _Day ("Fronts, alpha is glass", 2DArray) = "" {}
        [NoScaleOffset] _Shape ("Directions, glass", 2DArray) = "" {}
        [NoScaleOffset] _Lit ("Rooms and signs at night", 2DArray) = "" {}
        _Rooms ("Strength of the rooms, share that is lit, dullness", Vector) = (0, 0, 1, 0)
        _Far ("Far away: without directions", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D_ARRAY(_Day); SAMPLER(sampler_Day); TEXTURE2D_ARRAY(_Shape); SAMPLER(sampler_Shape); TEXTURE2D_ARRAY(_Lit); SAMPLER(sampler_Lit);
        CBUFFER_START(UnityPerMaterial)
            float4 _Rooms; float _Far;
        CBUFFER_END
        // colour.a: shade near the ground; uv: metres along and above the ground floor; own: picture, dice, flat, lamps; high: of the house.
        struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; float2 high : TEXCOORD2; };
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            struct Mid { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; float4 own : TEXCOORD1; float3 sky : TEXCOORD2; float3 n : TEXCOORD3; float3 world : TEXCOORD4; float3 tint : TEXCOORD5; float4 air : TEXCOORD6; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = normalize(v.n.xyz); o.uv = float4(v.uv, v.high.x, v.colour.a); o.own = float4(floor(v.own.x * 255.0 + 0.5), v.own.y, v.own.z, v.own.w); o.tint = v.colour.rgb;
                o.sky = ApexRound(o.n) + lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, o.n.y * 0.5 + 0.5) * INV_PI + _ApexSun.rgb * (INV_PI * max(0.0, _ApexSunWay.y) * (0.15 - 0.15 * o.n.y)); o.air = ApexFogAt(o.world); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float2 at = i.uv.xy; float4 slope = float4(ddx(at), ddy(at)) / 16.0; float y = at.y, H = i.uv.z, is = step(0.5, i.own.z), layer = floor(i.own.x + 0.5);
                float v = y < 0.0 ? 14.0 + frac(y) : y < 4.0 ? y : y > H - 4.0 ? 14.0 - (H - y) : 4.0 + fmod(y - 4.0, 6.0); float2 uv = float2(at.x, lerp(v, y, is)) / 16.0;
                float4 wall = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Day, sampler_Day, uv, layer, slope.xy, slope.zw); float3 n = i.n, tone = wall.rgb * i.tint * i.tint * 1.5; float glass = wall.a * (1.0 - is);
                if (_Far < 0.5 && is < 0.5 && i.air.w < 90.0)
                {
                    float2 lean = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Shape, sampler_Shape, uv, layer, slope.xy, slope.zw).xy * 2.0 - 1.0; lean *= 1.0 - smoothstep(50.0, 90.0, i.air.w); float3 along = normalize(cross(i.n, float3(0, 1, 0)) + float3(0, 0, 1e-5)); n = normalize(n + along * lean.x + float3(0, lean.y, 0));
                }
                // Deep in a street a wall sees less of the sky.
                float open = 1.0 - i.uv.w * exp(-max(y, 0.0) / 12.0) * 0.6 * (1.0 - is) - i.uv.w * is * 0.4, bent = 1.0 + dot(n - i.n, float3(0, 0.55, 0)); float3 sun = _ApexSun.rgb * (INV_PI * saturate(dot(n, _ApexSunWay.xyz)));
                float shadow = sun.r > 0.0 ? ApexShadow(i.world) : 0.0; float3 lamps = _ApexCity.rgb * INV_PI * (i.own.w * exp(-abs(y - 2.2) * 0.22) * (1.0 - is) * 1.6 + 0.05 * exp(-max(y, 0.0) * 0.05));
                float3 c = tone * _Rooms.z * (i.sky * (open * bent) + sun * shadow + lamps + ApexBeam(i.world, n) * INV_PI);
                // Glass: the sky it mirrors, low down the houses on the other side.
                float3 way = normalize(i.world - _WorldSpaceCameraPos), back = reflect(way, i.n); back.xz += sin(at.yx * float2(1.9, 1.3) + at * 0.7) * 0.03; back.y = abs(back.y) + 0.02; float slant = 1.0 - abs(dot(way, i.n)); slant *= slant;
                float over = smoothstep(0.02, 0.35, back.y) * open, share = glass * lerp(0.30, 0.95, slant * slant); c = lerp(c, min(ApexSkyAt(back, 0.12), 2.5) * lerp(0.28, 1.0, over), share);
                if (_Rooms.x > 0.0 && is < 0.5)
                {
                    float2 room = float2(floor(at.x / 4.0), y < 4.0 ? -1.0 : floor((y - 4.0) / 3.0)); float dice = frac(sin(dot(fmod(room, float2(289.0, 97.0)) + floor(i.own.y * 255.0 + 0.5) * float2(1.7, 3.1), float2(12.9898, 78.233))) * 43758.5453), near = 1.0 - smoothstep(0.35, 1.0, max(length(slope.xz), length(slope.yw)) * 4.0);
                    float on = y < 4.0 ? 0.35 + 0.65 * step(0.25, dice) : lerp(_Rooms.y * 0.8, step(1.0 - _Rooms.y, dice) * (0.5 + 0.8 * frac(dice * 47.0)), near); if (y >= H - 0.9 || y < 0.0) on = 0.0; c += SAMPLE_TEXTURE2D_ARRAY_GRAD(_Lit, sampler_Lit, uv, layer, slope.xy, slope.zw).rgb * (on * _Rooms.x);
                }
                return half4(ApexThrough(c, i.air), 1);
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
