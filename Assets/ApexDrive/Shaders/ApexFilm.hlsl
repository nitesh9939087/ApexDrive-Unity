#ifndef APEX_FILM_INCLUDED
#define APEX_FILM_INCLUDED
// From light to screen values: a film curve. White gets white, black black, and colours keep their hue.
float4 _ApexGrade[4];     // saturation, contrast, corners, grain / tint of the shadows / tint of the bright parts / exposure, glow, smear, -
float3 ApexCurve(float3 c) { return min(1.12 * c * (5.35 * c + 0.186) / (c * (5.35 * c + 1.59) + 0.0243), 1.0); }
float3 ApexUncurve(float3 d) { d = min(d, 0.99) / 1.12; float3 a = 5.35 - 5.35 * d, b = 0.186 - 1.59 * d; return (sqrt(b * b + 0.0972 * a * d) - b) / (2.0 * a); }
float3 ApexGraded(float3 d, float2 uv)
{
    float l = dot(d, float3(0.3, 0.56, 0.14)); d = lerp(l, d, _ApexGrade[0].x); d = lerp(d, d * d * (3.0 - 2.0 * d), _ApexGrade[0].y); d *= lerp(_ApexGrade[1].rgb, _ApexGrade[2].rgb, l);
    float2 p = uv - 0.5; float r = dot(p, p); return d * (1.0 - _ApexGrade[0].z * r * r * 2.0);
}
#endif
