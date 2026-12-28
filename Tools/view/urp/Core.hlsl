// Stands for the parts of URP that the shaders of the game use, so that view.py can run them without Unity.
#ifndef VIEW_CORE
#define VIEW_CORE
#define half float
#define half2 float2
#define half3 float3
#define half4 float4
#define PI 3.14159265359
#define INV_PI 0.31830988618
#define UNITY_REVERSED_Z 0
#define TEXTURE2D(n) Texture2D n
#define TEXTURE2D_ARRAY(n) Texture2DArray n
#define TEXTURECUBE(n) TextureCube n
#define SAMPLER(n) SamplerState n
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define SAMPLE_TEXTURE2D_BIAS(t, s, uv, b) t.SampleBias(s, uv, b)
#define SAMPLE_TEXTURE2D_GRAD(t, s, uv, x, y) t.SampleGrad(s, uv, x, y)
#define SAMPLE_TEXTURE2D_ARRAY(t, s, uv, i) t.Sample(s, float3(uv, i))
#define SAMPLE_TEXTURE2D_ARRAY_GRAD(t, s, uv, i, x, y) t.SampleGrad(s, float3(uv, i), x, y)
#define SAMPLE_TEXTURE2D_ARRAY_LOD(t, s, uv, i, l) t.SampleLevel(s, float3(uv, i), l)
#define SAMPLE_TEXTURECUBE_LOD(t, s, d, l) t.SampleLevel(s, d, l)
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_SETUP_INSTANCE_ID(v)
#define UNITY_INSTANCING_BUFFER_START(n) cbuffer n {
#define UNITY_INSTANCING_BUFFER_END(n) };
#define UNITY_DEFINE_INSTANCED_PROP(t, n) t n;
#define UNITY_ACCESS_INSTANCED_PROP(b, n) n

float4x4 _M, _V, _P, _VP, _ShadowNear, _ShadowFar;
float3 _WorldSpaceCameraPos;
float4 _ScreenParams;
TEXTURE2D(_BlitTexture); SamplerState sampler_LinearClamp; float4 _BlitTexture_TexelSize;

float3 TransformObjectToWorld(float3 p) { return mul(_M, float4(p, 1.0)).xyz; }
float3 TransformObjectToWorldNormal(float3 n) { return normalize(mul((float3x3)_M, n)); }
float3 TransformObjectToWorldDir(float3 n) { return normalize(mul((float3x3)_M, n)); }
float4 TransformWorldToHClip(float3 p) { return mul(_VP, float4(p, 1.0)); }
float4 TransformObjectToHClip(float3 p) { return TransformWorldToHClip(TransformObjectToWorld(p)); }
float4x4 GetWorldToViewMatrix() { return _V; }
float4x4 GetViewToHClipMatrix() { return _P; }
float3 SRGBToLinear(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 0.0), 2.4), c / 12.92, step(c, 0.04045)); }
#endif
