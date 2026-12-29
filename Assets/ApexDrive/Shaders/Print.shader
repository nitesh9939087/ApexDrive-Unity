// Draws the way of a wheel into the map of tyre tracks (Scripts/World/Prints.cs). The idea, a small picture round the player that all prints are drawn into and
// the ground reads, is that of two open projects: SnowShaderGraph (Mert Kirimgeri, MIT) and GenshinSandprints (NoiRC256, MIT).
// place: in the map, 0 to 1; uv: across the tyre and its rims 0 to 1, metres along; colour: how deep.
Shader "Apex/Print"
{
    Properties { _Spare ("Nothing", Vector) = (0, 0, 0, 0) }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float4 _Spare;
    CBUFFER_END
    struct In { float4 at : POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; };
    struct Mid { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; half deep : TEXCOORD1; };
    Mid vert(In v)
    {
        Mid o; o.clip = float4(v.at.xy * 2.0 - 1.0, 0.5, 1.0); o.uv = v.uv; o.deep = v.colour.r;
        #if UNITY_UV_STARTS_AT_TOP
        o.clip.y = -o.clip.y;
        #endif
        return o;
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Print" Blend One One BlendOp Max
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Mid i) : SV_Target
            {
                half x = abs((half)i.uv.x * 2.0h - 1.0h), in_ = 1.0h - smoothstep(0.58h, 0.72h, x), rim = smoothstep(0.62h, 0.78h, x) * (1.0h - smoothstep(0.82h, 1.0h, x)); float bar = frac(i.uv.y * 5.5 + x * 0.7); half lug = smoothstep(0.0, 0.2, bar) * (1.0 - smoothstep(0.5, 0.7, bar));
                return half4(in_ * i.deep * (0.62h + 0.38h * lug), rim * i.deep * 0.8h, 0, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Wipe" Blend One Zero
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Mid i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
