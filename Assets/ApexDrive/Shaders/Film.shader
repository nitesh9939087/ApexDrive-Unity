// From light to the picture on the screen: glow of bright things, speed at the edges, film curve, colours of the weather.
Shader "Hidden/Apex/Film"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "ApexFilm.hlsl"
        TEXTURE2D(_ApexGlow);
        float _ApexSharp;         // how much a small picture gets sharpened
        float4 _ApexFilmSize;     // 1/width, 1/height of what is read
        float3 Read(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }
        float3 Four(float2 uv, float2 d) { return 0.25 * (Read(uv + float2(-d.x, -d.y)) + Read(uv + float2(d.x, -d.y)) + Read(uv + float2(-d.x, d.y)) + Read(uv + d)); }
        ENDHLSL
        Pass
        {
            Name "Bright"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { float3 c = min(Four(i.texcoord, _BlitTexture_TexelSize.xy), 24.0); float m = max(c.r, max(c.g, c.b)), from = 1.35 + 1.75 * max(0.0, _ApexGrade[3].y - 0.22); return half4(c * (max(0.0, m - from) / max(m, 1e-3)), 1); }   // in the dark only lamps and neon are bright enough to glow, never the road
            ENDHLSL
        }
        Pass
        {
            Name "Down"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { return half4(Four(i.texcoord, _BlitTexture_TexelSize.xy), 1); }
            ENDHLSL
        }
        Pass
        {
            Name "Up" Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { return half4(Four(i.texcoord, _BlitTexture_TexelSize.xy * 0.75) * 0.72, 1); }
            ENDHLSL
        }
        Pass
        {
            Name "Film"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord; float3 c = Read(uv);
                if (_ApexSharp > 0.01)
                {
                    float2 e = _BlitTexture_TexelSize.xy; float3 a = Read(uv + float2(e.x, 0)), b = Read(uv - float2(e.x, 0)), f = Read(uv + float2(0, e.y)), g = Read(uv - float2(0, e.y)), low = min(c, min(min(a, b), min(f, g))), high = max(c, max(max(a, b), max(f, g)));
                    c = clamp(c + (c - 0.25 * (a + b + f + g)) * _ApexSharp, low * 0.94, high * 1.06);
                }
                // The world runs past at the edges of the eye; the car in the middle stays sharp.
                float smear = _ApexGrade[3].z;
                if (smear > 0.001)
                {
                    float2 p = uv - float2(0.5, 0.56); float r = saturate(dot(p * float2(1.0, 1.35), p * float2(1.0, 1.35)) * 3.2 - 0.28);
                    if (r > 0.0) { float2 d = p * (r * smear); c = (c + Read(uv - d * 0.33) + Read(uv - d * 0.66) + Read(uv - d) + Read(uv - d * 1.33)) * 0.2; }
                }
                c += SAMPLE_TEXTURE2D_LOD(_ApexGlow, sampler_LinearClamp, uv, 0).rgb * _ApexGrade[3].y;
                float3 d = ApexGraded(ApexCurve(max(0.0, c) * _ApexGrade[3].x), uv); d += (frac(52.98 * frac(dot(i.positionCS.xy, float2(0.06711, 0.00584)))) - 0.5) / 255.0;
                return half4(SRGBToLinear(saturate(d)), 1);
            }
            ENDHLSL
        }
    }
}
