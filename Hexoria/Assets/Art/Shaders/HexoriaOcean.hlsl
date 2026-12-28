#ifndef HEXORIA_OCEAN_INCLUDED
#define HEXORIA_OCEAN_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "HexoriaWind.hlsl"

float _HexoriaSeaTime; // the clock of BoardLife, so the sea can stand still

CBUFFER_START(UnityPerMaterial)
half4 _DeepColor, _WaterColor, _ShallowColor, _FoamColor, _GlintColor;
float _WaveHeight, _WaveScale, _WaveSpeed;
float _ShallowWidth, _FoamReach, _FoamSpacing, _FoamSpeed;
half _Smoothness, _Glint;
CBUFFER_END

struct Attributes
{
    float4 positionOS : POSITION;
    float2 shore : TEXCOORD0; // distance to the water line in metres, negative on land; size of the facets around here
};

float Hash(float2 p)
{
    p = frac(p * float2(0.1031, 0.1130));
    p += dot(p, p.yx + 33.33);
    return frac((p.x + p.y) * p.x);
}

float Noise(float2 p)
{
    float2 cell = floor(p), f = p - cell;
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
}

float2 Turned(float2 v, float2 by) { return float2(v.x * by.x - v.y * by.y, v.x * by.y + v.y * by.x); }

// -1 to 1. Three swells around the direction of the wind. "own" makes neighbouring points differ, which keeps the facets lively.
float Swell(float2 p, float own)
{
    float2 wind = dot(_HexoriaWind.xy, _HexoriaWind.xy) > 0.01 ? _HexoriaWind.xy : float2(1, 0);
    float t = _HexoriaSeaTime * _WaveSpeed;
    return 0.45 * sin(dot(p, wind) * _WaveScale - t)
         + 0.32 * sin(dot(p, Turned(wind, float2(0.62, 0.78))) * _WaveScale * 1.7 - t * 1.35 + own * 2.4)
         + 0.23 * sin(dot(p, Turned(wind, float2(0.80, -0.60))) * _WaveScale * 2.6 - t * 1.8 + own * 6.2832);
}

float3 WaterPosition(Attributes input)
{
    float3 world = TransformObjectToWorld(input.positionOS.xyz);
    // Calm against the beach, so that no gap opens there; higher where facets are large, so that they keep their slope.
    float calm = saturate(input.shore.x / 0.45);
    float own = Hash(floor(world.xz * 97.0));
    world.y += Swell(world.xz, own) * _WaveHeight * calm * min(input.shore.y, 3.0);
    return world;
}

float3 FacetNormal(float3 world)
{
    float3 n = normalize(cross(ddy(world), ddx(world)));
    return n.y < 0 ? -n : n;
}
#endif
