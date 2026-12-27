// The best lap as a car of light: bright at its edges, clear in the middle.
Shader "Apex/Ghost"
{
    Properties { _Tint ("Colour", Color) = (0.25, 0.8, 1.0, 1) _Show ("How much of it", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-40" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Back ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Apex.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Show;
            CBUFFER_END
            struct In { float4 at : POSITION; float3 n : NORMAL; };
            struct Mid { float4 clip : SV_POSITION; float3 n : TEXCOORD0; float3 world : TEXCOORD1; };
            Mid vert(In v) { Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); return o; }
            half4 frag(Mid i) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.world); float rim = 1.0 - saturate(abs(dot(normalize(i.n), V)));
                return half4(_Tint.rgb * (0.10 + 0.95 * rim * rim), _Show);
            }
            ENDHLSL
        }
    }
}
