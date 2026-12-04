Shader "Planet Harvest/Earth Terrain"
{
    // Palette and rules: Docs/Art/ART_BIBLE.md. Vertex colour: r = turf, g = sqrt(burial depth / 220 m), b = surface biome / 16.
    // Strata (Planets/Strata.cs, absolute bounds of worlds from r 120 m): topsoil to 4 m, sediment to 13 m, basalt to 40 m,
    // deep rock below. Each layer has its own colour and fracture pattern, so the player reads the hardness class off the wall.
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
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

            // Layer weights by burial depth in metres; the borders are the hardness borders of Planets/Strata.cs.
            half InSediment(float depth) { return smoothstep(3.7, 4.3, depth) * (1 - smoothstep(12.7, 13.3, depth)); }
            half InBasalt(float depth) { return smoothstep(12.7, 13.3, depth) * (1 - smoothstep(39.6, 40.4, depth)); }
            half InDeep(float depth) { return smoothstep(39.6, 40.4, depth); }

            // Warm surface strata into cool deep rock (reference "Bergbau"): sRGB stops by burial depth in metres. Each
            // stratum keeps its own hue and the change at a border is crisp: ochre topsoil (H1), beige sediment (H2),
            // slate basalt (H3), petrol deep rock (H4).
            half3 DepthRamp(float depth)
            {
                half3 c = lerp(half3(0.86, 0.50, 0.25), half3(0.80, 0.42, 0.21), smoothstep(0, 3.5, depth));
                half3 sediment = lerp(half3(0.82, 0.68, 0.46), half3(0.72, 0.58, 0.41), smoothstep(4, 13, depth));
                half3 basalt = lerp(half3(0.47, 0.44, 0.52), half3(0.36, 0.38, 0.46), smoothstep(13, 40, depth));
                half3 deep = lerp(half3(0.25, 0.45, 0.52), half3(0.14, 0.32, 0.38), smoothstep(40, 110, depth));
                c = lerp(c, sediment, smoothstep(3.7, 4.3, depth));
                c = lerp(c, basalt, smoothstep(12.7, 13.3, depth));
                c = lerp(c, deep, smoothstep(39.6, 40.4, depth));
                return SRGBToLinear(c);
            }

            // Fracture pattern of the stratum as a brightness factor: sediment splits into fine beds, basalt into columns
            // (joints that run radially, so they stand upright in a wall), deep rock shows small glinting facets.
            half Fracture(float3 p, float radius, float depth, float patch)
            {
                float bed = frac(radius / 0.38 + patch * 0.6);
                half beds = 1 - 0.13 * (1 - smoothstep(0.0, 0.16, bed));
                float3 dir = p / max(radius, 1e-3);
                float cell = Noise(dir * 260) * 5 + Noise(dir * 610) * 1.5;
                float joint = abs(frac(cell) - 0.5);
                half columns = 1 - 0.22 * (1 - smoothstep(0.0, 0.06, joint));
                float3 facet = floor(p * 2.2);
                half glint = 0.9 + 0.26 * step(0.8, Hash(facet)) + 0.1 * Hash(facet + 7.3);
                half f = lerp(1, beds, InSediment(depth));
                f = lerp(f, columns, InBasalt(depth));
                return lerp(f, glint, InDeep(depth));
            }

            // Layer bands about 1.4 m high: lit top lip, darker underside, so terraces read as layered rock.
            half Bands(float radius, float patch, float scale)
            {
                float band = frac(radius / scale + patch * 0.3);
                return 1 + 0.16 * smoothstep(0.86, 0.95, band) - 0.13 * (1 - smoothstep(0.0, 0.22, band));
            }

            // Build grid of the build mode (Planets/Placement/GridOverlay.cs). Global values, not material properties:
            // xyz = site origin / tangent / bitangent / up / focus point (world); origin.w = cell size, tangent.w = site
            // radius, focus.w = sight radius. Strength 0 (default) skips the grid entirely.
            float4 _PHGridOrigin, _PHGridTangent, _PHGridBitangent, _PHGridUp, _PHGridFocus;
            float _PHGridStrength;

            half3 BuildGrid(half3 lit, float3 positionWS, half3 normalWS)
            {
                // Cell coordinates: orthographic projection onto the tangent plane of the site origin, so the cell under
                // a point does not depend on its height (pit floor and rim share one grid).
                float3 offset = positionWS - _PHGridOrigin.xyz;
                float2 plane = float2(dot(offset, _PHGridBitangent.xyz), dot(offset, _PHGridTangent.xyz));
                float2 cells = plane / max(_PHGridOrigin.w, 0.01);
                // Thin lines of about one pixel at every distance: distance to the nearest line measured in pixels.
                float2 perPixel = max(fwidth(cells), 1e-5);
                float2 toLine = abs(frac(cells + 0.5) - 0.5) / perPixel;
                float gridLine = 1 - saturate(min(toLine.x, toLine.y) - 0.25);
                // Cells smaller than a few pixels fade out instead of shimmering.
                gridLine *= 1 - smoothstep(0.15, 0.35, max(perPixel.x, perPixel.y));
                // Only inside the site; its rim is a somewhat stronger line.
                float fromCentre = length(plane);
                float rimPerPixel = max(fwidth(fromCentre), 1e-5);
                float inside = 1 - saturate((fromCentre - _PHGridTangent.w) / rimPerPixel);
                float rim = 1 - saturate(abs(fromCentre - _PHGridTangent.w) / rimPerPixel - 0.75);
                // Soft fade towards the sight radius around the focus point.
                float sight = max(_PHGridFocus.w, 0.01);
                float fade = 1 - smoothstep(sight * 0.7, sight, distance(positionWS, _PHGridFocus.xyz));
                // Greyed out where the surface tilts more than about 30 degrees from the site's up (cos 30 = 0.866).
                float steep = 1 - smoothstep(0.83, 0.89, dot((float3)normalWS, _PHGridUp.xyz));
                float alpha = max(gridLine * inside * lerp(0.55, 0.3, steep), rim * 0.9) * fade * saturate(_PHGridStrength);
                half3 tint = SRGBToLinear(lerp(half3(0.45, 1.0, 0.85), half3(0.55, 0.56, 0.6), (half)steep));
                return lerp(lit, tint, (half)alpha);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.p;
                float radius = length(p);
                float patch = Noise(p * 0.18) * 0.65 + Noise(p * 0.55) * 0.35;
                float fine = Noise(p * 3.7);
                float depth = i.tint.y * i.tint.y * 220;
                int biome = (int)round(i.tint.z * 16);
                half3 color;
                if (_Layer < 0.5)
                {
                    // Exposed soil: warm strata like a freshly cut terrace wall; beaches and the harbour shore are sand.
                    color = DepthRamp(depth) * (0.92 + 0.12 * patch) * Bands(radius, patch, 1.15) * Fracture(p, radius, depth, patch);
                    if (biome == 4 && depth < 2.5)
                        color = SRGBToLinear(lerp(half3(0.93, 0.80, 0.56), half3(0.98, 0.88, 0.66), patch)) * (0.95 + 0.08 * fine);
                    // Turf per surface biome (EarthPlanetField.SurfaceBiome): yellow-green meadow, alien biomes tinted.
                    half3 grassLow = half3(0.40, 0.60, 0.17), grassHigh = half3(0.66, 0.80, 0.25);
                    if (biome == 1) { grassLow = half3(0.38, 0.62, 0.22); grassHigh = half3(0.62, 0.80, 0.30); }
                    else if (biome == 2) { grassLow = half3(0.28, 0.60, 0.38); grassHigh = half3(0.50, 0.80, 0.46); }
                    else if (biome == 5) { grassLow = half3(0.60, 0.50, 0.82); grassHigh = half3(0.86, 0.70, 0.96); }
                    else if (biome == 6) { grassLow = half3(0.06, 0.38, 0.42); grassHigh = half3(0.18, 0.66, 0.62); }
                    else if (biome == 7) { grassLow = half3(0.48, 0.16, 0.44); grassHigh = half3(0.76, 0.32, 0.62); }
                    else if (biome == 8) { grassLow = half3(0.44, 0.62, 0.18); grassHigh = half3(0.66, 0.80, 0.27); }
                    half3 grass = SRGBToLinear(lerp(grassLow, grassHigh, smoothstep(0.3, 0.75, patch)));
                    grass *= 0.94 + 0.1 * fine;
                    // Ragged turf lip over a band of dark red earth where the grass ends at a cut or slope.
                    half turf = saturate(i.tint.x);
                    half lip = smoothstep(0.42, 0.62, turf + (Noise(p * 1.9) - 0.5) * 0.45);
                    half earth = smoothstep(0.02, 0.25, turf) * (1 - lip);
                    color = lerp(color, SRGBToLinear(half3(0.62, 0.29, 0.17)) * (0.9 + 0.15 * fine), earth);
                    color = lerp(color, grass, lip);
                }
                else if (_Layer < 1.5)
                {
                    // Layered rock: the depth ramp, cooler and greyer than soil, banded with warm sandstone seams.
                    color = lerp(DepthRamp(depth), _Ground.rgb, 0.35) * (0.9 + 0.16 * patch) * Bands(radius, patch, 1.4)
                        * Fracture(p, radius, depth, patch);
                    float seam = frac(radius * 0.55 + 0.25 * patch);
                    color = lerp(color, SRGBToLinear(half3(0.86, 0.62, 0.42)), step(0.94, seam) * 0.5);
                    color *= 0.94 + 0.1 * fine;
                }
                else
                {
                    // Ore: host rock speckled with bright, readable mineral facets.
                    float vein = Noise(p * 1.7 + 3.1);
                    color = lerp(lerp(DepthRamp(depth), _Ground.rgb, 0.6), _Mark.rgb, smoothstep(0.42, 0.5, vein));
                }
                half3 normalWS = normalize(i.normalWS);
                half3 lit = PlanetToonLightFull(PlanetMatte(color), i.positionWS, normalWS, i.clip);
                // Ore facets glow a little so they read in dark tunnels (art bible: emission only on crystals and devices).
                if (_Layer > 1.5) lit += _Mark.rgb * 0.28 * smoothstep(0.5, 0.7, Noise(p * 1.7 + 3.1));
                // Planet heart (pattern alpha below 1): a slowly pulsing self-lit surface that bloom picks up.
                if (_Mark.a < 0.99)
                    lit += _Mark.rgb * (1 - _Mark.a) * 3 * (0.65 + 0.35 * sin(_Time.y * 1.7 + Noise(p * 0.35) * 6.2832));
                // Glow marsh: faint bioluminescent speckles in the turf.
                if (_Layer < 0.5 && biome == 6)
                    lit += SRGBToLinear(half3(0.25, 0.95, 0.85)) * 0.35 * saturate(i.tint.x) * smoothstep(0.78, 0.86, Noise(p * 2.3));
                lit = PlanetRim(lit, normalWS, i.positionWS, 0.08);
                // Build grid (build mode only). The strength is a global uniform, so the branch is uniform (derivatives
                // inside stay valid) and at strength 0 the image is exactly as before.
                UNITY_BRANCH
                if (_PHGridStrength > 0) lit = BuildGrid(lit, i.positionWS, normalWS);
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
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex PlanetDepthVert
            #pragma fragment PlanetDepthFrag
            #include "Assets/_Game/Art/Shaders/PlanetDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex PlanetDepthVert
            #pragma fragment PlanetDepthNormalsFrag
            #include "Assets/_Game/Art/Shaders/PlanetDepth.hlsl"
            ENDHLSL
        }
    }
}
