using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Looks around the ear and says what the place is like (<see cref="AmbiencePlace"/>): biomes, distance to the current
    /// water lines, height, depth and how much rock closes the sky. Reads only the planet's data, no scene and no
    /// colliders. One look is spread over <see cref="Spokes"/> steps, one per frame, and allocates nothing. All positions
    /// are planet-local metres; "up" is away from the planet's centre.
    /// </summary>
    public sealed class AmbienceScan
    {
        /// <summary>Directions along the ground of one look, and so its steps.</summary>
        public const int Spokes = 16;
        /// <summary>Rays into the sky of one look: one straight up, the others leaning out around it.</summary>
        public const int SkyRays = 7;
        /// <summary>Share of the straight ray in the closed sky, and the lean of the others.</summary>
        private const float UpShare = .4f, LeanSin = .766f, LeanCos = .643f;
        /// <summary>The biome under the ear counts this much, the rest is spread over a ring this far away (m).</summary>
        private const float CentreShare = .4f, BiomeRing = 16;
        /// <summary>Above this depth (m) nothing can close the sky; from <see cref="CoverFull"/> on rock above counts fully.</summary>
        private const float CoverFrom = 1, CoverFull = 5;
        private static readonly float[] Rings = { 3, 6, 10, 15, 21, 28, 36, 45, 55 };

        private AmbiencePlace seen = AmbiencePlace.Open;
        private Vector3 from, up, right, forward;
        private float surface, closed;
        private int next, home;

        /// <summary>What the last finished look found.</summary>
        public AmbiencePlace Place { get; private set; } = AmbiencePlace.Open;

        /// <summary>
        /// The next step of the running look; the first step of a look fixes the place it is about. True when the look is
        /// finished and <see cref="Place"/> is new. <paramref name="water"/> and <paramref name="ground"/> may be null
        /// (no water, open sky).
        /// </summary>
        public bool Step(EarthPlanetField field, WaterLevels water, VoxelData ground, Vector3 ear)
        {
            if (next == 0) Begin(field, water, ear);
            LookAlong(field, water, next);
            if (next < SkyRays && ground != null && seen.Depth > CoverFrom) LookUp(ground, next);
            if (++next < Spokes) return false;
            next = 0;
            seen.Enclosed = AmbienceMix.Smooth(.1f, .65f, closed) * AmbienceMix.Smooth(CoverFrom, CoverFull, seen.Depth);
            Place = seen;
            return true;
        }

        /// <summary>A whole look at once (after a teleport or a load).</summary>
        public void Survey(EarthPlanetField field, WaterLevels water, VoxelData ground, Vector3 ear)
        {
            next = 0;
            while (!Step(field, water, ground, ear)) { }
        }

        private void Begin(EarthPlanetField field, WaterLevels water, Vector3 ear)
        {
            float radius = ear.magnitude;
            from = ear;
            up = radius > .01f ? ear / radius : Vector3.up;
            right = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            forward = Vector3.Cross(right, up);
            surface = field.SurfaceRadius(up);
            home = WetAt(water, up);
            closed = 0;
            seen = AmbiencePlace.Open;
            seen.Height = radius - (home >= 0 ? water.Level(home) : surface);
            seen.Depth = Mathf.Max(0, surface - radius);
            seen.DepthShare = Mathf.Clamp01(seen.Depth / Mathf.Max(1, surface - field.PlanetHeartRadius));
            if (home >= 0)
            {
                bool sea = field.Lakes[home].Kind == WaterKind.Sea;
                seen.OnSea = sea;
                seen.OnLake = !sea;
            }
            seen.Add(field.BiomeAt(up), CentreShare);
        }

        /// <summary>The water body that covers the ground in a direction at its current level, or -1.</summary>
        private static int WetAt(WaterLevels water, Vector3 direction)
        {
            if (water == null) return -1;
            int body = water.BodyAt(direction);
            return body >= 0 && !water.Empty(body) && water.GroundRadius(direction) < water.Level(body) ? body : -1;
        }

        /// <summary>One way along the ground: its biome and the first water line on it.</summary>
        private void LookAlong(EarthPlanetField field, WaterLevels water, int spoke)
        {
            float angle = spoke * (Mathf.PI * 2 / Spokes), scale = 1 / field.Radius, before = 0;
            Vector3 way = (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * scale;
            seen.Add(field.BiomeAt((up + way * BiomeRing).normalized), (1 - CentreShare) / Spokes);
            for (int i = 0; i < Rings.Length; i++)
            {
                float metres = Rings[i];
                int body = WetAt(water, (up + way * metres).normalized);
                if ((body >= 0) == (home >= 0))
                {
                    before = metres;
                    continue;
                }
                float near = before, far = metres;
                for (int k = 0; k < 3; k++)
                {
                    float middle = (near + far) * .5f;
                    if ((WetAt(water, (up + way * middle).normalized) >= 0) == (home >= 0)) near = middle;
                    else far = middle;
                }
                float line = (near + far) * .5f;
                if (field.Lakes[home >= 0 ? home : body].Kind == WaterKind.Sea) seen.Sea = Mathf.Min(seen.Sea, line);
                else seen.Lake = Mathf.Min(seen.Lake, line);
                return;
            }
        }

        private void LookUp(VoxelData ground, int ray)
        {
            Vector3 way = up;
            if (ray > 0)
            {
                float angle = (ray - 1) * (Mathf.PI * 2 / (SkyRays - 1));
                way = up * LeanCos + (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * LeanSin;
            }
            if (!Opens(ground, from, way, surface + 1)) closed += ray == 0 ? UpShare : (1 - UpShare) / (SkyRays - 1);
        }

        /// <summary>
        /// Whether a way (unit vector) leads out to <paramref name="radius"/> metres from the planet's centre without
        /// meeting rock. Steps of one cell (a metre) near the ear, of three farther away.
        /// </summary>
        public static bool Opens(VoxelData ground, Vector3 from, Vector3 way, float radius)
        {
            float along = .5f;
            for (int i = 0; i < 200; i++)
            {
                Vector3 p = from + way * along;
                if (p.sqrMagnitude >= radius * radius) return true;
                if (ground.IsSolid(Vector3Int.FloorToInt(p))) return false;
                along += along < 40 ? 1 : 3;
            }
            return false;
        }
    }
}
