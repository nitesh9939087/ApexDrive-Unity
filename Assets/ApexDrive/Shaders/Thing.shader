// Road cars, what stands along the streets, and people (RoadCars.apx, Street.apx, People.apx). Many of one kind are drawn at once.
// n.w: sky that a corner sees; colour: root of the light, roughness; look: metal, lacquer, share of the paint, lamp / 16; hub: of its wheel.
Shader "Apex/Thing"
{
    Properties
    {
        [NoScaleOffset] _Main ("Picture of the cars, alpha is paint", 2D) = "white" {}
        _Paint ("Paint", Vector) = (1, 1, 1, 1)
        _OwnPaint ("Paint of the player's car", Vector) = (1, 1, 1, 1)
        _OwnState ("State of the player's car", Vector) = (0, 0, 0, 0)
        _State ("Front lamps, rear lamps, turn of the wheels, traffic light", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-10" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Main); SAMPLER(sampler_Main);
        struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 look : TEXCOORD1; float2 hub : TEXCOORD2;
        #if defined(_PEOPLE)
            float4 glide : TEXCOORD3; // the way to the next step
        #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID };
        UNITY_INSTANCING_BUFFER_START(Things)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Paint)
            UNITY_DEFINE_INSTANCED_PROP(float4, _State)
        UNITY_INSTANCING_BUFFER_END(Things)
        // The player's car is one of a kind and says its own colour.
        float4 _OwnPaint, _OwnState;
        #if defined(_ONE)
            #define THING_PAINT _OwnPaint
            #define THING_STATE _OwnState
        #else
            #define THING_PAINT UNITY_ACCESS_INSTANCED_PROP(Things, _Paint)
            #define THING_STATE UNITY_ACCESS_INSTANCED_PROP(Things, _State)
        #endif
        void Placed(In v, out float3 p, out float3 n, out float kind)
        {
            p = v.at.xyz; n = v.n.xyz; kind = floor(v.look.w * 16.0 + 0.5);
        #if defined(_PEOPLE)
            p += v.glide.xyz * THING_STATE.w;
        #else
            if (kind < 14.5) return;
            float s, c; sincos(THING_STATE.z, s, c); float2 q = p.yz - v.hub; p.yz = v.hub + float2(q.x * c - q.y * s, q.x * s + q.y * c); n.yz = float2(n.y * c - n.z * s, n.y * s + n.z * c);
        #endif
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _ _PEOPLE _ONE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            struct Mid { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; float4 n : TEXCOORD1; float3 world : TEXCOORD2; float4 dye : TEXCOORD3; float4 look : TEXCOORD4; float3 paint : TEXCOORD5; float3 glow : TEXCOORD6; float4 air : TEXCOORD7; };
            Mid vert(In v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); float3 p, n; float kind; Placed(v, p, n, kind); o.world = TransformObjectToWorld(p); o.clip = TransformWorldToHClip(o.world); o.n = float4(TransformObjectToWorldNormal(n), v.n.w); o.uv = float4(v.uv, 0, 0); o.dye = float4(v.colour.rgb * v.colour.rgb, v.colour.a); o.look = v.look; o.air = ApexFogAt(o.world);
                float4 state = THING_STATE; o.paint = THING_PAINT.rgb; o.glow = 0.0; o.uv.z = THING_PAINT.a > 1.5 ? p.z + 0.19 : 0.0;
            #if defined(_PEOPLE)
                // Trousers, skin and hair of this one.
                float own = THING_PAINT.a, tone = saturate(floor(own) * 0.25), hair = frac(own); if (kind > 7.5 && kind < 8.5) o.dye.rgb *= state.xyz; else if (kind > 8.5 && kind < 9.5) o.dye.rgb *= lerp(float3(0.56, 0.34, 0.22), float3(0.12, 0.058, 0.034), tone); else if (kind > 9.5 && kind < 10.5) o.dye.rgb *= hair < 0.6 ? float3(0.020, 0.014, 0.011) : hair < 0.85 ? float3(0.075, 0.040, 0.020) : float3(0.26, 0.24, 0.22);
            #else
                if (kind > 0.5 && kind < 7.5)
                {
                    if (kind < 1.5) o.glow = float3(1.0, 0.95, 0.85) * state.x; else if (kind < 2.5) o.glow = float3(1.0, 0.02, 0.015) * state.y; else if (kind < 3.5) o.glow = float3(1.0, 0.38, 0.02) * state.w; else if (kind > 6.5) o.glow = float3(1.0, 0.78, 0.50) * state.x;
                    else { float mine = 1.0 - step(0.5, abs(kind - 4.0 - state.w)); o.glow = o.dye.rgb * (mine * 3.2); o.dye.rgb *= 0.05 + 0.3 * mine; }
                }
            #endif
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float4 pic = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv.xy); float share = i.look.z * pic.a; float3 base = i.dye.rgb * pic.rgb * lerp(1.0, abs(i.uv.z) < 1.01 ? i.paint : 0.018, share); float metal = i.look.x, rough = i.dye.a, open = i.n.w, coat = i.look.y;
                float3 N = normalize(i.n.xyz), V = normalize(_WorldSpaceCameraPos - i.world); float nv = saturate(dot(N, V)) + 1e-3, nl = dot(N, _ApexSunWay.xyz); float3 F0 = lerp(0.04, base, metal), matt = base * (1.0 - metal);
                float3 sky = ApexRound(N) * PI + lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, 0.5 * N.y + 0.5), lit = matt * INV_PI * open * (sky + _ApexCity.rgb * (0.30 + 0.30 * saturate(N.y)) + ApexBeam(i.world, N)), shine = 0.0;
                float3 R = reflect(-V, N); float edge = ApexFifth(1.0 - nv);
                if (nl > 0.0)
                {
                    float3 H = normalize(_ApexSunWay.xyz + V); float nh = saturate(dot(N, H)), vh = saturate(dot(V, H)), a = max(rough * rough, 0.02), a2 = a * a, q = nh * nh * (a2 - 1.0) + 1.0, k = 0.5 / max(lerp(2.0 * nl * nv, nl + nv, a), 1e-3), fh = ApexFifth(1.0 - vh); float3 beam = _ApexSun.rgb * (nl * ApexShadow(i.world) * saturate(open * 1.7 - 0.1));
                    lit += matt * INV_PI * beam; shine = beam * min(a2 * INV_PI / (q * q) * k, 40.0) * (F0 + (1.0 - F0) * fh); if (coat > 0.0) { float c2 = 0.0016, cq = nh * nh * (c2 - 1.0) + 1.0; shine += beam * (coat * min(c2 * INV_PI / (cq * cq) * k, 160.0) * (0.04 + 0.96 * fh)); }
                }
                // The sky in the metal and in the lacquer. Below the horizon it is the street.
                float above = smoothstep(-0.12, 0.16, R.y); float3 street = (_ApexHemiLow.rgb * 0.10 + ApexRound(float3(0, 1, 0)) * 0.20 + _ApexSun.rgb * (0.022 * max(0.0, _ApexSunWay.y)) + _ApexCity.rgb * 0.02), mirrored = lerp(street, ApexSkyAt(R, rough), above); float3 back = mirrored * (F0 + (1.0 - F0) * edge * (1.0 - rough)) * open;
                if (coat > 0.0) { float seen = coat * (0.04 + 0.96 * edge); back = back * (1.0 - seen) + lerp(street, ApexSkyAt(R, 0.04), above) * (seen * saturate(open * 1.3)); lit *= 1.0 - seen; }
                float3 lamps = _ApexCity.rgb * (coat * 0.35 * pow(saturate(R.y), 24.0) * open);
                return half4(ApexThrough(lit + shine + back + lamps + i.glow * (0.4 + 0.6 * nv), i.air), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shadow" Tags { "LightMode" = "ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _ _PEOPLE _ONE
            float4 vert(In v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); float3 p, n; float k; Placed(v, p, n, k); return ApexShadowPlace(TransformObjectToWorld(p), TransformObjectToWorldNormal(n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_vertex _ _PEOPLE _ONE
            float4 vert(In v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); float3 p, n; float k; Placed(v, p, n, k); return TransformObjectToHClip(p); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
