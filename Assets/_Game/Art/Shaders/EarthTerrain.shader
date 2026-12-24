Shader "Planet Harvest/Earth Terrain"
{
    // Palette and rules: Docs/Art/ART_BIBLE.md. Vertex colour: r = turf, g = sqrt(burial depth / 220 m), b = surface biome / 16,
    // a = height over the original water line of a shore (Planets/ShoreMap.cs: -26 .. 6 m, 1 = no shore).
    // uv0 (Voxel/OreRim.cs): fraction = place in the face * 0.5 + 0.25, whole part = where the ore of the face ends
    // (x: every such edge and corner, y: those that end in stone). 0 on soil, stone and the far view.
    // Strata (Planets/Strata.cs, absolute bounds of worlds from r 120 m): topsoil to 4 m, sediment to 13 m, basalt to 40 m,
    // deep rock below. Each layer has its own colour and fracture pattern, so the player reads the hardness class off the wall.
    Properties
    {
        _Layer ("Layer (soil, stone, ore)", Float) = 0
        _Ground ("Base", Color) = (0.54, 0.30, 0.17, 1)
        _Mark ("Pattern", Color) = (0.72, 0.45, 0.24, 1)
        _Ore ("Ore habit (0 iron .. 7 heart)", Float) = 0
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
            float _Ore;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            // Back faces show as dark rock (BackFace): a gap between chunks that are being meshed again, or an eye inside
            // the rock, never shows the sky below the horizon. DepthOnly and DepthNormals draw both sides as well.
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            // Far view only. Not shader_feature: its material is made at runtime, a build would strip the variant.
            #pragma multi_compile_local_fragment _ _PH_FAR_SHELL
            #include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"
            #include "Assets/_Game/Art/Shaders/PlanetFarCut.hlsl"

            struct Attributes { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float2 rim : TEXCOORD0; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 p : TEXCOORD0;      // planet-local position: patterns continue across chunks
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tint : TEXCOORD3;    // turf, burial, biome, shore height
                half fog : TEXCOORD4;
                // Biome index, flat per triangle: blended between two vertices it would run through every biome in between.
                nointerpolation half biome : TEXCOORD5;
                float2 rim : TEXCOORD6;    // uv0 as it is: the masks are the same at all corners of a face
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.p.xyz);
                o.clip = TransformWorldToHClip(o.positionWS);
                o.p = v.p.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.n);
                o.tint = v.color;
                o.biome = round(v.color.b * 16);
                o.rim = v.rim;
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

            // Surface structure (Art/TerrainTextures.cs, set by Art/ShaderLook.cs): one tiling volume texture in planet
            // space, R = fine grain, G = clods, B = soft blotches, A = height. A volume needs one lookup per scale, has no
            // seams on curved ground and continues through the rock, so a fresh cut shows the same grain. Its mip levels
            // average the grain away with distance: wide areas stay calm. x = strength (0 while nothing is pushed: the
            // picture is exactly the flat one), y = relief, z = 1 / tile size in metres, w = tile size.
            TEXTURE3D(_PH_TerrainDetail); SAMPLER(sampler_PH_TerrainDetail);
            float4 _PH_Terrain;
            float4 _PH_TerrainDetail_TexelSize;   // x = 1 / edge, z = edge in texels

            // One lookup with the fraction inside a texel eased (smoothstep): plain trilinear filtering has a constant
            // slope per texel, which up close would light every texel of the relief as its own flat facet. The mip level
            // is taken from the true coordinates, so the easing never disturbs the fade with distance.
            half4 TerrainGrain(float3 uvw)
            {
                float edge = max(_PH_TerrainDetail_TexelSize.z, 1);
                float3 texels = uvw * edge;
                float3 dx = ddx(texels), dy = ddy(texels);
                float lod = max(0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-12)), 0);
                float3 at = texels + 0.5;
                float3 whole = floor(at), part = at - whole;
                part = part * part * (3 - 2 * part);
                return SAMPLE_TEXTURE3D_LOD(_PH_TerrainDetail, sampler_PH_TerrainDetail, (whole + part - 0.5) / edge, lod) - 0.5h;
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

            // ---- Ore (Voxel/VoxelPlanet.cs sets _Ore per material). Every ore grows its own way, so a wall reads by its
            // pattern as well as by its colour: 0 iron = rusty beds with nuggets, 1 copper = branching veins with a patina,
            // 2 quartz = upright crystal shards, 3 gold = nuggets and flecks, 4 titanium = angular plates, 5 alien alloy = a
            // lattice no rock grows, 6 core material = glowing cracks in a crust, 7 planet heart = molten blotches.
            // Three random numbers of a cell without a sine: the cells ask for it 27 times a pixel.
            float3 Hash3(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Cells in planet space: x = distance to the nearest seed, y = distance to the border of the cell (0 on the
            // border), z = a random number of the cell.
            float3 Cells(float3 p)
            {
                float3 base = floor(p), f = p - base;
                float nearest = 8, second = 8, id = 0;
                for (int z = -1; z <= 1; z++)
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float3 g = float3(x, y, z);
                    float3 h = Hash3(base + g);
                    float3 r = g + h - f;
                    float d = dot(r, r);
                    if (d < nearest) { second = nearest; nearest = d; id = h.z; }
                    else if (d < second) second = d;
                }
                nearest = sqrt(nearest);
                return float3(nearest, sqrt(second) - nearest, id);
            }

            // Layer bands about 1.4 m high: lit top lip, darker underside, so terraces read as layered rock.
            half Bands(float radius, float patch, float scale)
            {
                float band = frac(radius / scale + patch * 0.3);
                return 1 + 0.16 * smoothstep(0.86, 0.95, band) - 0.13 * (1 - smoothstep(0.0, 0.22, band));
            }

            // Facets inside a piece of mineral: flat faces, each with a brightness of its own, and a dark seam between
            // them. Asked only inside a piece and up close.
            half Facets(float3 q, half detail)
            {
                float3 c = Cells(q);
                return lerp(1.0, (0.62 + 0.46 * c.z) * (0.74 + 0.26 * smoothstep(0.02, 0.07, c.y)), detail);
            }

            // A piece cut out of a cell (y = distance to the cell's border): a dark line just inside its outline and a
            // light bevel behind it, as if chiselled.
            half Chisel(float y, half detail)
            {
                half cut = lerp(0.52, 1.0, smoothstep(0.09, 0.14, y)) + 0.18 * (smoothstep(0.13, 0.16, y) - smoothstep(0.19, 0.27, y));
                return lerp(1.0, cut, detail);
            }

            // x = share of mineral (0 host rock .. 1 mineral), y = brightness of the mineral (facets), z = glow.
            // crust = brightness of the host rock (the core material sits in a dark crust). An ore is never wallpaper: "rich"
            // gathers it into pockets a few metres wide with poorer rock between them, but never leaves a block bare: a
            // vein is only a few cells thick and may lie wholly between two pockets.
            // micro = the surface structure at a fine scale (TerrainGrain, values round 0: r grains of 2 to 6 cm, g lumps
            // of 10 cm with dark seams, b soft), detail = how much of the fine drawing shows (1 up close, 0 from the
            // middle distance on, where facets, bevels and striae are smaller than a pixel and the piece is one colour).
            // tinge: x = the mineral's colour stains the host rock, y = the host rock is bleached, z = the mineral is
            // white-hot.
            half3 OreHabit(float3 p, float radius, float patch, float3 turned, half4 micro, half detail, out half crust, out half3 tinge)
            {
                int habit = (int)round(_Ore);
                float amount = 0, shade = 1, glow = 0;
                float pocket = smoothstep(0.32, 0.62, Noise(p * 0.31 + 5.3) * 0.7 + patch * 0.3);
                float rich = max(pocket, 0.3);
                crust = 1;
                tinge = 0;
                // Real branches: flattened, every pixel would pay for all habits.
                UNITY_BRANCH
                if (habit == 0)
                {
                    // Iron: beds of rust that break off and start again, with angular nuggets between them.
                    float bed = frac(radius * 0.85 + patch * 1.6 + Noise(p * 0.5 + 1.7) * 0.9);
                    float gate = smoothstep(0.42, 0.52, Noise(p * 0.9 + 3.1) * 0.6 + rich * 0.4);
                    float band = smoothstep(0.50, 0.55, bed) * (1 - smoothstep(0.80, 0.85, bed)) * gate;
                    float3 c = Cells(p * 2.2);
                    float nugget = step(lerp(0.9, 0.55, rich), c.z) * smoothstep(0.05, 0.1, c.y);
                    amount = max(band, nugget);
                    // Fine laminae run through a bed and its rust is grainy; a nugget is chiselled and faceted.
                    float lamina = smoothstep(0.3, 0.7, frac(bed * 17.0 + micro.b * 1.5));
                    float bedShade = (0.74 + 0.3 * Noise(p * 5.0)) * (1 - detail * (0.3 * lamina - 0.5 * micro.r));
                    half cut = 1;
                    UNITY_BRANCH
                    if (nugget > 0 && detail > 0.01) cut = Facets(p * 7.0 + 3.7, detail) * Chisel(c.y, detail);
                    shade = lerp(bedShade, (0.9 + 0.35 * step(0.5, frac(c.z * 7.0))) * cut, nugget);
                    glow = nugget;
                    // Rust stains the rock beside a bed.
                    tinge.x = smoothstep(0.38, 0.50, bed) * (1 - smoothstep(0.85, 1.0, bed)) * gate;
                }
                else UNITY_BRANCH if (habit == 1)
                {
                    // Copper: one vein that swells and thins (a level line of noise), finer branches beside it, spots of
                    // patina and beads of native copper along it.
                    float a = Noise(p * 0.55 + 3.1) + 0.3 * Noise(p * 1.9 + 7.7);
                    float b = Noise(p * 1.3 + 11.3) + 0.3 * Noise(p * 3.1 + 1.9);
                    float offA = abs(a - 0.66), offB = abs(b - 0.7);
                    float width = lerp(0.006, 0.022, Noise(p * 1.1 + 4.2));
                    float main = 1 - smoothstep(width, width + 0.010, offA);
                    float vein = max(main, (1 - smoothstep(0.007, 0.015, offB)) * step(0.5, rich));
                    float bead = smoothstep(0.2, 0.26, micro.r) * (1 - smoothstep(0.03, 0.14, min(offA, offB * 1.6))) * detail;
                    // The patina is a crust with pores, not a flat spot.
                    float patina = (1 - smoothstep(0.03, 0.11, offA)) * step(0.52, Noise(p * 4.6 + 2.0));
                    patina *= 1 - 0.8 * detail * smoothstep(0.0, 0.2, -micro.g);
                    float metal = max(vein, bead);
                    amount = max(metal, patina * 0.5);
                    // The vein is knobbly metal: lumps with dark seams, darker towards its walls.
                    float walls = smoothstep(width * 0.25, width + 0.004, offA) * main;
                    float knobs = clamp(1 + detail * (2.2 * micro.g - 0.4 * walls), 0.45, 1.2);
                    shade = lerp(0.6, (0.92 + 0.25 * Noise(p * 7.0)) * knobs, metal);
                    // The glow follows the knobs, or it would wash them out again.
                    glow = metal * knobs * knobs;
                    tinge.x = (1 - smoothstep(0.02, 0.2, offA)) * 0.5;
                }
                else UNITY_BRANCH if (habit == 2)
                {
                    // Quartz: druses of shards that stand upright (cells stretched along the radius), bare rock between them.
                    // A point is dir * radius, so stretching needs a fixed part: across the wall the cells are about
                    // 0.3 m wide, along the radius about 1 m (260 = the scale Fracture uses for its columns).
                    float3 dir = p / max(radius, 1e-3);
                    float3 c = Cells(dir * (260.0 * 2.4 + radius * 1.0));
                    float shard = step(lerp(0.95, 0.35, rich), c.z) * smoothstep(0.03, 0.08, c.y);
                    amount = shard;
                    float facet = frac(c.z * 11.0);
                    // Striae run the length of a shard (they depend on the direction alone), its outline is cut dark
                    // and single points glitter.
                    float stria = smoothstep(0.35, 0.65, frac(dot(dir, float3(0.8, 0.55, 1.0)) * 5400.0 + facet * 3.0));
                    float glint = smoothstep(0.31, 0.36, micro.r) * detail;
                    shade = (0.6 + 0.62 * facet + 0.3 * smoothstep(0.22, 0.0, c.x)) * (1 - 0.26 * detail * stria) * Chisel(c.y * 1.4, detail) + glint;
                    glow = shard * (0.35 + step(0.55, facet) + glint);
                }
                else UNITY_BRANCH if (habit == 3)
                {
                    // Gold: angular nuggets, flecks round them in the rich rock and a hair-thin veinlet, bare rock elsewhere.
                    float3 big = Cells(p * 2.6);
                    // Flecks only in the rich rock: the second set of cells is not paid for in barren rock.
                    float3 tiny = float3(1, 0, 0);
                    UNITY_BRANCH
                    if (pocket > 0.03) tiny = Cells(p * 5.0 + 5.2);
                    float nugget = step(lerp(0.97, 0.66, rich), big.z) * smoothstep(0.05, 0.1, big.y);
                    float fleck = step(lerp(0.97, 0.8, pocket), tiny.z) * smoothstep(0.08, 0.14, tiny.y);
                    float off = abs(Noise(p * 0.9 + 8.4) + 0.25 * Noise(p * 2.7) - 0.62);
                    float reef = smoothstep(0.3, 0.6, pocket);
                    float thread = (1 - smoothstep(0.006, 0.014, off)) * reef;
                    amount = max(max(nugget, fleck), thread);
                    // A nugget is chiselled and faceted, with one point of pure shine near its heart.
                    half cut = 1;
                    UNITY_BRANCH
                    if (nugget > 0 && detail > 0.01) cut = Facets(p * 8.0 + 1.3, detail) * Chisel(big.y, detail);
                    float shine = smoothstep(0.16, 0.07, big.x) * nugget * detail;
                    shade = (0.8 + 0.42 * step(0.5, frac((nugget > fleck ? big.z : tiny.z) * 9.0)) * max(nugget, fleck) + 0.12 * thread)
                        * lerp(1.0, cut, nugget) + 0.5 * shine;
                    glow = amount + shine;
                    // The veinlet lies in a selvage of bleached quartz.
                    tinge.y = (1 - smoothstep(0.014, 0.07, off)) * reef;
                }
                else UNITY_BRANCH if (habit == 4)
                {
                    // Titanium: flat angular plates with a bright bevel, set apart by a gap of host rock.
                    float3 c = Cells(p * 1.5);
                    float plate = step(lerp(0.9, 0.38, rich), c.z) * smoothstep(0.03, 0.06, c.y);
                    amount = plate;
                    // Each plate is brushed its own way and broken once into two facets.
                    float3 way = normalize(frac(c.z * float3(13.0, 29.0, 47.0)) - 0.5 + 1e-3);
                    float brush = smoothstep(0.3, 0.7, frac(dot(p, way) * 24.0 + micro.b * 2.0));
                    float fold = step(0.5, frac(dot(p, way.zxy) * 1.3 + c.z * 5.0));
                    shade = (0.7 + 0.32 * frac(c.z * 5.0) + 0.32 * (1 - smoothstep(0.06, 0.12, c.y)))
                        * (1 - detail * (0.16 * brush + 0.2 * fold));
                    glow = plate * 0.45;
                }
                else UNITY_BRANCH if (habit == 5)
                {
                    // Alien alloy: a thin regular lattice with a few filled nodes, turned against the voxel grid so no cut
                    // face lies in it. No pockets: it was built, it did not grow.
                    float3 q = turned * 0.5;
                    float3 wall = 0.5 - abs(frac(q) - 0.5);
                    float nearestWall = min(wall.x, min(wall.y, wall.z));
                    float farthestWall = max(wall.x, max(wall.y, wall.z));
                    float bar = 1 - smoothstep(0.016, 0.03, nearestWall);
                    float node = step(0.82, Hash(floor(q) + 0.5)) * smoothstep(0.2, 0.23, nearestWall);
                    // Where two walls cross, a strut runs through the rock: a ring round it and a lit point in it. Between
                    // the bars a faint finer lattice.
                    float strut = sqrt(max(dot(wall, wall) - farthestWall * farthestWall, 0));
                    float ring = (1 - smoothstep(0.007, 0.014, abs(strut - 0.06))) * detail;
                    float lamp = (1 - smoothstep(0.012, 0.026, strut)) * detail;
                    float3 fineWall = 0.5 - abs(frac(q * 4.0) - 0.5);
                    float mesh = (1 - smoothstep(0.025, 0.06, min(fineWall.x, min(fineWall.y, fineWall.z)))) * detail;
                    amount = max(max(bar, node * 0.85), max(ring, mesh * 0.3));
                    shade = lerp(0.62 + 0.2 * Hash(floor(q * 4.0)), 1.1, max(bar, ring));
                    glow = bar + node * 0.3 + lamp * 1.2;
                }
                else UNITY_BRANCH if (habit == 6)
                {
                    // Core material: a dark crust broken into plates; the wide cracks glow, fine ones branch off beside them.
                    float3 wide = Cells(p * 0.7);
                    float3 thin = float3(1, 1, 0);
                    UNITY_BRANCH
                    if (wide.y < 0.3) thin = Cells(p * 2.3 + 9.1);
                    float crack = 1 - smoothstep(0.012, 0.05, wide.y);
                    float branch = (1 - smoothstep(0.006, 0.024, thin.y)) * (1 - smoothstep(0.08, 0.3, wide.y));
                    float heat = 1 - smoothstep(0.04, 0.26, wide.y);
                    // The middle of a wide crack is white-hot; the crust is scaled, darker in the seams between the scales.
                    float hot = (1 - smoothstep(0.0, 0.022, wide.y)) * detail;
                    amount = max(max(crack, branch * 0.8), heat * 0.22);
                    shade = 0.85 + 0.4 * crack;
                    glow = crack * 1.5 + branch * 0.6 + hot;
                    crust = (0.42 + 0.28 * wide.z) * (1 - 0.35 * detail * smoothstep(0.0, 0.25, -micro.g));
                    tinge.z = hot * 0.65;
                }
                else
                {
                    // Planet heart: molten blotches (its own glow comes from the pattern alpha).
                    float vein = Noise(p * 1.7 + 3.1);
                    amount = smoothstep(0.42, 0.5, vein);
                    glow = smoothstep(0.5, 0.7, vein);
                }
                return half3(amount, shade, glow);
            }

            // Where the ore of a face ends (Voxel/OreRim.cs): 0 on every edge and corner the ore ends at, 1 from about
            // 10 to 25 cm inside the block. The ore block alone carries the change: on the edge it is the neighbour's
            // rock whatever the noise says, so no ore ever shows on a block that is none, and no straight seam either.
            // rim = uv0 (fraction: place in the face, whole part: masks), ragged = -1 .. 1 frays the line,
            // stone = share of stone in the rock the ore ends in (the rest is the bare rock of the stratum).
            float4 RimBits(float mask, float4 scale) { return step(0.25, frac(floor(mask * scale) * 0.5)); }
            float Least(float4 v) { return min(min(v.x, v.y), min(v.z, v.w)); }
            float Most(float4 v) { return max(max(v.x, v.y), max(v.z, v.w)); }

            half OreCore(float2 rim, half ragged, out half stone)
            {
                // Depth in metres (a face is one cell) over which an edge is felt. Two edges that meet round the corner
                // between them with it, so a single ore cell is a rounded patch, not a square with a frame.
                const float reach = 0.35;
                float2 mask = floor(rim);
                float2 f = saturate((rim - mask - 0.25) * 2);
                float4 edge = float4(f.x, 1 - f.x, f.y, 1 - f.y);
                float4 corner = float4(length(edge.xz), length(edge.yz), length(edge.yw), length(edge.xw));
                const float4 edgeScale = float4(1, 0.5, 0.25, 0.125), cornerScale = float4(0.0625, 0.03125, 0.015625, 0.0078125);
                float4 edgeAll = RimBits(mask.x, edgeScale), cornerAll = RimBits(mask.x, cornerScale);
                float4 edgeStone = RimBits(mask.y, edgeScale), cornerStone = RimBits(mask.y, cornerScale);
                float4 inEdge = saturate(reach - edge) * edgeAll, inCorner = saturate(reach - corner) * cornerAll;
                float inside = reach - max(length(float2(max(inEdge.x, inEdge.y), max(inEdge.z, inEdge.w))), Most(inCorner));
                // Which rock: that of the nearer neighbour (4 = none of that kind).
                float toStone = min(Least(lerp(4, edge, edgeStone)), Least(lerp(4, corner, cornerStone)));
                float toSoil = min(Least(lerp(4, edge, edgeAll - edgeStone)), Least(lerp(4, corner, cornerAll - cornerStone)));
                stone = saturate((toSoil - toStone) * 5 + 0.5);
                return smoothstep(0.12, 0.18, inside + 0.12 * clamp(ragged, -1, 1));
            }

            // Bare rock of the soil layer (layer 0 without turf and shore) and of the stone layer (layer 1 without shore).
            // Functions of their own, so an ore face that ends in its neighbour draws exactly the neighbour's rock.
            half3 SoilRock(half3 ramp, half fracture, float radius, float patch, half rockTone)
            {
                return ramp * (0.92 + 0.12 * patch) * Bands(radius, patch, 1.15) * fracture * rockTone;
            }

            half4 _PHStoneGround;   // the stone material's base colour (Voxel/VoxelPlanet.cs), for ore faces

            half3 StoneRock(half3 ramp, half fracture, float radius, float patch, float fine, half rockTone, half3 ground)
            {
                // Layered rock: the depth ramp, cooler and greyer than soil, banded with warm sandstone seams.
                half3 color = lerp(ramp, ground, 0.35) * (0.9 + 0.16 * patch) * Bands(radius, patch, 1.4) * fracture;
                float seam = frac(radius * 0.55 + 0.25 * patch);
                color = lerp(color, SRGBToLinear(half3(0.86, 0.62, 0.42)), step(0.94, seam) * 0.5);
                return color * (0.94 + 0.1 * fine) * rockTone;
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

            // Robot zones of the build mode (Planets/Placement/GridOverlay.ShowZones, Machines/ZoneGrid.cs). Planet-local, so
            // the display is radial like the zones: pit walls show the column borders as vertical lines. Entry 0 is the own
            // zone, the others are zones of active robots. Edges: tan of the tile's borders (u0, u1, v0, v1). Every border is
            // a plane through the planet's centre, so distances need no trigonometry and have no seam at cube edges.
            // Info: x = face axis (0 x, 1 y, 2 z), y = sign of the face normal, z = strength.
            // Grid: x = fields per face edge, y = tiles per face edge, z = entries (0 = nothing shown), w = own zone valid.
            // Focus: xyz = focus point, w = sight radius of the grid lines.
            #define PH_ZONE_ENTRIES 17
            float4 _PHZoneEdges[PH_ZONE_ENTRIES], _PHZoneInfo[PH_ZONE_ENTRIES];
            float4 _PHZoneGrid, _PHZoneFocus;

            // Face of a point (ZoneGrid.FaceOf): dominant axis, ties x, y, z; and the sign of its normal.
            float2 ZoneFace(float3 p)
            {
                float3 a = abs(p);
                if (a.x >= a.y && a.x >= a.z) return float2(0, p.x >= 0 ? 1 : -1);
                if (a.y >= a.z) return float2(1, p.y >= 0 ? 1 : -1);
                return float2(2, p.z >= 0 ? 1 : -1);
            }

            // Part of a vector along the face normal (x) and the two face axes (yz), see ZoneGrid.Split.
            float3 ZoneSplit(float3 p, float2 face)
            {
                float3 q = face.x < 0.5 ? p.xyz : (face.x < 1.5 ? p.yzx : p.zxy);
                return float3(q.x * face.y, q.yz);
            }

            // Robots cut their pits along zone borders, the walls there wind around the border plane. Such a wall (wall = 1,
            // tilt = cosine between its normal and the plane's) belongs to the rock behind it: metres to look into the rock.
            float4 ZoneBehind(float4 tilt, float wall) { return 0.7 * wall * tilt * smoothstep(0.35, 0.75, abs(tilt)); }

            // Sine of the angle between the surface and a border plane.
            float2 ZoneAcross(float2 tilt) { return sqrt(saturate(1 - tilt * tilt)); }

            // Whether a line shows: not on walls that run along the border, where every bump would draw a loop. Slopes and walls
            // across the border keep their lines.
            float2 ZoneCrossing(float2 across, float wall) { return lerp(smoothstep(0.12, 0.4, across), smoothstep(0.65, 0.92, across), wall); }

            // Coverage of a line `width` metres wide on the surface. Distances and pixel sizes are measured across the border
            // plane. Never thinner than a pixel but paler instead, so it does not shimmer in the distance.
            float2 ZoneLine(float2 away, float2 pixel, float2 across, float wall, float width)
            {
                float2 wide = width * across;
                float2 drawn = max(wide, pixel);
                return saturate((0.5 * drawn - abs(away)) / pixel + 0.5) * lerp(0.45, 1, wide / drawn) * ZoneCrossing(across, wall);
            }

            // Lines at the borders of `tiles` equal angles per face edge. Pixel sizes come from the derivatives of the
            // position (dx, dy), not of the tile coordinates: those jump at cube edges. All arguments split by the face.
            float ZoneLines(float3 q, float3 dx, float3 dy, float3 n, float wall, float tiles, float width)
            {
                float2 arm = sqrt(q.yz * q.yz + q.x * q.x);
                float2 at = (atan(q.yz / q.x) * (2 * INV_PI) + 0.5) * tiles;
                float2 spacing = HALF_PI / tiles * arm;
                float2 tilt = (q.x * n.yz - q.yz * n.x) / arm;
                at -= ZoneBehind(tilt.xyxy, wall).xy / spacing;
                float2 away = (at - round(at)) * spacing;
                float2 stepX = (q.x * dx.yz - q.yz * dx.x) / arm, stepY = (q.x * dy.yz - q.yz * dy.x) / arm;
                float2 pixel = max(sqrt(stepX * stepX + stepY * stepY), 1e-5);
                // Lines only a few pixels apart fade out instead of turning into moire.
                float2 cover = ZoneLine(away, pixel, ZoneAcross(tilt), wall, width) * (1 - smoothstep(0.12, 0.3, pixel / spacing));
                return max(cover.x, cover.y);
            }

            // One zone: x = fill, y = border line, z = metres outside the tile (negative inside).
            float3 ZoneTile(int entry, float3 p, float3 dx, float3 dy, float3 n, float wall, float width)
            {
                float2 face = _PHZoneInfo[entry].xy;
                float4 edges = _PHZoneEdges[entry];
                // Signed distance to the four border planes, positive outside. Linear: derivatives and the surface normal go
                // through the same expression. On the far side of the planet opposite borders exclude each other.
                float4 scale = float4(-1, 1, -1, 1) * rsqrt(1 + edges * edges);
                float3 q = ZoneSplit(p, face), qn = ZoneSplit(n, face);
                float4 tilt = (qn.yyzz - edges * qn.x) * scale;
                float4 away = (q.yyzz - edges * q.x) * scale - ZoneBehind(tilt, wall);
                float outside = max(max(away.x, away.y), max(away.z, away.w));
                float3 tile = float3(0, 0, outside);
                UNITY_BRANCH
                if (outside < 1 + length(dx) + length(dy))
                {
                    // Continue with the border nearest to the pixel (the mean of two at a corner).
                    float4 nearest = step(outside, away);
                    nearest /= dot(nearest, 1);
                    float3 qx = ZoneSplit(dx, face), qy = ZoneSplit(dy, face);
                    float4 stepX = (qx.yyzz - edges * qx.x) * scale, stepY = (qy.yyzz - edges * qy.x) * scale;
                    float pixel = max(dot(nearest, sqrt(stepX * stepX + stepY * stepY)), 1e-5);
                    float across = ZoneAcross(dot(nearest, abs(tilt))).x;
                    // The fill ends sharply on the ground and softly on walls that run along the border.
                    tile.x = saturate(0.5 - outside / max(pixel, 0.8 * (1 - ZoneCrossing(across, wall).x)));
                    tile.y = ZoneLine(outside, pixel, across, wall, width).x;
                }
                return tile;
            }

            // Tints the ground by its brightness, so red and orange stay red and orange on green turf and the relief shows.
            half3 ZoneFill(half3 lit, half3 tint, float alpha) { return lerp(lit, tint * (0.3 + Luminance(lit)), (half)alpha); }

            // Grid lines around the focus, the zones of other robots (orange), the own zone (green, red = not allowed).
            half3 ZoneOverlay(half3 lit, float3 p, float3 dx, float3 dy, float3 n)
            {
                float wall = 1 - smoothstep(0.35, 0.65, abs(dot(n, normalize(p))));
                float2 face = ZoneFace(p);
                float3 q = ZoneSplit(p, face), qx = ZoneSplit(dx, face), qy = ZoneSplit(dy, face), qn = ZoneSplit(n, face);
                float sight = max(_PHZoneFocus.w, 0.01);
                float fade = 1 - smoothstep(sight * 0.6, sight, distance(p, _PHZoneFocus.xyz));
                float grid = max(ZoneLines(q, qx, qy, qn, wall, _PHZoneGrid.x, 0.04) * 0.22,
                    ZoneLines(q, qx, qy, qn, wall, _PHZoneGrid.y, 0.06) * 0.6);
                lit = lerp(lit, SRGBToLinear(half3(0.45, 1.0, 0.85)), (half)(grid * fade));

                float2 others = 0;
                int entries = min((int)_PHZoneGrid.z, PH_ZONE_ENTRIES);
                UNITY_LOOP
                for (int k = 1; k < entries; k++)
                    others = max(others, ZoneTile(k, p, dx, dy, n, wall, 0.08).xy * _PHZoneInfo[k].z);
                half3 orange = SRGBToLinear(half3(1.0, 0.52, 0.08));
                lit = ZoneFill(lit, orange, others.x * 0.6);
                lit = lerp(lit, orange, (half)(others.y * 0.9));

                float3 own = ZoneTile(0, p, dx, dy, n, wall, 0.1) * float3(_PHZoneInfo[0].zz, 1);
                bool valid = _PHZoneGrid.w > 0.5;
                half3 tint = SRGBToLinear(valid ? half3(0.30, 1.0, 0.55) : half3(1.0, 0.16, 0.18));
                // Soft glow along the inner side of the border; the border itself is brighter and pulses slowly.
                float glow = saturate(1 + own.z / 1.5);
                lit = ZoneFill(lit, tint, own.x * ((valid ? 0.42 : 0.62) + 0.25 * glow * glow));
                return lerp(lit, lerp(tint, 1, valid ? 0.3 : 0.08), (half)(own.y * (0.86 + 0.14 * sin(_Time.y * 4))));
            }

            // Ground that is about to break (Mining/GroundBreakMarks.cs): place (planet-local, m) and radius; strength and
            // colour (0 plain cracks, 1 plasma, 2 crystal crawler, 3 violet). Count 0 = nothing is computed.
            #define PH_BREAK_MARKS 8
            float4 _PHBreakMarks[PH_BREAK_MARKS];
            float4 _PHBreakInfo[PH_BREAK_MARKS];
            float _PHBreakCount;

            // Cracks that open with the strength, dark in cold rock and lit from inside in hot rock, on a soft glow.
            half3 BreakMarks(half3 lit, float3 p)
            {
                float3 glow = 0;
                float open = 0;
                int entries = min((int)_PHBreakCount, PH_BREAK_MARKS);
                UNITY_LOOP
                for (int k = 0; k < entries; k++)
                {
                    float at = distance(p, _PHBreakMarks[k].xyz) / max(_PHBreakMarks[k].w, 0.01);
                    float share = (1 - smoothstep(0.45, 1.0, at)) * _PHBreakInfo[k].x;
                    float kind = _PHBreakInfo[k].y;
                    // Crystal crawler: its pink accent, the same light as its lumps (GroundBreak.CrawlerAccent).
                    float3 tint = kind < 0.5 ? float3(0, 0, 0) : kind < 1.5 ? float3(2.4, 0.85, 0.2)
                        : kind < 2.5 ? float3(2.2, 0.172, 1.271) : float3(1.2, 0.6, 2.1);
                    glow += tint * share;
                    open = max(open, share);
                }
                UNITY_BRANCH
                if (open <= 0.001) return lit;
                // The seams of two noises: a net of cracks, wider the further it has opened.
                float seam = min(abs(Noise(p * 1.7 + 8.1) - 0.5), abs(Noise(p * 3.1 + 2.4) - 0.5) * 1.6);
                half crack = (half)((1 - smoothstep(0.02, 0.03 + 0.07 * open, seam)) * saturate(open * 2));
                lit *= 1 - 0.65h * crack;
                return lit + (half3)glow * (crack * 0.9h + 0.10h);
            }

            // Water lines of the bodies (Planets/EarthLandscape.cs): x = original line, y = shown line (0 = empty).
            float4 _PHShoreLines[4];

            // Shore and sea floor: dry sand, sand wet by the current water line, rippled sand under water, dark silt and
            // stones in the depth; steep faces stay rock with a wet rim. height = metres over the original line.
            half3 ShoreGround(float3 p, float radius, float height, half slope, float patch, float fine)
            {
                // Current line of the body this ground belongs to: the one whose original line fits.
                float origin = radius - height, now = 0, best = 1e6;
                for (int k = 0; k < 4; k++)
                {
                    float off = abs(_PHShoreLines[k].x - origin);
                    if (off < best) { best = off; now = _PHShoreLines[k].y; }
                }
                float below = -height;
                half3 dry = lerp(half3(0.93, 0.81, 0.57), half3(0.99, 0.90, 0.69), patch);
                half3 bed = lerp(half3(0.86, 0.76, 0.54), half3(0.95, 0.86, 0.64), patch);
                half3 silt = lerp(half3(0.40, 0.45, 0.42), half3(0.54, 0.56, 0.48), patch);
                half3 mud = lerp(half3(0.20, 0.25, 0.28), half3(0.31, 0.36, 0.37), patch);
                half3 c = lerp(dry, bed, smoothstep(0.3, 1.5, below));
                c = lerp(c, silt, smoothstep(3.5, 10, below + (patch - 0.5) * 5));
                c = lerp(c, mud, smoothstep(11, 19, below + (patch - 0.5) * 6));
                // Ripples: wide soft ones by the wind, close ones where the waves reach, none in the silt.
                float warp = Noise(p * 0.45) * 7 + Noise(p * 1.3) * 1.6;
                // Two fixed frequencies are blended: a frequency that varies over the ground would tear the phase apart.
                float along = dot(p, float3(2.1, 1.3, 1.7));
                float wave = lerp(sin(along * 0.9 + warp), sin(along * 2.1 + warp), smoothstep(0.2, 1.5, below));
                half ripple = 1 + 0.055 * wave * (1 - smoothstep(7, 14, below));
                // Shells and pebbles: bright specks on the beach, stones in the depth.
                float speck = Noise(p * 9.0);
                c = lerp(c, half3(1.0, 0.96, 0.88), smoothstep(0.86, 0.92, speck) * 0.7 * (1 - smoothstep(2, 5, below)));
                float stones = smoothstep(0.64, 0.72, Noise(p * 1.1 + 5.2)) * smoothstep(5, 12, below);
                c = lerp(c, half3(0.34, 0.36, 0.40), stones * 0.75);
                c *= ripple * (0.96 + 0.07 * fine);
                // Steep faces: layered rock.
                half3 rock = lerp(half3(0.50, 0.44, 0.40), half3(0.64, 0.56, 0.49), patch) * Bands(radius, patch, 1.4);
                rock = lerp(rock, half3(0.27, 0.31, 0.33), smoothstep(6, 16, below));
                c = lerp(rock, c, smoothstep(0.62, 0.80, slope + (fine - 0.5) * 0.12));
                // Wet: everything under the current line and a hand's breadth above it, where the waves run up.
                float wet = now > 1 ? 1 - smoothstep(0.12, 0.75 + 0.35 * patch, radius - now) : 0;
                c *= lerp(half3(1, 1, 1), half3(0.66, 0.67, 0.72), wet);
                return SRGBToLinear(c);
            }

            // Limits of the vegetation (Planets/Flora/FloraRenderer.cs): x = trees, y = undergrowth, z = distance from which
            // the trees thin out. Global, 0 while no forest is drawn.
            float4 _PH_FloraFar;

            // Forest seen from beyond the plants (it takes over where the trees thin out): crowns as rounded light patches
            // with dark gaps, tinted per biome like GlobeMath.Ground (Art/PlanetGlobe.cs) - change both together. Returns how
            // much of the ground is canopy (0 near the eye and outside the forest biomes).
            half Canopy(int biome, float3 p, inout half3 ground, float eyeDistance)
            {
                float2 range = _PH_FloraFar.x > 1 ? _PH_FloraFar.zx : float2(115, 165);
                half amount = smoothstep(range.x, range.y, eyeDistance);
                UNITY_BRANCH
                if (amount <= 0 || (biome != 2 && biome < 6)) return 0;
                half3 low = half3(0.10, 0.29, 0.16), high = half3(0.31, 0.52, 0.21);
                if (biome == 2) { low = half3(0.14, 0.38, 0.28); high = half3(0.52, 0.62, 0.36); }
                else if (biome == 6) { low = half3(0.05, 0.31, 0.34); high = half3(0.16, 0.58, 0.52); }
                else if (biome == 7) { low = half3(0.33, 0.12, 0.33); high = half3(0.62, 0.27, 0.52); }
                else if (biome == 8) { low = half3(0.31, 0.47, 0.14); high = half3(0.58, 0.71, 0.25); }
                // Crowns of 6 to 9 m; the detail fades out before it gets smaller than a pixel.
                half detail = 1 - smoothstep(350, 900, eyeDistance);
                float crowns = lerp(0.5, Noise(p * 0.21) * 0.65 + Noise(p * 0.47 + 7.7) * 0.35, detail);
                half3 colour = lerp(low, high, smoothstep(0.28, 0.72, crowns * 0.7 + Noise(p * 0.035) * 0.3));
                // Single orange caps stand out of the mushroom forest.
                if (biome == 2) colour = lerp(colour, half3(0.86, 0.48, 0.27), smoothstep(0.70, 0.78, Noise(p * 0.31 + 3.9)) * detail);
                ground = lerp(ground, SRGBToLinear(colour) * lerp(1, 0.78 + 0.3 * smoothstep(0.2, 0.6, crowns), detail), amount);
                return amount;
            }

            // The inside of the rock: dark and unlit, earth brown near the surface, slate in the depth. No fog, which would
            // bring the colour of the sky back in the distance.
            half3 BackFace(float depth, float patch)
            {
                return SRGBToLinear(lerp(half3(0.17, 0.12, 0.10), half3(0.08, 0.09, 0.12), smoothstep(2, 30, depth))) * (0.85 + 0.3 * patch);
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 p = i.p;
                PlanetFarCut(p);
                float radius = length(p);
                float patch = Noise(p * 0.18) * 0.65 + Noise(p * 0.55) * 0.35;
                float fine = Noise(p * 3.7);
                float depth = i.tint.y * i.tint.y * 220;
                int biome = (int)round(i.biome);
                // Surface structure at two scales: the tile itself up close, and one about six times as large, turned
                // and shifted so the two never line up, for the middle distance. Beyond that only the patches remain.
                float tile = max(_PH_Terrain.w, 0.5);
                float3 turned = float3(dot(p, float3(0.80, 0.36, -0.48)), dot(p, float3(-0.60, 0.48, -0.64)), dot(p, float3(0.0, 0.80, 0.60)));
                half4 grainNear = TerrainGrain(p * _PH_Terrain.z);
                half4 grainMid = TerrainGrain(turned * (_PH_Terrain.z * 0.175) + 0.37);
                float eyeDistance = length(GetWorldSpaceViewDir(i.positionWS));
                float reach = tile * 0.25;
                half nearFade = 1 - smoothstep(14 * reach, 42 * reach, eyeDistance);
                half midFade = 1 - smoothstep(80 * reach, 210 * reach, eyeDistance);
                // Each stratum mixes the channels its own way: crumbly topsoil (clods), fine-grained sediment, blocky
                // basalt (cells), crystalline deep rock (grain).
                half3 mixNear = half3(0.7, 1.0, 0.2), mixMid = half3(0.3, 0.5, 0.4);
                mixNear = lerp(mixNear, half3(1.2, 0.3, 0.2), InSediment(depth)); mixMid = lerp(mixMid, half3(0.5, 0.2, 0.4), InSediment(depth));
                mixNear = lerp(mixNear, half3(0.5, 1.2, 0.2), InBasalt(depth)); mixMid = lerp(mixMid, half3(0.2, 0.9, 0.3), InBasalt(depth));
                mixNear = lerp(mixNear, half3(1.3, 0.4, 0.2), InDeep(depth)); mixMid = lerp(mixMid, half3(0.5, 0.3, 0.3), InDeep(depth));
                // The patches make some stretches rougher than others, so no repetition can be read.
                half structure = _PH_Terrain.x * (0.7h + 0.6h * (half)patch);
                half rockTone = 1 + 0.5h * structure * (dot(grainNear.rgb, mixNear) * nearFade + dot(grainMid.rgb, mixMid) * midFade);
                // Turf and sand are the widest areas: soft blotches and a fine speckle only, weaker than rock.
                half turfTone = 1 + 0.32h * structure * ((grainNear.b * 0.5h + grainNear.r * 0.8h) * nearFade + (grainMid.b * 0.7h + grainMid.r * 0.2h) * midFade);
                half sandTone = 1 + 0.3h * structure * (grainNear.r * nearFade + grainMid.b * 0.5h * midFade);
                // Height in metres for the relief (lighting only); how much of it shows is set per material below.
                float height = grainNear.a * (0.05 * tile) * nearFade + grainMid.a * (0.1 * tile) * midFade * nearFade;
                half relief = 1;
                half3 ore = 0;
                half3 color;
                if (_Layer < 0.5)
                {
                    // Exposed soil: warm strata like a freshly cut terrace wall; beaches and the harbour shore are sand.
                    color = SoilRock(DepthRamp(depth), Fracture(p, radius, depth, patch), radius, patch, rockTone);
                    if (biome == 4 && depth < 2.5)
                        color = SRGBToLinear(lerp(half3(0.93, 0.80, 0.56), half3(0.98, 0.88, 0.66), patch)) * (0.95 + 0.08 * fine) * sandTone;
                    // Turf per surface biome (EarthPlanetField.SurfaceBiome): yellow-green meadow, alien biomes tinted.
                    half3 grassLow = half3(0.40, 0.60, 0.17), grassHigh = half3(0.66, 0.80, 0.25);
                    if (biome == 1) { grassLow = half3(0.38, 0.62, 0.22); grassHigh = half3(0.62, 0.80, 0.30); }
                    else if (biome == 2) { grassLow = half3(0.28, 0.60, 0.38); grassHigh = half3(0.50, 0.80, 0.46); }
                    else if (biome == 5) { grassLow = half3(0.60, 0.50, 0.82); grassHigh = half3(0.86, 0.70, 0.96); }
                    else if (biome == 6) { grassLow = half3(0.06, 0.38, 0.42); grassHigh = half3(0.18, 0.66, 0.62); }
                    else if (biome == 7) { grassLow = half3(0.48, 0.16, 0.44); grassHigh = half3(0.76, 0.32, 0.62); }
                    else if (biome == 8) { grassLow = half3(0.44, 0.62, 0.18); grassHigh = half3(0.66, 0.80, 0.27); }
                    else if (biome == 9) { grassLow = half3(0.17, 0.33, 0.15); grassHigh = half3(0.33, 0.47, 0.19); }
                    half3 grass = SRGBToLinear(lerp(grassLow, grassHigh, smoothstep(0.3, 0.75, patch)));
                    // Primeval forest floor: moss with drifts of brown leaf litter and single bright leaves.
                    UNITY_BRANCH
                    if (biome == 9)
                    {
                        float litter = smoothstep(0.48, 0.66, Noise(p * 0.8 + 11.3) * 0.6 + Noise(p * 2.7 + 4.1) * 0.4);
                        half3 leaves = lerp(half3(0.35, 0.24, 0.14), half3(0.52, 0.37, 0.19), fine);
                        leaves = lerp(leaves, half3(0.70, 0.50, 0.20), smoothstep(0.80, 0.88, Noise(p * 6.1 + 2.7)));
                        grass = lerp(grass, SRGBToLinear(leaves), litter * 0.75);
                    }
                    grass *= (0.94 + 0.1 * fine) * turfTone;
                    // Beyond the plants' view distance the forest biomes show as canopy, so a wood never looks bare from afar.
                    half canopy = Canopy(biome, p, grass, eyeDistance);
                    // Ragged turf lip over a band of dark red earth where the grass ends at a cut or slope.
                    half turf = saturate(i.tint.x);
                    half lip = smoothstep(0.42, 0.62, turf + (Noise(p * 1.9) - 0.5) * 0.45);
                    lip = max(lip, canopy * smoothstep(0.05, 0.3, turf));
                    half earth = smoothstep(0.02, 0.25, turf) * (1 - lip);
                    float coast = lerp(-26, 6, i.tint.w);
                    half slope = saturate(dot(normalize(i.normalWS), normalize(TransformObjectToWorldDir(p / max(radius, 1e-3)))));
                    half shore = 1 - smoothstep(3.0, 4.6, coast + (patch - 0.5) * 1.2);
                    half3 sand = 0;
                    UNITY_BRANCH
                    if (shore > 0) sand = ShoreGround(p, radius, coast, slope, patch, fine) * sandTone;
                    color = lerp(color, sand, shore);
                    // No dark earth lip on the beach: the turf frays out over the sand.
                    color = lerp(color, SRGBToLinear(half3(0.62, 0.29, 0.17)) * (0.9 + 0.15 * fine) * rockTone, earth * (1 - shore));
                    // Sand and turf lie soft: far less relief than open rock and soil.
                    relief = lerp(lerp(1.0h, 0.4h, shore), 0.35h, lip);
                    grass = lerp(grass, grass * 0.55 + sand * 0.45, shore * 0.8);
                    color = lerp(color, grass, lip);
                }
                else if (_Layer < 1.5)
                {
                    color = StoneRock(DepthRamp(depth), Fracture(p, radius, depth, patch), radius, patch, fine, rockTone, _Ground.rgb);
                    float coast = lerp(-26, 6, i.tint.w);
                    UNITY_BRANCH
                    if (coast < 4.6)
                    {
                        half slope = saturate(dot(normalize(i.normalWS), normalize(TransformObjectToWorldDir(p / max(radius, 1e-3)))));
                        color = lerp(color, ShoreGround(p, radius, coast, slope, patch, fine) * sandTone, 1 - smoothstep(1.0, 4.0, coast));
                    }
                }
                else
                {
                    // Ore: the host rock of the stratum with the ore's own habit in it (OreHabit). Only the host rock is
                    // grained and jointed: the mineral stays clean and readable. Far away the habit is smaller than a
                    // pixel and would flicker, so it settles into its mean colour.
                    // Beyond that nothing of it is computed.
                    half crustFar = _Ore > 5.5 && _Ore < 6.5 ? 0.56h : 1.0h;
                    half crust = crustFar;
                    half3 tinge = 0;
                    // The surface structure once more at a fine scale (a tile of 0.7 m): the small drawing of the
                    // mineral, the grains in its host rock and the fraying of its rim. Its mip levels let all of that
                    // go with distance. Taken here, outside the branches below, because the lookup needs derivatives.
                    half4 micro = TerrainGrain(p * 1.43 + 0.19);
                    // Where the ore ends at a neighbour that is none (OreCore).
                    half core = 1, stoneShare = 0;
                    UNITY_BRANCH
                    if (i.rim.x >= 1) core = OreCore(i.rim, (fine - 0.5) * 1.6 + micro.b * 2.6 + grainNear.g * nearFade, stoneShare);
                    ore = half3(0.3h, 1.0h, 0.0h);
                    UNITY_BRANCH
                    if (eyeDistance < 150 && core > 0) ore = OreHabit(p, radius, patch, turned, micro, nearFade, crust, tinge);
                    half away = smoothstep(45, 150, eyeDistance);
                    ore.x = lerp(ore.x, 0.3h, away);
                    ore.y = lerp(ore.y, 1.0h, away);
                    ore.z *= 1 - away;
                    crust = lerp(crust, crustFar, away);
                    tinge *= 1 - away;
                    // The mineral ends a little inside the tinted host rock, cut off rather than faded: a ghost of a
                    // nugget would read as dirt.
                    half keep = smoothstep(0.45, 0.75, core);
                    ore.x *= keep;
                    ore.z *= keep;
                    half3 ramp = DepthRamp(depth);
                    half fracture = Fracture(p, radius, depth, patch);
                    half3 host = lerp(ramp, _Ground.rgb, 0.6) * rockTone * (0.9 + 0.16 * patch) * fracture * crust;
                    // Grains of the mineral lie in the host rock of the ores that grew, so a block reads as ore between
                    // its pieces as well; beside the mineral the rock is stained or bleached (tinge).
                    half speck = _Ore < 4.5 ? smoothstep(0.24h, 0.31h, micro.r) * nearFade : 0.0h;
                    host = lerp(host, _Mark.rgb * 0.8h, max(tinge.x * 0.3h, speck * 0.6h));
                    host = lerp(host, half3(0.82h, 0.82h, 0.78h) * rockTone, tinge.y * 0.55h);
                    UNITY_BRANCH
                    if (core < 1)
                    {
                        half3 beside = lerp(SoilRock(ramp, fracture, radius, patch, rockTone),
                            StoneRock(ramp, fracture, radius, patch, fine, rockTone, _PHStoneGround.rgb), stoneShare);
                        host = lerp(beside, host, core);
                    }
                    color = lerp(host, lerp(_Mark.rgb, half3(1.0h, 0.95h, 0.8h), tinge.z) * ore.y, ore.x);
                    // A dark seam where mineral meets rock, as drawn with a pen.
                    color *= 1 - 0.3h * (1 - away) * ore.x * (1 - ore.x) * 4;
                    relief = lerp(1.0h, 0.6h, core);
                }
                half3 normalWS = normalize(i.normalWS);
                // Relief: the grain catches the sun as a soft change of brightness (an emboss). The lighting itself keeps
                // the true normal: bending it would flip grains across the toon terminator into shadow colour and dots,
                // which reads as dirt. Dot raster, rim, grids, contours and ambient occlusion are untouched as well.
                half3 bumped = PlanetBump(normalWS, i.positionWS, height, _PH_Terrain.y * relief);
                half emboss = clamp(dot(bumped - normalWS, GetMainLight().direction), -0.2h, 0.2h);
                color *= 1 + 0.7h * emboss;
                half3 lit = PlanetToonLightFull(PlanetMatte(color), i.positionWS, normalWS, i.clip);
                // Ore facets glow a little so they read in dark tunnels (art bible: emission only on crystals and devices).
                if (_Layer > 1.5) lit += _Mark.rgb * 0.28 * ore.z;
                // Planet heart (pattern alpha below 1): a slowly pulsing self-lit surface that bloom picks up.
                if (_Mark.a < 0.99)
                    lit += _Mark.rgb * (1 - _Mark.a) * 3 * (0.65 + 0.35 * sin(_Time.y * 1.7 + Noise(p * 0.35) * 6.2832));
                // Glow marsh: faint bioluminescent speckles in the turf.
                if (_Layer < 0.5 && biome == 6 && eyeDistance < 170)
                    lit += SRGBToLinear(half3(0.25, 0.95, 0.85)) * 0.35 * saturate(i.tint.x) * smoothstep(0.78, 0.86, Noise(p * 2.3));
                lit = PlanetRim(lit, normalWS, i.positionWS, 0.08);
                // Build grid (build mode only). The strength is a global uniform, so the branch is uniform (derivatives
                // inside stay valid) and at strength 0 the image is exactly as before.
                UNITY_BRANCH
                if (_PHGridStrength > 0) lit = BuildGrid(lit, i.positionWS, normalWS);
                // Robot zones, the same way: a uniform branch, nothing is computed while no zone is shown.
                UNITY_BRANCH
                if (_PHZoneGrid.z > 0) lit = ZoneOverlay(lit, p, ddx(p), ddy(p), TransformWorldToObjectDir(normalWS));
                UNITY_BRANCH
                if (_PHBreakCount > 0) lit = BreakMarks(lit, p);
                lit = MixFog(lit, i.fog);
                // Chosen at the end, not by an early return: the code above needs screen derivatives, which must not depend
                // on a branch that differs within a pixel quad. Back faces are hardly ever visible, so it costs nothing.
                half3 inside = BackFace(depth, patch);
                return half4(IS_FRONT_VFACE(facing, lit, inside), 1);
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
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex PlanetDepthVert
            #pragma fragment PlanetDepthFrag
            #pragma multi_compile_local _ _PH_FAR_SHELL
            #include "Assets/_Game/Art/Shaders/PlanetDepth.hlsl"
            ENDHLSL
        }

        // Terrain mask for the stylised contours (Art/ShaderLookFeature.cs): eye depth of the terrain where it is the visible
        // surface, nothing elsewhere. Only this shader has the pass, so every chunk (new, changed, reused) and the far view
        // are marked without any bookkeeping, and no other object can ever get a contour.
        Pass
        {
            Name "TerrainMask"
            Tags { "LightMode"="PHTerrainMask" }
            ZWrite Off ZTest Always Cull Back
            HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFrag
            #pragma multi_compile_local _ _PH_FAR_SHELL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Game/Art/Shaders/PlanetFarCut.hlsl"

            struct MaskVaryings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };

            MaskVaryings MaskVert(float4 positionOS : POSITION)
            {
                MaskVaryings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.positionOS = positionOS.xyz;
                return o;
            }

            float MaskFrag(MaskVaryings i) : SV_Target
            {
                PlanetFarCut(i.positionOS);
                float eye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float scene = LinearEyeDepth(LoadSceneDepth((uint2)i.positionCS.xy), _ZBufferParams);
                // Hidden behind anything (a tool, a building, other terrain): not marked.
                clip(scene * 1.002 + 0.01 - eye);
                return eye;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex PlanetDepthVert
            #pragma fragment TerrainDepthNormalsFrag
            #pragma multi_compile_local _ _PH_FAR_SHELL
            #include "Assets/_Game/Art/Shaders/PlanetDepth.hlsl"

            // Back faces look towards the eye as well, otherwise the ambient occlusion would read them inside out.
            half4 TerrainDepthNormalsFrag(PlanetDepthVaryings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                i.normalWS = IS_FRONT_VFACE(facing, i.normalWS, -i.normalWS);
                return PlanetDepthNormalsFrag(i);
            }
            ENDHLSL
        }
    }
}
