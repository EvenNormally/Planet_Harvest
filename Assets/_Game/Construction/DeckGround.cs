using System;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Ground for placement and support that includes the decks of the construction modules: the top faces of floors and
    /// platforms count as standing ground next to the terrain. Stairs, ramps, walls and posts are not ground here.
    /// <para>Rays are in world space like every <see cref="IPlacementGround"/> (<see cref="PlanetGround"/> casts physics in
    /// world space, the scene <see cref="VoxelGround"/> converts world → planet-local through the planet transform). The decks
    /// are intersected analytically in planet-local space (the <c>planetToWorld</c> delegate of the constructor, evaluated
    /// per cast), only from above (rays going down along the site up), and the nearest of terrain and deck hit wins. The normal of
    /// a deck hit is its site up (world).</para>
    /// <para>No allocation per call: the module ledger's per-site index gives the distinct deck levels of every site, and each
    /// level is one plane intersection plus one cell lookup. Empty ledgers cost nothing beyond the terrain cast.</para>
    /// </summary>
    public sealed class DeckGround : IPlacementGround
    {
        /// <summary>A point up to this far (metres) below a deck top still counts as standing on it (<see cref="DeckAt"/>).</summary>
        public const float OnTolerance = .05f;

        private readonly IPlacementGround terrain;
        private readonly ModuleLedger modules;
        private readonly BuildSites sites;
        private readonly Func<Matrix4x4> planetToWorld;

        /// <param name="terrain">Terrain rays (world space); null = decks only.</param>
        /// <param name="modules">Standing modules.</param>
        /// <param name="sites">Build sites of the modules.</param>
        /// <param name="planetToWorld">Planet-local → world (the planet's localToWorldMatrix); null = identity.</param>
        public DeckGround(IPlacementGround terrain, ModuleLedger modules, BuildSites sites, Func<Matrix4x4> planetToWorld)
        {
            this.terrain = terrain;
            this.modules = modules ?? throw new ArgumentNullException(nameof(modules));
            this.sites = sites ?? throw new ArgumentNullException(nameof(sites));
            this.planetToWorld = planetToWorld;
        }

        public bool Cast(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal)
        {
            hitDistance = 0;
            normal = Vector3.zero;
            bool hit = false;
            if (terrain != null && terrain.Cast(origin, direction, distance, out float terrainDistance, out Vector3 terrainNormal))
            {
                hit = true;
                hitDistance = terrainDistance;
                normal = terrainNormal;
            }
            if (modules.Count == 0 || !(distance > 0) || !(direction.sqrMagnitude > 1e-12f) || !SurfaceGrid.Finite(origin)) return hit;

            Matrix4x4 toWorld = planetToWorld != null ? planetToWorld() : Matrix4x4.identity;
            Matrix4x4 toLocal = toWorld.inverse;
            Vector3 unit = direction.normalized;
            Vector3 localOrigin = toLocal.MultiplyPoint3x4(origin);
            // Planet-local displacement per world metre along the ray: the parameter stays the world distance.
            Vector3 localStep = toLocal.MultiplyVector(unit);
            if (!DeckCast(localOrigin, localStep, hit ? hitDistance : distance, !hit, out float deck, out Vector3 localUp)) return hit;
            hitDistance = deck;
            normal = toWorld.MultiplyVector(localUp).normalized;
            return true;
        }

        /// <summary>
        /// Nearest deck top along a planet-local ray (<paramref name="localStep"/> per unit of the parameter) closer than
        /// <paramref name="limit"/> (or equal when <paramref name="inclusive"/>).
        /// </summary>
        private bool DeckCast(Vector3 localOrigin, Vector3 localStep, float limit, bool inclusive, out float best, out Vector3 up)
        {
            best = limit;
            up = Vector3.zero;
            bool found = false;
            for (int s = 0; s < modules.IndexedSiteCount; s++)
            {
                int siteId = modules.IndexedSite(s);
                int levels = modules.DeckLevelCount(siteId);
                if (levels == 0 || !sites.TryGet(siteId, out var site)) continue;
                Vector3 siteUp = site.Up;
                double rate = (double)localStep.x * siteUp.x + (double)localStep.y * siteUp.y + (double)localStep.z * siteUp.z;
                // Only top faces: the ray has to go down along the site up.
                if (!(rate < -1e-9)) continue;
                double start = SurfaceGrid.HeightAbovePlane(site, localOrigin);
                for (int i = 0; i < levels; i++)
                {
                    int level = modules.DeckLevel(siteId, i);
                    double t = (level * (double)ConstructionCatalog.LevelStep - start) / rate;
                    if (t < 0 || t > best || (t == best && !(inclusive && !found))) continue;
                    Vector3 point = localOrigin + localStep * (float)t;
                    if (modules.FloorAt(siteId, SurfaceGrid.CellOf(site, point), level) == 0) continue;
                    best = (float)t;
                    up = siteUp;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// The deck top directly under a planet-local point (in the column of its site cell, along the site up) at most
        /// <paramref name="reach"/> metres below it; a point up to <see cref="OnTolerance"/> below the top still counts.
        /// The nearest deck wins (ties: lower site id). False (site -1, level 0) when there is none.
        /// </summary>
        public bool DeckAt(Vector3 planetLocalPoint, float reach, out int site, out int level)
        {
            site = -1;
            level = 0;
            if (modules.Count == 0 || !SurfaceGrid.Finite(planetLocalPoint) || !(reach >= 0)) return false;
            float bestGap = float.MaxValue;
            for (int s = 0; s < modules.IndexedSiteCount; s++)
            {
                int siteId = modules.IndexedSite(s);
                int levels = modules.DeckLevelCount(siteId);
                if (levels == 0 || !sites.TryGet(siteId, out var frame)) continue;
                float height = SurfaceGrid.HeightAbovePlane(frame, planetLocalPoint);
                Vector2Int cell = SurfaceGrid.CellOf(frame, planetLocalPoint);
                // Highest level first: the first deck found below the point is the nearest of this site.
                for (int i = levels - 1; i >= 0; i--)
                {
                    int candidate = modules.DeckLevel(siteId, i);
                    float gap = height - candidate * ConstructionCatalog.LevelStep;
                    if (gap < -OnTolerance) continue;
                    if (gap > reach) break;
                    if (modules.FloorAt(siteId, cell, candidate) == 0) continue;
                    if (gap < bestGap)
                    {
                        bestGap = gap;
                        site = siteId;
                        level = candidate;
                    }
                    break;
                }
            }
            return site >= 0;
        }
    }
}
