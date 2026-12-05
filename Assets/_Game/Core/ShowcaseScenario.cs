using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Reproducible developer scene for the mining comparison view (visual overhaul, reference "Bergbau"): a terraced
    /// open pit dug next to the base, the bucket-wheel excavator on its first bench and a tractor-beam hopper at the rim.
    /// The pit site is chosen deterministically from the baked world, so every run (editor shot, player benchmark) shows
    /// the same place. Marks the session as a developer session; the dug material is delivered like the developer dig.
    /// </summary>
    public static class ShowcaseScenario
    {
        /// <summary>
        /// Bench radii (outermost first) and the height of every bench step, metres. Sized for the 1:1 bucket-wheel
        /// excavator (tracks 9 × 12 m, boom 16 m, wheel Ø 10 m): it stands on the first bench in front of a 9-m wall.
        /// </summary>
        public static readonly float[] BenchRadii = { 90, 62, 34 };
        public const float BenchHeight = 9;
        /// <summary>Distance of the excavator from the outer wall on the first bench (m): track front 6 m + clear berm.</summary>
        public const float ExcavatorSetback = 14;
        /// <summary>Pit centre distance from the elevator (m): the whole pit stays clear of the base.</summary>
        public const float PitDistance = 140, PitDistanceStep = 12;

        /// <summary>Planet-local frame of the pit: origin at the original surface on the axis, up radial.</summary>
        public static bool TryPitFrame(EarthMining miner, out Vector3 origin, out Quaternion rotation)
        {
            origin = default;
            rotation = Quaternion.identity;
            if (!miner || !miner.Planet) return false;
            var field = miner.Planet.Earth;
            Vector3 axis = PitDirection(miner);
            if (axis == Vector3.zero) return false;
            origin = axis * field.SurfaceRadius(axis);
            // Forward points from the pit towards the elevator: the camera on the far rim then looks at the base.
            Vector3 toBase = miner.Planet.transform.InverseTransformPoint(miner.Elevator.transform.position) - origin;
            Vector3 forward = Vector3.ProjectOnPlane(toBase, axis);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Vector3.forward, axis);
            rotation = Quaternion.LookRotation(forward.normalized, axis);
            return true;
        }

        private static Vector3 cachedDirection;
        private static int cachedFor;

        /// <summary>Flattest dry meadow-like spot 140–188 m from the elevator, away from water, towns and the base.</summary>
        public static Vector3 PitDirection(EarthMining miner)
        {
            if (cachedFor == miner.GetInstanceID() && cachedDirection != Vector3.zero) return cachedDirection;
            var planet = miner.Planet;
            var field = planet.Earth;
            Vector3 baseDir = planet.transform.InverseTransformPoint(miner.Elevator.transform.position).normalized;
            Vector3 side = Vector3.Cross(baseDir, Mathf.Abs(baseDir.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(baseDir, side);
            float best = float.MaxValue;
            Vector3 found = Vector3.zero;
            for (int ring = 0; ring < 5; ring++)
            for (int step = 0; step < 48; step++)
            {
                float distance = PitDistance + ring * PitDistanceStep;
                float angle = step * Mathf.PI * 2 / 48;
                Vector3 dir = (baseDir * field.Radius + (side * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * distance).normalized;
                float score = Score(miner, dir, baseDir);
                if (score < best) { best = score; found = dir; }
            }
            cachedDirection = found;
            cachedFor = miner.GetInstanceID();
            return found;
        }

        private static float Score(EarthMining miner, Vector3 dir, Vector3 baseDir)
        {
            var field = miner.Planet.Earth;
            if (field.WaterBodyAt(dir) >= 0) return float.MaxValue;
            float centre = field.SurfaceRadius(dir);
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(dir, side);
            float spread = 0;
            for (int ring = 1; ring <= 3; ring++)
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6;
                Vector3 sample = (dir * field.Radius + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * ring * (BenchRadii[0] / 3)).normalized;
                if (field.WaterBodyAt(sample) >= 0 || field.SurfaceRadius(sample) < field.WaterLevel + 2) return float.MaxValue;
                var biome = field.BiomeAt(sample);
                if (biome == Planets.SurfaceBiome.Shore) return float.MaxValue;
                spread += Mathf.Abs(field.SurfaceRadius(sample) - centre);
            }
            var baked = field.Baked;
            if (baked != null)
                foreach (var site in baked.Sites)
                    if (Vector3.Angle(site.Position, dir) * Mathf.Deg2Rad * field.Radius < BenchRadii[0] + 30) return float.MaxValue;
            return spread;
        }

        /// <summary>Digs the pit, parks the excavator on the first bench and builds a hopper. Host or solo only.</summary>
        public static string Prepare(EarthMining miner) => Prepare(miner, null);

        /// <summary>
        /// Same pit; cells for which <paramref name="keep"/> returns true are left standing (the industry benchmark keeps
        /// small cubes inside the dug volume, which then float as islands). Null keeps nothing (the showcase as before).
        /// </summary>
        public static string Prepare(EarthMining miner, System.Predicate<Vector3Int> keep)
        {
            if (!miner || (miner.Crew != null && miner.Crew.IsGuest)) return "kein Host";
            if (!TryPitFrame(miner, out var origin, out var frame)) return "kein Grubenort";
            DeveloperMode.Tainted = true;
            var planet = miner.Planet;
            var field = planet.Earth;
            Vector3 axis = frame * Vector3.up;
            planet.EnsureLoadedAround(planet.transform.TransformPoint(origin), BenchRadii[0] + 30);
            float outer = BenchRadii[0] + 1;
            float deepest = BenchRadii.Length * BenchHeight;
            // Bench floors lie at constant distances from the centre (gravity is radial): depth is measured from the
            // surface radius on the pit axis, so every floor is an even sphere the excavator can hold its level on.
            float reference = origin.magnitude;
            Vector3 low = origin - Vector3.one * (outer + deepest + 2), high = origin + Vector3.one * (outer + deepest + 2);
            var pack = new HarvestInventory(1000000L * HarvestInventory.CubicMetre);
            int mined = 0;
            using (planet.Batch())
                for (int x = Mathf.FloorToInt(low.x); x <= high.x; x++)
                for (int y = Mathf.FloorToInt(low.y); y <= high.y; y++)
                for (int z = Mathf.FloorToInt(low.z); z <= high.z; z++)
                {
                    var cell = new Vector3Int(x, y, z);
                    Vector3 p = (Vector3)cell + Vector3.one * .5f;
                    Vector3 offAxis = p - Vector3.Dot(p, axis) * axis;
                    float rho = offAxis.magnitude;
                    if (rho > outer) continue;
                    float depth = reference - p.magnitude;
                    if (depth > deepest) continue;
                    int bench = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0, depth) / BenchHeight), 0, BenchRadii.Length - 1);
                    if (rho > BenchRadii[bench]) continue;
                    if (miner.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (keep != null && keep(cell)) continue;
                    if (planet.TryMine(pack, cell, out _)) mined++;
                }
            planet.FlushAllNow();
            var freight = miner.Elevator.Freight;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (pack.AmountOf(material) > 0 && freight.Program.Contains(material)) freight.DeliverDirect(material, pack.AmountOf(material));
            }

            // Excavator on the first bench floor (9 m deep), 14 m in front of the 9-m outer wall, wheel towards it.
            string vehicle = "Bagger fehlt";
            var bay = miner.Vehicles;
            if (bay != null)
            {
                bay.SetOwned(VehicleKind.BucketWheel, true);
                float rho = BenchRadii[0] - ExcavatorSetback;
                Vector3 outward = frame * Vector3.right;
                Vector3 local = origin + outward * rho;
                Vector3 dir = local.normalized;
                local = dir * (reference - BenchHeight + 1);
                // The bench floor is where the dig stopped: find the first solid cell below.
                for (int k = 0; k < 12 && !planet.Data.IsSolid(Vector3Int.FloorToInt(local - dir * .5f)); k++) local -= dir;
                Vector3 world = planet.transform.TransformPoint(local);
                Vector3 up = planet.transform.TransformDirection(dir);
                Vector3 facing = Vector3.ProjectOnPlane(planet.transform.TransformDirection(outward), up).normalized;
                var rotation = Quaternion.LookRotation(facing, up);
                bay.SetPose(VehicleKind.BucketWheel, world, rotation);
                var body = bay.Body(VehicleKind.BucketWheel);
                if (body) body.SetPositionAndRotation(world, rotation);
                vehicle = "Bagger auf Bank 1";
            }
            return $"Grube: {mined} Zellen, {vehicle}";
        }
    }
}
