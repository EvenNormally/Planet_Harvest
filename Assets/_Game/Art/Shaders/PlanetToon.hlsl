// Planet Harvest · shared stylised lighting (see Docs/Art/ART_BIBLE.md).
// Soft two-band toon ramp, received main-light shadows, cool violet shadow tint, sky ambient and fog.
#ifndef PLANET_HARVEST_TOON_INCLUDED
#define PLANET_HARVEST_TOON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Shadow side keeps colour: a cool violet tint instead of grey (art bible: "Schatten nie grau").
static const half3 PH_ShadowTint = half3(0.40, 0.38, 0.66); // linear

half3 PlanetToonLight(half3 albedo, float3 positionWS, half3 normalWS)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light sun = GetMainLight(shadowCoord);
    half ndl = dot(normalWS, sun.direction);
    // Wide soft terminator: readable form without hard cel lines.
    half lit = smoothstep(-0.05h, 0.35h, ndl);
    half shadow = lerp(1.0h, sun.shadowAttenuation, 0.85h);
    half band = lit * shadow;
    half3 shaded = albedo * PH_ShadowTint;
    half3 sunny = albedo * (0.86h + 0.22h * saturate(ndl)) * sun.color;
    half3 color = lerp(shaded, sunny, band);
    // Sky fill from the spherical-harmonics ambient keeps caves and shadows colourful.
    color += albedo * SampleSH(normalWS) * 0.35h;
    return color;
}

// Fresnel-ish rim towards the sky so silhouettes separate from the background.
half3 PlanetRim(half3 color, half3 normalWS, float3 positionWS, half strength)
{
    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(positionWS));
    half rim = pow(1.0h - saturate(dot(normalWS, viewDir)), 4.0h);
    return color + rim * strength * half3(0.52, 0.56, 1.0);
}

#endif
