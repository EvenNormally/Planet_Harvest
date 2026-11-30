Shader "Planet Harvest/Earth Terrain"
{
    // Palette and rules: Docs/Art/ART_BIBLE.md. Vertex colour: r = turf, g = burial depth (0..8 m), b = surface biome / 16.
    Properties
    {
        _Layer ("Layer (soil, stone, ore)", Float) = 0
        _Ground ("Base", Color) = (0.54, 0.30, 0.17, 1)
        _Mark ("Pattern", Color) = (0.72, 0.45, 0.24, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Ground, _Mark;
            float _Layer;
        CBUFFER_END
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
            #pragma multi_compile_fog
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

            struct Attributes { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 p : TEXCOORD0;      // planet-local position: patterns continue across chunks
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half3 tint : TEXCOORD3;    // turf, burial, biome
                half fog : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.clip = TransformWorldToHClip(o.positionWS);
                o.p = v.p.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.n);
                o.tint = v.color.rgb;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            // Cheap value noise in planet space; enough for patchy grass and mottled rock.
            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float Noise(float3 p)
            {
                float3 i = floor(p); float3 f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.p;
                float radius = length(p);
                float patch = Noise(p * 0.18) * 0.65 + Noise(p * 0.55) * 0.35;
                half3 color;
                if (_Layer < 0.5)
                {
                    // Exposed soil: warm terracotta in concentric strata like a freshly cut crater.
                    float stratum = frac(radius * 0.85 + patch * 0.35);
                    color = lerp(_Ground.rgb, _Mark.rgb, smoothstep(0.45, 0.55, stratum));
                    // Turf per surface biome (EarthPlanetField.SurfaceBiome): alien biomes wear alien colours.
                    int biome = (int)round(i.tint.z * 16);
                    half3 grassLow = SRGBToLinear(half3(0.33, 0.63, 0.20));
                    half3 grassHigh = SRGBToLinear(half3(0.49, 0.77, 0.27));
                    if (biome == 2) { grassLow = SRGBToLinear(half3(0.20, 0.52, 0.42)); grassHigh = SRGBToLinear(half3(0.34, 0.70, 0.52)); }
                    else if (biome == 5) { grassLow = SRGBToLinear(half3(0.60, 0.50, 0.82)); grassHigh = SRGBToLinear(half3(0.86, 0.70, 0.96)); }
                    else if (biome == 6) { grassLow = SRGBToLinear(half3(0.06, 0.38, 0.42)); grassHigh = SRGBToLinear(half3(0.18, 0.66, 0.62)); }
                    else if (biome == 7) { grassLow = SRGBToLinear(half3(0.48, 0.16, 0.44)); grassHigh = SRGBToLinear(half3(0.76, 0.32, 0.62)); }
                    else if (biome == 8) { grassLow = SRGBToLinear(half3(0.80, 0.50, 0.16)); grassHigh = SRGBToLinear(half3(0.96, 0.72, 0.30)); }
                    half3 grass = lerp(grassLow, grassHigh, smoothstep(0.35, 0.7, patch));
                    color = lerp(color, grass, saturate(i.tint.x));
                }
                else if (_Layer < 1.5)
                {
                    // Layered rock: soft violet-grey bands with occasional warm sandstone seams.
                    float stratum = frac(radius * 0.55 + 0.25 * patch);
                    color = lerp(_Ground.rgb, _Mark.rgb, smoothstep(0.55, 0.62, stratum));
                    color = lerp(color, SRGBToLinear(half3(0.80, 0.58, 0.42)), step(0.93, stratum) * 0.6);
                }
                else
                {
                    // Ore: host rock speckled with bright, readable mineral facets.
                    float vein = Noise(p * 1.7 + 3.1);
                    color = lerp(_Ground.rgb, _Mark.rgb, smoothstep(0.42, 0.5, vein));
                }
                // Deeper material cools towards violet instead of turning muddy.
                color = lerp(color, color * half3(0.55, 0.50, 0.78), saturate(i.tint.y));
                half3 normalWS = normalize(i.normalWS);
                half3 lit = PlanetToonLight(color, i.positionWS, normalWS);
                // Ore facets glow a little so they read in dark tunnels (art bible: emission only on crystals and devices).
                if (_Layer > 1.5) lit += _Mark.rgb * 0.22 * smoothstep(0.5, 0.7, Noise(p * 1.7 + 3.1));
                // Glow marsh: faint bioluminescent speckles in the turf.
                if (_Layer < 0.5 && (int)round(i.tint.z * 16) == 6)
                    lit += SRGBToLinear(half3(0.25, 0.95, 0.85)) * 0.35 * saturate(i.tint.x) * smoothstep(0.78, 0.86, Noise(p * 2.3));
                lit = PlanetRim(lit, normalWS, i.positionWS, 0.10);
                return half4(MixFog(lit, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex PlanetShadowVert
            #pragma fragment PlanetShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/_Game/Art/Shaders/PlanetShadowCaster.hlsl"
            ENDHLSL
        }
    }
}
