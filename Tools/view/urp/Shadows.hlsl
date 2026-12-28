#ifndef VIEW_SHADOWS
#define VIEW_SHADOWS
TEXTURE2D(_ShadeNear); TEXTURE2D(_ShadeFar); SamplerState sampler_PointClamp;
#define SHADE(name, t) float name(float3 c, float size) \
{ \
    float2 p = c.xy * size - 0.5, f = frac(p), o = (floor(p) + 0.5) / size; float sum = 0.0; \
    for (int y = -1; y <= 2; y++) for (int x = -1; x <= 2; x++) { float w = (x == -1 ? 1.0 - f.x : x == 2 ? f.x : 1.0) * (y == -1 ? 1.0 - f.y : y == 2 ? f.y : 1.0); sum += w * step(c.z, t.SampleLevel(sampler_PointClamp, o + float2(x, y) / size, 0).r); } \
    return sum / 9.0; \
}
SHADE(ShadeNear, _ShadeNear)
SHADE(ShadeFar, _ShadeFar)
float4 TransformWorldToShadowCoord(float3 w) { return float4(w, 1.0); }
float MainLightRealtimeShadow(float4 w)
{
    float3 a = mul(_ShadowNear, w).xyz * 0.5 + 0.5, b = mul(_ShadowFar, w).xyz * 0.5 + 0.5;
    if (all(a > 0.01) && all(a < 0.99)) return ShadeNear(a - float3(0, 0, 0.0004), 2048.0);
    if (all(b > 0.01) && all(b < 0.99)) return ShadeFar(b - float3(0, 0, 0.0012), 2048.0);
    return 1.0;
}
float GetMainLightShadowFade(float3 w) { return saturate((distance(w, _WorldSpaceCameraPos) - 128.0) / 22.0); }
float3 ApplyShadowBias(float3 p, float3 n, float3 l) { return p; }
float4 ApplyShadowClamping(float4 p) { return p; }
#endif
