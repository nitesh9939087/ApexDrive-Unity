// The tunnel carries its own light, worked out once: lamps, sky, sun (only outside), light of its own.
Shader "Apex/Tunnel"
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
        struct In { float4 at : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 den : TEXCOORD1; float2 raw : TEXCOORD2; };
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float4 den : TEXCOORD1; float3 in_ : TEXCOORD2; float4 air : TEXCOORD3; };
            Mid vert(In v)
            {
                Mid o; float3 w = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(w); o.uv = v.uv; o.den = v.den * 4.0; o.in_ = float3(v.raw.x, w.y - ApexSpot(w).y, v.raw.y); o.air = ApexFogAt(w); return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                float3 light = _ApexDenLamps.rgb * i.den.x + _ApexDenSky.rgb * i.den.y + i.den.w; light += _ApexDenSun.rgb * (i.den.z > 0.01 ? i.den.z : ApexStripe(i.in_) * 0.8 * step(i.in_.x, 8.0));
                return half4(ApexThrough(SAMPLE_TEXTURE2D(_Main, sampler_Main, i.uv).rgb * light, i.air), 1);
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
            Name "Depth" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(In v) : SV_POSITION { return TransformObjectToHClip(v.at.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
