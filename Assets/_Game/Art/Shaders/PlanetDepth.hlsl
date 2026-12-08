// Planet Harvest · DepthOnly and DepthNormals passes shared by the stylised opaque shaders, so that the camera depth
// texture (water depth, caustics) and the SSAO normals contain terrain, models and grass.
// Include after the pass' UnityPerMaterial CBUFFER so the SRP batcher layout stays identical across passes.
#ifndef PLANET_HARVEST_DEPTH_INCLUDED
#define PLANET_HARVEST_DEPTH_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Assets/_Game/Art/Shaders/PlanetFarCut.hlsl"

struct PlanetDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct PlanetDepthVaryings
{
    float4 positionCS : SV_POSITION;
    half3 normalWS : TEXCOORD0;
#if defined(_PH_FAR_SHELL)
    float3 positionOS : TEXCOORD1;
#endif
};

PlanetDepthVaryings PlanetDepthVert(PlanetDepthAttributes v)
{
    UNITY_SETUP_INSTANCE_ID(v);
    PlanetDepthVaryings o;
    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
#if defined(_PH_FAR_SHELL)
    o.positionOS = v.positionOS.xyz;
#endif
    return o;
}

half PlanetDepthFrag(PlanetDepthVaryings i) : SV_Target
{
#if defined(_PH_FAR_SHELL)
    PlanetFarCut(i.positionOS);
#endif
    return i.positionCS.z;
}

half4 PlanetDepthNormalsFrag(PlanetDepthVaryings i) : SV_Target
{
#if defined(_PH_FAR_SHELL)
    PlanetFarCut(i.positionOS);
#endif
    return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
}

#endif
