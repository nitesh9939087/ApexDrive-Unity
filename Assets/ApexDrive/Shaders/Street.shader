// The ground of San Francisco (CityGround.apx): asphalt with its lines, pavements, grass, from pictures, with fine stones close by, rain and lamps.
// colour: tint, number of the picture (0 asphalt, 1 zebra, 2 and 4 roads, 3 and 5 crossings, 6 grass, 7 car park, 8 and 9 pavement, 10 paint, 11 concrete).
Shader "Apex/Street"
{
    Properties
    {
        [NoScaleOffset] _Main ("Pictures", 2DArray) = "" {}
        [NoScaleOffset] _Grain ("Stones: light, lean", 2D) = "grey" {}
        [NoScaleOffset] _Wide ("Paving, rubber, height", 2D) = "grey" {}
        [NoScaleOffset] _Place ("Lamps and sky at a place of the city", 2D) = "black" {}
        _Field ("Corner of the city, 1 / size", Vector) = (0, 0, 1, 1)
        _Tone ("Light of asphalt, pavement, grass, paint", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+20" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D_ARRAY(_Main); SAMPLER(sampler_Main); TEXTURE2D(_Grain); SAMPLER(sampler_Grain); TEXTURE2D(_Wide); SAMPLER(sampler_Wide); TEXTURE2D(_Place); SAMPLER(sampler_Place);
        CBUFFER_START(UnityPerMaterial)
            float4 _Field, _Tone;
        CBUFFER_END
        struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; };
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; float4 tint : TEXCOORD1; float3 n : TEXCOORD2; float3 world : TEXCOORD3; float4 air : TEXCOORD4; float3 around : TEXCOORD5; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n.xyz); float layer = floor(v.colour.a * 255.0 + 0.5); o.uv = float4(v.uv, layer, 0); o.tint = float4(v.colour.rgb * v.colour.rgb, 0); o.air = ApexFogAt(o.world);
                float3 to = normalize(o.world - _WorldSpaceCameraPos) * float3(1, -1, 1); o.around = ApexSkyAt(lerp(to, float3(0, 1, 0), 0.65), 0.86); return o;
            }
            float2 rings(float2 p, float time)
            {
                float2 cell = floor(p); float3 h = frac(sin(float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)))) * 4375.85);
                float age = frac(time + h.z); float2 d = p - cell - 0.3 - 0.4 * h.xy; float r = length(d) + 1e-4, front = age * 0.3, ring = sin(clamp((r - front) * 42.0, -6.2832, 6.2832)); return d / r * ring * (1.0 - age) * step(r, 0.3) * step(0.25, h.x);
            }
            half4 frag(Mid i) : SV_Target
            {
                float layer = floor(i.uv.z + 0.5), grass = step(abs(layer - 6.0), 0.5), paved = step(7.5, layer) * step(layer, 9.5), paint = step(abs(layer - 10.0), 0.5), stone = step(10.5, layer), road = 1.0 - saturate(grass + paved + stone); float2 at = i.world.xz;
                float slab = step(abs(layer - 8.0), 0.5); float2 joint = abs(frac(i.uv.xy * 2.0 + 0.5) - 0.5), wide = fwidth(i.uv.xy * 2.0); float gap = slab * max(1.0 - smoothstep(0.006, 0.006 + wide.x * 1.2, joint.x), 1.0 - smoothstep(0.006, 0.006 + wide.y * 1.2, joint.y)) * saturate(1.4 - max(wide.x, wide.y) * 7.0);
                float3 pic = SAMPLE_TEXTURE2D_ARRAY(_Main, sampler_Main, i.uv.xy * (1.0 + 3.0 * slab), layer).rgb; pic = lerp(pic, lerp(float3(0.150, 0.150, 0.148), pic, 0.5) * (1.0 - 0.45 * gap), slab); float3 g = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, at / 3.2).rgb, w = SAMPLE_TEXTURE2D(_Wide, sampler_Wide, float2(at.x / 17.0, at.y / 61.0)).rgb; float2 place = SAMPLE_TEXTURE2D(_Place, sampler_Place, (at - _Field.xy) * _Field.zw).rg;
                float luma = dot(g, float3(0.299, 0.587, 0.114)), grain = (luma - 0.5) * 7.5, white = smoothstep(0.12, 0.32, min(pic.r, pic.g)) * road; float2 lean = float2(g.b - luma, g.r - luma) * float2(0.86, 1.09) * (0.35 + 0.65 * road);
                float3 c = pic * i.tint.rgb * (road * lerp(_Tone.x, _Tone.w, max(white, paint)) + (paved + stone) * _Tone.y + grass * _Tone.z) * (1.0 + grain * (0.30 * road + 0.10) * (1.0 - 0.6 * white)) * (1.0 + (w.r - 0.5) * 0.9);
                float rough = lerp(0.86, 0.6, white * 0.6) - grain * 0.03, wet = _ApexMood.z * (1.0 - grass), open = 0.46 + 0.54 * place.g, up = saturate(i.n.y); float3 base = normalize(i.n), V = normalize(_WorldSpaceCameraPos - i.world), N = normalize(base + float3(lean.x, 0, lean.y) * 0.8); float pool = 0.0, film = 0.0;
                float3 sky = (lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, base.y * 0.5 + 0.5) + ApexRound(base) * PI) * open; sky += _ApexSun.rgb * (max(0.0, _ApexSunWay.y) * 0.085); sky = lerp(dot(sky, float3(0.30, 0.56, 0.14)) * float3(1.05, 1.0, 0.93), sky, 0.42 + 0.3 * wet);
                if (wet > 0.01)
                {
                    float low = w.b * 0.8 + 0.12 + 0.25 * paved, level = wet * 0.4 - 0.12, foot = length(float2(ddx(at.x), ddy(at.y))); pool = (1.0 - smoothstep(level - 0.05, level + 0.05, low)) * up; film = wet * (0.62 + 0.38 * (1.0 - smoothstep(level, level + 0.45, low))) * up;
                    c *= 1.0 - 0.42 * film - 0.16 * pool; rough = lerp(lerp(rough, 0.26, film), 0.05, pool); lean *= (1.0 - 0.72 * film) * (1.0 - pool); float near = clamp(1.3 - foot * 7.0, 0.0, 1.0) * smoothstep(0.5, 0.9, wet) * film; if (near > 0.0) lean += rings(at * 2.7, _ApexTime.x * 1.7) * near * (0.05 + 0.1 * pool); N = normalize(base + float3(lean.x, 0, lean.y) * 0.8);
                }
                float ny = max(dot(N, V), 0.02), a = rough * rough, nl = max(dot(N, _ApexSunWay.xyz), 0.0); float3 light = sky, shine = 0.0;
                if (nl > 0.0)
                {
                    float3 H = normalize(V + _ApexSunWay.xyz); float nh = max(dot(N, H), 0.0), vh = max(dot(V, H), 0.0), a2 = a * a, q = nh * nh * (a2 - 1.0) + 1.0, glint = a2 / (q * q) * 0.5 / lerp(2.0 * nl * ny, nl + ny, a); float3 beamed = _ApexSun.rgb * (nl * ApexShadow(i.world)); light += beamed; shine = beamed * (min(glint, 60.0) * INV_PI * (0.022 + 0.8 * ApexFifth(1.0 - vh))) * (1.0 - 0.7 * grass);
                }
                float3 lamps = _ApexCity.rgb * (place.r * 1.6 * (0.35 + 0.65 * up)); light += lamps + ApexBeam(i.world, N);
                float3 R = reflect(-V, N); R.y = abs(R.y); float mirror = (0.035 + 0.05 * film + (1.0 - min(rough * 1.3, 0.96)) * ApexFifth(1.0 - ny)) * (1.0 - 0.8 * grass); float3 around = i.around; if (film > 0.0) around = ApexSkyAt(normalize(lerp(R, float3(0, 1, 0), a)), rough);
                // Low down houses stand in the way of the sky; on wet ground the lamps draw long streaks.
                around *= lerp(1.0, 0.35 + 0.65 * smoothstep(0.02, 0.5, R.y), 1.0 - open * 0.5) * lerp(0.45, 1.0, open); if (film > 0.0) around += lamps * (film * (0.12 + 1.4 * ApexFifth(1.0 - ny))) + _ApexCity.rgb * (film * 0.05);
                return half4(ApexThrough(c * light * INV_PI + shine + around * mirror, i.air), 1);
            }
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
