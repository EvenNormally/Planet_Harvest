Shader "Hidden/Planet Harvest/Underwater"
{
    // Full-screen pass while the lens is in the water (Art/UnderwaterFeature.cs). Everything seen through water loses
    // red first and sinks into the body's own colour with the distance the light travels under water: the view ray is
    // cut where it leaves through the surface sphere, so the world above stays clear inside Snell's window. Caustic
    // light lines lie on everything below the surface, light shafts stand in the water, the picture wobbles a little,
    // and a half-submerged lens shows the water line with its dark meniscus.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "Underwater"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_PH_WaterDetail); SAMPLER(sampler_PH_WaterDetail);
            float4 _PH_PlanetCenter;
            float4x4 _PH_WorldToPlanet;
            float _PH_WaterTime;
            // Linear colours of the body, absorption per metre, x = haze per metre, y = eye depth (m), z = blend,
            // w = radius of the surface over the eye (world units from the planet centre).
            half4 _PH_UnderShallow, _PH_UnderDeep;
            float4 _PH_UnderAbsorb, _PH_UnderParams, _PH_UnderAxisU, _PH_UnderAxisV;

            float DeviceDepth(float2 uv)
            {
            #if UNITY_REVERSED_Z
                return SampleSceneDepth(uv);
            #else
                return lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(uv));
            #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float t = _PH_WaterTime;
                float3 centre = _PH_PlanetCenter.xyz;
                float3 eye = _WorldSpaceCameraPos;
                float surface = _PH_UnderParams.w;
                half2 wobble = SAMPLE_TEXTURE2D(_PH_WaterDetail, sampler_PH_WaterDetail, uv * float2(1.7, 1.0) + t * float2(0.031, 0.047)).rg - 0.5;

                // The water line on the lens: is this pixel's point on the near plane below the surface?
            #if UNITY_REVERSED_Z
                float3 lens = ComputeWorldSpacePosition(uv, 1, UNITY_MATRIX_I_VP);
            #else
                float3 lens = ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
            #endif
                float side = surface - length(lens - centre) + wobble.x * 0.012;
                float under = smoothstep(-0.003, 0.003, side);
                half3 original = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv).rgb;
                if (under <= 0.001) return half4(original, 1);

                float2 bent = uv + wobble * 0.007 * under;
                half3 scene = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, bent).rgb;
                float device = DeviceDepth(bent);
                float3 world = ComputeWorldSpacePosition(bent, device, UNITY_MATRIX_I_VP);
                float3 ray = world - eye;
                float reach = length(ray);
                ray /= max(reach, 1e-4);

                // Where the ray leaves the water through the surface sphere (the eye is inside it).
                float3 fromCentre = eye - centre;
                float b = dot(fromCentre, ray);
                float c = dot(fromCentre, fromCentre) - surface * surface;
                float leave = -b + sqrt(max(0, b * b - c));
                bool wet = reach < leave;
                float path = min(reach, max(leave, 0));
                float3 up = normalize(fromCentre);
                float eyeDepth = max(0, _PH_UnderParams.y);
                float lookUp = dot(ray, up);

                // Caustics on everything that lies under water, fading with the depth below the surface.
                float3 hit = eye + ray * path;
                float below = surface - length(hit - centre);
                float3 hitPlanet = mul(_PH_WorldToPlanet, float4(hit, 1)).xyz;
                float2 q = float2(dot(hitPlanet, _PH_UnderAxisU.xyz), dot(hitPlanet, _PH_UnderAxisV.xyz)) + wobble * 0.5;
                half c1 = SAMPLE_TEXTURE2D(_PH_WaterDetail, sampler_PH_WaterDetail, q * 0.085 + t * float2(0.013, 0.008)).a;
                half c2 = SAMPLE_TEXTURE2D(_PH_WaterDetail, sampler_PH_WaterDetail, q * 0.123 - t * float2(0.010, -0.012) + 0.37).a;
                half caustic = min(c1, c2) * 2.2 + c1 * c2 * 0.6;
                float causticFade = (wet ? 1 : 0) * smoothstep(0.0, 0.3, below) * (1 - smoothstep(3.0, 11.0, below));
                scene += (scene + _PH_UnderShallow.rgb * 0.08) * caustic * causticFade * 2.4;

                // Absorption and the water's own light. Deeper eyes and downward rays see darker, bluer water.
                float3 transmittance = exp(-path * _PH_UnderAbsorb.rgb);
                float haze = 1 - exp(-path * _PH_UnderParams.x);
                float dive = eyeDepth + path * max(0, -lookUp) * 0.6;
                half3 water = lerp(_PH_UnderShallow.rgb, _PH_UnderDeep.rgb, saturate(dive / 14));
                water *= exp(-eyeDepth * 0.03) * (0.72 + 0.5 * saturate(lookUp * 0.5 + 0.5));

                // Light shafts: streaks fixed to the sun-lit surface, seen when looking up and across.
                float3 rayPlanet = mul((float3x3)_PH_WorldToPlanet, ray);
                float2 streak = float2(dot(rayPlanet, _PH_UnderAxisU.xyz), dot(rayPlanet, _PH_UnderAxisV.xyz)) / max(0.3, lookUp + 0.55);
                half s1 = SAMPLE_TEXTURE2D(_PH_WaterDetail, sampler_PH_WaterDetail, streak * 0.33 + t * 0.011).b;
                half s2 = SAMPLE_TEXTURE2D(_PH_WaterDetail, sampler_PH_WaterDetail, streak * 0.81 - t * 0.017).b;
                half shafts = smoothstep(0.24, 0.5, s1 * s2) * saturate(lookUp * 1.2 + 0.35) * exp(-eyeDepth * 0.1);

                half3 color = scene * transmittance * (1 - haze) + water * haze * (1 + shafts * 0.9);

                // Meniscus: a dark line with a bright rim where the surface cuts the lens.
                float edge = 1 - smoothstep(0.0, 0.009, abs(side));
                color = lerp(color, color * 0.5 + _PH_UnderShallow.rgb * 0.12, edge * 0.7);
                return half4(lerp(original, color, under), 1);
            }
            ENDHLSL
        }
    }
}
