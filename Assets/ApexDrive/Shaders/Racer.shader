// The closed cars (Cars.apx), the player's own and those of the others. No pictures: every corner knows its own colour.
// APEX_SKIN: cars that wear the paint of a real team (W17.apx, made by Tools/painted.py). There the share is that of the picture, not of the paint.
// n.w: sky that a corner sees; colour: root of the light, roughness; look: metal, lacquer, share of the paint, kind / 16
// (1 front lamp, 2 rear lamp, 3 turn lamp, 4 glass, 5 second paint, 8 9 10 11 the wheels: front left, front right, rear left, rear right, 12 to 15 the same in the second paint).
Shader "Apex/Racer"
{
    Properties
    {
        _Paint ("Paint, how metallic", Vector) = (0.6, 0.05, 0.03, 0.4)
        _Second ("Second paint, how metallic", Vector) = (0.02, 0.02, 0.022, 0.2)
        _Front ("Place of the right front wheel, its radius", Vector) = (0.85, 0.34, 1.3, 0.34)
        _Rear ("Place of the right rear wheel, its radius", Vector) = (0.85, 0.34, -1.4, 0.34)
        _Rim ("Rims that turn fast: colour, blur 0 to 1", Vector) = (0.2, 0.2, 0.2, 0)
        _Motion ("Turn of the wheels, steering, rear lamps, front lamps", Vector) = (0, 0, 0, 0)
        _Body ("How the body leans, nods and sinks", Vector) = (0, 0, 0, 0)
        _Alone ("The shape is one wheel around its hub", Float) = 0
        [NoScaleOffset] _Skin ("Picture of the paint", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-15" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Paint, _Second, _Front, _Rear, _Rim, _Motion, _Body; float _Alone;
        CBUFFER_END
        float4 _ApexRoadLight;    // light that comes up from the road
        struct In
        {
            float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float4 look : TEXCOORD0;
            #if defined(APEX_SKIN)
                float2 uv : TEXCOORD1;
            #endif
        };
        // Wheels turn round their hubs, the front ones also steer. own: place on the wheel, and its radius (0: not a wheel).
        void Placed(In v, out float3 p, out float3 n, out float4 own, out float kind)
        {
            p = v.at.xyz; n = v.n.xyz; kind = floor(v.look.w * 16.0 + 0.5); own = float4(p, _Alone * _Front.w); if (kind < 7.5) { p = ApexLean(p, _Body.xyz); return; }
            float dye = kind > 11.5 ? 5.0 : 0.0; if (dye > 0.0) kind -= 4.0;
            bool front = kind < 9.5; float4 at = front ? _Front : _Rear; float3 hub = float3(fmod(kind, 2.0) > 0.5 ? at.x : -at.x, at.yz), q = p - hub; float s, c; sincos(_Motion.x, s, c);
            q.yz = float2(q.y * c - q.z * s, q.y * s + q.z * c); n.yz = float2(n.y * c - n.z * s, n.y * s + n.z * c); own = float4(q, at.w);
            if (front) { sincos(_Motion.y, s, c); q.xz = float2(q.x * c + q.z * s, q.z * c - q.x * s); n.xz = float2(n.x * c + n.z * s, n.z * c - n.x * s); } p = hub + q; kind = dye;
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma shader_feature_local APEX_SKIN
            TEXTURE2D(_Skin); SAMPLER(sampler_Skin);
            struct Mid
            {
                float4 clip : SV_POSITION; float4 dye : TEXCOORD0; float4 n : TEXCOORD1; float3 world : TEXCOORD2; float3 look : TEXCOORD3; float4 own : TEXCOORD4; float3 glow : TEXCOORD5; float4 spot : TEXCOORD6; float4 air : TEXCOORD7;
                #if defined(APEX_SKIN)
                    float2 uv : TEXCOORD8;
                #endif
            };
            Mid vert(In v)
            {
                Mid o; float3 p, n; float kind; Placed(v, p, n, o.own, kind); o.world = TransformObjectToWorld(p); o.clip = TransformWorldToHClip(o.world); o.n = float4(TransformObjectToWorldNormal(n), v.n.w); o.spot = ApexSpot(o.world); o.air = ApexFogAt(o.world);
                float share = v.look.z; float4 coat = kind > 4.5 ? _Second : _Paint; o.dye = float4(v.colour.rgb * v.colour.rgb * lerp(1.0, coat.rgb, share), v.colour.a); o.look = float3(lerp(v.look.x, coat.w, share), v.look.y, share); o.glow = 0.0;
                #if defined(APEX_SKIN)
                    o.uv = v.uv; o.dye.rgb = v.colour.rgb * v.colour.rgb; o.look.x = v.look.x;
                #endif
                // In the dark and in the rain the lamps are on, at the rear faintly until the driver brakes.
                float dark = saturate((_ApexMood.w - 1.3) / 3.2 + _ApexMood.z); if (kind > 0.5 && kind < 1.5) o.glow = float3(1.0, 0.95, 0.86) * max(_Motion.w, dark * 1.5); else if (kind > 1.5 && kind < 2.5) o.glow = float3(1.0, 0.018, 0.02) * max(_Motion.z, dark * 0.6);
                return o;
            }
            half4 frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 base = i.dye.rgb, V = normalize(_WorldSpaceCameraPos - i.world), N = normalize(i.n.xyz) * (front ? 1.0 : -1.0); float metal = i.look.x, coat = i.look.y, open = saturate(i.n.w), rough = i.dye.a;
                #if defined(APEX_SKIN)
                    base *= lerp(1.0, SAMPLE_TEXTURE2D_BIAS(_Skin, sampler_Skin, i.uv, -0.4).rgb, i.look.z);
                #endif
                // The spokes of a wheel that turns fast run together to one shallow dish.
                if (i.own.w > 0.0 && _Rim.w > 0.0)
                {
                    float ring = length(i.own.yz) / i.own.w, disc = (1.0 - smoothstep(0.70, 0.76, ring)) * _Rim.w; float3 dish = normalize(TransformObjectToWorldDir(float3(-1.0, -i.own.yz * 0.8))); dish *= sign(dot(dish, V));
                    base = lerp(base, _Rim.rgb * (0.55 + 0.6 * smoothstep(0.15, 0.66, ring)), disc); metal = lerp(metal, 0.7, disc); rough = lerp(rough, 0.42, disc); coat *= 1.0 - disc; N = normalize(lerp(N, dish, disc)); open = lerp(open, 0.35 + 0.5 * smoothstep(0.1, 0.7, ring), disc);
                }
                // Rain: a film of water on all that looks up.
                float film = _ApexMood.z * saturate(N.y * 1.4) * saturate(open * 1.5 - 0.4); coat = max(coat, film * 0.8); rough = lerp(rough, rough * 0.7, film);
                float3 turns = max(abs(ddx(i.n.xyz)), abs(ddy(i.n.xyz))); float bent = max(max(turns.x, turns.y), turns.z); rough = min(rough + bent * 0.6, 1.0); float slick = min(0.05 + bent * 0.7, 0.6);
                float nv = saturate(dot(N, V)) + 1e-3, nl = dot(N, _ApexSunWay.xyz), edge = ApexFifth(1.0 - nv), flood = ApexFlood(i.spot, i.world.y), in_ = ApexInside(i.spot, i.world.y); float3 F0 = lerp(0.04, base, metal), matt = base * (1.0 - metal), R = reflect(-V, N), lit = 0.0, shine = 0.0;
                if (nl > 0.0 && in_ < 1.0)
                {
                    float3 H = normalize(_ApexSunWay.xyz + V); float nh = saturate(dot(N, H)), vh = saturate(dot(V, H)), a = max(rough * rough, 0.03), a2 = a * a, q = nh * nh * (a2 - 1.0) + 1.0, k = 0.5 / max(lerp(2.0 * nl * nv, nl + nv, a), 1e-3), fh = ApexFifth(1.0 - vh);
                    float3 beam = _ApexSun.rgb * (nl * ApexShadow(i.world) * flood * saturate(open * 1.7 - 0.1) * (1.0 - in_)); lit = matt * INV_PI * beam; shine = beam * min(a2 * INV_PI / (q * q) * k, 40.0) * (F0 + (1.0 - F0) * fh);
                    if (coat > 0.0) { float b = max(slick * slick, 0.0016), cq = nh * nh * (b - 1.0) + 1.0; shine += beam * (coat * min(b * INV_PI / (cq * cq) * k, 130.0) * (0.04 + 0.96 * fh)); }
                }
                // The sky, what stands beside the road, and the road below: on matt parts, in the metal and in the lacquer.
                float cone = rough * rough; float3 up = float3(N.y, R.y, R.y), wide = float3(0.6, rough * 0.6, slick * 0.6), below = 1.0 - smoothstep(-0.10 - wide, 0.04 + wide, up), road = _ApexRoadLight.rgb;
                float3 at = ApexAroundUv(R, ApexAlong(i.world), i.spot.x, bent); bool lacquer = coat > 0.01; half4 beside = ApexAroundAs(at, lacquer ? slick * slick : cone * 0.5), hazy = beside; if (lacquer && metal > 0.1 && i.air.w < 30.0) hazy = ApexAroundAs(at, cone * 0.5); float wall = 0.55 - 0.55 * smoothstep(0.02, 0.9, abs(N.y - 0.04));
                float3 round_ = lerp(lerp(ApexRound(N) * 1.2, road * 0.8, wall), road, below.x) * PI, dull = lerp(lerp(ApexSkyAt(R, rough) * 1.35, hazy.rgb, hazy.a), road, below.y), clear = 0.0; if (lacquer) clear = lerp(lerp(ApexSkyAt(R, slick) * 1.1, beside.rgb, beside.a), road * (0.55 + 0.45 * smoothstep(0.0, -0.5, R.y)), below.z);
                float3 soft = matt * INV_PI * open * (round_ + lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, 0.5 * N.y + 0.5)), back = dull * ApexMirror(F0, rough, nv) * open; float seen = coat * (0.055 + 0.75 * edge); float3 skin = clear * (seen * saturate(open * 1.35));
                // Masts of the night race: their light on the paint, and the lamps themselves in the lacquer.
                float3 night = 0.0; if (_ApexMood.y > 0.0) night = _ApexMood.y * open * ((matt + F0 * 0.35) * (0.34 + 0.2 * N.y + 0.16 * abs(N.x)) + coat * 0.5 * pow(saturate(R.y), 20.0) * (0.4 + 0.6 * ApexPool(i.spot.x, i.spot.z)));
                if (in_ > 0.0) { float3 den = ApexDen(float3(i.spot.x, i.world.y - i.spot.y, i.spot.w), N); soft = lerp(soft, (matt + F0 * 0.3) * den * open, in_); back *= 1.0 - in_ * 0.72; skin = lerp(skin, den * seen * (0.35 + 1.6 * pow(saturate(R.y), 12.0)), in_); night *= 1.0 - in_; }
                float3 light = (soft + lit + night) * (1.0 - seen) + shine + back * (1.0 - seen) + skin + i.glow * (0.35 + 0.65 * nv);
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
            float4 vert(In v) : SV_POSITION { float3 p, n; float4 o; float k; Placed(v, p, n, o, k); return ApexShadowPlace(TransformObjectToWorld(p), TransformObjectToWorldNormal(n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(In v) : SV_POSITION { float3 p, n; float4 o; float k; Placed(v, p, n, o, k); return TransformObjectToHClip(p); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
