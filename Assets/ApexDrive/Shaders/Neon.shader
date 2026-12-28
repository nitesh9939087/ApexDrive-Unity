// Neon: tubes of arches, signs and frames round boards, and the soft light under a car. All of it is one material: colour, thickness and
// beat of each tube are in its corners, so a whole stretch of road costs one draw. Two triangles for a tube, turned to the eye here.
Shader "Apex/Neon"
{
    Properties
    {
        _Power ("At night, by day, white of the core, halo", Vector) = (3.0, 0.5, 0.5, 0.42)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Apex.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Power;
            CBUFFER_END
            // n: along the tube. uv: which side; metres from its middle. own: how far its light reaches (2 m), 1/4: goes on into the next one, 1: lies on the ground (then 8 m), beat, where in the beat.
            struct In { float4 at : POSITION; float4 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; };
            struct Mid { float4 clip : SV_POSITION; float3 p : TEXCOORD0; half4 c : TEXCOORD1; };
            Mid vert(In v)
            {
                Mid o; float3 w = TransformObjectToWorld(v.at.xyz), d = normalize(TransformObjectToWorldDir(v.n.xyz)), eye = _WorldSpaceCameraPos - w; float away = length(eye), flat = step(0.5, v.own.y), reach = v.own.x * lerp(2.0, 8.0, flat);
                // Far away a tube stays two pixels wide and gets paler instead, or it would flicker.
                float wide = max(reach, away * 0.0034 * (1.0 - flat)), pale = reach / wide; float3 side = normalize(lerp(cross(d, eye), float3(d.z, 0.0, -d.x), flat)); float end = (v.uv.y < 0.0 ? -1.0 : 1.0) * (v.own.y > 0.1 && v.own.y < 0.5 ? 0.06 : 1.0);
                w += (side * v.uv.x + d * end) * wide; if (flat > 0.5) w += normalize(eye) * 0.05; o.clip = TransformWorldToHClip(w); o.p = float3(v.uv.x, v.uv.y / wide + end, abs(v.uv.y) / wide);
                // The beat: 0 steady, about 1/3 breathing, 2/3 running along, 1 a tube that is worn out.
                float t = _ApexTime.x, beat = v.own.z * 3.0, turn = frac(t * 0.55 - v.own.w), on = 1.0;
                if (beat > 2.5) on = frac(sin(floor(t * 9.0 + v.own.w * 61.0) * 12.9898) * 43758.5) > 0.16 ? 1.0 : 0.25; else if (beat > 1.5) on = 0.4 + 0.9 * smoothstep(0.55, 1.0, turn) * smoothstep(1.0, 0.9, turn) * 1.6; else if (beat > 0.5) on = 0.82 + 0.18 * sin((t * 0.5 + v.own.w) * 6.2832);
                float night = smoothstep(0.6, 4.2, _ApexMood.w), air = 1.0 - ApexThick(away); o.c = half4(v.colour.rgb * v.colour.rgb * (lerp(_Power.y * (1.0 - flat), _Power.x, night) * v.colour.a * on * pale * air), flat); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                half x = i.p.x, y = max(0.0, abs(i.p.y) - i.p.z), r = sqrt(x * x + y * y), soft = saturate(1.0h - r); half core = smoothstep(0.30h, 0.17h, r) * (1.0h - i.c.a), halo = soft * soft * lerp((half)_Power.w, 0.16h, i.c.a);
                return half4(i.c.rgb * (halo + core) + dot(i.c.rgb, half3(0.4h, 0.4h, 0.4h)) * core * (half)_Power.z, 1);
            }
            ENDHLSL
        }
    }
}
