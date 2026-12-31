// Planet Harvest · How dense the clouds of the planet in the station's windows are in a direction: read by the clouds
// themselves and by the ground for their shadows, so both always agree (Resources/WindowPlanet.shader, WindowPlanetClouds.shader).
// Include after the CBUFFER with _Cover and _Weather and after WindowPlanetLight.hlsl.
#ifndef PLANET_HARVEST_WINDOW_MAPS_INCLUDED
#define PLANET_HARVEST_WINDOW_MAPS_INCLUDED

TEXTURECUBE(_NightMap); SAMPLER(sampler_NightMap);
TEXTURECUBE(_CloudMap); SAMPLER(sampler_CloudMap);

// Two layers that turn against each other round the planet's z axis; thin over the crew's base, pits and high peaks, so what
// the players have done to the planet stays in view.
float CloudDensity(float3 direction)
{
    float weather = SAMPLE_TEXTURECUBE(_CloudMap, sampler_CloudMap, WpRotateZ(direction, _Weather.x)).x;
    float streaks = SAMPLE_TEXTURECUBE(_CloudMap, sampler_CloudMap, WpRotateZ(direction, _Weather.y)).y;
    float open = SAMPLE_TEXTURECUBE_LOD(_NightMap, sampler_NightMap, direction, _Weather.w).a;
    return saturate(weather + streaks * _Cover.y) * (1.0 - _Cover.z * open);
}

#endif
