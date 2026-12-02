// Planet Harvest · shared stylised lighting (see Docs/Art/ART_BIBLE.md, visual overhaul 2026-12).
// Soft toon ramp with a coloured shadow side, radial hemisphere ambient (sky above, warm bounce below along the
// planet radial, set by PlanetAtmosphere), screen-space ambient occlusion, stylised specular for metal, brass,
// glass and water, rim light and fog.
#ifndef PLANET_HARVEST_TOON_INCLUDED
#define PLANET_HARVEST_TOON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"

// Globals written by PlanetAtmosphere every frame (linear colours).
float4 _PH_PlanetCenter;     // xyz centre of the planet, w = 1 when the hemisphere ambient is active
half4 _PH_SkyAmbient;        // light from the sky half
half4 _PH_GroundAmbient;     // warm bounce from the ground half
half4 _PH_ShadowTint;        // albedo multiplier on the shadow side (never grey)

// Shadow side keeps colour: a cool violet-blue tint instead of grey (art bible: "Schatten nie grau").
half3 PlanetShadowTint()
{
    return _PH_ShadowTint.a > 0 ? _PH_ShadowTint.rgb : half3(0.40, 0.38, 0.66);
}

half3 PlanetUp(float3 positionWS)
{
    return SafeNormalize(positionWS - _PH_PlanetCenter.xyz);
}

// Sky above, ground bounce below along the planet radial; spherical harmonics where no planet is set (station).
half3 PlanetAmbient(half3 normalWS, float3 positionWS)
{
    half3 sh = SampleSH(normalWS);
    if (_PH_PlanetCenter.w < 0.5) return sh;
    half t = dot(normalWS, PlanetUp(positionWS)) * 0.5h + 0.5h;
    return lerp(_PH_GroundAmbient.rgb, _PH_SkyAmbient.rgb, t * t * (3 - 2 * t));
}

// Ambient occlusion from the SSAO pass (1 = open). x: indirect, y: direct.
half2 PlanetOcclusion(float4 positionCS)
{
#if defined(_SCREEN_SPACE_OCCLUSION)
    float2 uv = GetNormalizedScreenSpaceUV(positionCS);
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(uv);
    return half2(ao.indirectAmbientOcclusion, ao.directAmbientOcclusion);
#else
    return half2(1, 1);
#endif
}

struct PlanetMaterial
{
    half3 albedo;
    half occlusion;      // baked occlusion (vertex), 1 = open
    half specular;       // 0 matte .. 1 polished
    half smoothness;     // highlight tightness 0..1
    half metallic;       // tints the highlight and adds the environment gradient
};

PlanetMaterial PlanetMatte(half3 albedo)
{
    PlanetMaterial m;
    m.albedo = albedo; m.occlusion = 1; m.specular = 0; m.smoothness = 0.3h; m.metallic = 0;
    return m;
}

half3 PlanetToonLightFull(PlanetMaterial m, float3 positionWS, half3 normalWS, float4 positionCS)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light sun = GetMainLight(shadowCoord);
    half2 ssao = PlanetOcclusion(positionCS);
    half ndl = dot(normalWS, sun.direction);
    // Soft terminator: readable form without hard cel lines.
    half lit = smoothstep(-0.04h, 0.30h, ndl);
    half shadow = lerp(1.0h, sun.shadowAttenuation, 0.82h);
    half band = lit * shadow * lerp(1.0h, ssao.y, 0.6h);
    half3 albedo = m.albedo;
    half3 shaded = albedo * PlanetShadowTint();
    half3 sunny = albedo * (0.80h + 0.30h * saturate(ndl)) * sun.color;
    half3 color = lerp(shaded, sunny, band);
    half occlusion = m.occlusion * ssao.x;
    color *= lerp(0.55h, 1.0h, occlusion);
    color += albedo * PlanetAmbient(normalWS, positionWS) * 0.38h * occlusion;

    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(positionWS));
    if (m.specular > 0.001h)
    {
        half3 h = SafeNormalize(sun.direction + viewDir);
        half nh = saturate(dot(normalWS, h));
        half power = exp2(3 + m.smoothness * 8);
        half highlight = pow(nh, power) * (power + 2) / 8;
        // Stylised: soft-stepped highlight so metal reads as painted toy metal, not chrome.
        highlight = smoothstep(0.08h, 0.6h, highlight) * 1.6h + highlight * 0.15h;
        half3 tint = lerp(half3(1, 1, 1), albedo * 1.4h + 0.1h, m.metallic);
        color += tint * sun.color * highlight * m.specular * band;
        // Environment: reflected direction against the radial sky/ground gradient.
        half3 r = reflect(-viewDir, normalWS);
        half3 env = PlanetAmbient(r, positionWS) * 1.4h;
        half fres = pow(1 - saturate(dot(normalWS, viewDir)), 3);
        color += env * lerp(albedo, half3(1, 1, 1), 1 - m.metallic) * m.specular * (m.metallic * 0.45h + fres * 0.35h) * occlusion;
    }
    return color;
}

// Older entry point kept for every shader that only has a colour.
half3 PlanetToonLight(half3 albedo, float3 positionWS, half3 normalWS)
{
    float4 positionCS = TransformWorldToHClip(positionWS);
    positionCS.xy = (positionCS.xy / positionCS.w * float2(0.5, -0.5 * _ProjectionParams.x) + 0.5) * _ScreenParams.xy;
    return PlanetToonLightFull(PlanetMatte(albedo), positionWS, normalWS, positionCS);
}

// Fresnel-ish rim towards the sky so silhouettes separate from the background.
half3 PlanetRim(half3 color, half3 normalWS, float3 positionWS, half strength)
{
    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(positionWS));
    half rim = pow(1.0h - saturate(dot(normalWS, viewDir)), 4.0h);
    half3 sky = _PH_PlanetCenter.w > 0.5 ? _PH_SkyAmbient.rgb * 1.3h : half3(0.52, 0.56, 1.0);
    return color + rim * strength * sky;
}

#endif
