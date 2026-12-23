using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>One grass clump: planet-local foot point, growth direction, yaw, size and biome (visual only).</summary>
    public struct GrassClump
    {
        public Vector3 Position;
        public Vector3 Up;
        public float Yaw;
        public float Height;
        public float Width;
        public SurfaceBiome Biome;
        /// <summary>Clump on the rim of a turf area (cut edge, slope): taller, leaning outwards.</summary>
        public bool Edge;
        /// <summary>Also drawn in the coarse distance layer (about every third clump plus all edges).</summary>
        public bool Far;
    }

    /// <summary>
    /// Scatters 3D grass clumps over the turf triangles of a terrain chunk mesh (pure logic, no Unity objects). The terrain
    /// mesher marks turf in the vertex colour (r = turf, b = biome / 16); grass therefore exists exactly where the turf
    /// surface exists, and disappears with it when the ground is mined and the chunk is remeshed. Placement is a hash of
    /// the planet-local position, so it is stable across remeshing and identical on every co-op client.
    /// </summary>
    public static class GrassField
    {
        /// <summary>Clumps per square metre of full turf (near layer).</summary>
        public const float Density = 9f;
        /// <summary>Weight of the planet radial in the growth direction (the rest follows the slope).</summary>
        public const float RadialWeight = .7f;

        /// <summary>Biomes that grow grass blades on their turf; rock fields and the alien crystal steppe stay bare
        /// (bare sand has no turf flag and therefore no grass either).</summary>
        public static bool Grows(SurfaceBiome biome) =>
            biome != SurfaceBiome.RockField && biome != SurfaceBiome.CrystalSteppe;

        /// <summary>Share of the grass that is left under trees and undergrowth (ferns and bushes take its place there).</summary>
        public static float Share(SurfaceBiome biome) => biome switch
        {
            SurfaceBiome.DeepForest => .4f,
            SurfaceBiome.TentacleJungle => .45f,
            SurfaceBiome.MushroomForest => .5f,
            SurfaceBiome.SporeFields => .6f,
            SurfaceBiome.GlowMarsh => .6f,
            _ => 1
        };

        /// <summary>
        /// Adds the clumps of one mesh. <paramref name="excluded"/> (planet-local point, up) may veto spots covered by
        /// buildings or paving. Returns the number of clumps added.
        /// </summary>
        public static int Scatter(IReadOnlyList<Vector3> vertices, IReadOnlyList<Color> colors, IReadOnlyList<int> triangles,
            List<GrassClump> into, Func<Vector3, Vector3, bool> excluded = null, float density = Density)
        {
            int before = into.Count;
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int ia = triangles[t], ib = triangles[t + 1], ic = triangles[t + 2];
                float ra = colors[ia].r, rb = colors[ib].r, rc = colors[ic].r;
                int turf = (ra > .5f ? 1 : 0) + (rb > .5f ? 1 : 0) + (rc > .5f ? 1 : 0);
                if (turf == 0) continue;
                Vector3 a = vertices[ia], b = vertices[ib], c = vertices[ic];
                var biome = (SurfaceBiome)Mathf.RoundToInt(Mathf.Max(colors[ia].b, Mathf.Max(colors[ib].b, colors[ic].b)) * 16);
                if (!Grows(biome)) continue;
                // Beach grass: sparse, tall and straw-coloured between the bare sand and the meadow; nothing below the line.
                float coast = ShoreMap.Decode(Mathf.Min(colors[ia].a, Mathf.Min(colors[ib].a, colors[ic].a)));
                if (coast < .3f) continue;
                bool dune = coast < ShoreMap.DuneTop;
                float stand = dune ? Mathf.Lerp(.05f, .45f, Mathf.InverseLerp(ShoreMap.BeachTop, ShoreMap.DuneTop, coast)) : Share(biome);
                if (dune) biome = SurfaceBiome.Shore;
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float area = cross.magnitude * .5f;
                if (area < 1e-4f) continue;
                Vector3 normal = cross / (2 * area);
                Vector3 centre = (a + b + c) / 3;
                Vector3 radial = centre.normalized;
                if (Vector3.Dot(normal, radial) < 0) normal = -normal;
                // Overhangs and walls carry no grass.
                if (Vector3.Dot(normal, radial) < .35f) continue;
                Vector3 up = (radial * RadialWeight + normal * (1 - RadialWeight)).normalized;
                if (excluded != null && excluded(centre, up)) continue;
                uint seed = Hash(centre);
                if (turf < 3)
                {
                    if (dune && Next(ref seed) > stand) continue;
                    // Rim of the turf: a fringe clump at every turf corner, leaning away from the bare side.
                    Vector3 turfCentre = Vector3.zero, bare = Vector3.zero;
                    int turfCount = 0, bareCount = 0;
                    if (ra > .5f) { turfCentre += a; turfCount++; } else { bare += a; bareCount++; }
                    if (rb > .5f) { turfCentre += b; turfCount++; } else { bare += b; bareCount++; }
                    if (rc > .5f) { turfCentre += c; turfCount++; } else { bare += c; bareCount++; }
                    turfCentre /= turfCount;
                    bare /= bareCount;
                    Vector3 outward = Vector3.ProjectOnPlane(bare - turfCentre, up);
                    int fringe = 1 + (int)(Next(ref seed) * 2);
                    for (int k = 0; k < fringe; k++)
                    {
                        Vector3 p = Vector3.Lerp(turfCentre, bare, .15f + .2f * Next(ref seed));
                        p += Vector3.ProjectOnPlane(new Vector3(Next(ref seed) - .5f, Next(ref seed) - .5f, Next(ref seed) - .5f), up) * .35f;
                        Vector3 lean = outward.sqrMagnitude > 1e-6f ? (up + outward.normalized * .45f).normalized : up;
                        into.Add(new GrassClump
                        {
                            Position = p, Up = lean, Yaw = Next(ref seed) * 360, Biome = biome, Edge = true, Far = true,
                            Height = .5f + .35f * Next(ref seed), Width = 1.1f + .3f * Next(ref seed),
                        });
                    }
                    continue;
                }
                float expected = area * density * stand;
                int count = (int)expected + (Next(ref seed) < expected - (int)expected ? 1 : 0);
                for (int k = 0; k < count; k++)
                {
                    float u = Next(ref seed), v = Next(ref seed);
                    if (u + v > 1) { u = 1 - u; v = 1 - v; }
                    Vector3 p = a + (b - a) * u + (c - a) * v;
                    // Patches: a slow value pattern decides tall tufts and short lawn.
                    float patch = Patch(p);
                    float height = Mathf.Lerp(.16f, .42f, patch) * (.75f + .5f * Next(ref seed)) * (dune ? 1.7f : 1);
                    Vector3 tilt = Vector3.ProjectOnPlane(new Vector3(Next(ref seed) - .5f, Next(ref seed) - .5f, Next(ref seed) - .5f), up) * .35f;
                    into.Add(new GrassClump
                    {
                        Position = p, Up = (up + tilt).normalized, Yaw = Next(ref seed) * 360, Biome = biome,
                        Height = height, Width = 1f + .5f * Next(ref seed), Far = (seed & 3) == 0,
                    });
                }
            }
            return into.Count - before;
        }

        /// <summary>Slow 0..1 pattern (about 3 m) for tall and short patches.</summary>
        public static float Patch(Vector3 p)
        {
            return .5f + .25f * Mathf.Sin(p.x * .9f + Mathf.Sin(p.z * .7f) * 1.3f) + .25f * Mathf.Sin(p.y * .8f + p.z * .55f);
        }

        private static uint Hash(Vector3 p)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)Mathf.RoundToInt(p.x * 8)) * 16777619;
                h = (h ^ (uint)Mathf.RoundToInt(p.y * 8)) * 16777619;
                h = (h ^ (uint)Mathf.RoundToInt(p.z * 8)) * 16777619;
                return h == 0 ? 1 : h;
            }
        }

        private static float Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
