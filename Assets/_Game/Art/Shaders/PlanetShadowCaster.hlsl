// Planet Harvest · minimal URP shadow caster shared by the stylised shaders.
// Include after the pass' UnityPerMaterial CBUFFER so the SRP batcher layout stays identical across passes.
#ifndef PLANET_HARVEST_SHADOW_CASTER_INCLUDED
#define PLANET_HARVEST_SHADOW_CASTER_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct ShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

float4 PlanetShadowVert(ShadowAttributes v) : SV_POSITION
{
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirection = normalize(_LightPosition - positionWS);
#else
    float3 lightDirection = _LightDirection;
#endif
    float4 clip = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
#if UNITY_REVERSED_Z
    clip.z = min(clip.z, UNITY_NEAR_CLIP_VALUE);
#else
    clip.z = max(clip.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return clip;
}

half4 PlanetShadowFrag() : SV_Target { return 0; }

#endif
