// Blades of grass on the strip beside the road (Grass.apx): cards that turn to the viewer, in the colour of the ground below them, see Ground.shader.
// uv: place in the picture; own: metres to the side and up; road: metres along and across. In the picture red is light, alpha where a blade is.
Shader "Apex/Blades"
{
    Properties { [NoScaleOffset] _Main ("Picture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Apex.hlsl"
            TEXTURE2D(_Main); SAMPLER(sampler_Main);
            CBUFFER_START(UnityPerMaterial)
                float4 _Spare;
            CBUFFER_END
            float _ApexGrass;                         // so far there are blades, metres
            struct In { float4 at : POSITION; float2 uv : TEXCOORD0; float2 own : TEXCOORD1; float2 road : TEXCOORD2; };
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; half3 sky : TEXCOORD1; half3 sun : TEXCOORD2; float3 world : TEXCOORD3; float4 air : TEXCOORD4; };
            Mid vert(In v)
            {
                Mid o; float3 base = TransformObjectToWorld(v.at.xyz); float2 to = _WorldSpaceCameraPos.xz - base.xz; float far = length(to); to /= max(far, 0.01); float s, c0; sincos((frac(v.road.x * 7.31) - 0.5) * 1.5, s, c0); to = float2(to.x * c0 - to.y * s, to.x * s + to.y * c0);
                // They grow out of the ground as the viewer comes near, and sway with the wind.
                float tall = v.own.y * (1.0 - smoothstep(_ApexGrass * 0.6, _ApexGrass, far)); float sway = (sin(_ApexTime.x * 1.9 + v.road.x * 0.35 + v.road.y) + 0.5 * sin(_ApexTime.x * 4.3 + v.road.x * 1.7)) * 0.14 * tall;
                o.world = base + float3(to.y * v.own.x + sway, tall, -to.x * v.own.x); o.clip = TransformWorldToHClip(o.world); o.uv = v.uv; o.air = ApexFogAt(o.world);
                float2 m = v.road; float wide = 0.5 * sin(m.x * 0.113 + 1.7 * sin(m.y * 0.071)) + 0.5 * sin(m.y * 0.157 + 1.3 * sin(m.x * 0.047 + 2.0)); half3 c = half3(0.092, 0.120, 0.038) * ((1.03 + 0.16 * smoothstep(-0.12, 0.12, sin((m.x + m.y * 0.5) * 0.5236))) * (1.0 + float3(0.16, 0.09, 0.05) * wide)); c *= 1.0h - 0.25h * (half)_ApexMood.z;
                half flood = ApexFlood(ApexSpot(base), base.y), behind = saturate(-dot(normalize(_ApexSunWay.xz + 1e-4), to)); o.sky = c * ((ApexHemi(1.0h) * (0.35h + 0.65h * flood)) * HINV_PI + ApexRound(half3(0, 1, 0)) * flood); o.sun = c * _ApexSun.rgb * (HINV_PI * flood * (saturate(_ApexSunWay.y) + 0.16h * behind));
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv); half edge = saturate((t.a - 0.5h) / max(fwidth(t.a), 0.1h) + 0.5h); clip(edge - 0.05h);
                // Down between the blades it is darker than on the lawn, the tips are lighter; thin blades let some light into the shade.
                return half4(ApexThrough((i.sky * 1.2h + i.sun * (0.12h + 0.88h * ApexShadow(i.world))) * (half3(0.56, 0.60, 0.56) + half3(1.12, 1.00, 0.80) * (t.r * t.r)), i.air), edge);
            }
            ENDHLSL
        }
    }
}
