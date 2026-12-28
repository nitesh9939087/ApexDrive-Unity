#ifndef APEX_INCLUDED
#define APEX_INCLUDED

// Light, air and night of Apex Drive, shared by all shaders. World.cs sets the values.
// Light comes from the sun with its shadows, from a cube picture of the sky (its smaller steps are for
// rougher surfaces) and from two soft lamps, one above and one below.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

#define APEX_STEPS 5.0

float4 _ApexSun;            // light of the sun
float4 _ApexSunWay;         // way to the sun
float4 _ApexHemiHigh;       // soft light from above
float4 _ApexHemiLow;        // and from below
float4 _ApexRound[10];      // light of the sky on matt surfaces: 1 x y z xy yz xz xx yy yyy
float4 _ApexAirs[5];        // colour of the haze: all round, to the right, ahead, glow; way of the glow
float4 _ApexWater;          // light of the far sea, how much of the air lies over it
float4 _ApexMood;           // density of the air, floodlights, water on the road, light of the lamps
float4 _ApexNight;          // lit windows, lamps of stands, screens, dusk 0 to 1
float4 _ApexBounce;         // sunlight that comes back from the ground
float4 _ApexLane;           // where the map of the circuit lies: corner, 1/size
float4 _ApexDenLamps, _ApexDenSky, _ApexDenSun; // light in the tunnel; last w: how flat the sun falls in
float4 _ApexTime;           // seconds, metres driven, speed 0 to 1
float4 _ApexAroundAt;       // place along the lap: laps at the origin, laps for each metre ahead; way of the road (x, z)
float _ApexFine;            // 1: relief and mirrors on what stands beside the road, 0 for slow phones
float4 _ApexAroundLight;    // light on what stands beside the road, beside the light of a clear day

TEXTURECUBE(_ApexSky);      SAMPLER(sampler_ApexSky);
TEXTURE2D(_ApexLaneMap);    SAMPLER(sampler_ApexLaneMap);
TEXTURE2D(_ApexAround);     SAMPLER(sampler_ApexAround);

float3 ApexRound(float3 n)
{
    return max(0.0, _ApexRound[0].rgb + n.x * (_ApexRound[1].rgb + n.y * _ApexRound[4].rgb + n.z * _ApexRound[6].rgb + n.x * _ApexRound[7].rgb)
        + n.y * (_ApexRound[2].rgb + n.z * _ApexRound[5].rgb + n.y * (_ApexRound[8].rgb + n.y * _ApexRound[9].rgb)) + n.z * _ApexRound[3].rgb);
}

float3 ApexSkyAt(float3 way, float rough) { return SAMPLE_TEXTURECUBE_LOD(_ApexSky, sampler_ApexSky, way, rough * APEX_STEPS).rgb; }

// Colour of the haze in a direction.
float3 ApexAirAt(float3 way)
{
    float2 d = normalize(way.xz + float2(0.0, 1e-5)); float g = max(0.0, dot(d, _ApexAirs[4].xy)); g *= g * g;
    return max(0.0, _ApexAirs[0].rgb + _ApexAirs[1].rgb * d.x + _ApexAirs[2].rgb * d.y + _ApexAirs[3].rgb * (g * g));
}

float ApexThick(float away) { away *= _ApexMood.x; return 1.0 - exp(-away * away); }

// Place on the circuit: metres to the right of the road, height of the road, turn of the masts, metres from the middle of the tunnel.
// The body of a car on its springs, its wheels stay where they are. body: lean and nod in radians, metres that it is lifted.
float3 ApexLean(float3 p, float3 body) { float high = p.y - 0.3; return p + float3(-high * body.x, p.x * body.x - p.z * body.y + body.z, high * body.y); }
float4 ApexSpot(float3 world) { return SAMPLE_TEXTURE2D_LOD(_ApexLaneMap, sampler_ApexLaneMap, (world.xz - _ApexLane.xy) * _ApexLane.zw, 0); }

// The masts of a night race stand on both sides in turn, one every 60 metres.
float ApexPool(float side, float turn) { float a = turn * turn; return a * a * (1.0 - 0.06 * clamp(side, -9.0, 9.0) * turn); }

// Floodlights shine on the track and on what stands next to it: 1 in daylight.
float ApexFlood(float4 spot, float y)
{
    float lit = 1.0;
    if (_ApexMood.y > 0.0)
    {
        float2 off = smoothstep(float2(13.0, 6.0), float2(46.0, 24.0), float2(abs(spot.x), max(0.0, y - spot.y)));
        lit = 1.0 - _ApexMood.y * (1.0 - (1.0 - off.x) * (1.0 - off.y * 0.85) * (0.62 + 0.5 * ApexPool(spot.x, spot.z)));
    }
    return lit;
}

// Inside the tunnel: 0 to 1.
float ApexInside(float4 spot, float y) { return (1.0 - smoothstep(145.0, 151.0, abs(spot.w))) * step(abs(spot.x), 9.3) * step(y - spot.y, 6.6); }

// Is this place in one of the stripes of sun that fall between the pillars?
float ApexStripe(float3 p)
{
    float way = 8.72 - p.x, y = p.y + _ApexDenSun.w * way, z = (p.z - 0.62 * way) / 12.0, off = abs(frac(z) - 0.5) * 12.0, soft = 0.12 + way * 0.02;
    return smoothstep(1.55 - soft, 1.55 + soft, 6.0 - off) * smoothstep(1.16 - soft, 1.16 + soft, y) * (1.0 - smoothstep(4.9 - soft, 4.9 + soft, y));
}

// Light in the tunnel. p: right, up, metres from its middle; n: direction as seen along the road.
float3 ApexDen(float3 p, float3 n)
{
    float ends = smoothstep(116.0, 150.0, abs(p.z)), open = 8.7 - p.x;
    float3 c = _ApexDenLamps.rgb * ((0.42 + 0.58 * max(0.0, n.y)) * (0.86 + 0.3 * cos(p.z * 1.0472)))
        + _ApexDenSky.rgb * (0.1 + ends * 0.5 + (0.16 + 0.5 * max(0.0, n.x + 0.12)) / (1.0 + 0.045 * open * open));
    return c + _ApexDenSun.rgb * (ApexStripe(p) * max(0.0, dot(n, normalize(float3(0.75, _ApexDenSun.w + 0.25, -0.46)))));
}

float ApexShadow(float3 world)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    return lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(world)), 1.0, GetMainLightShadowFade(world));
#else
    return 1.0;
#endif
}

// Light on a matt surface without its highlights.
half3 ApexMatt(half3 colour, float3 n, half shadow, half flood)
{
    half3 light = lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, n.y * 0.5 + 0.5) * (0.35 + 0.65 * flood) + ApexRound(n) * (PI * flood);
    light += _ApexSun.rgb * (saturate(dot(n, _ApexSunWay.xyz)) * shadow * flood);
    return colour * light * (half)INV_PI + ApexRound(n) * (0.02 * flood);
}

float ApexFifth(float x) { float s = x * x; return s * s * x; }

// --- Physically based light: how much of its surroundings a surface mirrors, and the glint of the sun on it.
// shine: mirrored share when looked at from the front (0.04 for all that is no metal); rough: 0 mirror to 1 chalk.
half3 ApexMirror(half3 shine, half rough, half nv)
{
    half4 r = rough * half4(-1.0, -0.0275, -0.572, 0.022) + half4(1.0, 0.0425, 1.04, -0.04); half a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y; return shine * (r.z - 1.04 * a) + (1.04 * a + r.w);
}
float ApexGlint(float3 n, float3 v, float3 l, float rough, out float vh)
{
    float3 h = normalize(v + l); float nh = saturate(dot(n, h)), a = max(rough * rough, 0.002), a2 = a * a, q = nh * nh * (a2 - 1.0) + 1.0; vh = saturate(dot(v, h));
    return min(a2 * INV_PI / (q * q) * 0.5 / max(lerp(2.0 * saturate(dot(n, l)) * saturate(dot(n, v)), saturate(dot(n, l)) + saturate(dot(n, v)), a), 1e-3), 60.0);
}
// Light on a surface with its highlights. metal: 0 or 1, open: how much of the sky a spot sees, v: way to the viewer.
half3 ApexLit(half3 colour, float3 n, float3 v, half rough, half metal, half open, half shadow, half flood)
{
    float3 r = reflect(-v, n); half3 shine = lerp(0.04, colour, metal), matt = colour * (1.0 - metal), beam = _ApexSun.rgb * (saturate(dot(n, _ApexSunWay.xyz)) * shadow * flood); float vh, nv = saturate(dot(n, v)) + 1e-3, glint = min(ApexGlint(n, v, _ApexSunWay.xyz, rough, vh), 1.6);
    half3 light = (lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, n.y * 0.5 + 0.5) * (0.35 + 0.65 * flood) + ApexRound(n) * (PI * flood)) * open + beam;
    half3 around = lerp(ApexSkyAt(r, rough), _ApexHemiLow.rgb * (0.4 * INV_PI) + _ApexBounce.rgb, 1.0 - smoothstep(-0.25 - 0.4 * rough, 0.15, r.y)) * (flood * open);
    return matt * light * INV_PI + beam * (glint * (shine + (1.0 - shine) * ApexFifth(1.0 - vh))) + around * ApexMirror(shine, rough, nv);
}
// The same for grass, gravel and rock: so rough that the soft light of the whole sky is all they mirror, and half of that is lost between blades and stones.
half3 ApexChalk(half3 colour, float3 n, float3 v, half rough, half open, half shadow, half flood)
{
    half3 round_ = ApexRound(n) * (flood * open), beam = _ApexSun.rgb * (saturate(dot(n, _ApexSunWay.xyz)) * shadow * flood); float vh, glint = min(ApexGlint(n, v, _ApexSunWay.xyz, rough, vh), 1.6);
    return colour * ((lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, n.y * 0.5 + 0.5) * ((0.35 + 0.65 * flood) * open) + beam) * (half)INV_PI + round_) + (beam * (glint * (0.04 + 0.96 * ApexFifth(1.0 - vh))) + round_ * ApexMirror(0.04, rough, saturate(dot(n, v)) + 1e-3)) * 0.45;
}
// What stands beside the road, as a mirror at this place shows it: a picture with one column for every step of the lap (Tools/view/around.py).
// along: ApexAlong of the place, side: metres right of the middle, blur: 0 sharp to 1, bent: how much the way turns from one pixel to the next.
float ApexAlong(float3 world) { return _ApexAroundAt.x + dot(world.xz, _ApexAroundAt.zw) * _ApexAroundAt.y; }
float3 ApexAroundUv(float3 way, float along, float side, float bent)
{
    float2 h = _ApexAroundAt.zw; float aside = way.x * h.y - way.z * h.x, ahead = dot(way.xz, h), hand = aside < 0.0 ? -1.0 : 1.0, wide = max(abs(aside), 0.03), up = max(way.y, 0.0), high = up / (abs(aside) + up + 1e-4);
    return float3(along + lerp(8.4 - hand * side, 20.0, high) * ahead / wide * _ApexAroundAt.y, 0.5 + 0.5 * hand * high, 1.0 + bent * (70.0 + 6.0 / (wide * wide)));
}
half4 ApexAroundAs(float3 uv, float blur) { half4 c = SAMPLE_TEXTURE2D_LOD(_ApexAround, sampler_ApexAround, uv.xy, log2(uv.z + 70.0 * blur)); return half4(c.rgb * (half3)(2.0 * _ApexAroundLight.rgb), c.a); }
half4 ApexAround(float3 way, float along, float side, float blur, float bent) { return ApexAroundAs(ApexAroundUv(way, along, side, bent), blur); }
// The lean of a picture (to its right and up) put on a surface that knows only its direction and its place in the picture.
float3 ApexLean(float3 n, float3 world, float2 uv, float2 lean)
{
    float3 px = ddx(world), py = ddy(world); float2 ux = ddx(uv), uy = ddy(uv); float3 a = cross(py, n), b = cross(n, px), t = a * ux.x + b * uy.x, u = a * ux.y + b * uy.y; float s = rsqrt(max(max(dot(t, t), dot(u, u)), 1e-20));
    return normalize(n - (t * lean.x + u * lean.y) * s);
}

struct ApexFog { float4 air : TEXCOORD6; };
float4 ApexFogAt(float3 world) { float3 to = world - _WorldSpaceCameraPos; return float4(ApexAirAt(to), length(to)); }
float3 ApexThrough(float3 c, float4 air) { return lerp(c, air.rgb, ApexThick(air.w)); }

// --- Depth and shadow pictures.
float3 _LightDirection;
float4 ApexShadowPlace(float3 world, float3 n) { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, n, _LightDirection))); }

#endif
