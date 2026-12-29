// The visor and the small screen of the player's car.
Shader "Apex/Glass"
{
    Properties { _Tint ("Colour, solid", Color) = (0.01, 0.012, 0.016, 0.86) _Cull ("Sides that are not seen", Float) = 2 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull [_Cull] ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Apex.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Cull;
            CBUFFER_END
            struct In { float4 at : POSITION; float4 n : NORMAL; };
            struct Mid { float4 clip : SV_POSITION; float3 n : TEXCOORD0; float3 world : TEXCOORD1; };
            Mid vert(In v) { Mid o; o.world = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n.xyz); return o; }
            half4 frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.world), N = normalize(i.n) * (front ? 1.0 : -1.0); float f = 0.05 + 0.95 * ApexFifth(1.0 - saturate(dot(N, V))); float3 H = normalize(V + _ApexSunWay.xyz); float s = pow(saturate(dot(N, H)), 900.0) * 12.0;
                return half4(ApexSkyAt(reflect(-V, N), 0.05) * f + _ApexSun.rgb * s * 0.05 + _Tint.rgb, lerp(_Tint.a, 1.0, f));
            }
            ENDHLSL
        }
    }
}
