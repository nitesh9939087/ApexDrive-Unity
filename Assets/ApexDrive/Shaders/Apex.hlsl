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
float4 _ApexCity;           // light of the street lamps in the free city; w: 1 there, 0 on the circuit
float4 _ApexBeamAt, _ApexBeamWay; // headlamps of the player's road car: place, strength; way

TEXTURECUBE(_ApexSky);      SAMPLER(sampler_ApexSky);
TEXTURE2D(_ApexLaneMap);    SAMPLER(sampler_ApexLaneMap);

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
float4 ApexSpot(float3 world) { return SAMPLE_TEXTURE2D_LOD(_ApexLaneMap, sampler_ApexLaneMap, (world.xz - _ApexLane.xy) * _ApexLane.zw, 0); }

// The masts of a night race stand on both sides in turn, one every 60 metres.
float ApexPool(float side, float turn) { float a = turn * turn; return a * a * (1.0 - 0.06 * clamp(side, -9.0, 9.0) * turn); }

// Floodlights shine on the track and on what stands next to it: 1 in daylight.
float ApexFlood(float4 spot, float y)
{
    float2 off = smoothstep(float2(13.0, 6.0), float2(46.0, 24.0), float2(abs(spot.x), max(0.0, y - spot.y)));
    return 1.0 - _ApexMood.y * (1.0 - (1.0 - off.x) * (1.0 - off.y * 0.85) * (0.62 + 0.5 * ApexPool(spot.x, spot.z)));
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
float3 ApexMatt(float3 colour, float3 n, float shadow, float flood)
{
    float3 light = lerp(_ApexHemiLow.rgb, _ApexHemiHigh.rgb, n.y * 0.5 + 0.5) * (0.35 + 0.65 * flood) + ApexRound(n) * (PI * flood);
    light += _ApexSun.rgb * (saturate(dot(n, _ApexSunWay.xyz)) * shadow * flood);
    return colour * light * INV_PI + ApexRound(n) * (0.02 * flood);
}

// The headlamps of the player on a surface.
float3 ApexBeam(float3 world, float3 n)
{
    if (_ApexBeamAt.w <= 0.0) return 0.0; float3 d = world - _ApexBeamAt.xyz; float away = length(d); d /= max(away, 0.01); float side = dot(d, _ApexBeamWay.xyz);
    float cone = smoothstep(0.72, 0.96, side) * 0.55 + smoothstep(0.93, 0.995, side) * 0.9; return float3(1.0, 0.95, 0.84) * (_ApexBeamAt.w * cone * (0.16 + 0.84 * saturate(-dot(n, d))) * smoothstep(0.2, 3.0, away) / (1.0 + away * away * 0.0035));
}

float ApexFifth(float x) { float s = x * x; return s * s * x; }

struct ApexFog { float4 air : TEXCOORD6; };
float4 ApexFogAt(float3 world) { float3 to = world - _WorldSpaceCameraPos; return float4(ApexAirAt(to), length(to)); }
float3 ApexThrough(float3 c, float4 air) { return lerp(c, air.rgb, ApexThick(air.w)); }

// --- Depth and shadow pictures.
float3 _LightDirection;
float4 ApexShadowPlace(float3 world, float3 n) { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, n, _LightDirection))); }

#endif
