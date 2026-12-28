// The cars of the others (Rivals.apx): one shape in three steps of detail, one picture for all teams.
// colour: kind of part / 16, place it slides to / 4, right copy, roughness.
Shader "Apex/Rival"
{
    Properties
    {
        [NoScaleOffset] _Paint ("Paint of the teams", 2D) = "grey" {}
        [NoScaleOffset] _Shape ("Directions", 2D) = "bump" {}
        _SkinAt ("Team, tyres", Vector) = (0, 0, 0, 0)
        _Motion ("Wheels, steering, rain light, front lamps", Vector) = (0, 0, 0, 0)
        _Helmet ("Helmet", Color) = (1, 1, 1, 1)
        _Body ("The body on its springs: lean, nod, lift", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-10" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Paint); SAMPLER(sampler_Paint); TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
        CBUFFER_START(UnityPerMaterial)
            float4 _SkinAt, _Motion, _Helmet, _Body;
        CBUFFER_END
        half4 _ApexRoadLight;    // light that comes up from the road
        struct In { float4 at : POSITION; float3 n : NORMAL; float4 part : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
        // Wheels turn round their hubs, the front ones also steer. turn: cos and sin of the wheel and of the steering.
        float3 Placed(In v, out float4 turn, out float kind)
        {
            kind = floor(v.part.r * 16.0 + 0.5); turn = float4(1, 0, 1, 0); float3 p = v.at.xyz; if (kind > 4.5 && kind < 7.5) return float3(0.0, 0.8, -0.9);
            if (kind > 0.5 && kind < 2.5)
            {
                float3 hub = float3(sign(p.x) * (kind < 1.5 ? 0.785 : 0.748), 0.35, kind < 1.5 ? 1.223 : -2.162), q = p - hub; turn.xy = float2(cos(_Motion.x), sin(_Motion.x)); q.yz = float2(q.y * turn.x - q.z * turn.y, q.y * turn.y + q.z * turn.x);
                if (kind < 1.5) { turn.zw = float2(cos(_Motion.y), sin(_Motion.y)); q.xz = float2(q.x * turn.z + q.z * turn.w, q.z * turn.z - q.x * turn.w); } p = hub + q;
            }
            else p = ApexLean(p, _Body.xyz);
            return p;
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
            struct Mid { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; half3 n : TEXCOORD1; float3 world : TEXCOORD2; half4 dye : TEXCOORD3; half4 look : TEXCOORD4; float4 turn : TEXCOORD5; half3 glow : TEXCOORD6; float4 spot : TEXCOORD7; float4 air : TEXCOORD8; half2 night : TEXCOORD9; };
            Mid vert(In v)
            {
                Mid o; float kind; float3 p = Placed(v, o.turn, kind); o.world = TransformObjectToWorld(p); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); float slide = v.part.g * 4.0;
                o.uv = float4(v.uv + (slide > 1.5 ? _SkinAt.zw : slide > 0.5 ? _SkinAt.xy : 0.0), v.uv2); o.dye = 1.0; o.glow = 0.0; float mirror = v.part.a > 0.5 ? 0.25 : 0.45, rubber = 0.0;
                if (kind > 7.5) o.dye.rgb = _Helmet.rgb; else if (kind > 4.5) mirror = 0.12; else if (kind > 3.5) { o.dye = float4(0.05, 0.05, 0.05, 0); o.glow = float3(1.0, 0.95, 0.86) * _Motion.w; mirror = 0.12; }
                else if (kind > 2.5) { o.dye = float4(0.10, 0.002, 0.003, 0); o.glow = float3(1.0, 0.012, 0.02) * _Motion.z; mirror = 0.12; } else if (kind > 0.5) rubber = 0.014;
                o.look = float4(v.part.a, mirror, rubber, 1.0 - 2.0 * v.part.b); o.spot = ApexSpot(o.world); o.air = ApexFogAt(o.world); o.night = half2(ApexFlood(o.spot, o.world.y), ApexInside(o.spot, o.world.y)); return o;
            }
            half4 frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 paint = SAMPLE_TEXTURE2D_BIAS(_Paint, sampler_Paint, i.uv.xy, -0.5).rgb; paint += i.look.z * (1.0h - smoothstep(0.01h, 0.08h, max(paint.r, paint.g))); paint = lerp(1.0h, paint, i.dye.w) * i.dye.rgb;
                // The picture of directions also tells, by its length, how much of the sky a spot can mirror. z runs the other way than in the picture.
                float3 q = SAMPLE_TEXTURE2D(_Shape, sampler_Shape, i.uv.zw).xyz * 2.0 - 1.0; q.x *= i.look.w; q.z = -q.z; q.yz = float2(q.y * i.turn.x - q.z * i.turn.y, q.y * i.turn.y + q.z * i.turn.x); q.xz = float2(q.x * i.turn.z + q.z * i.turn.w, q.z * i.turn.z - q.x * i.turn.w);
                half open = min(1.0, length(q)); float3 N = TransformObjectToWorldDir(q) * (front ? 1.0 : -1.0), V = normalize(_WorldSpaceCameraPos - i.world); half3 turns = max(abs(ddx(i.n)), abs(ddy(i.n))); half bent = max(max(turns.x, turns.y), turns.z), rough = min(i.look.x + bent, 1.0h), flood = i.night.x, in_ = i.night.y; float nl = dot(N, _ApexSunWay.xyz), dv = dot(N, V); half NV = saturate(dv);
                half3 lit = 0.0h, shine = 0.0h;
                if (nl > 0.0)
                {
                    float vs = dot(V, _ApexSunWay.xyz), mid = rsqrt(2.0 + 2.0 * vs + 1e-4), nh = saturate((nl + dv) * mid), a = rough * rough, a2 = a * a, rest = 1.0 - a2, w = 1.0 - nh * nh * rest; half vh = saturate((1.0 + vs) * mid); half3 beam = _ApexSun.rgb * ((half)nl * ApexShadow(i.world) * flood);
                    lit = beam * paint * HINV_PI; shine = beam * ((half)min(400.0, a2 * (0.5 * INV_PI) / (w * w * max(nl * sqrt(a2 + rest * dv * dv) + NV * sqrt(a2 + rest * nl * nl), 1e-3))) * (0.04h + 0.96h * exp2((-5.55473h * vh - 6.98316h) * vh)));
                }
                float3 R = normalize(lerp(2.0 * dv * N - V, N, rough * rough)); half3 n = N, sky = ApexRound(n) * HPI, mirrored = ApexSkyAt(R, rough); half4 beside = ApexAround(R, ApexAlong(i.world), i.spot.x, rough * rough * 0.5h, bent); mirrored = lerp(lerp(mirrored, beside.rgb, beside.a), _ApexRoadLight.rgb, 1.0h - smoothstep(-0.2h - rough * 0.3h, 0.02h, (half)R.y));
                half r1 = 1.0h - rough, a4 = min(r1 * r1, exp2(-9.28h * NV)) * r1 + 0.0425h - 0.0275h * rough, fa = 1.04h - 0.572h * rough - 1.04h * a4, fb = 0.022h * rough - 0.04h + 1.04h * a4, once = 0.04h * fa + fb, lost = 1.0h - fa - fb, often = once * 0.085714h / (1.0h - lost * 0.085714h) * lost;
                half3 matte = paint * HINV_PI * (ApexHemi(n.y) + sky * (1.0h - once - often)), back = mirrored * once + sky * (often * HINV_PI);
                if (in_ > 0.0h) { half3 den = ApexDen(float3(i.spot.x, i.world.y - i.spot.y, i.spot.w), N); lit *= 1.0h - in_; shine *= 1.0h - in_; matte = lerp(matte, paint * den, in_); back *= 1.0h - in_ * 0.72h; }
                half3 light = matte * lerp(0.6h, 1.0h, open) + lit + shine + back * (open * open * i.look.y) + i.glow + paint * ((half)_ApexMood.y * open * (0.34h + 0.2h * n.y + 0.16h * abs(n.x)));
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
            float4 vert(In v) : SV_POSITION { float4 t; float k; return ApexShadowPlace(TransformObjectToWorld(Placed(v, t, k)), TransformObjectToWorldNormal(v.n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(In v) : SV_POSITION { float4 t; float k; return TransformObjectToHClip(Placed(v, t, k)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
