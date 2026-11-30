using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>What a box of cells contains, decided conservatively from field bounds (chunk storage).</summary>
    public enum ChunkFill : byte { Air, Solid, Mixed }

    /// <summary>Surface regions of generator 5 (Spieldesign §4); decoration and the soil layer follow them.</summary>
    public enum SurfaceBiome : byte { Meadow, Highland, MushroomForest, RockField, Shore, CrystalSteppe, GlowMarsh, TentacleJungle, SporeFields }

    /// <summary>A lake basin: centre direction (unit), radius of the basin in metres and its depth below the rim.</summary>
    public readonly struct LakeBasin
    {
        public readonly Vector3 Direction;
        public readonly float Radius, Depth;

        public LakeBasin(Vector3 direction, float radius, float depth)
        {
            Direction = direction.normalized;
            Radius = radius;
            Depth = depth;
        }
    }

    /// <summary>
    /// The planet as an immutable density field in planet-local metres (positive = solid), generator 5: a 120-m world
    /// (ENTSCHEIDUNGEN.md #67/#69) with meadows, hills and mountain ridges, mushroom forests, rock fields, the lake,
    /// a network of galleries with chambers, deep crystal caverns and ores layered by depth in act order (copper near
    /// the surface, iron in the rock zone, titanium, gold and alien alloy deeper, core material at the centre). The
    /// landing gallery, the lake and the crystal cave with its shaft keep their places from the prototype planet.
    /// Carved volumes are capsules kept in a coarse bucket grid so a sample only tests the caves near it.
    /// The field has no mutable random state; every value depends on the seed and the position only.
    /// </summary>
    public sealed class EarthPlanetField
    {
        public const int GeneratorVersion = 6;
        /// <summary>Direction of the crystal cave, far from the landing site.</summary>
        public static readonly Vector3 CrystalDirection = new Vector3(0.55f, -0.6f, 0.58f).normalized;
        public const float CrystalCaveRadius = 4.6f, CrystalDepth = 15, ShaftRadius = 1.7f, RockZoneDepth = 13;
        /// <summary>Act-order depth bands (m below the local surface) of the deeper resources.</summary>
        public const float TitaniumDepth = 28, GoldDepth = 42, AlienDepth = 55;
        public static readonly Vector3 LakeDirection = new Vector3(-0.34f, 1, 0.16f).normalized;
        private const float BucketSize = 16;

        private enum CarveKind : byte { Gallery, Chamber, CrystalCavern, Shaft }

        private readonly struct Carve
        {
            public readonly Vector3 A, B;
            public readonly float Radius;
            public readonly CarveKind Kind;

            public Carve(Vector3 a, Vector3 b, float radius, CarveKind kind)
            {
                A = a;
                B = b;
                Radius = radius;
                Kind = kind;
            }
        }

        private readonly int seed;
        private readonly float radius, amplitude, frequency, tunnelRadius, soilDepth, oreDepth, oreChance, mountainHeight;
        private readonly Vector3 phases;
        private readonly Vector3[] passage;
        private readonly Vector3 chamber, chamberVein, crystalCave, shaftTop;
        private readonly List<Carve> carves = new List<Carve>();
        private readonly List<int>[] buckets;
        private readonly List<LakeBasin> lakes = new List<LakeBasin>();
        /// <summary>Lake basins: index 0 is the mountain lake with the pump, the rest are the large lakes of generator 6.</summary>
        public IReadOnlyList<LakeBasin> Lakes => lakes;
        /// <summary>Water level of every lake (radius from the centre): the rim is levelled to the mean radius.</summary>
        public float WaterLevel => radius - 1.2f;
        private const float MaxLakeDepth = 8;
        private readonly int bucketMin, bucketSpan;

        public int Extent => Mathf.CeilToInt(radius + amplitude + mountainHeight + 1);
        public Vector3 SpawnDirection => new Vector3(0, radius, -7).normalized;
        public float WaterRadius => radius - 1.2f;
        public float Radius => radius;
        /// <summary>Radius of the glowing core-material ball at the planet centre.</summary>
        public float CoreRadius => Mathf.Max(6.5f, radius * .15f);
        /// <summary>Number of carved capsules (galleries, chambers, caverns, shafts).</summary>
        public int CarveCount => carves.Count;
        private readonly List<Vector3> entrances = new List<Vector3>();
        private readonly List<(Vector3 centre, float radius)> caverns = new List<(Vector3, float)>();
        /// <summary>Surface directions where generated galleries open (cave entrance props).</summary>
        public IReadOnlyList<Vector3> GalleryEntrances => entrances;
        /// <summary>Crystal caverns (centre, radius), the original crystal cave first.</summary>
        public IReadOnlyList<(Vector3 centre, float radius)> CrystalCaverns => caverns;

        public EarthPlanetField(int seed, int radius = 150, float amplitude = 10, float frequency = 6,
            float tunnelRadius = 2.8f, float caveDepth = 10, float soilDepth = 2.5f,
            float oreDepth = 7, float oreChance = 0.28f)
        {
            this.seed = seed;
            this.radius = Mathf.Clamp(radius, 26, 200);
            this.amplitude = Mathf.Clamp(amplitude, 0, 16);
            this.frequency = Mathf.Clamp(frequency, 1, 12);
            this.tunnelRadius = Mathf.Clamp(tunnelRadius, 2.3f, 3.5f);
            this.soilDepth = Mathf.Clamp(soilDepth, 1, 4);
            this.oreDepth = Mathf.Clamp(oreDepth, 5, 10);
            this.oreChance = Mathf.Clamp(oreChance, 0.05f, 0.5f);
            mountainHeight = this.amplitude * 1.4f;
            phases = new Vector3(UnitHash(1, 0, 0), UnitHash(0, 1, 0), UnitHash(0, 0, 1)) * (2 * Mathf.PI);
            AddLakes();

            // Landing gallery: descends along the curvature from the spawn and ends in a larger chamber; its first
            // section starts outside the hillside so the mouth always opens.
            float descent = Mathf.Clamp(caveDepth, 8, 14);
            float length = (descent + this.tunnelRadius) * 2.8f;
            passage = new Vector3[9];
            for (int i = 0; i < passage.Length; i++)
            {
                float t = i / (float)(passage.Length - 1);
                float angle = length * t / this.radius;
                // Lateral bend of at most 2.9 m (as on the prototype planet), independent of the radius.
                Vector3 direction = new Vector3(2.88f / this.radius * Mathf.Sin(t * Mathf.PI) * Mathf.Sin(phases.x),
                    Mathf.Cos(angle), Mathf.Sin(angle)).normalized;
                passage[i] = direction * (SurfaceRadius(direction) + Mathf.Lerp(this.tunnelRadius, -descent, t));
            }
            chamber = passage[passage.Length - 1];
            Vector3 branchEnd = passage[5] + Vector3.right * (7 + 2 * Mathf.Sin(phases.z));
            chamberVein = chamber - Vector3.right * (this.tunnelRadius + 1.2f);
            float surface = SurfaceRadius(CrystalDirection);
            crystalCave = CrystalDirection * (surface - CrystalDepth);
            shaftTop = CrystalDirection * (surface + 2);
            for (int i = 1; i < passage.Length; i++) carves.Add(new Carve(passage[i - 1], passage[i], this.tunnelRadius, CarveKind.Gallery));
            carves.Add(new Carve(passage[5], branchEnd, this.tunnelRadius, CarveKind.Gallery));
            carves.Add(new Carve(chamber, chamber, this.tunnelRadius + 1.4f, CarveKind.Chamber));
            carves.Add(new Carve(crystalCave, crystalCave, CrystalCaveRadius, CarveKind.CrystalCavern));
            carves.Add(new Carve(shaftTop, crystalCave, ShaftRadius, CarveKind.Shaft));
            caverns.Add((crystalCave, CrystalCaveRadius));
            AddCaveNetwork();

            bucketMin = Mathf.FloorToInt(-Extent / BucketSize) - 1;
            bucketSpan = Mathf.CeilToInt(2 * Extent / BucketSize) + 3;
            buckets = new List<int>[bucketSpan * bucketSpan * bucketSpan];
            for (int i = 0; i < carves.Count; i++)
            {
                var carve = carves[i];
                Vector3 low = Vector3.Min(carve.A, carve.B) - Vector3.one * (carve.Radius + 2);
                Vector3 high = Vector3.Max(carve.A, carve.B) + Vector3.one * (carve.Radius + 2);
                Vector3Int a = Bucket(low), b = Bucket(high);
                for (int x = a.x; x <= b.x; x++)
                for (int y = a.y; y <= b.y; y++)
                for (int z = a.z; z <= b.z; z++)
                {
                    int index = BucketIndex(x, y, z);
                    if (index < 0) continue;
                    (buckets[index] ??= new List<int>(4)).Add(i);
                }
            }
        }

        /// <summary>
        /// Galleries from surface entrances (and some blind ones) winding down to chambers, plus deep crystal caverns.
        /// Nothing is carved within 25° of the landing site, so the base stands on untouched ground.
        /// </summary>
        private void AddCaveNetwork()
        {
            Vector3 spawn = SpawnDirection;
            int galleries = Mathf.RoundToInt(radius / 12f), cavernCount = Mathf.Max(1, Mathf.RoundToInt(radius / 30f));
            int placed = 0;
            for (int attempt = 0; placed < galleries && attempt < galleries * 8; attempt++)
            {
                Vector3 direction = RandomDirection(attempt, 21);
                if (Vector3.Angle(direction, spawn) < 25 || Vector3.Angle(direction, CrystalDirection) < 15) continue;
                // No gallery opens in a lake bed (the water would hang above the hole).
                bool wet = false;
                foreach (var lake in lakes) if ((direction - lake.Direction).magnitude * radius < lake.Radius * 2.2f) wet = true;
                if (wet) continue;
                placed++;
                Vector3 tangent = Vector3.Cross(direction, RandomDirection(attempt, 22)).normalized;
                float width = Mathf.Lerp(2.3f, 3.2f, UnitHash(attempt, 0, 0, 23));
                float target = Mathf.Lerp(9, 30, UnitHash(attempt, 0, 0, 24));
                bool blind = UnitHash(attempt, 0, 0, 25) < .3f;
                float depth = blind ? 6 : -width;
                Vector3 previous = direction * (SurfaceRadius(direction) - depth);
                if (!blind) entrances.Add(direction);
                for (int segment = 0; segment < 7; segment++)
                {
                    float step = Mathf.Lerp(6, 9, UnitHash(attempt, segment, 0, 26));
                    float bend = (UnitHash(attempt, segment, 0, 27) - .5f) * .9f;
                    tangent = (Quaternion.AngleAxis(bend * Mathf.Rad2Deg, previous.normalized) * tangent).normalized;
                    depth = Mathf.Min(target, depth + step * .45f);
                    Vector3 along = (previous + tangent * step).normalized;
                    Vector3 next = along * (SurfaceRadius(along) - depth);
                    carves.Add(new Carve(previous, next, width, CarveKind.Gallery));
                    tangent = Vector3.ProjectOnPlane(tangent, along).normalized;
                    previous = next;
                }
                carves.Add(new Carve(previous, previous, width + Mathf.Lerp(1.5f, 3f, UnitHash(attempt, 0, 0, 28)), CarveKind.Chamber));
            }
            placed = 0;
            for (int attempt = 0; placed < cavernCount && attempt < cavernCount * 10; attempt++)
            {
                Vector3 direction = RandomDirection(attempt, 31);
                if (Vector3.Angle(direction, spawn) < 30 || Vector3.Angle(direction, CrystalDirection) < 25) continue;
                placed++;
                float size = Mathf.Lerp(5, 7, UnitHash(attempt, 0, 0, 32));
                Vector3 centre = direction * (SurfaceRadius(direction) - Mathf.Lerp(20, 40, UnitHash(attempt, 0, 0, 33)));
                carves.Add(new Carve(centre, centre, size, CarveKind.CrystalCavern));
                caverns.Add((centre, size));
            }
        }

        private Vector3 RandomDirection(int index, int salt)
        {
            float z = UnitHash(index, 0, 0, salt) * 2 - 1;
            float angle = UnitHash(index, 0, 0, salt + 100) * Mathf.PI * 2;
            float ring = Mathf.Sqrt(Mathf.Max(0, 1 - z * z));
            return new Vector3(ring * Mathf.Cos(angle), z, ring * Mathf.Sin(angle));
        }

        private Vector3Int Bucket(Vector3 p) => Vector3Int.FloorToInt(p / BucketSize);

        private int BucketIndex(int x, int y, int z)
        {
            x -= bucketMin; y -= bucketMin; z -= bucketMin;
            if ((uint)x >= (uint)bucketSpan || (uint)y >= (uint)bucketSpan || (uint)z >= (uint)bucketSpan) return -1;
            return (x * bucketSpan + y) * bucketSpan + z;
        }

        private List<int> CarvesNear(Vector3 p)
        {
            Vector3Int b = Bucket(p);
            int index = BucketIndex(b.x, b.y, b.z);
            return index < 0 ? null : buckets[index];
        }

        /// <summary>Centre of the crystal cave in planet-local metres.</summary>
        public Vector3 CrystalCave => crystalCave;

        public float SurfaceRadius(Vector3 direction)
        {
            Vector3 n = direction.normalized;
            Vector3 p = n * frequency;
            float broad = Mathf.Sin(p.x + phases.x) * Mathf.Cos(p.z + phases.z);
            float hills = Mathf.Sin(p.y * 2 + p.z + phases.y) * Mathf.Cos(2 * p.x - p.y);
            float relief = Relief(n);
            float surface = radius + amplitude * relief * (0.65f * broad + 0.35f * hills) + mountainHeight * relief * Mountain(n);
            // Lakes: the land around a basin is levelled to the mean radius (so the water line closes all round),
            // then the bowl is cut in.
            float basin = 0;
            foreach (var lake in lakes)
            {
                float d = (n - lake.Direction).magnitude * radius;
                if (d > lake.Radius * 1.9f) continue;
                float level = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lake.Radius * 1.15f, lake.Radius * 1.9f, d));
                surface = Mathf.Lerp(surface, radius, level);
                basin = Mathf.Max(basin, lake.Depth * (1 - Mathf.SmoothStep(0, 1, d / lake.Radius)));
            }
            return surface - basin;
        }

        /// <summary>
        /// Relief factor of a direction: the landing meadow around the pole (spawn, base, elevator with both ramps, up to
        /// 30 degrees = 63 m) is a smooth sphere cap, blending into the full relief by 45 degrees.
        /// </summary>
        private static float Relief(Vector3 n)
        {
            float landing = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(LandingCapCos, LandingBlendCos, n.y));
            return Mathf.SmoothStep(0.12f, 1, Mathf.Clamp01((1 - n.y) * 3)) * landing;
        }

        private static readonly float LandingCapCos = Mathf.Cos(30 * Mathf.Deg2Rad), LandingBlendCos = Mathf.Cos(45 * Mathf.Deg2Rad);

        /// <summary>Mountain ridges (0..1) inside the mountain regions of the hill biome.</summary>
        private float Mountain(Vector3 n)
        {
            float mask = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .75f, Region(n, 1.3f, 41)));
            if (mask <= 0) return 0;
            Vector3 q = n * frequency * .7f;
            float ridge = 1 - Mathf.Abs(Mathf.Sin(q.x * 1.7f + phases.y) * Mathf.Cos(q.y * 1.3f - q.z + phases.x));
            return mask * ridge * ridge;
        }

        /// <summary>Smooth low-frequency value in 0..1 over the sphere (region masks).</summary>
        private float Region(Vector3 n, float scale, int salt)
        {
            float a = UnitHash(salt, 0, 0, 50) * 6.283f, b = UnitHash(salt, 0, 0, 51) * 6.283f, c = UnitHash(salt, 0, 0, 52) * 6.283f;
            Vector3 q = n * scale;
            float v = Mathf.Sin(q.x * 2.1f + a) * Mathf.Cos(q.y * 1.7f + b) + Mathf.Sin(q.z * 2.3f + c) * .6f
                + Mathf.Sin((q.x + q.y + q.z) * 1.4f + a + b) * .4f;
            return Mathf.Clamp01(.5f + v / 4f);
        }

        /// <summary>Surface biome of a direction (Spieldesign §4).</summary>
        public SurfaceBiome BiomeAt(Vector3 direction)
        {
            Vector3 n = direction.normalized;
            for (int i = 0; i < lakes.Count; i++)
                if ((n - lakes[i].Direction).magnitude * radius < lakes[i].Radius + 6) return SurfaceBiome.Shore;
            // The landing meadow (flat cap with spawn, base and ramps) stays a meadow; regions start beyond it.
            if (n.y > LandingCapCos) return SurfaceBiome.Meadow;
            // The large lakes are ringed by a glowing marsh.
            for (int i = 1; i < lakes.Count; i++)
                if ((n - lakes[i].Direction).magnitude * radius < lakes[i].Radius * 2.3f) return SurfaceBiome.GlowMarsh;
            float relief = Relief(n);
            if (relief * Mountain(n) > .25f) return SurfaceBiome.Highland;
            if (Region(n, 2.2f, 43) > .72f) return SurfaceBiome.RockField;
            if (Region(n, 1.9f, 53) > .63f) return SurfaceBiome.CrystalSteppe;
            if (Region(n, 2.4f, 59) > .63f) return SurfaceBiome.TentacleJungle;
            if (Region(n, 2.1f, 61) > .64f) return SurfaceBiome.SporeFields;
            if (Region(n, 2.6f, 47) > .66f) return SurfaceBiome.MushroomForest;
            return SurfaceBiome.Meadow;
        }

        /// <summary>
        /// Mountain lake (pump) near the landing site plus large lakes (radius 24-40 m) away from the landing cap, the
        /// crystal cave and each other (generator 6).
        /// </summary>
        private void AddLakes()
        {
            lakes.Add(new LakeBasin(LakeDirection, 12, 4.5f));
            int wanted = Mathf.RoundToInt(radius / 30f);
            for (int attempt = 0; lakes.Count < wanted + 1 && attempt < wanted * 20; attempt++)
            {
                Vector3 direction = RandomDirection(attempt, 71);
                float size = Mathf.Lerp(24, 40, UnitHash(attempt, 0, 0, 72));
                if (Vector3.Angle(direction, Vector3.up) < 42 || Vector3.Angle(direction, CrystalDirection) < 28) continue;
                bool clear = true;
                foreach (var other in lakes)
                    if ((direction - other.Direction).magnitude * radius < (size + other.Radius) * 2.4f) clear = false;
                if (!clear) continue;
                lakes.Add(new LakeBasin(direction, size, Mathf.Lerp(5, MaxLakeDepth, UnitHash(attempt, 0, 0, 73))));
            }
        }

        /// <summary>True for a planet-local direction inside a lake basin (within its radius).</summary>
        public bool InLakeBasin(Vector3 direction, out int lake)
        {
            Vector3 n = direction.normalized;
            for (lake = 0; lake < lakes.Count; lake++)
                if ((n - lakes[lake].Direction).magnitude * radius < lakes[lake].Radius) return true;
            lake = -1;
            return false;
        }

        /// <summary>Soil thickness of a biome: rock fields show bare stone, highlands a thin turf.</summary>
        public float SoilDepthAt(Vector3 direction) => BiomeAt(direction) switch
        {
            SurfaceBiome.RockField => .4f,
            SurfaceBiome.Highland => 1.2f,
            SurfaceBiome.MushroomForest => soilDepth + .5f,
            SurfaceBiome.CrystalSteppe => 1f,
            SurfaceBiome.TentacleJungle => soilDepth + .5f,
            _ => soilDepth
        };

        public float Depth(Vector3 p) => SurfaceRadius(p) - p.magnitude;

        /// <summary>Highest and lowest possible surface radius.</summary>
        private float Highest => radius + amplitude + mountainHeight;
        private float Lowest => radius - amplitude - MaxLakeDepth - .5f;

        /// <summary>
        /// Conservative content of an axis-aligned box (planet-local metres): air when every point lies above the
        /// highest possible surface, solid when every point lies below the lowest one and no carved cave can reach it,
        /// otherwise mixed.
        /// </summary>
        public ChunkFill Classify(Vector3 min, Vector3 max)
        {
            Vector3 centre = (min + max) * .5f, half = (max - min) * .5f;
            float near = new Vector3(Mathf.Max(0, Mathf.Abs(centre.x) - half.x), Mathf.Max(0, Mathf.Abs(centre.y) - half.y),
                Mathf.Max(0, Mathf.Abs(centre.z) - half.z)).magnitude;
            float far = new Vector3(Mathf.Abs(centre.x) + half.x, Mathf.Abs(centre.y) + half.y, Mathf.Abs(centre.z) + half.z).magnitude;
            if (near > Highest + .5f) return ChunkFill.Air;
            if (far >= Lowest - .5f) return ChunkFill.Mixed;
            float reach = half.magnitude;
            Vector3Int a = Bucket(min - Vector3.one), b = Bucket(max + Vector3.one);
            for (int x = a.x; x <= b.x; x++)
            for (int y = a.y; y <= b.y; y++)
            for (int z = a.z; z <= b.z; z++)
            {
                int index = BucketIndex(x, y, z);
                if (index < 0 || buckets[index] == null) continue;
                foreach (int i in buckets[index])
                {
                    var carve = carves[i];
                    if (Mathf.Sqrt(SegmentDistanceSquared(centre, carve.A, carve.B)) < reach + carve.Radius + .5f) return ChunkFill.Mixed;
                }
            }
            return ChunkFill.Solid;
        }

        public float Density(Vector3 p) => Density(p, out _);

        /// <summary>Density and the depth below the local surface (computed once, reused by the chunk sampler).</summary>
        public float Density(Vector3 p, out float depth)
        {
            depth = Depth(p);
            if (depth < -1) return depth;
            var near = CarvesNear(p);
            if (near == null) return depth;
            float density = depth;
            foreach (int i in near)
            {
                var carve = carves[i];
                density = Mathf.Min(density, Mathf.Sqrt(SegmentDistanceSquared(p, carve.A, carve.B)) - carve.Radius);
            }
            return density;
        }

        public MaterialId MaterialAt(Vector3 p)
        {
            if (Density(p) <= 0) return MaterialId.None;
            return SolidMaterial(p);
        }

        // Called on known solid samples by the chunker.
        internal MaterialId SolidMaterial(Vector3 p) => SolidMaterial(p, Depth(p));

        internal MaterialId SolidMaterial(Vector3 p, float depth)
        {
            if (depth <= soilDepth + .5f && depth <= SoilDepthAt(p)) return MaterialId.Soil;
            // Accessible seams in the landing gallery lead prospectors towards the deeper chamber.
            if ((p - (passage[4] - Vector3.right * tunnelRadius)).sqrMagnitude < 5) return MaterialId.CopperOre;
            if ((p - (chamber + Vector3.right * (tunnelRadius + 1.4f))).sqrMagnitude < 5) return MaterialId.Quartz;
            // Cave walls: crystal caverns glitter with crystal and quartz, gallery chambers with some quartz.
            var near = CarvesNear(p);
            if (near != null)
                foreach (int i in near)
                {
                    var carve = carves[i];
                    if (carve.Kind != CarveKind.CrystalCavern && carve.Kind != CarveKind.Chamber) continue;
                    float shell = Vector3.Distance(p, carve.A) - carve.Radius;
                    if (shell >= (carve.Kind == CarveKind.CrystalCavern ? 1.6f : 1.2f)) continue;
                    Vector3Int facet = Vector3Int.FloorToInt(p / 1.5f);
                    float sparkle = UnitHash(facet.x, facet.y, facet.z, 7);
                    if (carve.Kind == CarveKind.CrystalCavern)
                    {
                        if (sparkle < 0.45f) return MaterialId.Crystal;
                        if (sparkle < 0.7f) return MaterialId.Quartz;
                    }
                    else if (depth > 4 && sparkle < .3f) return MaterialId.Quartz;
                }
            if (p.magnitude < CoreRadius) return MaterialId.CoreMaterial;
            if (depth < oreDepth)
            {
                // Act 1: copper lies close to the surface.
                Vector3Int shallow = Vector3Int.FloorToInt(p / 5);
                if (depth > 2.5f && UnitHash(shallow.x, shallow.y, shallow.z, 15) < .2f)
                {
                    Vector3 core = (Vector3)(shallow * 5) + Vector3.one * 2.5f;
                    if ((p - core).sqrMagnitude < 2.2f) return MaterialId.CopperOre;
                }
                return MaterialId.Stone;
            }
            if ((p - chamberVein).sqrMagnitude < 2.4f) return MaterialId.IronOre;
            if (depth > AlienDepth)
            {
                Vector3Int deep = Vector3Int.FloorToInt(p / 9);
                if (UnitHash(deep.x, deep.y, deep.z, 11) < .06f)
                {
                    Vector3 pocket = (Vector3)(deep * 9) + Vector3.one * 4.5f;
                    if ((p - pocket).sqrMagnitude < 1.9f) return MaterialId.AlienAlloy;
                }
            }
            if (depth > TitaniumDepth)
            {
                Vector3Int seam = Vector3Int.FloorToInt(p / 5);
                float metal = UnitHash(seam.x, seam.y, seam.z, 12);
                if (metal < .16f)
                {
                    Vector3 core = (Vector3)(seam * 5) + Vector3.one * 2.5f;
                    Vector3 off = p - core;
                    off.y *= 1.6f;
                    bool gold = depth > GoldDepth && metal < .05f;
                    if (off.sqrMagnitude < (gold ? 1.3f : 2.2f)) return gold ? MaterialId.Gold : MaterialId.Titanium;
                }
            }
            Vector3Int key = Vector3Int.FloorToInt(p / 6);
            // Below the rock-zone depth iron veins are twice as frequent (Felszone).
            float chance = depth > RockZoneDepth ? Mathf.Min(0.6f, oreChance * 2) : oreChance;
            if (UnitHash(key.x, key.y, key.z) >= chance) return MaterialId.Stone;
            Vector3 offset = new Vector3(UnitHash(key.x, key.y, key.z, 1),
                UnitHash(key.x, key.y, key.z, 2), UnitHash(key.x, key.y, key.z, 3));
            Vector3 delta = p - ((Vector3)(key * 6) + Vector3.one * 2 + offset * 2);
            delta.y *= 1.35f;
            if (delta.sqrMagnitude >= 3.2f) return MaterialId.Stone;
            float mineral = UnitHash(key.x, key.y, key.z, 4);
            if (mineral < 0.36f) return MaterialId.CopperOre;
            return mineral < 0.60f ? MaterialId.Quartz : MaterialId.IronOre;
        }

        private static float SegmentDistanceSquared(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 segment = b - a;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < 1e-6f) return (p - a).sqrMagnitude;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, segment) / lengthSquared);
            return (p - a - segment * t).sqrMagnitude;
        }

        private float UnitHash(int x, int y, int z, int salt = 0)
        {
            unchecked
            {
                uint h = (uint)seed ^ (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u
                    ^ (uint)z * 0xcb1ab31fu ^ (uint)salt * 0x165667b1u;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                return (h ^ (h >> 16)) % 16777216u / 16777216f;
            }
        }
    }
}
