using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Ore of the first cave (ENTSCHEIDUNGEN.md #563): what stages 1-3 of the cannon ask for shows in the walls of the
    /// gallery beside the base. Pure: the seams follow from the site <c>cave.first</c> and the carves of its gallery, so
    /// nothing is baked; a world without that cave gets none. The front seams lie above the topsoil bound (4 m), where the
    /// starting drill already cuts, the others lead down to the chamber. Moving a seam changes the material of untouched
    /// cells: raise <see cref="OreDistribution.Version"/>.
    /// Round the base the generator also scatters additional iron (#576, <see cref="IronBonus"/>).
    /// </summary>
    public static class StarterOre
    {
        public const string SiteName = "cave.first";

        /// <summary>
        /// Start region (#576): surface distance from the spawn (m) up to which the full iron bonus holds, and where it ends.
        /// </summary>
        public const float RegionFull = 110, RegionEnd = 150;

        /// <summary>
        /// Additional iron deposits in the start region, as a share of the deposit chance, and the chance of an iron pocket
        /// close to the surface. They come on top of the ore provinces: no other deposit changes or disappears.
        /// </summary>
        public const float DepositBonus = .5f, PocketBonus = .12f;

        /// <summary>Strength of the iron bonus (1 at the base, 0 outside the start region) at a planet-local deposit centre.</summary>
        public static float IronBonus(Vector3 centre, Vector3 spawnDirection, float radius)
        {
            float cos = Vector3.Dot(centre, spawnDirection) / centre.magnitude;
            if (cos <= 0) return 0;
            return Mathf.Clamp01((RegionEnd - Mathf.Acos(Mathf.Min(1, cos)) * radius) / (RegionEnd - RegionFull));
        }

        /// <summary>One seam along a gallery wall: share of the way in, depth below the surface, both at three places.</summary>
        private readonly struct Seam
        {
            public readonly MaterialId Ore;
            public readonly int Side;
            public readonly float Radius, Inset;
            public readonly Vector3 Along, Depth;

            public Seam(MaterialId ore, int side, float radius, float inset, Vector3 along, Vector3 depth)
            {
                Ore = ore;
                Side = side;
                Radius = radius;
                Inset = inset;
                Along = along;
                Depth = depth;
            }
        }

        /// <summary>Iron on the right wall, copper on the left; seen from the mouth.</summary>
        private static readonly Seam[] Seams =
        {
            new Seam(MaterialId.IronOre, 1, 2.0f, .45f, new Vector3(.27f, .40f, .53f), new Vector3(1.5f, 2.0f, 2.4f)),
            new Seam(MaterialId.CopperOre, -1, 1.45f, .45f, new Vector3(.30f, .42f, .53f), new Vector3(1.6f, 2.0f, 2.4f)),
            new Seam(MaterialId.IronOre, 1, 2.1f, .5f, new Vector3(.64f, .76f, .88f), new Vector3(5.0f, 6.4f, 7.9f)),
            new Seam(MaterialId.CopperOre, -1, 1.65f, .5f, new Vector3(.62f, .76f, .90f), new Vector3(4.9f, 6.4f, 8.1f)),
        };

        /// <summary>Quartz at the back wall of the chamber: right and ahead of its centre (m), start and end, and its radius.</summary>
        private static readonly Vector2 QuartzFrom = new Vector2(2.9f, 3.3f), QuartzTo = new Vector2(-1.8f, 4.4f);
        private const float QuartzRadius = 1.6f;

        /// <summary>Seams of the first cave, appended to <paramref name="into"/> (nothing for a world without it).</summary>
        public static void AddTo(BakedWorld world, List<BakedWorld.Vein> into)
        {
            var path = Gallery(world);
            if (path == null) return;
            foreach (var seam in Seams)
                for (int i = 0; i < 2; i++)
                    into.Add(new BakedWorld.Vein
                    {
                        A = OnWall(world, path, seam, i), B = OnWall(world, path, seam, i + 1), Radius = seam.Radius, Material = seam.Ore
                    });
            Vector3 chamber = path[path.Count - 1], up = chamber.normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(chamber - path[0], up).normalized, right = Vector3.Cross(up, ahead);
            into.Add(new BakedWorld.Vein
            {
                A = chamber + right * QuartzFrom.x + ahead * QuartzFrom.y, B = chamber + right * QuartzTo.x + ahead * QuartzTo.y,
                Radius = QuartzRadius, Material = MaterialId.Quartz
            });
        }

        /// <summary>Centre line of the first cave's gallery from the mouth to the chamber, or null without that cave.</summary>
        public static List<Vector3> Gallery(BakedWorld world)
        {
            if (world == null || !world.TryGetSite(SiteName, out var site)) return null;
            const float mouthReach = 5, joint = .01f;
            List<Vector3> path = null;
            foreach (var carve in world.Carves)
            {
                if (carve.Kind != (byte)EarthPlanetField.CarveKind.Gallery) continue;
                if (path == null)
                {
                    if ((carve.A - site.Position).sqrMagnitude > mouthReach * mouthReach) continue;
                    path = new List<Vector3> { carve.A, carve.B };
                }
                else if ((carve.A - path[path.Count - 1]).sqrMagnitude < joint * joint) path.Add(carve.B);
            }
            return path;
        }

        /// <summary>Point just inside the gallery wall at the seam's side and depth.</summary>
        private static Vector3 OnWall(BakedWorld world, List<Vector3> path, in Seam seam, int place)
        {
            float at = seam.Along[place] * (path.Count - 1);
            int i = Mathf.Min((int)at, path.Count - 2);
            Vector3 centre = Vector3.Lerp(path[i], path[i + 1], at - i), up = centre.normalized;
            Vector3 right = Vector3.Cross(up, Vector3.ProjectOnPlane(path[path.Count - 1] - path[0], up).normalized);
            float rise = world.Radius + world.Height(up) - seam.Depth[place] - centre.magnitude;
            float half = Mathf.Sqrt(Mathf.Max(0, GalleryRadius * GalleryRadius - rise * rise));
            return centre + up * rise + right * (seam.Side * (half + seam.Inset));
        }

        /// <summary>Radius of the first gallery (m), as the generator carves it.</summary>
        private const float GalleryRadius = 2.8f;
    }
}
