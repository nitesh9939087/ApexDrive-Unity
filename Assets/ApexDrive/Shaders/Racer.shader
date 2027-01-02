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
        _Signals ("Turn lamps left and right, reverse lamps, front lamps: 0 by themselves, 1 off, 2 low, 3 high", Vector) = (0, 0, 0, 0)
        _Alone ("The shape is one wheel around its hub", Float) = 0
        // Dents of the own car in the open world (Vehicle/Dents.cs). The three rows lead from the world to the hull; the fourth number of the first dent says by its size whether there are any.
        _HullX ("From the world to the hull, right", Vector) = (1, 0, 0, 0)
        _HullY ("From the world to the hull, up", Vector) = (0, 1, 0, 0)
        _HullZ ("From the world to the hull, ahead", Vector) = (0, 0, 1, 0)
        _Dent0 ("Dent: its middle on the hull, how far it reaches", Vector) = (0, 0, 0, 0)
        _Dent1 ("Dent", Vector) = (0, 0, 0, 0)
        _Dent2 ("Dent", Vector) = (0, 0, 0, 0)
        _Dent3 ("Dent", Vector) = (0, 0, 0, 0)
        _Dent4 ("Dent", Vector) = (0, 0, 0, 0)
        _Dent5 ("Dent", Vector) = (0, 0, 0, 0)
        _Push0 ("Where it goes in the middle, how scratched", Vector) = (0, 0, 0, 0)
        _Push1 ("Push", Vector) = (0, 0, 0, 0)
        _Push2 ("Push", Vector) = (0, 0, 0, 0)
        _Push3 ("Push", Vector) = (0, 0, 0, 0)
        _Push4 ("Push", Vector) = (0, 0, 0, 0)
        _Push5 ("Push", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _Skin ("Picture of the paint", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-15" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Paint, _Second, _Front, _Rear, _Rim, _Motion, _Body, _Signals; float _Alone;
            float4 _HullX, _HullY, _HullZ, _Dent0, _Dent1, _Dent2, _Dent3, _Dent4, _Dent5, _Push0, _Push1, _Push2, _Push3, _Push4, _Push5;
        CBUFFER_END
        half4 _ApexRoadLight;    // light that comes up from the road
        struct In
        {
            float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float4 look : TEXCOORD0;
            #if defined(APEX_SKIN)
                float2 uv : TEXCOORD1;
            #endif
        };
        // One dent: what lies near the blow goes the way of the blow, most in the middle. The surface tilts as it does there; by: how far it all moves, worn: how scratched it is.
        void Dent(float3 at, float3 n, float4 dent, float4 push, inout float3 by, inout float3 tilt, inout float worn)
        {
            float3 d = at - dent.xyz; float wide = max(dent.w * dent.w, 1e-4), close = saturate(1.0 - dot(d, d) / wide); by += push.xyz * (close * close); tilt += d * (4.0 * close / wide * dot(push.xyz, n)); worn = max(worn, push.w * saturate(close * close * 1.7));
        }
        void Dents(inout float3 p, inout float3 n, out float worn)
        {
            worn = 0.0; if (_Dent0.w < 0.01) return;
            // Doors and lids have a middle of their own: where that is on the hull is added, so that a dent goes over the gap between two pieces.
            float4 mid = float4(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23, 1.0); float3 at = p + float3(dot(_HullX, mid), dot(_HullY, mid), dot(_HullZ, mid)), by = 0.0, tilt = 0.0;
            Dent(at, n, _Dent0, _Push0, by, tilt, worn); Dent(at, n, _Dent1, _Push1, by, tilt, worn); Dent(at, n, _Dent2, _Push2, by, tilt, worn); Dent(at, n, _Dent3, _Push3, by, tilt, worn); Dent(at, n, _Dent4, _Push4, by, tilt, worn); Dent(at, n, _Dent5, _Push5, by, tilt, worn);
            // Sheet metal folds: waves of a hand's width, the same for two corners at one place, so that nothing tears.
            float deep = length(by); by *= min(1.0, 0.30 / max(deep, 1e-3)); float3 wave = sin(at.yzx * 21.0 + at.zxy * 13.0); p += by * (1.0 + 0.30 * wave.x * wave.y) + wave.zxy * (min(deep, 0.30) * 0.07); n = normalize(n + tilt + cos(at.yzx * 21.0 + at.zxy * 13.0) * (min(deep, 0.25) * 1.5));
        }
        // Wheels turn round their hubs, the front ones also steer. own: place on the wheel, and its radius (0: not a wheel).
        void Placed(In v, out float3 p, out float3 n, out float4 own, out float kind, out float worn)
        {
            p = v.at.xyz; n = v.n.xyz; worn = 0.0; kind = floor(v.look.w * 16.0 + 0.5); own = float4(p, _Alone * _Front.w); if (kind < 7.5) { if (_Alone < 0.5) Dents(p, n, worn); p = ApexLean(p, _Body.xyz); return; }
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
                float4 clip : SV_POSITION; half4 dye : TEXCOORD0; float4 n : TEXCOORD1; float3 world : TEXCOORD2; half3 look : TEXCOORD3; float4 own : TEXCOORD4; half3 glow : TEXCOORD5; float4 spot : TEXCOORD6; float4 air : TEXCOORD7; half2 night : TEXCOORD9;
                #if defined(APEX_SKIN)
                    float2 uv : TEXCOORD8;
                #endif
            };
            Mid vert(In v)
            {
                Mid o; float3 p, n; float kind, worn; Placed(v, p, n, o.own, kind, worn); o.world = TransformObjectToWorld(p); o.clip = TransformWorldToHClip(o.world); o.n = float4(TransformObjectToWorldNormal(n), v.n.w); o.spot = ApexSpot(o.world); o.air = ApexFogAt(o.world); o.night = half2(ApexFlood(o.spot, o.world.y), ApexInside(o.spot, o.world.y));
                float share = v.look.z; float4 coat = kind > 4.5 ? _Second : _Paint; o.dye = float4(v.colour.rgb * v.colour.rgb * lerp(1.0, coat.rgb, share), v.colour.a); o.look = float3(lerp(v.look.x, coat.w, share), v.look.y, share); o.glow = 0.0;
                #if defined(APEX_SKIN)
                    o.uv = v.uv; o.dye.rgb = v.colour.rgb * v.colour.rgb; o.look.x = v.look.x;
                #endif
                // Where the paint is gone there is grey metal under it, dull and without lacquer.
                o.dye.rgb = lerp(o.dye.rgb, o.dye.rgb * 0.30 + 0.035, worn * 0.85); o.dye.a = lerp(o.dye.a, max(o.dye.a, 0.62), worn); o.look.y *= 1.0 - 0.85 * worn;
                // The front lamps are always on, in the dark and in the rain so bright that they glow; at the rear faintly there until the driver brakes.
                float dark = saturate((_ApexMood.w - 1.3) / 3.2 + _ApexMood.z); if (kind > 0.5 && kind < 1.5) o.glow = float3(1.0, 0.95, 0.86) * (_Signals.w > 0.5 ? (_Signals.w < 1.5 ? 0.02 : _Signals.w < 2.5 ? 1.6 + dark * 2.2 : 3.4 + dark * 4.0) : max(_Motion.w, 0.55 + dark * 3.2)); else if (kind > 1.5 && kind < 2.5) o.glow = float3(1.0, 0.018, 0.02) * max(_Motion.z, abs(_Signals.w - 1.0) < 0.5 ? 0.0 : dark * 0.9);
                if (kind > 2.5 && kind < 3.5) o.glow = float3(1.0, 0.36, 0.02) * (v.at.x < 0.0 ? _Signals.x : _Signals.y) * 3.0;
                return o;
            }
            half4 frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.world), N = normalize(i.n.xyz) * (front ? 1.0 : -1.0); half3 base = i.dye.rgb; half metal = i.look.x, coat = i.look.y, open = saturate(i.n.w), rough = i.dye.a;
                #if defined(APEX_SKIN)
                    base *= lerp(1.0h, (half3)SAMPLE_TEXTURE2D_BIAS(_Skin, sampler_Skin, i.uv, -0.4).rgb, i.look.z);
                #endif
                // The spokes of a wheel that turns fast run together to one shallow dish.
                if (i.own.w > 0.0 && _Rim.w > 0.0)
                {
                    float ring = length(i.own.yz) / i.own.w; half disc = (1.0 - smoothstep(0.70, 0.76, ring)) * _Rim.w; float3 dish = normalize(TransformObjectToWorldDir(float3(-1.0, -i.own.yz * 0.8))); dish *= sign(dot(dish, V));
                    base = lerp(base, (half3)(_Rim.rgb * (0.55 + 0.6 * smoothstep(0.15, 0.66, ring))), disc); metal = lerp(metal, 0.7h, disc); rough = lerp(rough, 0.42h, disc); coat *= 1.0h - disc; N = normalize(lerp(N, dish, disc)); open = lerp(open, (half)(0.35 + 0.5 * smoothstep(0.1, 0.7, ring)), disc);
                }
                // Rain: a film of water on all that looks up.
                if (_ApexMood.z > 0.0) { half film = _ApexMood.z * saturate(N.y * 1.4) * saturate(open * 1.5h - 0.4h); coat = max(coat, film * 0.8h); rough = lerp(rough, rough * 0.7h, film); }
                half3 turns = max(abs(ddx(i.n.xyz)), abs(ddy(i.n.xyz))); half bent = max(max(turns.x, turns.y), turns.z); rough = min(rough + bent * 0.6h, 1.0h); half slick = min(0.05h + bent * 0.7h, 0.6h);
                float nl = dot(N, _ApexSunWay.xyz), dv = dot(N, V); half nv = saturate(dv) + 1e-3, edge = ApexFifth(1.0h - nv), flood = i.night.x, in_ = i.night.y; half3 F0 = lerp(0.04h, base, metal), matt = base * (1.0h - metal), lit = 0.0h, shine = 0.0h; float3 R = 2.0 * dv * N - V;
                if (nl > 0.0 && in_ < 1.0h)
                {
                    float vs = dot(V, _ApexSunWay.xyz), mid = rsqrt(2.0 + 2.0 * vs + 1e-4), nh = saturate((nl + dv) * mid), a = max(rough * rough, 0.03), a2 = a * a, q = nh * nh * (a2 - 1.0) + 1.0; half fh = ApexFifth(1.0h - saturate((half)((1.0 + vs) * mid))), s = nl, k = 0.5h / max(lerp(2.0h * s * nv, s + nv, (half)a), 1e-3h);
                    half3 beam = _ApexSun.rgb * (s * ApexShadow(i.world) * flood * saturate(open * 1.7h - 0.1h) * (1.0h - in_)); lit = matt * HINV_PI * beam; shine = beam * (half)min(a2 * INV_PI / (q * q) * k, 40.0) * (F0 + (1.0h - F0) * fh);
                    if (coat > 0.0h) { float b = max(slick * slick, 0.0016), cq = nh * nh * (b - 1.0) + 1.0; shine += beam * (coat * (half)min(b * INV_PI / (cq * cq) * k, 130.0) * (0.04h + 0.96h * fh)); }
                }
                // The sky, what stands beside the road, and the road below: on matt parts, in the metal and in the lacquer.
                half3 n = N; half cone = rough * rough, up = R.y; half3 wide = half3(0.6h, rough * 0.6h, slick * 0.6h), below = 1.0h - smoothstep(-0.10h - wide, 0.04h + wide, half3(n.y, up, up)), road = _ApexRoadLight.rgb;
                float3 at = ApexAroundUv(R, ApexAlong(i.world), i.spot.x, bent); bool lacquer = coat > 0.01h; half4 beside = ApexAroundAs(at, lacquer ? slick * slick : cone * 0.5h), hazy = beside; if (lacquer && metal > 0.1h && i.air.w < 30.0) hazy = ApexAroundAs(at, cone * 0.5h); half wall = 0.55h - 0.55h * smoothstep(0.02h, 0.9h, abs(n.y - 0.04h));
                half3 round_ = lerp(lerp(ApexRound(n) * 1.6h, road, wall), road, below.x) * HPI, dull = lerp(lerp(ApexSkyAt(R, rough) * 1.4h, hazy.rgb * 1.3h, hazy.a), road, below.y), clear = 0.0h; if (lacquer) clear = lerp(lerp(ApexSkyAt(R, slick) * 1.2h, beside.rgb, beside.a), road * (0.55h + 0.45h * smoothstep(0.0h, -0.5h, up)), below.z);
                half3 soft = matt * (HINV_PI * open) * (round_ + ApexHemi(n.y)), back = dull * ApexMirror(F0, rough, nv) * open; half seen = coat * (0.055h + 0.75h * edge); half3 skin = clear * (seen * saturate(open * 1.35h));
                // Masts of the night race: their light on the paint, and the lamps themselves in the lacquer.
                half3 night = 0.0h; if (_ApexMood.y > 0.0) night = (half)_ApexMood.y * open * ((matt + F0 * 0.35h) * (0.34h + 0.2h * n.y + 0.16h * abs(n.x)) + coat * 0.5h * pow(saturate(up), 20.0h) * (0.4h + 0.6h * ApexPool(i.spot.x, i.spot.z)));
                if (in_ > 0.0h) { half3 den = ApexDen(float3(i.spot.x, i.world.y - i.spot.y, i.spot.w), N); soft = lerp(soft, (matt + F0 * 0.3h) * den * open, in_); back *= 1.0h - in_ * 0.72h; skin = lerp(skin, den * seen * (0.35h + 1.6h * pow(saturate(up), 12.0h)), in_); night *= 1.0h - in_; }
                half3 light = (soft + lit + night) * (1.0h - seen) + shine + back * (1.0h - seen) + skin + i.glow * (0.35h + 0.65h * nv);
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
            float4 vert(In v) : SV_POSITION { float3 p, n; float4 o; float k, w; Placed(v, p, n, o, k, w); return ApexShadowPlace(TransformObjectToWorld(p), TransformObjectToWorldNormal(n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(In v) : SV_POSITION { float3 p, n; float4 o; float k, w; Placed(v, p, n, o, k, w); return TransformObjectToHClip(p); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
