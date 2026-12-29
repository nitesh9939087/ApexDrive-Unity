// The sea out to the horizon (Road.apx, "sea"). uv: metres from the shore, foam, how clear, metres along the lap.
Shader "Apex/Sea"
{
    Properties { [NoScaleOffset] _Waves ("Slopes of waves, foam", 2D) = "grey" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+60" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Apex.hlsl"
            TEXTURE2D(_Waves); SAMPLER(sampler_Waves);
            CBUFFER_START(UnityPerMaterial)
                float4 _Spare;
            CBUFFER_END
            struct In { float4 at : POSITION; float4 uv : TEXCOORD0; };       // uv.z + 2: a river
            struct Mid { float4 clip : SV_POSITION; float4 sea : TEXCOORD0; float3 world : TEXCOORD1; float3 day : TEXCOORD2; float sun : TEXCOORD3; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.sea = v.uv;
                #if UNITY_REVERSED_Z
                o.clip.z = max(o.clip.z, o.clip.w * 1e-6);
                #endif
                o.sun = 1.0 - step(0.9, _ApexMood.y) * smoothstep(9.0, 32.0, v.uv.x + 20.0); o.day = ApexRound(float3(0, 1, 0)) + _ApexSun.rgb * (max(0.0, _ApexSunWay.y) * 0.3183 * o.sun * (1.0 - 0.6 * step(0.9, _ApexMood.y))); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float3 to = _WorldSpaceCameraPos - i.world; float away = length(to); float3 eye = to / away; float2 at = i.world.xz; float t = _ApexTime.x;
                // Two sizes of waves, turned against each other.
                float3 a = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, float2(dot(at, float2(0.0341667, 0.0177083)), dot(at, float2(-0.0177083, 0.0341667))) + t * float2(-0.021, -0.012)).rgb;
                float3 b = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, float2(dot(at, float2(0.0041667, -0.01125)), dot(at, float2(0.01125, 0.0041667))) + t * float2(0.004, -0.0075)).rgb;
                float gust = sin(at.x * 0.021 + at.y * 0.011781 + t * 0.05) * sin(at.y * 0.0274889 - at.x * 0.009 + 1.3 * sin(at.x * 0.013));
                float2 sa = float2(dot(a.xy - 0.5, float2(0.888, -0.459)), dot(a.xy - 0.5, float2(0.459, 0.888))), sb = float2(dot(b.xy - 0.5, float2(0.341, 0.94)), dot(b.xy - 0.5, float2(-0.94, 0.341)));
                float2 slope = (sa + sb * 0.6) * (0.95 + 0.25 * gust) * (1.0 - 0.75 * smoothstep(150.0, 600.0, away)); float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                float rough = lerp(0.12, 0.27, smoothstep(10.0, 240.0, away)), facing = dot(n, eye); facing = 0.5 * (facing + sqrt(facing * facing + 0.02));
                float mirror = 0.02 + 0.98 * pow(max(0.0, 1.0 - facing), 5.0 * exp(-2.69 * rough)) / (1.0 + 22.7 * pow(rough, 1.5)); float3 back = reflect(-eye, n); back.y = abs(back.y) + rough * 0.55; float3 sky = ApexSkyAt(back, rough * 1.2);
                // More than 1.5: a river. Greener and darker, and it runs along itself.
                float river = step(1.5, i.sea.z), shoal = i.sea.z - 2.0 * river; float clear = clamp(shoal * (1.0 + 0.25 * gust) + (a.b - 0.5) * 0.06 * step(0.02, shoal), 0.0, 1.0); float3 body = lerp(lerp(float3(0.004, 0.050, 0.118), float3(0.055, 0.36, 0.37), clear), lerp(float3(0.012, 0.034, 0.030), float3(0.085, 0.150, 0.105), clear * 1.6), river); float3 c = body * i.day * (1.0 + dot(slope, float2(0.8, 1.6))) * (1.0 - mirror) + sky * mirror;
                // Glitter: how many small waves lean just right to show the sun.
                float3 mid = normalize(eye + _ApexSunWay.xyz); float2 lean = -mid.xz / mid.y - slope; float spread = rough * rough * 0.28, glint = exp(-dot(lean, lean) / (2.0 * spread)) / (6.283 * spread), seen = 0.02 + 0.98 * ApexFifth(1.0 - max(0.0, dot(eye, mid))), m2 = mid.y * mid.y;
                c += _ApexSun.rgb * i.sun * min(9.0, seen * glint / (4.0 * max(eye.y, 0.06) * m2 * m2));
                // Foam: lines that roll to the shore, and white water round rocks.
                float lace = a.b * 0.55 + b.b * 0.45, near = i.sea.x, s = i.sea.w, beach = smoothstep(0.35, 0.7, shoal), roll = frac(near * 0.085 + t * 0.075 + 0.32 * sin(s * 0.0366519 + 1.0) + 0.17 * sin(s * 0.1099557 + t * 0.1));
                float crest = smoothstep(0.0, 0.03, roll) * (1.0 - smoothstep(0.03, 0.3, roll)) * (1.0 - smoothstep(6.0, 19.0, near)) * beach * (0.55 + 0.45 * sin(s * 0.0706858 + floor(near * 0.085 + t * 0.075) * 2.0));
                float edge = (1.0 - smoothstep(-0.6, 1.5 + sin(t * 0.7 + s * 0.0602139) + 0.6 * sin(s * 0.310232), near)) * (0.35 + 0.6 * beach); float white = max(max(crest, edge), i.sea.y); white = smoothstep(1.0 - white, 1.55 - white, lace) * step(0.02, white); c = lerp(c, i.day * 0.8, white * 0.95);
                // Far away the water fades into the sky that stands behind it.
                float air = (1.0 - exp(-_ApexMood.x * _ApexMood.x * away * away * 0.16)) * _ApexWater.a; c = lerp(c, ApexAirAt(-eye), max(air, smoothstep(1800.0, 5200.0, away))); return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
