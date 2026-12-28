Shader "Planet Harvest/Flora"
{
    // Instanced vegetation of the wild planet (Planets/Flora). Shape, wind and variation per instance: Flora.hlsl;
    // lighting and dot raster: PlanetToon.hlsl, surface classes like Field Finish. Instancing in every pass. No contour
    // passes: plants never get a line. The material asset Art/Materials/Flora.mat (referenced by the FloraCatalog) brings
    // the shader into the build. The kit's meshes are closed, so back faces are culled.
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow of the luminous parts", Range(0, 6)) = 1.6
        _Fade ("Fade out start/end (m), thinning (share)", Vector) = (142, 158, 0, 0)
        _Flex ("Push, wind, own shape", Vector) = (0, 1, 1, 0)
        _Lod ("Level grows start/end, shrinks start/end (m), 0 = whole", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Fade;
            float4 _Flex;
            float4 _Lod;
            half _Glow;
        CBUFFER_END
        #include "Assets/_Game/Art/Shaders/Flora.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

            struct Output
            {
                float4 pos : SV_POSITION;
                half4 color : TEXCOORD0;        // linear colour, occlusion
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half3 surface : TEXCOORD3;      // class + 1, bend weight, fog
                float3 positionOS : TEXCOORD4;
                half3 normalOS : TEXCOORD5;
                half4 own : TEXCOORD6;          // values of the instance, w = size
            };

            Output Vert(FloraInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                FloraVertex plant = FloraShape(v);
                o.positionWS = plant.positionWS;
                o.pos = TransformWorldToHClip(plant.positionWS);
                o.normalWS = plant.normalWS;
                o.color = half4(SRGBToLinear(v.color.rgb) * _Tint.rgb, v.color.a);
                o.surface = half3(v.surface.x, v.surface.y, ComputeFogFactor(o.pos.z));
                o.positionOS = plant.shapeOS;
                o.normalOS = plant.normalOS;
                o.own = half4(plant.own.xyz, plant.size);
                return o;
            }

            float BarkHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float BarkNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(BarkHash(i), BarkHash(i + float2(1, 0)), f.x), lerp(BarkHash(i + float2(0, 1)), BarkHash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Output i) : SV_Target
            {
                FloraEyeClip(i.positionWS, i.pos);
                half3 normalWS = normalize(i.normalWS);
                int cls = (int)round(i.surface.x);
                half3 albedo = i.color.rgb;
                // Own shade of every plant: brighter or deeper, warmer (yellow green) or cooler (blue green).
                half value = 1 + 0.13h * i.own.x, warm = i.own.y;
                half3 hue = 1 + half3(0.13, 0.01, -0.16) * warm;
                bool foliage = cls == 9;
                bool glow = cls == 7;
                if (!glow) albedo *= lerp(half3(1, 1, 1), hue, foliage ? 1.0h : 0.45h) * value;
                if (cls == 8)
                {
                    // Bark: long streaks along the trunk.
                    float round_ = atan2(i.positionOS.z, i.positionOS.x) * 4.0;
                    albedo *= 0.84h + 0.32h * (half)BarkNoise(float2(round_, i.positionOS.y * 0.9));
                }
                PlanetMaterial m = PlanetMatte(albedo);
                m.occlusion = lerp(1.0h, i.color.a, 0.85h);
                if (foliage) { m.specular = 0.08h; m.smoothness = 0.4h; }
                if (glow) { m.raster = 0; m.specular = 0.3h; m.smoothness = 0.6h; }
                float3 size = float3(i.own.w, i.own.w, i.own.w);
                // The raster sits on the plant, so wind does not let the dots slide over the leaves.
                half3 lit = PlanetToonLightAnchored(m, i.positionWS, normalWS, i.pos, PlanetDotAnchorObject(i.positionOS, i.normalOS, size));
                if (foliage)
                {
                    // Light shining through the leaves from behind, strongest at the thin tips.
                    Light sun = GetMainLight();
                    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                    lit += albedo * sun.color * (0.18h + 0.2h * i.surface.y) * saturate(dot(-viewDir, sun.direction)) * m.occlusion;
                }
                lit = PlanetRim(lit, normalWS, i.positionWS, 0.12h);
                if (glow) lit += i.color.rgb * _Glow;
                return half4(MixFog(lit, i.surface.z), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            float4 Vert(FloraInput v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                FloraVertex plant = FloraShape(v);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - plant.positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 clip = TransformWorldToHClip(ApplyShadowBias(plant.positionWS, plant.normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                clip.z = min(clip.z, UNITY_NEAR_CLIP_VALUE);
            #else
                clip.z = max(clip.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return clip;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Output { float4 pos : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Output Vert(FloraInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                FloraVertex plant = FloraShape(v);
                o.pos = TransformWorldToHClip(plant.positionWS);
                o.positionWS = plant.positionWS;
                return o;
            }
            half Frag(Output i) : SV_Target { FloraEyeClip(i.positionWS, i.pos); return i.pos.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Output { float4 pos : SV_POSITION; half3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Output Vert(FloraInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                FloraVertex plant = FloraShape(v);
                o.pos = TransformWorldToHClip(plant.positionWS);
                o.normalWS = plant.normalWS;
                o.positionWS = plant.positionWS;
                return o;
            }
            half4 Frag(Output i) : SV_Target { FloraEyeClip(i.positionWS, i.pos); return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
