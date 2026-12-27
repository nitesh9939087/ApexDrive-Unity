// Columns of light over the places where something begins, and over the gates of a run.
Shader "Apex/Beacon"
{
    Properties { [HideInInspector] _Colour ("Colour", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Apex.hlsl"
            float4 _Colour;
            struct In { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float4 air : TEXCOORD1; };
            Mid vert(In v) { Mid o; float3 w = TransformObjectToWorld(v.at.xyz); o.clip = TransformWorldToHClip(w); o.uv = v.uv; o.air = ApexFogAt(w); return o; }
            half4 frag(Mid i) : SV_Target
            {
                float up = i.uv.y, fade = (1.0 - up) * (1.0 - up), ring = smoothstep(0.06, 0.0, abs(frac(up * 2.0 - _ApexTime.x * 0.35) - 0.5) * (0.25 + up)) * 0.5, foot = smoothstep(0.05, 0.0, up), stripes = 0.75 + 0.25 * sin(i.uv.x * 150.8 + _ApexTime.x * 2.0); float near = smoothstep(2.0, 9.0, i.air.w);
                return half4(_Colour.rgb * ((fade * 0.42 * stripes + ring * fade + foot * 1.2) * near * (1.0 - ApexThick(i.air.w)) * 1.3), 0);
            }
            ENDHLSL
        }
    }
}
