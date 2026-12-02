Shader "Planet Harvest/Lake Water"
{
    // Coast and lake water (visual overhaul 2026-12, reference "Hafenstadt"): drawn after the opaque pass from the
    // camera's opaque and depth textures. Submerged stairs and stones stay visible: the water depth along the view ray
    // turns clear turquoise into saturated blue (absorption), bright caustics lie on the ground, narrow foam lines follow
    // edges just under the surface and small waves break the sun into single glints. The planet radial is "up"
    // (_PH_PlanetCenter); waves only bend normals, the water mesh and swimming stay as they are.
    Properties
    {
        _Shallow ("Shallow colour (sRGB)", Color) = (0.30, 0.90, 0.84, 1)
        _Deep ("Deep colour (sRGB)", Color) = (0.04, 0.30, 0.86, 1)
        _Clarity ("Visibility (1/m)", Float) = 0.28
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Cull Off ZWrite Off Blend Off
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
                float _Clarity;
            CBUFFER_END
            float4 _PH_PlanetCenter;
            half4 _PH_SkyAmbient;

            struct Input { float4 p : POSITION; float3 n : NORMAL; };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screen : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Output Vert(Input v)
            {
                Output o;
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.screen = ComputeScreenPos(o.pos);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Voronoi edge distance: thin bright cell borders like caustic light lines.
            float Caustic(float2 p, float t)
            {
                float2 cell = floor(p), f = frac(p);
                float f1 = 8, f2 = 8;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = Hash2(cell + g);
                    o = 0.5 + 0.42 * sin(t + 6.2831 * o);
                    float d = length(g + o - f);
                    if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) f2 = d;
                }
                return 1 - smoothstep(0.0, 0.16, f2 - f1);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float a = Hash2(i).x, b = Hash2(i + float2(1, 0)).x, c = Hash2(i + float2(0, 1)).x, d = Hash2(i + 1).x;
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Height of the small stylised waves at tangent coordinates (metres).
            float Wave(float2 q, float t)
            {
                float w = sin(dot(q, float2(0.62, 0.78)) * 1.9 + t * 1.3) * 0.5
                        + sin(dot(q, float2(-0.81, 0.58)) * 2.7 + t * 1.7) * 0.32
                        + sin(dot(q, float2(0.27, -0.96)) * 4.3 + t * 2.3) * 0.18;
                return w + (Noise(q * 1.3 + t * 0.35) - 0.5) * 0.9;
            }

            half4 Frag(Output i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 up = _PH_PlanetCenter.w > 0.5 ? normalize(i.positionWS - _PH_PlanetCenter.xyz) : float3(0, 1, 0);
                float3 tangent = normalize(cross(up, abs(up.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float3 bitangent = cross(up, tangent);
                float2 q = float2(dot(i.positionWS, tangent), dot(i.positionWS, bitangent));
                float t = _Time.y;
                float3 toCamera = _WorldSpaceCameraPos - i.positionWS;
                float distance = length(toCamera);
                float3 viewDir = toCamera / distance;

                // Wave normal from the height field; flatter with distance so far water reads calm.
                float e = 0.08;
                float h0 = Wave(q, t);
                float2 slope = float2(Wave(q + float2(e, 0), t) - h0, Wave(q + float2(0, e), t) - h0) / e;
                float calm = saturate(1 - distance / 220);
                slope *= 0.15 * (0.35 + 0.65 * calm);
                float3 normal = normalize(up - tangent * slope.x - bitangent * slope.y);

                float2 uv = i.screen.xy / i.screen.w;
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float surfaceEye = dot(-toCamera, forward);

                // Refraction: offset by the wave normal, damped near the edge so shore lines do not smear.
                float rawDepth = SampleSceneDepth(uv);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float rayDepth = max(0, sceneEye - surfaceEye) * distance / max(surfaceEye, 1e-3);
                float2 offset = slope * 0.35 * saturate(rayDepth * 0.5);
                float2 refracted = uv + offset;
                float refractedEye = LinearEyeDepth(SampleSceneDepth(refracted), _ZBufferParams);
                if (refractedEye < surfaceEye) { refracted = uv; refractedEye = sceneEye; }
                float along = max(0, refractedEye - surfaceEye) * distance / max(surfaceEye, 1e-3);
                float3 floorWS = _WorldSpaceCameraPos - toCamera / max(surfaceEye, 1e-3) * refractedEye;
                float vertical = max(0, dot(i.positionWS - floorWS, up));
                half3 scene = SampleSceneColor(refracted);

                half3 shallow = SRGBToLinear(_Shallow.rgb), deep = SRGBToLinear(_Deep.rgb);
                if (!front)
                {
                    // Seen from below while diving: the surface is a bright, tinted window.
                    half3 under = lerp(scene, shallow * 0.8, 0.45);
                    return half4(MixFog(under, i.fog), 1);
                }

                // Caustics on the ground, strongest in shallow water.
                float2 qFloor = float2(dot(floorWS, tangent), dot(floorWS, bitangent));
                float caustic = Caustic(qFloor * 0.55 + float2(t * 0.05, 0), t * 0.9) * 0.6
                              + Caustic(qFloor * 0.85 - float2(0, t * 0.04), t * 1.1 + 2) * 0.4;
                float causticFade = smoothstep(0.05, 0.4, vertical) * (1 - smoothstep(1.5, 5.0, vertical));
                Light sun = GetMainLight(TransformWorldToShadowCoord(floorWS));
                scene += scene * caustic * causticFade * 1.5 * sun.shadowAttenuation;

                // Absorption along the view ray: clear turquoise over steps, saturated blue in the depth.
                float3 transmittance = exp(-along * float3(0.42, 0.14, 0.10));
                float haze = 1 - exp(-along * _Clarity);
                half3 inscatter = lerp(shallow, deep, smoothstep(1.0, 9.0, vertical + along * 0.25));
                Light surfaceSun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half sunLit = lerp(0.65h, 1.0h, surfaceSun.shadowAttenuation);
                inscatter *= sunLit * (0.75h + 0.35h * saturate(dot(up, surfaceSun.direction)));
                half3 color = scene * transmittance * (1 - haze) + inscatter * haze;

                // Sky reflection (Fresnel) and the sun as single glints on wave crests.
                float ndv = saturate(dot(normal, viewDir));
                float fresnel = 0.02 + 0.98 * pow(1 - ndv, 5);
                half3 sky = (_PH_PlanetCenter.w > 0.5 ? _PH_SkyAmbient.rgb : half3(0.5, 0.55, 0.95)) * 1.15h;
                color = lerp(color, sky, fresnel * 0.35);
                float3 halfVector = normalize(surfaceSun.direction + viewDir);
                float nh = saturate(dot(normal, halfVector));
                float glint = smoothstep(0.9935 - 0.004 * (1 - calm), 0.9975, nh) * step(0.55, Noise(q * 3.1 + t * 0.6));
                color += surfaceSun.color * (glint * 3.5 + pow(nh, 220) * 0.6) * surfaceSun.shadowAttenuation;

                // Cartoon wave crests: short bright dashes on the open water, and sparkles independent of the sun.
                float crest = smoothstep(0.55, 0.72, h0 * 0.45 + 0.5) * smoothstep(1.5, 4.0, vertical);
                color = lerp(color, color * 1.25 + half3(0.10, 0.16, 0.22), crest * 0.45 * (0.4 + 0.6 * calm));
                float sparkle = step(0.985, Noise(q * 5.3 + float2(t * 0.8, -t * 0.5))) * step(0.5, Noise(q * 0.7 - t * 0.2));
                color += half3(0.9, 0.95, 1.0) * sparkle * 1.2 * smoothstep(2.0, 6.0, vertical) * surfaceSun.shadowAttenuation;

                // Foam lines where the ground comes within a hand's breadth of the surface (stair edges, shore).
                float foamBand = 1 - smoothstep(0.04, 0.22 + 0.06 * Noise(q * 2.3 + t * 0.4), vertical);
                float foamBreak = step(0.38, Noise(q * 4.7 - t * 0.5) * 0.7 + Noise(q * 11.0 + t) * 0.3);
                float foam = foamBand * foamBreak * saturate(along * 6);
                color = lerp(color, half3(0.95, 0.98, 1.0) * sunLit, foam * 0.85);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
