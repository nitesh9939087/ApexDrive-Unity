// Streets of the free city (City.apx, "road"). The paint on them is worked out, not a picture: it stays sharp close by and calm far away.
Shader "Apex/CityRoad"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Stones: light, lean", 2D) = "grey" {}
        [NoScaleOffset] _Streaks ("The same at speed", 2D) = "grey" {}
        [NoScaleOffset] _Wide ("Paving, rubber, height", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+20" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Grain); SAMPLER(sampler_Grain); TEXTURE2D(_Streaks); SAMPLER(sampler_Streaks); TEXTURE2D(_Wide); SAMPLER(sampler_Wide);
        CBUFFER_START(UnityPerMaterial)
            float4 _Spare;
        CBUFFER_END
        // colour: tone / 2, light of the lamps, shade; uv: metres to the right and along; own: half width, length, lanes each way, kind (0 plain, 1 street between two crossings, 2 Harbour Drive).
        struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; };
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float4 road : TEXCOORD0; float4 own : TEXCOORD1; float3 n : TEXCOORD2; float3 world : TEXCOORD3; float4 air : TEXCOORD4; float3 around : TEXCOORD5; float shade : TEXCOORD6; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n.xyz); o.road = float4(v.uv, v.colour.r * 2.0, v.colour.g); o.own = v.own; o.shade = 1.0 - v.colour.b; o.air = ApexFogAt(o.world);
                float3 to = normalize(o.world - _WorldSpaceCameraPos) * float3(1, -1, 1); o.around = ApexSkyAt(lerp(to, float3(0, 1, 0), 0.65), 0.86); return o;
            }
            // How much of a pixel lies between a and b, and in dashes. Exact, so lines neither flicker nor get thicker far away.
            float span(float v, float a, float b, float size) { return clamp((min(v + size * 0.5, b) - max(v - size * 0.5, a)) / size, 0.0, 1.0); }
            float dashed(float v, float every, float len, float size) { float2 e = float2(v + size * 0.5, v - size * 0.5), k = floor(e / every), s = k * len + min(e - k * every, float2(len, len)); return clamp((s.x - s.y) / size, 0.0, 1.0); }
            float2 rings(float2 p, float time)
            {
                float2 cell = floor(p); float3 h = frac(sin(float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)))) * 4375.85);
                float age = frac(time + h.z); float2 d = p - cell - 0.3 - 0.4 * h.xy; float r = length(d) + 1e-4, front = age * 0.3, ring = sin(clamp((r - front) * 42.0, -6.2832, 6.2832)); return d / r * ring * (1.0 - age) * step(r, 0.3) * step(0.25, h.x);
            }
            half4 frag(Mid i) : SV_Target
            {
                float2 at = i.world.xz, line_ = i.road.xy; float ax = abs(line_.x), half_ = i.own.x, len = i.own.y, lanes = i.own.z, kind = i.own.w; float2 foot = float2(length(float2(ddx(line_.x), ddy(line_.x))), length(float2(ddx(line_.y), ddy(line_.y)))) + 1e-4;
                // Lines of speed only run along a road, so they need its own metres; crossings keep their stones.
                float along = step(0.5, kind), fast = _ApexTime.w * along; float2 tile = lerp(at, line_, along) / 3.2; float3 g = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, tile).rgb; if (fast > 0.01) g = lerp(g, SAMPLE_TEXTURE2D(_Streaks, sampler_Streaks, tile).rgb, fast); float3 w = SAMPLE_TEXTURE2D(_Wide, sampler_Wide, float2(at.x / 17.0, at.y / 61.0)).rgb;
                float luma = dot(g, float3(0.299, 0.587, 0.114)), grain = (luma - 0.5) * 7.5; float2 lean = float2(g.b - luma, g.r - luma) * float2(0.86, 1.09);
                // Tyres polish two tracks in each lane; between them oil has dripped.
                float lane = half_ / max(lanes, 1.0), within = lanes > 0.0 ? abs(abs(frac(ax / lane) - 0.5) * lane - 0.8) : 9.0, track = (1.0 - smoothstep(0.1, 0.65, within)) * along, oil = (1.0 - smoothstep(0.1, 0.7, abs(frac(ax / lane) - 0.5) * lane)) * along;
                float tone = 1.0 + (w.r - 0.5) * 1.5; float3 c = float3(0.078, 0.079, 0.081) * (tone * i.road.z * (1.0 + grain * 0.42) * (1.0 - 0.16 * track - 0.2 * oil * w.g)); float gutter = smoothstep(half_ - 0.55, half_ - 0.1, ax) * along; c = lerp(c, float3(0.17, 0.165, 0.15) * (1.0 + grain * 0.15) * tone, gutter * 0.75);
                float rough = 0.86 - grain * 0.03 - 0.05 * track, worn = smoothstep(-2.6, -0.8, grain) * (0.72 + 0.28 * w.b) * (1.0 - 0.25 * track), white = 0.0, yellow = 0.0;
                if (kind > 0.5)
                {
                    float ends = kind < 1.5 ? min(line_.y, len - line_.y) : 99.0, open = kind < 1.5 ? clamp((ends - 5.4) / foot.y + 0.5, 0.0, 1.0) : 1.0;
                    yellow = (lanes > 1.5 ? span(ax, 0.11, 0.24, foot.x) : span(line_.x, -0.07, 0.07, foot.x) * dashed(line_.y, 9.0, 4.5, foot.y)) * open;
                    if (lanes > 1.5) { float q = ax - lane * round(ax / lane); white = span(q, -0.06, 0.06, foot.x) * dashed(line_.y, 9.0, 3.0, foot.y) * step(1.0, ax) * step(ax, half_ - 1.0) * open; } if (kind > 1.5) white = max(white, span(ax, half_ - 0.75, half_ - 0.62, foot.x));
                    if (kind < 1.5)
                    {
                        float bars = dashed(line_.x + 60.0, 1.2, 0.6, foot.x) * span(ends, 0.8, 3.8, foot.y) * step(ax, half_ - 0.4); white = max(white, bars);
                        // Who drives on the right stops before the crossing.
                        float to = line_.x > 0.0 ? len - line_.y : line_.y; white = max(white, span(to, 4.5, 4.95, foot.y) * step(0.25, ax) * step(ax, half_ - 0.4));
                    }
                }
                float cover = max(white, yellow) * worn; float3 paint = lerp(float3(0.62, 0.62, 0.59), float3(0.58, 0.36, 0.045), step(white, yellow)); c = lerp(c, paint * (1.0 + grain * 0.05), cover); rough = lerp(rough, 0.55, cover * 0.7); lean *= 1.0 - cover * 0.5;

                float wet = _ApexMood.z, open_ = i.shade; float3 sky = (_ApexHemiHigh.rgb + ApexRound(float3(0, 1, 0)) * PI) * open_; sky = lerp(dot(sky, float3(0.30, 0.56, 0.14)) * float3(1.05, 1.0, 0.93), sky, 0.42 + 0.3 * wet); float3 V = normalize(_WorldSpaceCameraPos - i.world), base = normalize(i.n); float3 N = normalize(base + float3(lean.x, 0, lean.y) * 0.8); float ny = max(dot(N, V), 0.02), pool = 0.0, film = 0.0;
                if (wet > 0.01)
                {
                    float low = w.b * 0.8 + 0.12 - 0.14 * track - 0.34 * smoothstep(half_ - 2.6, half_ - 0.3, ax) * along, level = wet * 0.4 - 0.12; pool = 1.0 - smoothstep(level - 0.05, level + 0.05, low); film = wet * (0.62 + 0.38 * (1.0 - smoothstep(level, level + 0.45, low)));
                    c *= 1.0 - 0.42 * film - 0.16 * pool; rough = lerp(lerp(rough, 0.26, film), 0.05, pool); lean *= (1.0 - 0.72 * film) * (1.0 - pool); float near = clamp(1.3 - foot.y * 7.0, 0.0, 1.0) * smoothstep(0.5, 0.9, wet) * film; if (near > 0.0) lean += rings(at * 2.7, _ApexTime.x * 1.7) * near * (0.05 + 0.1 * pool); N = normalize(base + float3(lean.x, 0, lean.y) * 0.8); ny = max(dot(N, V), 0.02);
                }
                float3 light = sky, shine = 0.0; float a = rough * rough, nl = max(dot(N, _ApexSunWay.xyz), 0.0);
                if (nl > 0.0)
                {
                    float3 H = normalize(V + _ApexSunWay.xyz); float nh = max(dot(N, H), 0.0), vh = max(dot(V, H), 0.0), a2 = a * a, q = nh * nh * (a2 - 1.0) + 1.0, glint = a2 / (q * q) * 0.5 / lerp(2.0 * nl * ny, nl + ny, a); float3 beamed = _ApexSun.rgb * (nl * ApexShadow(i.world)); light += beamed; shine = beamed * (min(glint, 60.0) * INV_PI * (0.022 + 0.8 * ApexFifth(1.0 - vh)));
                }
                float3 lamps = _ApexCity.rgb * i.road.w; light += lamps + ApexBeam(i.world, N);
                float3 R = reflect(-V, N); R.y = abs(R.y); float mirror = 0.035 + 0.05 * film + (1.0 - min(rough * 1.3, 0.96)) * ApexFifth(1.0 - ny); float3 around = i.around; if (film > 0.0 || cover > 0.01) around = ApexSkyAt(normalize(lerp(R, float3(0, 1, 0), a)), rough);
                // Low down houses stand in the way of the sky; on wet ground the lamps draw long streaks.
                around *= lerp(1.0, 0.35 + 0.65 * smoothstep(0.02, 0.5, R.y), 1.0 - open_ * 0.5); if (film > 0.0) around += lamps * (film * (0.12 + 1.4 * ApexFifth(1.0 - ny))) + _ApexCity.rgb * (film * 0.05);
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
