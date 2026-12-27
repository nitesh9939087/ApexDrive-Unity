// Dark things that lie on the road: skid marks and the soft shade right below a car.
Shader "Apex/Mark"
{
    Properties { [Toggle(APEX_SHADE)] _IsShade ("Shade below a car", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+30" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend Zero OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local APEX_SHADE
            #include "Apex.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _IsShade;
            CBUFFER_END
            struct In { float4 at : POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; };
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };
            Mid vert(In v)
            {
                Mid o; float3 w = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(w); o.uv = v.uv; o.a = v.colour.a * (1.0 - ApexThick(length(w - _WorldSpaceCameraPos)));
                #if UNITY_REVERSED_Z
                o.clip.z += 0.00004 * o.clip.w;
                #else
                o.clip.z -= 0.00008 * o.clip.w;
                #endif
                return o;
            }
            half4 frag(Mid i) : SV_Target
            {
                #if defined(APEX_SHADE)
                float2 p = abs(i.uv * 2.0 - 1.0); float2 q = smoothstep(1.0, 0.35, p); return half4(0, 0, 0, i.a * q.x * q.y);
                #else
                float e = smoothstep(0.0, 0.25, i.uv.x) * smoothstep(1.0, 0.75, i.uv.x), g = 0.75 + 0.25 * sin(i.uv.x * 37.0) * sin(i.uv.y * 5.0); return half4(0, 0, 0, i.a * e * g);
                #endif
            }
            ENDHLSL
        }
    }
}
