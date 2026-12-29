// The road: asphalt of a street circuit with its rubber, dust, kerbs, painted lines and water (Road.apx).
Shader "Apex/Road"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Stones: lean, light, roughness", 2D) = "grey" {}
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
        float4 _ApexBeam; half _ApexBeams;            // the player's car: place, way it looks (x, z); how strong its front lamps shine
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
            struct Mid { float4 clip : SV_POSITION; float2 road : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; half4 paint : TEXCOORD3; half3 n : TEXCOORD4; float3 world : TEXCOORD5; float2 spot : TEXCOORD6; float4 air : TEXCOORD7; half3 around : TEXCOORD8; half3 up : TEXCOORD9; float2 beam : TEXCOORD10; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); o.road = v.uv; o.a = v.a; o.b = v.b; o.spot = ApexSpot(o.world).zw; o.air = ApexFogAt(o.world);
                float3 p = v.colour.rgb; o.paint = float4(p * p, v.colour.a); float3 to = normalize(o.world - _WorldSpaceCameraPos) * float3(1, -1, 1); o.around = ApexSkyAt(lerp(to, float3(0, 1, 0), 0.65), 0.86); o.up = _ApexHemiHigh.rgb + ApexRound(float3(0, 1, 0)) * PI; float2 away = o.world.xz - _ApexBeam.xy; o.beam = float2(away.x * _ApexBeam.w - away.y * _ApexBeam.z, dot(away, _ApexBeam.zw));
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
                // The road fills half of the picture: what only its edges, water, night or the tunnel need is worked out only there, and in half numbers where they are fine enough.
                float2 at = i.road, dx = ddx(at), dy = ddy(at), foot = sqrt(dx * dx + dy * dy) + 1e-4; float ax = abs(at.x); foot.y += _ApexTime.z * 0.2;
                // Stones at rest, lines at speed.
                float2 tile = at / 3.2; half4 g; if (_ApexTime.w < 0.01) g = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, tile); else if (_ApexTime.w > 0.99) g = SAMPLE_TEXTURE2D(_Streaks, sampler_Streaks, tile); else g = lerp(SAMPLE_TEXTURE2D(_Grain, sampler_Grain, tile), SAMPLE_TEXTURE2D(_Streaks, sampler_Streaks, tile), (half)_ApexTime.w); half3 w = SAMPLE_TEXTURE2D(_Wide, sampler_Wide, float2(at.x / 16.0 + 0.5, at.y / 160.0)).rgb;
                half grain = (g.b - 0.5h) * 7.3h, tar = 1.0h - smoothstep(0.1h, 0.22h, w.r); half2 lean = (0.5h - g.rg) * 1.5h, slope = 0.0h;
                #if defined(APEX_MARKS)
                half off = 3.0h, braked = 0.0h; float2 walls = 8.1; float wall = 8.1;
                #else
                half off = i.a.x, braked = i.a.w; float2 walls = i.a.yz; float wall = at.x >= 0.0 ? walls.y : walls.x;
                #endif
                // Rubber: two broad bands on the ideal line, skid marks where the cars brake.
                half aside = abs(off), band = (1.0h - smoothstep(0.0h, 1.3h, abs(aside - 0.85h))) * 0.6h + (1.0h - smoothstep(0.8h, 4.4h, aside)) * 0.4h, streak = min(w.g * 2.0h, 1.0h), skid = max(w.g * 2.0h - 1.0h, 0.0h);
                half rubber = min(1.0h, band * 0.85h * (0.42h + 1.1h * streak) + skid * (braked * (1.0h - smoothstep(2.5h, 6.0h, aside)) + 0.22h * band));
                half tone = 1.0h + (w.r - 0.5h) * 1.9h, worn = smoothstep(-2.4h, -0.7h, grain) * (1.0h - 0.5h * rubber), cover = 0.0h, open = 1.0h, gutter = 0.0h; half3 paint = half3(0.66, 0.655, 0.63);
                // Dust off the line and next to the walls.
                half dust = smoothstep(2.4h, 6.5h, aside) * (0.12h + 0.36h * w.b) * (1.0h - 0.5h * streak);
                #if defined(APEX_MARKS)
                {
                    float2 m = i.a.xy, half_ = i.a.zw; half kind = i.paint.a * 4.0h; half3 tint = i.paint.rgb;
                    if (kind < 0.5h) cover = span(m.x, -half_.x, half_.x, foot.x) * span(m.y, -half_.y, half_.y, foot.y);
                    else if (kind < 1.5h) { float2 q = m / (half_ * 2.0) + 0.5; float d = SAMPLE_TEXTURE2D(_Marks, sampler_Marks, lerp(i.b.xy, i.b.zw, q)).r, soft = clamp(fwidth(d) * 0.75, 0.02, 0.5); cover = smoothstep(0.5 - soft, 0.5 + soft, d) * step(abs(m.x), half_.x) * step(abs(m.y), half_.y); }
                    else { float2 p = m / 0.8, s = foot / 0.8, k = 2.0 * (abs(frac((p - 0.5 * s) * 0.5) - 0.5) - abs(frac((p + 0.5 * s) * 0.5) - 0.5)) / s; cover = span(m.x, -half_.x, half_.x, foot.x) * span(m.y, -half_.y, half_.y, foot.y); paint *= 0.5 - 0.49 * k.x * k.y; }
                    paint *= tint; worn = lerp(worn, 1.0h, 0.25h);
                }
                #else
                if (ax + foot.x > 6.9)
                {
                    float kerb = at.x >= 0.0 ? i.b.y : i.b.x; dust += smoothstep(wall - 1.2, wall + 0.1, ax) * 0.4; open = 1.0 - 0.3 * smoothstep(wall - 1.1, wall + 0.4, ax);
                    // Painted run-off with lighter stripes, where the wall steps back. A highway has no such paint (black): its hard shoulder is plain asphalt.
                    float room = wall - 8.1; if (room > 0.3 && i.paint.r > 0.02h) { cover = span(ax, 8.14, wall - 0.25, foot.x) * smoothstep(0.3, 1.2, room); paint = lerp(paint, lerp(i.paint.rgb, 0.66h, (half)dashed(at.y + ax * 1.6, 16.0, 2.2, foot.y + foot.x)), cover); }
                    half near = span(ax, 7.02, 7.17, foot.x); paint = lerp(paint, half3(0.68, 0.675, 0.65), near); cover = max(cover, near);
                    half k = span(ax, 7.24, 7.24 + 0.86 * min(1.0, kerb * 1.02), foot.x);
                    if (k > 0.0h)
                    {
                        // Red and white stones, two metres each.
                        half red = dashed(at.y, 4.0, 2.0, foot.y); half3 stone = lerp(half3(0.64, 0.63, 0.6), half3(0.38, 0.01, 0.008), red); paint = lerp(paint, stone * (1.0h - 0.45h * streak * streak), k); cover = max(cover, k); worn = lerp(worn, 1.0h, k * 0.8h);
                        slope.y = 0.34 * sin(at.y * 12.566) * clamp(1.5 - foot.y * 3.0, 0.0, 1.0) * k;
                    }
                    gutter = smoothstep(wall - foot.x, wall + 0.02 + foot.x, ax); cover *= 1.0h - gutter;
                }
                #endif
                #if defined(APEX_MARKS)
                half3 c = half3(0.050, 0.050, 0.051);
                #else
                half3 c = half3(0.050, 0.050, 0.051) * (tone * i.paint.a * 2.0h * (1.0h + grain * 0.29h)); c = lerp(c, half3(0.108, 0.101, 0.090) * (1.0h + grain * 0.3h), min(dust, 0.7h) * 0.4h) * (1.0h - rubber * 0.62h); if (gutter > 0.0h) c = lerp(c, half3(0.2, 0.195, 0.18) * ((1.0h + grain * 0.12h) * tone), gutter);
                #endif
                // Dark matt asphalt: no metal in it, and as rough as its map says. Its smoothness never gets above 0.15, so neither lamps nor the moon shine on it. Only water makes it smooth.
                half rough = max(0.85h, 0.85h + 0.15h * g.a - rubber * 0.05h - tar * 0.1h);
                cover *= worn; c = lerp(c, paint * (1.0h + grain * 0.05h), cover); rough = lerp(rough, 0.85h, cover * 0.7h); lean *= 1.0h - cover * 0.5h;

                // Light. inside: in the tunnel.
                float deep = 150.0 - abs(i.spot.y); half inside = 0.0h, mouth = 1.0h, wet = _ApexMood.z, sunny = ApexShadow(i.world); half3 sky = i.up * open;
                if (deep > -0.6) { inside = smoothstep(-0.6, 0.6, deep); mouth = exp(-max(deep, 0.0) * 0.09); sunny *= 1.0h - inside; sky *= lerp(1.0h, 0.02h + 0.45h * mouth, inside); }
                float3 V = normalize(_WorldSpaceCameraPos - i.world); half3 base = i.n, flat_ = normalize(base + half3(lean.x * 0.8h + slope.x, 0.0h, lean.y * 0.8h + slope.y)); float3 N = flat_; float nv = dot(N, V);

                // Water: a film on everything, and pools in the low places, in the tracks of the tyres and along the edges.
                half pool = 0.0h, film = 0.0h;
                if (wet > 0.01h)
                {
                    float low = w.b * 0.8 + streak * 0.2 - 0.16 * band - 0.34 * smoothstep(wall - 3.3, wall - 0.7, ax), level = wet * 0.4 - 0.12; pool = (1.0 - smoothstep(level - 0.05, level + 0.05, low)) * (1.0 - inside);
                    film = wet * (0.62 + 0.38 * (1.0 - smoothstep(level, level + 0.45, low))) * (1.0 - inside * 0.85); c *= 1.0h - 0.42h * film - 0.16h * pool; rough = lerp(lerp(rough, 0.26h, film), 0.04h, pool); lean = (lean + slope) * ((1.0h - 0.72h * film) * (1.0h - pool));
                    float near = clamp(1.3 - foot.y * 7.0, 0.0, 1.0) * smoothstep(0.5, 0.9, wet) * film;
                    if (near > 0.0) { float2x2 turn = float2x2(0.8, 0.6, -0.6, 0.8); lean += (rings(mul(turn, at) * 3.1, _ApexTime.x * 1.7) + rings(at.yx * 2.3, _ApexTime.x * 1.4 + 0.4)) * near * (0.05 + 0.1 * pool); }
                    N = normalize(base + half3(lean.x * 0.8h, 0.0h, lean.y * 0.8h)); nv = dot(N, V);
                }
                float sl = dot(N, _ApexSunWay.xyz), vs = dot(V, _ApexSunWay.xyz), mid = rsqrt(2.0 + 2.0 * vs + 1e-4); half a = rough * rough, ny = max(nv, 0.02), nl = max(sl, 0.0); half3 beamed = _ApexSun.rgb * (nl * sunny), light = sky + beamed;
                // The direction between sun and eye, without working it out: its angles to both are known.
                float nh = saturate((sl + nv) * mid), a2 = (float)a * a, q = nh * nh * (a2 - 1.0) + 1.0; half vh = (1.0 + vs) * mid, glint = min(a2 / (q * q) * 0.5 / max(lerp(2.0h * nl * ny, nl + ny, a), 1e-3h), 60.0);
                half3 shine = beamed * (glint * HINV_PI * (0.04h + 0.8h * ApexFifth(1.0h - vh)));
                // Mirror of the sky; the walls stand in it, too.
                half mirror = ApexMirror(0.04h, rough, ny).x; half3 around = i.around; float3 R = float3(0, 1, 0);
                if (wet > 0.01h || cover > 0.01h || inside > 0.0h) { R = reflect(-V, N); R.y = abs(R.y); if (wet > 0.01h || cover > 0.01h) around = ApexSkyAt(normalize(lerp(R, float3(0, 1, 0), a)), rough); around *= lerp(1.0h, 0.03h + 0.3h * mouth, inside); }
                if (film > 0.0h)
                {
                    // What stands beside the road, upside down in the water. The picture of it was taken 0.25 m above the middle of the road.
                    float2 h = _ApexAroundAt.zw; float right = R.x * h.y - R.z * h.x, hand = right < 0.0 ? -1.0 : 1.0, wide = max(abs(right), 0.03); float mine = lerp(walls.x, walls.y, 0.5 + 0.5 * hand), away = max(mine - hand * at.x, 0.3), high = max(away * R.y / wide - 0.25, 0.0) / mine; high /= 1.0 + high;
                    half4 beside = SAMPLE_TEXTURE2D_LOD(_ApexAround, sampler_ApexAround, float2((at.y + away * dot(R.xz, h) / wide) * _ApexAroundAt.y, 0.5 + 0.5 * hand * high), log2(1.0 + 90.0 * a + 0.3 / wide)); around = lerp(around, beside.rgb * (_ApexAroundLight.rgb * 2.0h), beside.a * film * (1.0h - inside));
                }
                // Floodlights: a pool below each mast, dusk between them, and long streaks on wet ground.
                half night = _ApexMood.y;
                if (night > 0.0h)
                {
                    half lit = night * (1.0h - inside), under = ApexPool(at.x, i.spot.x); light = light * (1.0h - 0.35h * lit) + half3(1.0, 0.86, 0.66) * (lit * (0.10h + 2.5h * under));
                    if (film > 0.0h) around += half3(1.0, 0.95, 0.86) * (lit * film * (0.25h + 2.2h * ApexFifth(1.0h - ny) * (0.3h + under)));
                }
                if (inside > 0.0h)
                {
                    float3 p = float3(at.x, 0.0, i.spot.y), den = ApexDen(p, float3(0, 1, 0)); light = lerp(light, den * PI, inside); float t = 6.3 / max(R.y, 0.03), wx = 0.5 + a * t * 0.35, dx = abs(at.x) - 3.1; around += _ApexDenLamps.rgb * (inside * min(5.0 / wx, 6.0) * exp(-dx * dx / (wx * wx)) * 0.4);
                }
                // The front lamps of the player's car: two bright strips that run together.
                half beams = _ApexBeams;
                if (beams > 0.0h && i.beam.y > 1.8 && i.beam.y < 60.0)
                {
                    half z = i.beam.y, wide = 0.42h + z * 0.13h, x = (abs(i.beam.x) - 0.62h - z * 0.03h) / wide, glare = beams * exp2(-x * x) * smoothstep(1.8h, 7.0h, z) / (1.0h + z * z * 0.0025h) * (1.0h - smoothstep(25.0h, 60.0h, z)); light += half3(1.0, 0.94, 0.82) * glare; if (film > 0.0h) around += half3(1.0, 0.94, 0.82) * (glare * film * 0.12h);
                }
                half3 all = c * light * HINV_PI + shine + around * mirror; all = ApexThrough(all, i.air);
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
