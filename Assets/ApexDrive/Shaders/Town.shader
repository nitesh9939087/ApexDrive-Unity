// Houses, hotels, towers (Town.apx). The light is summed up at the corners; a pixel looks up its wall,
// the sky in its glass and at night the lit rooms.
Shader "Apex/Town"
{
    Properties
    {
        [NoScaleOffset] _Day ("Fronts, alpha is glass", 2DArray) = "" {}
        [NoScaleOffset] _Lit ("Rooms at night", 2DArray) = "" {}
        _Street ("Lamps of the street", Color) = (0, 0, 0, 0)
        _Rooms ("Strength of the rooms, dullness", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D_ARRAY(_Day); SAMPLER(sampler_Day); TEXTURE2D_ARRAY(_Lit); SAMPLER(sampler_Lit);
        CBUFFER_START(UnityPerMaterial)
            float4 _Street, _Rooms;
        CBUFFER_END
        // n.w: share of light that glass mirrors; colour.a: sky that this corner sees; kind: tile, house, foot.
        struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 kind : TEXCOORD1; };
        static const float2 ROOMS[16] = { float2(6, 6), float2(5, 6), float2(4, 6), float2(5, 5), float2(4, 6), float2(4, 6), float2(6, 6), float2(8, 6), float2(6, 6), float2(4, 6), float2(1, 4), float2(1, 8), float2(1, 1), float2(1, 1), float2(1, 1), float2(1, 1) };
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            struct Mid { float4 clip : SV_POSITION; float3 uv : TEXCOORD0; float2 room : TEXCOORD1; float3 shade : TEXCOORD2; float3 sunny : TEXCOORD3; float4 face : TEXCOORD4; float3 world : TEXCOORD5; float4 air : TEXCOORD6; float3 tint : TEXCOORD7; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); float3 n = normalize(v.n.xyz); float open = v.colour.a, tile = floor(v.kind.x * 255.0 + 0.5); float4 spot = ApexSpot(o.world); float y = o.world.y - spot.y;
                float2 off = smoothstep(float2(17.0, 5.0), float2(50.0, 30.0), float2(abs(spot.x), y)); float near = 1.0 - step(0.9, _ApexMood.y) * _ApexMood.y * (1.0 - (1.0 - off.x) * (1.0 - off.y * 0.93) * 0.8);
                float3 light = ApexRound(n) + lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, n.y * 0.5 + 0.5) * INV_PI, sun = _ApexSun.rgb * INV_PI;
                light += sun * (_ApexSunWay.y * (0.17 - 0.17 * n.y)); light *= open * (0.12 + 0.88 * near);
                light += _Street.rgb * (0.7 * (tile == 3.0 ? 2.6 : exp(-max(0.0, y) * 0.09)));
                float3 paint = v.colour.rgb; o.shade = paint * light * _Rooms.y; o.sunny = paint * sun * (near * max(0.0, dot(n, _ApexSunWay.xyz)) * smoothstep(0.2, 0.7, open) * _Rooms.y); o.tint = paint * paint;
                o.uv = float3(v.uv.x, -v.uv.y, tile); o.room = v.uv * ROOMS[(int)tile]; o.room.x += floor(v.kind.y * 255.0 + 0.5) * 37.0; o.face = float4(n, max(0.0, v.n.w)); o.air = ApexFogAt(o.world); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float tile = floor(i.uv.z + 0.5); float4 wall = SAMPLE_TEXTURE2D_ARRAY(_Day, sampler_Day, i.uv.xy, tile); float3 c = wall.rgb * (i.shade + i.sunny * ApexShadow(i.world));
                // Glass: the sky it mirrors, more of it at a flat angle. The panes are never quite even.
                float3 way = normalize(i.world - _WorldSpaceCameraPos), back = reflect(way, i.face.xyz); back.xz += sin(i.uv.yx * float2(9.4, 6.3) + i.uv.xy * 2.1) * 0.035; back.y = abs(back.y) + 0.02;
                float slant = 1.0 - abs(dot(way, i.face.xyz)); slant *= slant; float shine = wall.a * lerp(i.face.w, min(1.0, 0.32 + i.face.w * 1.15), slant * slant);
                // Low down it is not the sky but the other side of the street.
                float over = smoothstep(0.03, 0.42, back.y); c = lerp(c, min(ApexSkyAt(back, 0.14), 2.5) * lerp(float3(0.38, 0.40, 0.43), i.tint, over), shine);
                if (_Rooms.x > 0.0)
                {
                    float2 across = fwidth(i.room); float near = 1.0 - smoothstep(0.3, 0.8, max(across.x, across.y)); float2 room = fmod(floor(i.room), float2(289.0, 97.0)); float dice = frac(sin(dot(room, float2(12.9898, 78.233))) * 43758.5453);
                    float on = tile == 10.0 ? 1.0 : lerp(_ApexNight.x * 0.9, step(1.0 - _ApexNight.x, dice) * (0.55 + 0.7 * frac(dice * 47.0)), near); c += SAMPLE_TEXTURE2D_ARRAY(_Lit, sampler_Lit, i.uv.xy, tile).rgb * (on * _Rooms.x);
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
