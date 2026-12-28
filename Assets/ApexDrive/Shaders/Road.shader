// The road: asphalt of a street circuit with its rubber, dust, kerbs, painted lines and water (Road.apx).
Shader "Apex/Road"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Stones: lean, light", 2D) = "grey" {}
        [NoScaleOffset] _Streaks ("The same at speed", 2D) = "grey" {}
        [NoScaleOffset] _Wide ("Paving, rubber, height", 2D) = "grey" {}
        [NoScaleOffset] _Marks ("Figures and arrows", 2D) = "black" {}
        [Toggle(APEX_MARKS)] _IsMarks ("Marks on the road", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 0
        _Write ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+20" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Grain); SAMPLER(sampler_Grain); TEXTURE2D(_Streaks); SAMPLER(sampler_Streaks); TEXTURE2D(_Wide); SAMPLER(sampler_Wide); TEXTURE2D(_Marks); SAMPLER(sampler_Marks);
        CBUFFER_START(UnityPerMaterial)
            float _IsMarks, _Src, _Dst, _Write;
        CBUFFER_END
        #if defined(APEX_MARKS)
        struct In { float4 at : POSITION; float3 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; };
        #else
        struct In { float4 at : POSITION; float3 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; };
        #endif
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Blend [_Src] [_Dst] ZWrite [_Write]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_MARKS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float2 road : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; float4 paint : TEXCOORD3; float3 n : TEXCOORD4; float3 world : TEXCOORD5; float4 spot : TEXCOORD6; float4 air : TEXCOORD7; float3 around : TEXCOORD8; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); o.road = v.uv; o.a = v.a; o.b = v.b; o.spot = ApexSpot(o.world); o.spot.x = v.uv.x; o.air = ApexFogAt(o.world);
                float3 p = v.colour.rgb; o.paint = float4(p * p, v.colour.a); float3 to = normalize(o.world - _WorldSpaceCameraPos) * float3(1, -1, 1); o.around = ApexSkyAt(lerp(to, float3(0, 1, 0), 0.65), 0.86);
                #if defined(APEX_MARKS)
                #if UNITY_REVERSED_Z
                o.clip.z += 0.00002 * o.clip.w;
                #else
                o.clip.z -= 0.00004 * o.clip.w;
                #endif
                #endif
                return o;
            }
            // How much of a pixel lies between a and b. Exact, so lines neither flicker nor get thicker far away.
            float span(float v, float a, float b, float size) { return clamp((min(v + size * 0.5, b) - max(v - size * 0.5, a)) / size, 0.0, 1.0); }
            float dashed(float v, float every, float len, float size)
            {
                float2 e = float2(v + size * 0.5, v - size * 0.5), k = floor(e / every), s = k * len + min(e - k * every, float2(len, len)); return clamp((s.x - s.y) / size, 0.0, 1.0);
            }
            float2 rings(float2 p, float time)
            {
                float2 cell = floor(p); float3 h = frac(sin(float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)))) * 4375.85);
                float age = frac(time + h.z); float2 d = p - cell - 0.3 - 0.4 * h.xy; float r = length(d) + 1e-4, front = age * 0.3, ring = sin(clamp((r - front) * 42.0, -6.2832, 6.2832)); return d / r * ring * (1.0 - age) * step(r, 0.3) * step(0.25, h.x);
            }
            half4 frag(Mid i) : SV_Target
            {
                float2 at = i.road; float side = step(0.0, at.x), ax = abs(at.x); float2 foot = float2(length(float2(ddx(at.x), ddy(at.x))), length(float2(ddx(at.y), ddy(at.y)))) + 1e-4; foot.y += _ApexTime.z * 0.2;
                // Stones at rest, lines at speed.
                float2 tile = at / 3.2; half3 g; if (_ApexTime.w < 0.01) g = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, tile).rgb; else if (_ApexTime.w > 0.99) g = SAMPLE_TEXTURE2D(_Streaks, sampler_Streaks, tile).rgb; else g = lerp(SAMPLE_TEXTURE2D(_Grain, sampler_Grain, tile).rgb, SAMPLE_TEXTURE2D(_Streaks, sampler_Streaks, tile).rgb, _ApexTime.w); half3 w = SAMPLE_TEXTURE2D(_Wide, sampler_Wide, float2(at.x / 16.0 + 0.5, at.y / 160.0)).rgb;
                half grain = (g.b - 0.5) * 7.3, tar = 1.0 - smoothstep(0.1, 0.22, w.r); half2 lean = (0.5 - g.rg) * 1.5;
                #if defined(APEX_MARKS)
                float off = 3.0, braked = 0.0, wall = 8.1, kerbs = 0.0, kerb = 0.0; float2 walls = 8.1;
                #else
                float off = i.a.x, braked = i.a.w; float2 walls = i.a.yz, kerbTwo = i.b.xy; float wall = lerp(walls.x, walls.y, side), kerb = lerp(kerbTwo.x, kerbTwo.y, side);
                #endif
                // Rubber: two broad bands on the ideal line, skid marks where the cars brake.
                half aside = abs(off), band = (1.0 - smoothstep(0.0, 1.3, abs(aside - 0.85))) * 0.6 + (1.0 - smoothstep(0.8, 4.4, aside)) * 0.4, streak = min(w.g * 2.0, 1.0), skid = max(w.g * 2.0 - 1.0, 0.0);
                half rubber = min(1.0, band * 0.85 * (0.42 + 1.1 * streak) + skid * (braked * (1.0 - smoothstep(2.5, 6.0, aside)) + 0.22 * band));
                half tone = 1.0 + (w.r - 0.5) * 1.9; half3 c = half3(0.0945, 0.0935, 0.0915) * (tone * i.paint.a * 2.0 * (1.0 + grain * 0.36));
                // Dust off the line and next to the walls.
                half dust = smoothstep(2.4, 6.5, aside) * (0.12 + 0.36 * w.b) * (1.0 - 0.5 * streak) + smoothstep(wall - 1.2, wall + 0.1, ax) * 0.4; c = lerp(c, float3(0.175, 0.163, 0.142) * (1.0 + grain * 0.3), min(dust, 0.7) * 0.5); c *= 1.0 - rubber * 0.74;
                half rough = lerp(0.74 - grain * 0.04 - (w.r - 0.5) * 0.3 - rubber * 0.2, 0.36, tar), worn = smoothstep(-2.4, -0.7, grain) * (1.0 - 0.5 * rubber), cover = 0.0; half3 paint = half3(0.66, 0.655, 0.63); half2 slope = 0.0;
                #if defined(APEX_MARKS)
                {
                    float2 m = i.a.xy, half_ = i.a.zw; float kind = i.paint.a * 4.0; float3 tint = i.paint.rgb;
                    if (kind < 0.5) cover = span(m.x, -half_.x, half_.x, foot.x) * span(m.y, -half_.y, half_.y, foot.y);
                    else if (kind < 1.5) { float2 q = m / (half_ * 2.0) + 0.5; float d = SAMPLE_TEXTURE2D(_Marks, sampler_Marks, lerp(i.b.xy, i.b.zw, q)).r, soft = clamp(fwidth(d) * 0.75, 0.02, 0.5); cover = smoothstep(0.5 - soft, 0.5 + soft, d) * step(abs(m.x), half_.x) * step(abs(m.y), half_.y); }
                    else { float2 p = m / 0.8, s = foot / 0.8, k = 2.0 * (abs(frac((p - 0.5 * s) * 0.5) - 0.5) - abs(frac((p + 0.5 * s) * 0.5) - 0.5)) / s; cover = span(m.x, -half_.x, half_.x, foot.x) * span(m.y, -half_.y, half_.y, foot.y); paint *= 0.5 - 0.49 * k.x * k.y; }
                    paint *= tint; worn = lerp(worn, 1.0, 0.25); c = float3(0.0945, 0.0935, 0.0915);
                }
                #else
                {
                    // Painted run-off with lighter stripes, where the wall steps back.
                    float room = wall - 8.1, area = span(ax, 8.14, wall - 0.25, foot.x) * smoothstep(0.3, 1.2, room), stripe = dashed(at.y + ax * 1.6, 16.0, 2.2, foot.y + foot.x); paint = lerp(paint, lerp(i.paint.rgb, 0.66, stripe), area); cover = area;
                    float near = span(ax, 7.02, 7.17, foot.x); paint = lerp(paint, float3(0.68, 0.675, 0.65), near); cover = max(cover, near);
                    float k = span(ax, 7.24, 7.24 + 0.86 * min(1.0, kerb * 1.02), foot.x);
                    if (k > 0.0)
                    {
                        // Red and white stones, two metres each.
                        float red = dashed(at.y, 4.0, 2.0, foot.y); half3 stone = lerp(float3(0.64, 0.63, 0.6), float3(0.38, 0.01, 0.008), red); paint = lerp(paint, stone * (1.0 - 0.45 * streak * streak), k); cover = max(cover, k); worn = lerp(worn, 1.0, k * 0.8);
                        slope = float2(0.0, 0.34 * sin(at.y * 12.566) * clamp(1.5 - foot.y * 3.0, 0.0, 1.0)) * k;
                    }
                    float gutter = smoothstep(wall - foot.x, wall + 0.02 + foot.x, ax); c = lerp(c, float3(0.2, 0.195, 0.18) * (1.0 + grain * 0.12) * tone, gutter); cover *= 1.0 - gutter;
                }
                #endif
                cover *= worn; c = lerp(c, paint * (1.0 + grain * 0.05), cover); rough = lerp(rough, 0.55, cover * 0.7); lean *= 1.0 - cover * 0.5;

                // Light. sunny: straight from the sun; inside: in the tunnel.
                float deep = 150.0 - abs(i.spot.w), inside = smoothstep(-0.6, 0.6, deep), mouth = exp(-max(deep, 0.0) * 0.09), sunny = (1.0 - inside) * ApexShadow(i.world), wet = _ApexMood.z;
                float3 up = _ApexHemiHigh.rgb + ApexRound(float3(0, 1, 0)) * PI, sky = up * lerp(1.0, 0.02 + 0.45 * mouth, inside) * (1.0 - 0.3 * smoothstep(wall - 1.1, wall + 0.4, ax));
                float3 V = normalize(_WorldSpaceCameraPos - i.world), T = normalize(cross(i.n, float3(0, 0, 1))), base = normalize(i.n); float3 N = normalize(base + float3(lean.x * 0.8 + slope.x, 0, lean.y * 0.8 + slope.y)); float ny = max(dot(N, V), 0.02);

                // Water: a film on everything, and pools in the low places, in the tracks of the tyres and along the edges.
                float pool = 0.0, film = 0.0;
                if (wet > 0.01)
                {
                    float low = w.b * 0.8 + streak * 0.2 - 0.16 * band - 0.34 * smoothstep(wall - 3.3, wall - 0.7, ax), level = wet * 0.4 - 0.12; pool = (1.0 - smoothstep(level - 0.05, level + 0.05, low)) * (1.0 - inside);
                    film = wet * (0.62 + 0.38 * (1.0 - smoothstep(level, level + 0.45, low))) * (1.0 - inside * 0.85); c *= 1.0 - 0.42 * film - 0.16 * pool; rough = lerp(lerp(rough, 0.26, film), 0.04, pool); lean = (lean + slope) * (1.0 - 0.72 * film) * (1.0 - pool);
                    float near = clamp(1.3 - foot.y * 7.0, 0.0, 1.0) * smoothstep(0.5, 0.9, wet) * film;
                    if (near > 0.0) { float2x2 turn = float2x2(0.8, 0.6, -0.6, 0.8); lean += (rings(mul(turn, at) * 3.1, _ApexTime.x * 1.7) + rings(at.yx * 2.3, _ApexTime.x * 1.4 + 0.4)) * near * (0.05 + 0.1 * pool); }
                    N = normalize(base + float3(lean.x * 0.8, 0, lean.y * 0.8)); ny = max(dot(N, V), 0.02);
                }
                half3 light = sky, shine = 0.0; float a = rough * rough, nl = max(dot(N, _ApexSunWay.xyz), 0.0);
                {
                    float3 H = normalize(V + _ApexSunWay.xyz); float nh = max(dot(N, H), 0.0), vh = max(dot(V, H), 0.0), a2 = a * a, q = nh * nh * (a2 - 1.0) + 1.0, glint = a2 / (q * q) * 0.5 / lerp(2.0 * nl * ny, nl + ny, a);
                    float3 beamed = _ApexSun.rgb * (nl * sunny); light += beamed; shine += beamed * (min(glint, 60.0) * INV_PI * (0.04 + 0.8 * ApexFifth(1.0 - vh)));
                }
                // Mirror of the sky; the walls stand in it, too.
                float3 R = reflect(-V, N); R.y = abs(R.y); half mirror = ApexMirror(0.04, rough, ny).x; half3 around = i.around;
                if (wet > 0.01 || cover > 0.01) around = ApexSkyAt(normalize(lerp(R, float3(0, 1, 0), a)), rough); around *= lerp(1.0, 0.03 + 0.3 * mouth, inside);
                if (film > 0.0)
                {
                    // What stands beside the road, upside down in the water. The picture of it was taken 0.25 m above the middle of the road.
                    float2 h = _ApexAroundAt.zw; float right = R.x * h.y - R.z * h.x, hand = right < 0.0 ? -1.0 : 1.0, wide = max(abs(right), 0.03); float mine = lerp(walls.x, walls.y, 0.5 + 0.5 * hand), away = max(mine - hand * at.x, 0.3), high = max(away * R.y / wide - 0.25, 0.0) / mine; high /= 1.0 + high;
                    float4 beside = SAMPLE_TEXTURE2D_LOD(_ApexAround, sampler_ApexAround, float2((at.y + away * dot(R.xz, h) / wide) * _ApexAroundAt.y, 0.5 + 0.5 * hand * high), log2(1.0 + 90.0 * a + 0.3 / wide)); around = lerp(around, beside.rgb * (2.0 * _ApexAroundLight.rgb), beside.a * film * (1.0 - inside));
                }
                // Floodlights: a pool below each mast, dusk between them, and long streaks on wet ground.
                float night = _ApexMood.y;
                if (night > 0.0)
                {
                    float lit = night * (1.0 - inside), under = ApexPool(at.x, i.spot.z); light += float3(1.0, 0.97, 0.915) * (2.7 * lit); light *= 1.0 - lit * (0.68 - 0.84 * under);
                    if (film > 0.0) around += float3(1.0, 0.95, 0.86) * (lit * film * (0.25 + 2.2 * ApexFifth(1.0 - ny) * (0.3 + under)));
                }
                if (inside > 0.0)
                {
                    float3 p = float3(at.x, 0.0, i.spot.w), den = ApexDen(p, float3(0, 1, 0)); light = lerp(light, den * PI, inside); float t = 6.3 / max(R.y, 0.03), wx = 0.5 + a * t * 0.35, dx = abs(at.x) - 3.1; around += _ApexDenLamps.rgb * (inside * min(5.0 / wx, 6.0) * exp(-dx * dx / (wx * wx)) * 0.4);
                }
                half3 all = c * light * INV_PI + shine + around * mirror; all = ApexThrough(all, i.air);
                #if defined(APEX_MARKS)
                return half4(all, cover);
                #else
                return half4(all, 1);
                #endif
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
