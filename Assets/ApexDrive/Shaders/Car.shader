// The player's car (Car.apx, CarFine.apx). One sheet of paint for each livery, one of parts (carbon, metal, rubber).
// The info pictures hold: shade in gaps, roughness, kind of surface (0 lacquer, .25 matt, .5 carbon, 1 bare metal).
// uv1.x: sheet / 8 (0 paint, 1 parts, 2 parts that glow), uv1.y: part that moves / 8 (1 flap, 2 3 front brakes, 4 helmet, 5 steering wheel).
Shader "Apex/Car"
{
    Properties
    {
        [NoScaleOffset] _Skin ("Paint", 2D) = "grey" {}
        [NoScaleOffset] _SkinInfo ("Paint info", 2D) = "white" {}
        [NoScaleOffset] _Parts ("Parts", 2D) = "grey" {}
        [NoScaleOffset] _PartsInfo ("Parts info", 2D) = "white" {}
        [NoScaleOffset] _Weave ("Carbon fibres", 2D) = "grey" {}
        _Lacquer ("Roughness, strength and roughness of the clear coat, flakes", Vector) = (0.34, 0.6, 0.09, 0)
        _Band ("Stripe of the tyres", Color) = (1, 1, 1, 1)
        [Toggle(APEX_WHEEL)] _IsWheel ("Wheel", Float) = 0
        [Toggle(APEX_CLOSE)] _IsClose ("Seen from close by", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-20" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Skin); SAMPLER(sampler_Skin); TEXTURE2D(_SkinInfo); SAMPLER(sampler_SkinInfo); TEXTURE2D(_Parts); SAMPLER(sampler_Parts); TEXTURE2D(_PartsInfo); SAMPLER(sampler_PartsInfo); TEXTURE2D(_Weave); SAMPLER(sampler_Weave);
        CBUFFER_START(UnityPerMaterial)
            float4 _Lacquer, _Band; float _IsWheel, _IsClose;
        CBUFFER_END
        float4x4 _ApexBones[6];
        float4 _ApexCarNow;       // rear lamp, heat of the discs, blur of the wheels, lamp of the hall
        float4 _ApexRoadLight;    // light that comes up from the road, 1 outside
        float4 _ApexRoadWay;      // heading of the road (x, z), metres driven, 1 in the tunnel
        struct In { float4 at : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 part : TEXCOORD1; };
        void Moved(In v, out float3 p, out float3 n)
        {
            p = v.at.xyz; n = v.n;
            #if !defined(APEX_WHEEL)
            int bone = (int)(v.part.y * 8.0 + 0.5); if (bone > 0) { n = mul((float3x3)_ApexBones[bone], n); p = mul(_ApexBones[bone], float4(p, 1.0)).xyz; }
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_WHEEL
            #pragma shader_feature_local APEX_CLOSE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float3 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 world : TEXCOORD2; float4 own : TEXCOORD3; float4 spot : TEXCOORD4; float3 mine : TEXCOORD5; };
            Mid vert(In v)
            {
                Mid o; float3 p, n; Moved(v, p, n); o.world = TransformObjectToWorld(p); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(n); o.uv = float3(v.uv, v.part.x * 8.0);
                #if !defined(APEX_WHEEL)
                if (v.part.x < 0.06 && v.part.y > 0.6) o.uv.z = -1.0;    // gloves of the driver: plain dark cloth
                #endif
                o.own = float4(v.at.xyz, v.n.x); o.mine = v.n; o.spot = ApexSpot(o.world); return o;
            }

            // A wheel that turns fast, by the distance from its middle: colour and how much bare metal there is.
            float4 blurred(float r)
            {
                float spokes = clamp(0.026 / max(r, 0.02), 0.0, 1.0); float4 c = lerp(float4(0.012, 0.012, 0.013, 0.15), float4(0.20, 0.20, 0.203, 0.9), spokes);
                c = lerp(float4(0.2, 0.03, 0.03, 0.3), c, smoothstep(0.030, 0.040, r)); c = lerp(c, float4(0.34, 0.34, 0.345, 1.0), smoothstep(0.143, 0.149, r)); c = lerp(c, float4(0.021, 0.021, 0.022, 0.0), smoothstep(0.163, 0.167, r));
                float ring = smoothstep(0.219, 0.227, r) * (1.0 - smoothstep(0.245, 0.252, r)); c.rgb = lerp(c.rgb, _Band.rgb * 0.62, ring * 0.74 + smoothstep(0.192, 0.2, r) * (1.0 - smoothstep(0.215, 0.222, r)) * 0.1); return c;
            }
            // Direction as seen along the road: right, up, ahead.
            float3 OnRoad(float3 d) { return float3(d.x * _ApexRoadWay.y - d.z * _ApexRoadWay.x, d.y, d.x * _ApexRoadWay.x + d.z * _ApexRoadWay.y); }
            // Two rows of floodlights, seen in the paint, for two roughnesses at a time.
            float2 lampsIn(float3 r, float2 rough)
            {
                float high = lerp(10.0, 4.6, _ApexRoadWay.w); float2 hit = r.xz / max(r.y, 0.04) * high; float side = lerp(10.0, 3.2, _ApexRoadWay.w), step_ = lerp(24.0, 8.0, _ApexRoadWay.w); float2 wide = 1.1 + rough * high * 1.6, deep = 1.6 + rough * high * 2.0;
                float2 a = (abs(hit.x) - side) / wide, b = (frac((hit.y + _ApexRoadWay.z) / step_) - 0.5) * step_ / deep; return smoothstep(0.02, 0.2, r.y) * 9.0 * _ApexMood.y * exp(-a * a) * (exp(-b * b) + 0.12) / (1.0 + rough * rough * 60.0);
            }
            half4 frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 paint; float4 info; float2 dx = ddx(i.uv.xy) * 0.72, dy = ddy(i.uv.xy) * 0.72;
                if (i.uv.z < -0.5) { paint = float3(0.020, 0.022, 0.027); info = float4(0.75, 0.72, 0.28, 0.0); }
                else if (i.uv.z < 0.5) { paint = SAMPLE_TEXTURE2D_GRAD(_Skin, sampler_Skin, i.uv.xy, dx, dy).rgb; info = SAMPLE_TEXTURE2D_GRAD(_SkinInfo, sampler_SkinInfo, i.uv.xy, dx, dy); }
                else { paint = SAMPLE_TEXTURE2D_GRAD(_Parts, sampler_Parts, i.uv.xy, dx, dy).rgb; info = SAMPLE_TEXTURE2D_GRAD(_PartsInfo, sampler_PartsInfo, i.uv.xy, dx, dy); }
                float bare = smoothstep(0.7, 0.92, info.b), fibre = 1.0 - smoothstep(0.1, 0.18, abs(info.b - 0.5)), glossy = 1.0 - smoothstep(0.07, 0.17, info.b), matt = 1.0 - max(max(bare, fibre), glossy), shut = info.r, rough = info.g + (_Lacquer.x - 0.34) * glossy;
                float3 V = normalize(_WorldSpaceCameraPos - i.world), N = normalize(i.n) * (front ? 1.0 : -1.0);
                float3 turns = max(abs(ddx(N)), abs(ddy(N))); float uneven = max(max(turns.x, turns.y), turns.z); float3 glow = 0.0;
                #if defined(APEX_WHEEL)
                float ring = length(i.own.yz), hub = step(ring, 0.166), flatSide = max(1.0 - smoothstep(0.166, 0.172, ring), smoothstep(0.3, 0.5, abs(i.own.w))) * _ApexCarNow.z;
                if (flatSide > 0.0)
                {
                    float4 fast = blurred(ring); paint = lerp(paint, fast.rgb, flatSide); bare = lerp(bare, fast.a, flatSide); matt = lerp(matt, 1.0 - fast.a, flatSide); rough = lerp(rough, 0.42, flatSide * hub); shut = lerp(shut, lerp(0.45, 0.9, smoothstep(0.05, 0.16, ring)), flatSide * hub);
                    // The sides of a blurred wheel are one smooth shallow dish.
                    if (ring < 0.166) { float3 dish = normalize(TransformObjectToWorldDir(float3(-1.0, -i.own.yz / max(ring, 0.001) * 0.35))); N = normalize(lerp(N, dish * sign(dot(dish, V)), flatSide)); }
                }
                if (_ApexCarNow.y > 0.0) { float hot = _ApexCarNow.y * smoothstep(0.05, 0.12, ring), gaps = (1.0 - smoothstep(0.13, 0.142, ring)) * (1.0 - clamp(0.026 / max(ring, 0.02), 0.0, 1.0)); glow = float3(2.4, 0.36 + 0.35 * hot, 0.04) * hot * hot * lerp(step(1.5, i.uv.z), gaps * 0.8, flatSide); }
                #else
                if (i.uv.z > 1.5) glow = float3(4.5, 0.10, 0.12) * dot(paint, 0.33) * _ApexCarNow.x;
                #if defined(APEX_CLOSE)
                // Fibres and grain, laid on from three sides.
                {
                    float3 a = abs(i.mine); float2 on; float3 e1, e2; if (a.x > a.y && a.x > a.z) { on = i.own.zy; e1 = float3(0, 0, 1); e2 = float3(0, 1, 0); } else if (a.y > a.z) { on = i.own.xz; e1 = float3(1, 0, 0); e2 = float3(0, 0, 1); } else { on = i.own.xy; e1 = float3(1, 0, 0); e2 = float3(0, 1, 0); }
                    float3 sx = ddx(i.own.xyz) * 41.0, sy = ddy(i.own.xyz) * 41.0; float wide = max(length(sx), length(sy)); float4 w = SAMPLE_TEXTURE2D_GRAD(_Weave, sampler_Weave, on * 41.0, float2(wide, 0), float2(0, wide)); float2 tip = (w.rg - 0.5) * fibre * 0.75 + (float2(w.a, frac(w.a * 7.3)) - 0.5) * glossy * _Lacquer.w;
                    N = normalize(N + TransformObjectToWorldDir(e1) * tip.x + TransformObjectToWorldDir(e2) * tip.y); paint *= 1.0 + (w.b - 0.62) * 1.5 * fibre + (w.a - 0.5) * 0.5 * matt;
                }
                #endif
                #endif
                // Rain: dark cloth and rubber, and a film of water on all that looks up.
                float wet = _ApexMood.z * _ApexRoadLight.w * (1.0 - _ApexRoadWay.w); wet *= smoothstep(0.4, 0.9, wet); paint *= 1.0 - 0.35 * wet * matt; rough = min(clamp(rough - 0.22 * wet * matt, 0.0525, 1.0) + uneven, 1.0);
                float film = wet * smoothstep(-0.15, 0.55, N.y), coat = max(glossy * _Lacquer.y, fibre * 0.42), coatRough = lerp(_Lacquer.z, 0.16, fibre); coat = lerp(coat, max(coat, 0.85 - 0.35 * matt), film); coatRough = clamp(lerp(coatRough, 0.07, film) + uneven, 0.0525, 1.0);
                float3 own = paint * (1.0 - bare), mirror = lerp(0.04, paint, bare) * (1.0 - 0.45 * matt); float edge = lerp(lerp(0.35, 1.0, bare), 0.25, matt); float2 roughs = float2(rough, coatRough); float nv = dot(N, V), NV = saturate(nv);
                // The sun.
                float3 lit = 0.0, shine = 0.0, coatShine = 0.0; float nl = dot(N, _ApexSunWay.xyz), flood = _ApexRoadLight.w > 0.5 ? ApexFlood(i.spot, i.world.y) : 1.0;
                if (nl > 0.0)
                {
                    float open = ApexShadow(i.world) * flood; float3 H = normalize(_ApexSunWay.xyz + V); float nh = saturate(dot(N, H)), vh = saturate(dot(V, H)), away = exp2((-5.55473 * vh - 6.98316) * vh);
                    float2 a = roughs * roughs, a2 = a * a, rest = 1.0 - a2, q = 1.0 - nh * nh * rest, power = a2 * (0.5 * INV_PI) / (q * q * max(nl * sqrt(a2 + rest * NV * NV) + NV * sqrt(a2 + rest * nl * nl), 1e-5)); power = min(power, 400.0);
                    float3 beam = _ApexSun.rgb * (nl * open); lit = beam * own * INV_PI; shine = beam * power.x * (mirror * (1.0 - away) + edge * away); coatShine = beam * power.y * (0.04 + 0.46 * away);
                }
                // The sky, a row of walls and stands at the horizon that runs past, and the road below. In the tunnel: its ceiling.
                float3 R = 2.0 * nv * N - V, R1 = normalize(lerp(R, N, rough * rough)), R2 = lerp(R, N, coatRough * coatRough), sky0 = ApexRound(N), sky1 = ApexSkyAt(R1, rough), sky2 = ApexSkyAt(R2, coatRough);
                if (_ApexRoadLight.w > 0.0)
                {
                    float3 up = float3(N.y, R1.y, R2.y), soft = float3(0.6, roughs * 0.6), wall = 0.6 - 0.6 * smoothstep(0.02, 0.34 + soft, abs(up - 0.04)), below = 1.0 - smoothstep(-0.12 - soft, 0.06 + soft, up); float3 r = OnRoad(R2); float past = r.z / max(abs(r.x), 0.12) * 8.0 + _ApexRoadWay.z;
                    float stands = 0.496 + 0.16 * sin(past * 0.31) * sin(past * 0.117 + 1.0) * (1.0 - coatRough), dim = 1.0 - 0.9 * _ApexRoadWay.w; float3 near = _ApexRoadLight.rgb * 0.3;
                    sky0 = lerp(sky0 * (dim * (1.0 - 0.504 * wall.x)) + near * wall.x, _ApexRoadLight.rgb, below.x); sky1 = lerp(sky1 * (dim * (1.0 - 0.504 * wall.y)) + near * wall.y, _ApexRoadLight.rgb, below.y); sky2 = lerp(sky2 * (dim * (1.0 - (1.0 - stands) * wall.z)) + near * wall.z, _ApexRoadLight.rgb, below.z);
                }
                sky0 *= 1.35 * PI; sky1 *= 1.35; sky2 *= 1.35; sky0 = lerp(sky0, dot(sky0, float3(0.3, 0.5, 0.2)), matt * 0.6) * (1.0 + 1.5 * matt);
                float3 around = lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, 0.5 * N.y + 0.5);
                if (_ApexMood.y + _ApexCarNow.w > 0.0)
                {
                    float2 rows = lampsIn(OnRoad(R), roughs); around += PI * (float3(1.0, 0.97, 0.91) * _ApexMood.y * _ApexRoadLight.w * (0.62 + 0.38 * N.y + 0.3 * abs(OnRoad(N).x)) + _ApexCarNow.w * (0.16 + max(0.0, dot(N, normalize(float3(-0.42, 0.62, 0.66)))))); sky1 += float3(1.0, 0.97, 0.92) * rows.x * _ApexRoadLight.w; sky2 += float3(1.0, 0.97, 0.92) * rows.y * _ApexRoadLight.w;
                }
                // How much of it a surface throws back at this angle.
                float flat_ = exp2(-9.28 * NV); float2 r1 = 1.0 - roughs, a4 = min(r1 * r1, flat_) * r1 + 0.0425 - 0.0275 * roughs, fa = 1.04 - 0.572 * roughs - 1.04 * a4, fb = 0.022 * roughs - 0.04 + 1.04 * a4;
                float3 once = mirror * fa.x + edge * fb.x; float lost = 1.0 - fa.x - fb.x; float3 mean = mirror + (1.0 - mirror) * 0.047619, often = once * mean / (1.0 - lost * mean) * lost, all = once + often;
                float3 matte = own * INV_PI * (around + sky0 * (1.0 - max(max(all.r, all.g), all.b))), back = sky1 * once + often * sky0 * INV_PI, coatBack = sky2 * (0.04 * fa.y + 0.5 * fb.y);
                float in_ = ApexInside(i.spot, i.world.y) * _ApexRoadLight.w;
                if (in_ > 0.0) { float3 den = ApexDen(float3(i.spot.x, i.world.y - i.spot.y, i.spot.w), OnRoad(N) * float3(1, 1, -1)); lit *= 1.0 - in_; shine *= 1.0 - in_; coatShine *= 1.0 - in_; matte = lerp(matte, paint * den, in_); back *= 1.0 - in_ * 0.72; coatBack *= 1.0 - in_ * 0.72; }
                // The shade in gaps takes sky light away, not colour: bright parts throw light back into their own corners.
                float open = lerp(0.1, 1.0, shut); float3 k1 = 2.0404 * own - 0.3324, k2 = -4.7951 * own + 0.6417, k3 = 2.7552 * own + 0.6903; float clear = saturate(pow(max(0.0, NV + open), exp2(-16.0 * rough - 1.0)) - 1.0 + open);
                matte *= max(open, ((open * k1 + k2) * open + k3) * open); lit *= lerp(0.55, 1.0, smoothstep(0.1, 0.6, shut)) * (1.0 - 0.22 * matt);
                float3 light = matte + lit + shine + back * clear + glow; float skin = 0.04 + 0.46 * exp2((-5.55473 * NV - 6.98316) * NV); light = light * (1.0 - coat * skin) + coat * (coatShine * smoothstep(0.1, 0.5, shut) + coatBack * lerp(clear, 1.0, 0.15));
                return half4(ApexThrough(light, float4(ApexAirAt(-V), length(_WorldSpaceCameraPos - i.world) * _ApexRoadLight.w)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shadow" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_WHEEL
            float4 vert(In v) : SV_POSITION { float3 p, n; Moved(v, p, n); return ApexShadowPlace(TransformObjectToWorld(p), TransformObjectToWorldNormal(n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_WHEEL
            float4 vert(In v) : SV_POSITION { float3 p, n; Moved(v, p, n); return TransformObjectToHClip(p); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
