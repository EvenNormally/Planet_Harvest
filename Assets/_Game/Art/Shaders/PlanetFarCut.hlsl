// Planet Harvest · Cuts the far view (Voxel/PlanetFarShell.cs) out where the real voxel chunks are meshed. Its 3.3-m grid
// turns the upright wall of a pit into a slope that would stand in front of the real wall.
// Only the far view's material has the keyword _PH_FAR_SHELL; for everything else this is empty.
#ifndef PLANET_HARVEST_FAR_CUT_INCLUDED
#define PLANET_HARVEST_FAR_CUT_INCLUDED

#if defined(_PH_FAR_SHELL)
#define PH_FAR_SPHERES 8
// Global values: xyz = centre (planet-local), w = radius in metres.
float4 _PHFarNear[PH_FAR_SPHERES];
float _PHFarNearCount;

void PlanetFarCut(float3 p)
{
    int count = min((int)_PHFarNearCount, PH_FAR_SPHERES);
    UNITY_LOOP
    for (int k = 0; k < count; k++)
    {
        float3 offset = p - _PHFarNear[k].xyz;
        clip(dot(offset, offset) - _PHFarNear[k].w * _PHFarNear[k].w);
    }
}
#else
void PlanetFarCut(float3 p) { }
#endif

#endif
