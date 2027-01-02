// The coloured light under a car: brightest right beside the sills, soft further out.
Shader "Apex/Under"
{
    Properties { _Colour ("Colour of the light", Vector) = (0.1, 0.8, 1, 0) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+42" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Apex.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Colour;
            CBUFFER_END
            struct In { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float2 size : TEXCOORD1; float clear : TEXCOORD2; };
            Mid vert(In v)
            {
                Mid o; float3 w = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(w); o.uv = v.uv * 2.0 - 1.0; o.size = float2(length(TransformObjectToWorldDir(float3(1, 0, 0), false)), length(TransformObjectToWorldDir(float3(0, 0, 1), false))) * 0.5; o.clear = 1.0 - ApexThick(length(w - _WorldSpaceCameraPos));
                #if UNITY_REVERSED_Z
                o.clip.z += 0.00006 * o.clip.w;
                #else
                o.clip.z -= 0.00012 * o.clip.w;
                #endif
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                // Metres outside the body, which is one metre smaller than the picture on each side.
                float2 q = abs(i.uv) * i.size - (i.size - 1.0); float out_ = length(max(q, 0.0)), in_ = min(max(q.x, q.y), 0.0); half a = saturate(1.0 - out_); return half4(_Colour.rgb * (a * a * a * (0.55 + 0.45 * smoothstep(-0.9, 0.0, in_)) * i.clear * 0.8), 0);
            }
            ENDHLSL
        }
    }
}
