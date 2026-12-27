// Boats, harbour, beach, rocks (Coast.apx). own: number of the boat, gloss, afloat, height / 25.5; colour.a: glass.
Shader "Apex/Coast"
{
    Properties { [NoScaleOffset] _Main ("Picture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Main); SAMPLER(sampler_Main);
        CBUFFER_START(UnityPerMaterial)
            float4 _Spare;
        CBUFFER_END
        struct In { float4 at : POSITION; float3 n : NORMAL; float4 colour : COLOR; float2 uv : TEXCOORD0; float4 own : TEXCOORD1; };
        float3 Swayed(float3 p, float4 own)
        {
            if (own.z < 0.75) return p;
            float t = _ApexTime.x, turn = own.x * 40.0, high = own.w * 25.5; p.y += 0.06 * sin(t * 0.8 + turn); p.z += high * 0.016 * sin(t * 0.95 + turn * 1.7); p.x += high * 0.012 * sin(t * 0.7 + turn * 2.3); return p;
        }
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float4 colour : TEXCOORD1; float3 n : TEXCOORD2; float3 world : TEXCOORD3; float3 own : TEXCOORD4; float4 air : TEXCOORD5; };
            Mid vert(In v)
            {
                Mid o; o.world = Swayed(TransformObjectToWorld(v.at.xyz), v.own); o.clip = TransformWorldToHClip(o.world); o.uv = v.uv; o.n = TransformObjectToWorldNormal(v.n); o.colour = v.colour;
                o.air = ApexFogAt(o.world); o.own = float3(v.own.xy, ApexFlood(ApexSpot(o.world), o.world.y)); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float3 t = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).rgb, c = t * i.colour.rgb, n = normalize(i.n); float shadow = ApexShadow(i.world);
                float3 light = ApexMatt(c, n, shadow, i.own.z) + c * _ApexBounce.rgb;
                if (i.own.y > 0.05)
                {
                    float rough = lerp(0.95, 0.16, i.own.y); float3 to = normalize(i.world - _WorldSpaceCameraPos); float f = 0.04 + 0.6 * ApexFifth(1.0 - saturate(-dot(to, n))) * i.own.y;
                    light += ApexSkyAt(reflect(to, n), rough) * f * i.own.z; float3 h = normalize(_ApexSunWay.xyz - to); float a = rough * rough, q = saturate(dot(n, h)); q = q * q * (a * a - 1.0) + 1.0;
                    light += _ApexSun.rgb * (saturate(dot(n, _ApexSunWay.xyz)) * shadow * i.own.z * min(12.0, a * a / (q * q) * 0.0125));
                }
                if (_ApexNight.x > 0.0)
                {
                    float glass = i.colour.a * (1.0 - smoothstep(0.02, 0.2, t.g)), on = 0.45 + 0.55 * frac(i.own.x * 7.31);
                    light += _ApexNight.w * (glass * on * float3(1.0, 0.6, 0.28) * 0.85 + c * float3(1.0, 0.9, 0.74) * 0.13);
                }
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
            float4 vert(In v) : SV_POSITION { return ApexShadowPlace(Swayed(TransformObjectToWorld(v.at.xyz), v.own), TransformObjectToWorldNormal(v.n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(In v) : SV_POSITION { return TransformWorldToHClip(Swayed(TransformObjectToWorld(v.at.xyz), v.own)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
