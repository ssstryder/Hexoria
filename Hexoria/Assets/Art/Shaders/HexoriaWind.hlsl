#ifndef HEXORIA_WIND_INCLUDED
#define HEXORIA_WIND_INCLUDED

// Set once per scene by BoardLife: direction on the ground (x, z), strength in metres at full bend, and speed.
// Everything is still while it is zero, as in the editor.
float4 _HexoriaWind;

// 0 to 1. Gusts are wide bands that travel with the wind.
float WindGust(float2 ground)
{
    float along = dot(ground, _HexoriaWind.xy), across = dot(ground, float2(-_HexoriaWind.y, _HexoriaWind.x));
    float t = _Time.y * _HexoriaWind.w;
    float wide = sin(along * 1.7 - t * 1.6 + 0.8 * sin(across * 1.1 + t * 0.23));
    float fine = sin(along * 4.3 - t * 2.9 + across * 1.3);
    return saturate(0.5 + 0.38 * wide + 0.16 * fine);
}

// bend: 0 at the root to 1. phase: 0 to 1, one value per plant.
float3 WindOffset(float3 positionWS, float bend, float phase, float gust)
{
    float t = _Time.y * _HexoriaWind.w;
    float flutter = sin(t * 5.1 + phase * 6.2832);
    float2 across = float2(-_HexoriaWind.y, _HexoriaWind.x);
    float reach = bend * _HexoriaWind.z;
    float2 push = _HexoriaWind.xy * (gust * 1.1 - 0.25 + 0.16 * flutter) + across * (0.22 * sin(t * 3.7 + phase * 9.1));
    return float3(push.x, -0.3 * abs(gust) * bend, push.y) * reach;
}
#endif
