// The people of the open world (World/people.bytes): skin, cloth and hair in one picture, its alpha cuts the hair.
// Cloth is matt and lets a little light round its edge, skin and hair have a soft shine.
Shader "Apex/People"
{
    Properties
    {
        [NoScaleOffset] _Main ("Picture", 2D) = "white" {}
        _Glow ("A light on him, for who waits for the person", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "Apex.hlsl"
        TEXTURE2D(_Main); SAMPLER(sampler_Main);
        CBUFFER_START(UnityPerMaterial)
            half4 _Glow;
        CBUFFER_END
        struct In { float4 at : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Mid { float4 clip : SV_POSITION; float3 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 world : TEXCOORD2; float4 air : TEXCOORD3; half in_ : TEXCOORD4; };
            Mid vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); o.air = ApexFogAt(o.world); float4 spot = ApexSpot(o.world); o.uv = float3(v.uv, ApexFlood(spot, o.world.y)); o.in_ = ApexInside(spot, o.world.y); return o;
            }
            half4 frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv.xy); clip(t.a - 0.42h);
                float3 n = normalize(i.n) * (front ? 1.0 : -1.0), v = normalize(_WorldSpaceCameraPos - i.world); half3 c = t.rgb; half flood = i.uv.z, warm = saturate((c.r - c.b) * 3.0h - 0.15h);
                // What is warmer than it is blue is skin or leather: it shines softly, cloth hardly does.
                half3 light = ApexLit(c, n, v, 0.82h - 0.22h * warm, 0.0h, 0.92h, ApexShadow(i.world), flood); half rim = 1.0h - saturate((half)dot(n, v)); rim *= rim; light += c * ApexRound((half3)n) * (rim * 0.5h * flood) + c * _ApexBounce.rgb * 0.8h + c * ((half)_ApexMood.y * (0.34h + 0.2h * (half)n.y));
                light = lerp(light, c * 0.42h, i.in_) + _Glow.rgb * (0.10h + rim);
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
            float4 vert(In v) : SV_POSITION { return ApexShadowPlace(TransformObjectToWorld(v.at.xyz), TransformObjectToWorldNormal(v.n)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
            Mid vert(In v) { Mid o; o.clip = TransformObjectToHClip(v.at.xyz); o.uv = v.uv; return o; }
            half4 frag(Mid i) : SV_Target { clip(SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).a - 0.42h); return 0; }
            ENDHLSL
        }
    }
}
