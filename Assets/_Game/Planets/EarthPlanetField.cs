using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>What a box of cells contains, decided conservatively from field bounds (chunk storage).</summary>
    public enum ChunkFill : byte { Air, Solid, Mixed }

    /// <summary>
    /// Surface regions of generator 5 (Spieldesign §4); vegetation, decoration and the soil layer follow them. The values are
    /// stored in baked worlds and as index / 16 in the terrain's vertex colour: append only, at most 15.
    /// </summary>
    public enum SurfaceBiome : byte
    {
        Meadow, Highland, MushroomForest, RockField, Shore, CrystalSteppe, GlowMarsh, TentacleJungle, SporeFields,
        /// <summary>Primeval forest of the overgrown planet (generator 9), the most common biome.</summary>
        DeepForest = 9
    }

    public static class SurfaceBiomes
    {
        /// <summary>Number of biomes; tables with a row per biome are this long.</summary>
        public const int Count = (int)SurfaceBiome.DeepForest + 1;

        /// <summary>Biomes with a closed stand of plants one has to cut through (the far view shows them as canopy).</summary>
        public static bool IsForest(SurfaceBiome biome) => biome == SurfaceBiome.DeepForest || biome == SurfaceBiome.MushroomForest ||
            biome == SurfaceBiome.TentacleJungle || biome == SurfaceBiome.GlowMarsh || biome == SurfaceBiome.SporeFields;
    }

    /// <summary>A lake basin: centre direction (unit), radius of the basin in metres and its depth below the rim.</summary>
    public readonly struct LakeBasin
    {
        public readonly Vector3 Direction;
        public readonly float Radius, Depth;
        /// <summary>Water line (radius from the centre); NaN = the field's common <see cref="EarthPlanetField.WaterLevel"/>.</summary>
        public readonly float Level;
        public readonly WaterKind Kind;
        public readonly string Name;

        public LakeBasin(Vector3 direction, float radius, float depth, float level = float.NaN, WaterKind kind = WaterKind.Lake, string name = null)
        {
            Direction = direction.normalized;
            Radius = radius;
            Depth = depth;
            Level = level;
            Kind = kind;
            Name = name;
        }
    }

    /// <summary>Underground places of generator 7 that get their own props (decoration) and tests.</summary>
    public enum CaveFeature : byte { Hall, Dome, Ruin, HeartView }

    /// <summary>One underground place: centre and frame in planet-local metres, rough radius of its open space.</summary>
    public readonly struct UndergroundPlace
    {
        public readonly Vector3 Centre, Up, Forward;
        public readonly float Radius;
        public readonly CaveFeature Kind;

        public UndergroundPlace(Vector3 centre, Vector3 up, Vector3 forward, float radius, CaveFeature kind)
        {
            Centre = centre;
            Up = up.normalized;
            Forward = forward.normalized;
            Radius = radius;
            Kind = kind;
        }
    }

    /// <summary>
    /// The planet as an immutable density field in planet-local metres (positive = solid), generator 9: a 120-m world
    /// (ENTSCHEIDUNGEN.md #67/#69) with meadows, hills and mountain ridges, mushroom forests, rock fields, the lake,
    /// a network of galleries with chambers, deep crystal caverns and ores layered by depth in act order (copper near
    /// the surface, iron in the rock zone, titanium, gold and alien alloy deeper, core material at the centre). The
    /// landing gallery, the lake and the crystal cave with its shaft keep their places from the prototype planet.
    /// Generator 7 adds the underworld (<see cref="UnderworldPlan"/>): mid-depth cave systems, giant domes, alien ruins,
    /// ore nests, a chamber with a window down to the indestructible planet heart (<see cref="HeartRadius"/>).
    /// Generator 8 doubles the heart of large planets and moves the core shell outwards (the elevator ends on the heart).
    /// Generator 9 overgrows the planet: primeval forest instead of open meadow (<see cref="SurfaceBiome.DeepForest"/>).
    /// Carved volumes are capsules kept in a coarse bucket grid so a sample only tests the caves near it.
    /// The field has no mutable random state; every value depends on the seed and the position only.
    /// </summary>
    public sealed class EarthPlanetField
    {
        public const int GeneratorVersion = 9;
        /// <summary>
        /// Radius (m) of the indestructible planet heart at the centre, inside the minable core-material shell. Exact on
        /// every planet whose core is large enough (radius from 222 m, so the live world); smaller test planets shrink it
        /// to 60 % of their core radius, see <see cref="PlanetHeartRadius"/>.
        /// </summary>
        public const float HeartRadius = 20f;
        /// <summary>Depth bands (m below the local surface) of the underworld tiers on the coast planet.</summary>
        public const float MidCaveMinDepth = 40, MidCaveMaxDepth = 90, DomeMinDepth = 100, DomeMaxDepth = 220;
        /// <summary>Direction of the crystal cave, far from the landing site.</summary>
        public static readonly Vector3 CrystalDirection = new Vector3(0.55f, -0.6f, 0.58f).normalized;
        public const float CrystalCaveRadius = 4.6f, CrystalDepth = 15, ShaftRadius = 1.7f, RockZoneDepth = 13;
        /// <summary>Act-order depth bands (m below the local surface) of the deeper resources.</summary>
        public const float TitaniumDepth = 28, GoldDepth = 42, AlienDepth = 55;
        public static readonly Vector3 LakeDirection = new Vector3(-0.34f, 1, 0.16f).normalized;
        private const float BucketSize = 16;

        /// <summary>Kind of a carved capsule; stored as a byte in baked worlds (append only).</summary>
        internal enum CarveKind : byte { Gallery, Chamber, CrystalCavern, Shaft, Dome, Hall, HeartView }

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
        public float WaterLevel => baked != null ? seaLevel : radius - 1.2f;
        private readonly float seaLevel;
        /// <summary>Index into <see cref="Lakes"/> of the sea, or -1 (procedural planets have no sea).</summary>
        public int SeaIndex { get; } = -1;
        private const float MaxLakeDepth = 8;
        private readonly int bucketMin, bucketSpan;
        private readonly BakedWorld baked;
        /// <summary>The baked base world, or null for the procedural generator (tests, older settings).</summary>
        public BakedWorld Baked => baked;
        private readonly Vector3 spawnDirection, crystalUp;
        private readonly List<(BakedWorld.Box box, Quaternion inverse)> boxes = new List<(BakedWorld.Box, Quaternion)>();
        private readonly List<BakedWorld.Vein> veins = new List<BakedWorld.Vein>();

        public int Extent => baked != null ? Mathf.CeilToInt(radius + baked.GlobalMax + 2)
            : Mathf.CeilToInt(radius + amplitude + mountainHeight + 1);
        public Vector3 SpawnDirection => baked != null ? spawnDirection : new Vector3(0, radius, -7).normalized;
        /// <summary>Full water line of the mountain lake (index 0 of <see cref="Lakes"/>). Not the sea: see <see cref="WaterLevel"/>.</summary>
        [System.Obsolete("Misleading name: this is the mountain lake's level. Use LevelOf(0), or WaterLevels for the current level.")]
        public float WaterRadius => LevelOf(0);
        /// <summary>Direction of the pump lake (index 0 of <see cref="Lakes"/>).</summary>
        public Vector3 PumpLakeDirection => lakes[0].Direction;
        /// <summary>Up direction of the crystal cave (the confetti mushroom stands on its floor).</summary>
        public Vector3 CrystalUp => baked != null ? crystalUp : CrystalDirection;
        /// <summary>Water line of a basin of <see cref="Lakes"/>.</summary>
        public float LevelOf(int lake) => float.IsNaN(lakes[lake].Level) ? WaterLevel : lakes[lake].Level;
        public float Radius => radius;
        /// <summary>Radius of the glowing core-material ball at the planet centre.</summary>
        public float CoreRadius => CoreRadiusFor(radius);
        /// <summary>
        /// Core radius of a planet of the given mean radius (same rule for bakes and procedural planets): 15 % of the radius,
        /// on large planets so much that 279 m of crust remain (61 m at the live world's 340 m, around the 20-m heart).
        /// Planets up to 328 m keep the 15 % rule.
        /// </summary>
        // Nested on purpose: Mathf.Max with three values allocates an array, and this runs for every sampled cell.
        public static float CoreRadiusFor(float planetRadius) => Mathf.Max(Mathf.Max(6.5f, planetRadius * .15f), planetRadius - MaxCrust);
        /// <summary>Thickest crust (m) between surface and core shell.</summary>
        public const float MaxCrust = 279f;
        /// <summary>Heart radius of a planet: <see cref="HeartRadius"/>, at most 60 % of the core radius.</summary>
        public static float HeartRadiusFor(float planetRadius) => Mathf.Min(HeartRadius, CoreRadiusFor(planetRadius) * .6f);
        private readonly float heartRadius;
        /// <summary>Radius of this planet's indestructible heart (20 m on the live world).</summary>
        public float PlanetHeartRadius => heartRadius;
        /// <summary>True for a planet-local point inside the indestructible heart (cells: test the cell centre).</summary>
        public bool IsHeart(Vector3 p) => p.sqrMagnitude < heartRadius * heartRadius;
        private readonly bool hasSolidBoxes;
        private readonly List<UndergroundPlace> places = new List<UndergroundPlace>();
        /// <summary>Halls, domes, ruins and the heart-view chamber of the underworld (generator 7).</summary>
        public IReadOnlyList<UndergroundPlace> UndergroundPlaces => places;
        /// <summary>Number of carved capsules (galleries, chambers, caverns, shafts).</summary>
        public int CarveCount => carves.Count;
        private readonly List<Vector3> entrances = new List<Vector3>();
        private readonly List<(Vector3 centre, float radius)> caverns = new List<(Vector3, float)>();
        /// <summary>Surface directions where generated galleries open (cave entrance props).</summary>
        public IReadOnlyList<Vector3> GalleryEntrances => entrances;
        /// <summary>Crystal caverns (centre, radius), the original crystal cave first.</summary>
        public IReadOnlyList<(Vector3 centre, float radius)> CrystalCaverns => caverns;

        /// <summary>
        /// Field of a baked base world (Küstenplanet). Lake order: index 0 is the pump lake (mountain lake), then the
        /// other lakes, the sea last, so code written for "lake 0 = pumped lake" keeps working.
        /// </summary>
        public EarthPlanetField(BakedWorld world)
        {
            baked = world ?? throw new System.ArgumentNullException(nameof(world));
            seed = world.Seed;
            radius = world.Radius;
            heartRadius = HeartRadiusFor(radius);
            amplitude = 0;
            frequency = 6;
            tunnelRadius = 2.8f;
            soilDepth = 2.5f;
            oreDepth = 7;
            oreChance = .28f;
            mountainHeight = 0;
            phases = new Vector3(UnitHash(1, 0, 0), UnitHash(0, 1, 0), UnitHash(0, 0, 1)) * (2 * Mathf.PI);
            world.HeightRange(Vector3.one, Vector3.one * 2, out _, out _);
            int mountain = world.WaterIndex(CoastWorldGenerator.MountainLakeName);
            var order = new List<int>();
            if (mountain >= 0) order.Add(mountain);
            for (int i = 0; i < world.Water.Count; i++) if (i != mountain && world.Water[i].Kind == WaterKind.Lake) order.Add(i);
            for (int i = 0; i < world.Water.Count; i++) if (world.Water[i].Kind == WaterKind.Sea) order.Add(i);
            waterToLake = new int[world.Water.Count];
            seaLevel = radius;
            foreach (int i in order)
            {
                var body = world.Water[i];
                waterToLake[i] = lakes.Count;
                if (body.Kind == WaterKind.Sea) { SeaIndex = lakes.Count; seaLevel = body.Level; }
                lakes.Add(new LakeBasin(body.Centre, body.Extent, body.Level - body.Bed, body.Level, body.Kind, body.Name));
            }
            spawnDirection = world.TryGetSite("spawn", out var spawn) ? spawn.Position.normalized : Vector3.up;
            crystalUp = world.TryGetSite("crystal", out var crystal) ? crystal.Position.normalized : CrystalDirection;
            passage = null;
            foreach (var c in world.Carves)
            {
                var kind = (CarveKind)c.Kind;
                carves.Add(new Carve(c.A, c.B, c.Radius, kind));
                if (kind == CarveKind.CrystalCavern) caverns.Add((c.A, c.Radius));
            }
            if (caverns.Count > 0) crystalCave = caverns[0].centre;
            foreach (var site in world.Sites) if (site.Name == "cave.entrance" || site.Name == "cave.first") entrances.Add(site.Position.normalized);
            foreach (var box in world.Boxes) boxes.Add((box, Quaternion.Inverse(box.Rotation)));
            foreach (var box in world.Boxes) if (box.Kind == BoxKind.Solid) hasSolidBoxes = true;
            veins.AddRange(world.Veins);
            StarterOre.AddTo(world, veins);
            bucketMin = Mathf.FloorToInt(-Extent / BucketSize) - 1;
            bucketSpan = Mathf.CeilToInt(2 * Extent / BucketSize) + 3;
            buckets = new List<int>[bucketSpan * bucketSpan * bucketSpan];
            FillBuckets();
            CollectPlaces();
        }

        private const int BoxTag = 1 << 20, VeinTag = 1 << 21;

        /// <summary>Registers every carve, box and vein in the buckets it can reach.</summary>
        private void FillBuckets()
        {
            for (int i = 0; i < carves.Count; i++) AddToBuckets(i, carves[i].A, carves[i].B, carves[i].Radius);
            // Boxes and veins also mark their buckets (index offset) so classification and material lookups stay local.
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i].box;
                float reach = b.Half.magnitude;
                AddToBuckets(BoxTag + i, b.Centre, b.Centre, reach);
            }
            for (int i = 0; i < veins.Count; i++) AddToBuckets(VeinTag + i, veins[i].A, veins[i].B, veins[i].Radius);
        }

        /// <summary>Halls, domes and the heart-view chamber from their carves; deep air boxes are alien ruins.</summary>
        private void CollectPlaces()
        {
            foreach (var c in carves)
            {
                CaveFeature kind;
                if (c.Kind == CarveKind.Hall) kind = CaveFeature.Hall;
                else if (c.Kind == CarveKind.Dome) kind = CaveFeature.Dome;
                else if (c.Kind == CarveKind.HeartView) kind = CaveFeature.HeartView;
                else continue;
                Vector3 centre = (c.A + c.B) * .5f;
                Vector3 up = centre.normalized;
                Vector3 forward = Vector3.ProjectOnPlane(c.B - c.A, up);
                if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Mathf.Abs(up.z) < .9f ? Vector3.forward : Vector3.right, up);
                places.Add(new UndergroundPlace(centre, up, forward, c.Radius, kind));
            }
            foreach (var (box, _) in boxes)
                if (box.Kind == BoxKind.Air && Depth(box.Centre) > 20)
                    places.Add(new UndergroundPlace(box.Centre, box.Rotation * Vector3.up, box.Rotation * Vector3.forward,
                        Mathf.Max(box.Half.x, box.Half.z), CaveFeature.Ruin));
        }
        private readonly int[] waterToLake;

        /// <summary>Lake (index into <see cref="Lakes"/>) of a water body of the baked world (index into <see cref="BakedWorld.Water"/>).</summary>
        public int LakeOfWater(int water) => waterToLake[water];

        private void AddToBuckets(int tag, Vector3 a, Vector3 b, float reach)
        {
            Vector3 low = Vector3.Min(a, b) - Vector3.one * (reach + 2);
            Vector3 high = Vector3.Max(a, b) + Vector3.one * (reach + 2);
            Vector3Int lo = Bucket(low), hi = Bucket(high);
            for (int x = lo.x; x <= hi.x; x++)
            for (int y = lo.y; y <= hi.y; y++)
            for (int z = lo.z; z <= hi.z; z++)
            {
                int index = BucketIndex(x, y, z);
                if (index < 0) continue;
                (buckets[index] ??= new List<int>(4)).Add(tag);
            }
        }

        private ShoreMap shore;
        /// <summary>Beaches and sea floor for the terrain look (built on first use, about one face row per core at a time).</summary>
        public ShoreMap Shore => shore ??= new ShoreMap(this);

        /// <summary>Index into <see cref="Lakes"/> of the water body a direction drains into (baked worlds), or -1.</summary>
        public int WaterBodyAt(Vector3 direction)
        {
            if (baked == null) return InLakeBasin(direction, out int lake) ? lake : -1;
            int body = baked.WaterAt(direction.normalized);
            return body < 0 ? -1 : waterToLake[body];
        }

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
            heartRadius = HeartRadiusFor(this.radius);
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
            FillBuckets();
            CollectPlaces();
        }

        /// <summary>Planets from this radius get the underworld tiers (mid systems, domes, ruins, heart view).</summary>
        public const int UnderworldMinimumRadius = 100;

        /// <summary>
        /// Galleries from surface entrances (and some blind ones) winding down to chambers, plus deep crystal caverns.
        /// Nothing is carved within 25° of the landing site, so the base stands on untouched ground. Generator 7 doubles
        /// the galleries and adds a scaled underworld (same code as the coast bake) on planets from 100 m.
        /// </summary>
        private void AddCaveNetwork()
        {
            Vector3 spawn = SpawnDirection;
            int galleries = Mathf.RoundToInt(radius / 6f), cavernCount = Mathf.Max(1, Mathf.RoundToInt(radius / 30f));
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
            if (radius >= UnderworldMinimumRadius) AddUnderworld(spawn);
        }

        /// <summary>The underworld of the coast bake, scaled to a procedural planet (mid systems at 27-60 % of the
        /// radius, domes at 68-74 %, i.e. 40-90 m and 102-111 m on the 150-m test planet).</summary>
        private void AddUnderworld(Vector3 spawn)
        {
            float scale = radius / 150f;
            bool Clear(Vector3 d, float margin)
            {
                if (Vector3.Angle(d, spawn) < 30 || Vector3.Angle(d, CrystalDirection) < 15) return false;
                foreach (var lake in lakes) if ((d - lake.Direction).magnitude * radius < lake.Radius * 1.4f + margin) return false;
                return true;
            }
            var plan = new UnderworldPlan
            {
                CoreRadius = CoreRadius, HeartRadius = heartRadius,
                Systems = Mathf.Max(1, Mathf.RoundToInt(radius / 50f)), Domes = Mathf.Max(1, Mathf.RoundToInt(radius / 75f)),
                MidMin = radius * .27f, MidMax = radius * .6f, DomeMin = radius * .68f, DomeMax = radius * .74f,
                DomeRadiusMin = 8 * scale, DomeRadiusMax = 11 * scale, Size = Mathf.Clamp(scale, .7f, 1),
                Surface = SurfaceRadius, Clear = Clear,
                DeepClear = d => Vector3.Angle(d, spawn) >= 35 && Vector3.Angle(d, CrystalDirection) >= 15,
                Hash = UnitHash,
                Carve = (a, b, r, k) =>
                {
                    var kind = (CarveKind)k;
                    carves.Add(new Carve(a, b, r, kind));
                    if (kind == CarveKind.CrystalCavern) caverns.Add((a, r));
                },
                AirBox = (c, q, h) => boxes.Add((new BakedWorld.Box { Centre = c, Rotation = q, Half = h, Kind = BoxKind.Air, Material = BoxMaterial.Field },
                    Quaternion.Inverse(q))),
                Vein = (a, b, r, m) => veins.Add(new BakedWorld.Vein { A = a, B = b, Radius = r, Material = m }),
                Entrance = (d, _) => entrances.Add(d.normalized),
            };
            plan.Build();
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
            if (baked != null) return radius + baked.Height(direction.normalized);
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
            if (baked != null) return (SurfaceBiome)baked.BiomeAt(direction.normalized);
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
            if (Region(n, 1.9f, 53) > .69f) return SurfaceBiome.CrystalSteppe;
            if (Region(n, 2.4f, 59) > .63f) return SurfaceBiome.TentacleJungle;
            if (Region(n, 2.1f, 61) > .64f) return SurfaceBiome.SporeFields;
            if (Region(n, 2.6f, 47) > .66f) return SurfaceBiome.MushroomForest;
            // Generator 9: the rest is overgrown; meadows are small clearings (and the landing cap above).
            return Region(n, 7.5f, 67) > .8f ? SurfaceBiome.Meadow : SurfaceBiome.DeepForest;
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
            if (baked != null)
            {
                lake = WaterBodyAt(n);
                if (lake >= 0 && SurfaceRadius(n) < LevelOf(lake)) return true;
                lake = -1;
                return false;
            }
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
            SurfaceBiome.DeepForest => soilDepth + .5f,
            _ => soilDepth
        };

        public float Depth(Vector3 p) => SurfaceRadius(p) - p.magnitude;

        /// <summary>Highest and lowest possible surface radius.</summary>
        private float Highest => baked != null ? radius + baked.GlobalMax : radius + amplitude + mountainHeight;
        private float Lowest => baked != null ? radius + baked.GlobalMin : radius - amplitude - MaxLakeDepth - .5f;

        /// <summary>
        /// Lowest and highest surface radius any direction through the box (planet-local metres) can have: the baked
        /// tile bounds, or the field-wide extremes of the procedural generator. Read-only helper for the strata map;
        /// conservative like <see cref="Classify"/> (trusted for boxes up to one 16-m chunk, callers split larger ones).
        /// </summary>
        public void SurfaceRange(Vector3 min, Vector3 max, out float lowest, out float highest)
        {
            if (baked != null)
            {
                baked.HeightRange(min, max, out float low, out float high);
                lowest = radius + low;
                highest = radius + high;
                return;
            }
            lowest = Lowest;
            highest = Highest;
        }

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
            // Boxes reaching the planet heart are sampled, so the voxel grid can leave the heart out of the solid count.
            if (near < heartRadius + 1) return ChunkFill.Mixed;
            float highest = Highest, lowest = Lowest;
            if (baked != null)
            {
                baked.HeightRange(min, max, out float low, out float high);
                highest = radius + high;
                lowest = radius + low;
            }
            if (near > highest + 1.5f && !NearTagged(min, max, true)) return ChunkFill.Air;
            if (far >= lowest - 1.5f) return ChunkFill.Mixed;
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
                    if (i >= VeinTag) continue;
                    if (i >= BoxTag)
                    {
                        var bx = boxes[i - BoxTag].box;
                        if (bx.Kind == BoxKind.Air && (centre - bx.Centre).magnitude < reach + bx.Half.magnitude + .5f) return ChunkFill.Mixed;
                        continue;
                    }
                    var carve = carves[i];
                    if (Mathf.Sqrt(SegmentDistanceSquared(centre, carve.A, carve.B)) < reach + carve.Radius + .5f) return ChunkFill.Mixed;
                }
            }
            return ChunkFill.Solid;
        }

        /// <summary>True if a solid box (sediment plug) reaches into the box (it may stick out above the surface).</summary>
        private bool NearTagged(Vector3 min, Vector3 max, bool solidBoxes)
        {
            if (boxes.Count == 0) return false;
            Vector3 centre = (min + max) * .5f;
            float reach = ((max - min) * .5f).magnitude;
            foreach (var (b, _) in boxes)
                if (b.Kind == BoxKind.Solid == solidBoxes && (centre - b.Centre).magnitude < reach + b.Half.magnitude + .5f) return true;
            return false;
        }

        /// <summary>Signed distance to an oriented box (negative inside).</summary>
        private static float BoxDistance(Vector3 p, in BakedWorld.Box box, Quaternion inverse)
        {
            Vector3 q = inverse * (p - box.Centre);
            Vector3 d = new Vector3(Mathf.Abs(q.x) - box.Half.x, Mathf.Abs(q.y) - box.Half.y, Mathf.Abs(q.z) - box.Half.z);
            Vector3 outside = Vector3.Max(d, Vector3.zero);
            return outside.magnitude + Mathf.Min(Mathf.Max(d.x, Mathf.Max(d.y, d.z)), 0);
        }

        /// <summary>Surface gradient (rise per metre) above which a baked world shows rock (about 48 degrees).</summary>
        public const float SteepRock = 1.1f;
        private float SpawnClearCos => Mathf.Cos(14f / radius);

        /// <summary>Largest surface rise per metre round a point of a baked world (finite differences over ±1 m).</summary>
        public float Steepness(Vector3 p)
        {
            Vector3 n = p.normalized;
            Vector3 t1 = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized, t2 = Vector3.Cross(n, t1);
            float r = radius;
            float a = baked.Height((n * r + t1).normalized) - baked.Height((n * r - t1).normalized);
            float b = baked.Height((n * r + t2).normalized) - baked.Height((n * r - t2).normalized);
            return Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) * .5f;
        }

        public float Density(Vector3 p) => Density(p, out _);

        /// <summary>Density and the depth below the local surface (computed once, reused by the chunk sampler).</summary>
        public float Density(Vector3 p, out float depth)
        {
            depth = Depth(p);
            // Only solid boxes (sediment plugs) can make air above the surface solid.
            if (depth < -1 && !hasSolidBoxes) return depth;
            var near = CarvesNear(p);
            if (near == null) return depth;
            float density = depth;
            if (boxes.Count > 0)
                foreach (int i in near)
                    if (i >= BoxTag && i < VeinTag && boxes[i - BoxTag].box.Kind == BoxKind.Solid)
                        density = Mathf.Max(density, -BoxDistance(p, boxes[i - BoxTag].box, boxes[i - BoxTag].inverse));
            if (density < -1) return density;
            foreach (int i in near)
            {
                if (i >= VeinTag) continue;
                if (i >= BoxTag)
                {
                    var (box, inverse) = boxes[i - BoxTag];
                    if (box.Kind == BoxKind.Air) density = Mathf.Min(density, BoxDistance(p, box, inverse));
                    continue;
                }
                var carve = carves[i];
                density = Mathf.Min(density, Mathf.Sqrt(SegmentDistanceSquared(p, carve.A, carve.B)) - carve.Radius);
            }
            // The planet heart is never carved: a cave reaching it (the heart-view window) ends on its smooth sphere.
            float heartReach = heartRadius + 1;
            if (p.sqrMagnitude < heartReach * heartReach) density = Mathf.Max(density, heartRadius - p.magnitude);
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
            if (p.sqrMagnitude < heartRadius * heartRadius) return MaterialId.PlanetHeart;
            var near = CarvesNear(p);
            if (near != null && (veins.Count > 0 || boxes.Count > 0))
                foreach (int i in near)
                {
                    if (i >= VeinTag)
                    {
                        var vein = veins[i - VeinTag];
                        if (SegmentDistanceSquared(p, vein.A, vein.B) < vein.Radius * vein.Radius) return vein.Material;
                    }
                    else if (i >= BoxTag)
                    {
                        var (box, inverse) = boxes[i - BoxTag];
                        if (box.Kind != BoxKind.Solid || box.Material != BoxMaterial.Sediment || BoxDistance(p, box, inverse) > 0) continue;
                        // Dry harbour-mud sediment with copper-green streaks.
                        Vector3 q = inverse * (p - box.Centre);
                        float streak = Mathf.Sin(q.x * 1.7f + q.y * 2.3f) + Mathf.Sin(q.y * 3.1f - q.x * .9f + q.z);
                        return streak > 1.25f ? MaterialId.CopperOre : MaterialId.Soil;
                    }
                }
            // Baked worlds: steep faces (cliffs, trench walls, basalt walls) show bare rock instead of turf ledges.
            if (depth <= soilDepth + .5f && depth <= SoilDepthAt(p) && (baked == null || Steepness(p) < SteepRock)) return MaterialId.Soil;
            // Accessible seams in the landing gallery lead prospectors towards the deeper chamber.
            if (passage != null)
            {
                if ((p - (passage[4] - Vector3.right * tunnelRadius)).sqrMagnitude < 5) return MaterialId.CopperOre;
                if ((p - (chamber + Vector3.right * (tunnelRadius + 1.4f))).sqrMagnitude < 5) return MaterialId.Quartz;
            }
            // Cave walls: crystal caverns glitter with crystal and quartz, gallery chambers and halls with some quartz,
            // domes with scattered crystal, the heart-view chamber with crystal above the core shell.
            if (near != null)
                foreach (int i in near)
                {
                    if (i >= BoxTag) continue;
                    var carve = carves[i];
                    var kind = carve.Kind;
                    if (kind == CarveKind.Gallery || kind == CarveKind.Shaft) continue;
                    float shell = Mathf.Sqrt(SegmentDistanceSquared(p, carve.A, carve.B)) - carve.Radius;
                    if (shell >= (kind == CarveKind.CrystalCavern ? 1.6f : kind == CarveKind.Dome ? 1.5f : 1.2f)) continue;
                    Vector3Int facet = Vector3Int.FloorToInt(p / 1.5f);
                    float sparkle = UnitHash(facet.x, facet.y, facet.z, 7);
                    if (kind == CarveKind.CrystalCavern)
                    {
                        if (sparkle < 0.45f) return MaterialId.Crystal;
                        if (sparkle < 0.7f) return MaterialId.Quartz;
                    }
                    else if (kind == CarveKind.Dome)
                    {
                        if (sparkle < .12f) return MaterialId.Crystal;
                        if (sparkle < .26f) return MaterialId.Quartz;
                    }
                    else if (kind == CarveKind.HeartView)
                    {
                        // The floor cuts into the glowing core shell and stays core material.
                        if (p.magnitude >= CoreRadius && sparkle < .5f) return MaterialId.Crystal;
                    }
                    else if (depth > 4 && sparkle < .3f) return MaterialId.Quartz;
                }
            if (p.magnitude < CoreRadius) return MaterialId.CoreMaterial;
            // Baked worlds: the landing spot itself is plain soil and stone (the first contract); the placed ore veins
            // round the base and in the first gallery are the easy finds.
            if (baked != null && depth < oreDepth + 2 && Vector3.Dot(p.normalized, spawnDirection) > SpawnClearCos) return MaterialId.Stone;
            // Ore provinces (#257): every deposit takes the biome of the surface above its centre and the layer of its
            // centre (OreDistribution). The biome is looked up only for cells that passed the cheap hash and shape tests.
            if (depth < oreDepth)
            {
                // Act 1: copper (or quartz) pockets close to the surface, richest under mushroom forest and meadows.
                Vector3Int shallow = Vector3Int.FloorToInt(p / 5);
                float roll = UnitHash(shallow.x, shallow.y, shallow.z, 15);
                if (depth > 2.5f && roll < .2f * OreDistribution.MaxRichness + (baked != null ? StarterOre.PocketBonus : 0))
                {
                    Vector3 core = (Vector3)(shallow * 5) + Vector3.one * 2.5f;
                    if ((p - core).sqrMagnitude < 2.2f)
                    {
                        // Start region (#576): iron pockets on top of the usual ones.
                        float extra = StarterOre.PocketBonus * StarterIron(core);
                        if (roll >= .2f * OreDistribution.MaxRichness + extra) return MaterialId.Stone;
                        var biome = BiomeAt(core);
                        float usual = .2f * OreDistribution.RichnessOf(biome);
                        if (roll < usual)
                            return OreDistribution.VeinMineral(biome, Stratum.Topsoil, UnitHash(shallow.x, shallow.y, shallow.z, 16));
                        if (roll < usual + extra) return MaterialId.IronOre;
                    }
                }
                return MaterialId.Stone;
            }
            if (passage != null && (p - chamberVein).sqrMagnitude < 2.4f) return MaterialId.IronOre;
            if (depth > AlienDepth)
            {
                Vector3Int deep = Vector3Int.FloorToInt(p / 9);
                float roll = UnitHash(deep.x, deep.y, deep.z, 11);
                if (roll < .06f * AlienCap)
                {
                    Vector3 pocket = (Vector3)(deep * 9) + Vector3.one * 4.5f;
                    if ((p - pocket).sqrMagnitude < 1.9f && roll < .06f * OreDistribution.Abundance(BiomeAt(pocket), MaterialId.AlienAlloy))
                        return MaterialId.AlienAlloy;
                }
            }
            if (depth > TitaniumDepth)
            {
                Vector3Int seam = Vector3Int.FloorToInt(p / 5);
                float metal = UnitHash(seam.x, seam.y, seam.z, 12);
                if (metal < MetalCap)
                {
                    Vector3 core = (Vector3)(seam * 5) + Vector3.one * 2.5f;
                    Vector3 off = p - core;
                    off.y *= 1.6f;
                    // Cheap shape test first (the larger titanium seam contains the gold nugget).
                    if (off.sqrMagnitude < 2.2f)
                    {
                        var biome = BiomeAt(core);
                        float gold = depth > GoldDepth ? .05f * OreDistribution.Abundance(biome, MaterialId.Gold) : 0;
                        if (metal < gold) { if (off.sqrMagnitude < 1.3f) return MaterialId.Gold; }
                        else if (metal < gold + .11f * OreDistribution.Abundance(biome, MaterialId.Titanium)) return MaterialId.Titanium;
                    }
                }
            }
            Vector3Int key = Vector3Int.FloorToInt(p / 6);
            // Below the rock-zone depth veins are twice as frequent (Felszone).
            float chance = depth > RockZoneDepth ? Mathf.Min(0.6f, oreChance * 2) : oreChance;
            float deposit = UnitHash(key.x, key.y, key.z);
            if (deposit >= chance * (OreDistribution.MaxRichness + (baked != null ? StarterOre.DepositBonus : 0))) return MaterialId.Stone;
            Vector3 offset = new Vector3(UnitHash(key.x, key.y, key.z, 1),
                UnitHash(key.x, key.y, key.z, 2), UnitHash(key.x, key.y, key.z, 3));
            Vector3 centre = (Vector3)(key * 6) + Vector3.one * 2 + offset * 2;
            Vector3 delta = p - centre;
            delta.y *= 1.35f;
            if (delta.sqrMagnitude >= 3.2f) return MaterialId.Stone;
            // Start region (#576): iron deposits on top of the usual ones.
            float bonus = StarterOre.DepositBonus * StarterIron(centre);
            if (deposit >= chance * (OreDistribution.MaxRichness + bonus)) return MaterialId.Stone;
            var province = BiomeAt(centre);
            float richness = OreDistribution.RichnessOf(province);
            if (deposit >= chance * richness) return deposit < chance * (richness + bonus) ? MaterialId.IronOre : MaterialId.Stone;
            // Layer of the deposit centre (radial offset from this point), so one deposit is one mineral.
            float centreDepth = Mathf.Max(oreDepth, depth + p.magnitude - centre.magnitude);
            return OreDistribution.VeinMineral(province, Strata.Classify(centreDepth, centre.magnitude), UnitHash(key.x, key.y, key.z, 4));
        }

        /// <summary>Strength of the start region's iron bonus at a deposit centre (baked worlds only).</summary>
        private float StarterIron(Vector3 centre) => baked != null ? StarterOre.IronBonus(centre, spawnDirection, radius) : 0;

        /// <summary>Highest alien-alloy and metal-seam roll any biome accepts (cells above are rejected without a biome lookup).</summary>
        private static readonly float AlienCap = MaxAbundance(MaterialId.AlienAlloy),
            MetalCap = .05f * MaxAbundance(MaterialId.Gold) + .11f * MaxAbundance(MaterialId.Titanium);

        private static float MaxAbundance(MaterialId ore)
        {
            float best = 0;
            for (int b = 0; b < SurfaceBiomes.Count; b++) best = Mathf.Max(best, OreDistribution.Abundance((SurfaceBiome)b, ore));
            return best;
        }

        /// <summary>Layer bounds of this planet (same rule as <see cref="StrataMap"/>). Computed per call: the chunker samples
        /// in parallel, a lazily cached struct could be read half written.</summary>
        public StrataProfile Strata => StrataProfile.For(radius, CoreRadius, heartRadius);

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

    /// <summary>
    /// The underworld of generator 7, shared by the coast bake (<see cref="CoastWorldGenerator"/>) and the procedural
    /// field so tests see the same kinds of places:
    /// * mid-depth cave systems: a long hall with 3-4 branching tunnels that end in chambers (some with gold/titanium
    ///   ore nests) or crystal grottos; most systems have a walkable ramp (about 27°) up to a surface entrance;
    /// * giant domes far below, joined by inclined shafts to the nearest hall and to each other;
    /// * alien ruins: straight air halls opening off some domes and deep halls, lined with alien-alloy pillars;
    /// * one chamber cut into the core shell below the deepest dome, with a window shaft down to the planet heart.
    /// Features keep a minimum spacing, which bounds the carves per 16-m bucket. Every choice comes from the seeded
    /// hash (no mutable random state), so a re-bake is byte-identical.
    /// </summary>
    internal sealed class UnderworldPlan
    {
        public float CoreRadius, HeartRadius;
        public int Systems, Domes;
        /// <summary>Depth bands (m below the local surface) and dome radii; Size scales halls, tunnels and ruins.</summary>
        public float MidMin, MidMax, DomeMin, DomeMax, DomeRadiusMin, DomeRadiusMax, Size = 1;
        /// <summary>Surface radius of a unit direction.</summary>
        public System.Func<Vector3, float> Surface;
        /// <summary>True if a unit direction may hold a feature (exclusion zones, water) with the given margin in metres.</summary>
        public System.Func<Vector3, float, bool> Clear;
        /// <summary>True if a unit direction is far enough from the elevator axis for deep features.</summary>
        public System.Func<Vector3, bool> DeepClear;
        /// <summary>Seeded hash in 0..1 of (x, y, z, salt).</summary>
        public System.Func<int, int, int, int, float> Hash;
        public System.Action<Vector3, Vector3, float, byte> Carve;
        public System.Action<Vector3, Quaternion, Vector3> AirBox;
        public System.Action<Vector3, Vector3, float, MaterialId> Vein;
        /// <summary>A ramp opens at the surface: unit direction and the walking direction out of it.</summary>
        public System.Action<Vector3, Vector3> Entrance;
        /// <summary>Optional named site (baked worlds): name, position, rotation.</summary>
        public System.Action<string, Vector3, Quaternion> Site;

        private const byte Gallery = (byte)EarthPlanetField.CarveKind.Gallery, Chamber = (byte)EarthPlanetField.CarveKind.Chamber,
            CrystalCavern = (byte)EarthPlanetField.CarveKind.CrystalCavern, Shaft = (byte)EarthPlanetField.CarveKind.Shaft,
            Dome = (byte)EarthPlanetField.CarveKind.Dome, Hall = (byte)EarthPlanetField.CarveKind.Hall,
            HeartView = (byte)EarthPlanetField.CarveKind.HeartView;

        private readonly List<(Vector3 centre, float reach)> taken = new List<(Vector3, float)>();
        private readonly List<(Vector3 centre, float radius)> halls = new List<(Vector3, float)>();
        private readonly List<(Vector3 centre, float radius)> domes = new List<(Vector3, float)>();

        public void Build()
        {
            for (int attempt = 0; halls.Count < Systems && attempt < Systems * 40; attempt++) TrySystem(attempt);
            for (int attempt = 0; domes.Count < Domes && attempt < Domes * 60; attempt++) TryDome(attempt);
            AddHeartView();
        }

        // ------------------------------------------------------------------ mid-depth systems

        private void TrySystem(int attempt)
        {
            Vector3 d = Direction(attempt, 310);
            if (!Clear(d, 30)) return;
            float depth = Mathf.Lerp(MidMin + 8 * Size, MidMax - 8 * Size, Hash(attempt, 0, 0, 311));
            float size = Mathf.Lerp(6, 9, Hash(attempt, 0, 0, 312)) * Size;
            Vector3 hall = At(d, depth);
            float reach = size + 26 * Size;
            if (!Free(hall, reach)) return;
            taken.Add((hall, reach));
            halls.Add((hall, size));
            Vector3 up = hall.normalized;
            Vector3 axis = TangentOf(up, Direction(attempt, 313));
            Carve(hall - axis * (size * .4f), hall + axis * (size * .4f), size, Hall);
            Site?.Invoke("cave.hall", hall, Quaternion.LookRotation(axis, up));
            if (depth > EarthPlanetField.AlienDepth + 12 && Hash(attempt, 0, 0, 314) < .4f)
                Ruin(attempt, hall, size, up, Vector3.Cross(up, axis));
            int branches = 3 + (Hash(attempt, 0, 0, 315) < .5f ? 1 : 0);
            for (int b = 0; b < branches; b++) Branch(attempt, b, branches, hall, size, axis, depth);
            if (Hash(attempt, 0, 0, 316) < .6f) Ramp(attempt, hall, size, depth, Quaternion.AngleAxis(180f / branches, up) * axis);
        }

        private void Branch(int system, int b, int count, Vector3 hall, float size, Vector3 axis, float depth)
        {
            Vector3 up = hall.normalized;
            Vector3 tangent = Quaternion.AngleAxis(360f * b / count + (Hash(system, b, 0, 320) - .5f) * 40, up) * axis;
            Vector3 previous = hall + tangent * (size * .6f);
            float width = Mathf.Lerp(2.4f, 3.1f, Hash(system, b, 0, 321));
            int segments = 4 + Mathf.FloorToInt(Hash(system, b, 0, 322) * 3);
            float at = depth;
            for (int s = 0; s < segments; s++)
            {
                float step = Mathf.Lerp(7, 10, Hash(system, b, s, 323)) * Size;
                float bend = (Hash(system, b, s, 324) - .5f) * .8f;
                tangent = (Quaternion.AngleAxis(bend * Mathf.Rad2Deg, previous.normalized) * tangent).normalized;
                at = Mathf.Clamp(at + (Hash(system, b, s, 325) - .5f) * step * .7f, MidMin, MidMax);
                Vector3 along = (previous + tangent * step).normalized;
                if (!Clear(along, 10)) break;
                Vector3 next = At(along, at);
                Carve(previous, next, width, Gallery);
                tangent = Vector3.ProjectOnPlane(tangent, along).normalized;
                previous = next;
            }
            float end = Hash(system, b, 0, 326);
            if (end < .3f)
            {
                // Crystal grotto: a crystal cavern (crystal walls and crystal props like the original cave).
                Carve(previous, previous, Mathf.Lerp(4, 6, Hash(system, b, 0, 327)) * Size, CrystalCavern);
                return;
            }
            float room = width + Mathf.Lerp(1.5f, 3f, Hash(system, b, 0, 328));
            Carve(previous, previous, room, Chamber);
            if (end < .7f) Nest(system * 8 + b, previous, room);
        }

        /// <summary>Walkable ramp (rise 1 : 2) from a hall up to a surface entrance; stays blind where the surface is taken.</summary>
        private void Ramp(int system, Vector3 hall, float size, float depth, Vector3 tangent)
        {
            float width = 2.8f * Size;
            Vector3 previous = hall + tangent * (size * .6f);
            float at = depth;
            for (int s = 0; s < 64 && at > -width; s++)
            {
                float step = 8 * Size;
                float bend = (Hash(system, s, 0, 961) - .5f) * .5f;
                tangent = (Quaternion.AngleAxis(bend * Mathf.Rad2Deg, previous.normalized) * tangent).normalized;
                at = Mathf.Max(-width, at - step * .5f);
                Vector3 along = (previous + tangent * step).normalized;
                if (!Clear(along, at < 15 ? 40 : 10)) return;
                Vector3 next = At(along, at);
                Carve(previous, next, width, Gallery);
                tangent = Vector3.ProjectOnPlane(tangent, along).normalized;
                previous = next;
            }
            if (at <= -width + .01f) Entrance?.Invoke(previous.normalized, tangent);
        }

        /// <summary>Rich ore nest: 5-8 short gold/titanium veins in the wall round a room (respecting the act depths).</summary>
        private void Nest(int index, Vector3 centre, float radius)
        {
            int count = 5 + Mathf.FloorToInt(Hash(index, 0, 0, 730) * 4);
            for (int k = 0; k < count; k++)
            {
                Vector3 a = centre + Direction(index * 16 + k, 731) * (radius + .6f);
                Vector3 b = a + Direction(index * 16 + k, 733) * Mathf.Lerp(1.5f, 3.5f, Hash(index, k, 0, 735));
                float r = Mathf.Lerp(.9f, 1.4f, Hash(index, k, 0, 736));
                float depth = Mathf.Min(DepthOf(a), DepthOf(b)) - r - 2;
                if (depth <= EarthPlanetField.TitaniumDepth) continue;
                bool gold = depth > EarthPlanetField.GoldDepth && Hash(index, k, 0, 737) < .45f;
                Vein(a, b, r, gold ? MaterialId.Gold : MaterialId.Titanium);
            }
        }

        /// <summary>
        /// Alien ruin: a straight air hall opening off a room (dome or deep hall) along <paramref name="forward"/>, with
        /// alien-alloy pillars in both long walls and two glyph bands in the back wall (titanium where it is too shallow).
        /// </summary>
        private void Ruin(int index, Vector3 room, float radius, Vector3 up, Vector3 forward)
        {
            Vector3 half = new Vector3(Mathf.Lerp(3.5f, 5f, Hash(index, 0, 0, 860)) * Size, 3f,
                Mathf.Lerp(5.5f, 8f, Hash(index, 0, 0, 861)) * Size);
            Vector3 centre = room - up * (radius * .6f - half.y) + forward * (radius * .8f + half.z * .9f);
            Quaternion rotation = Quaternion.LookRotation(forward, up);
            AirBox(centre, rotation, half);
            Site?.Invoke("cave.ruin", centre, rotation);
            float depth = DepthOf(centre) - half.magnitude - 2;
            if (depth <= EarthPlanetField.TitaniumDepth) return;
            var metal = depth > EarthPlanetField.AlienDepth ? MaterialId.AlienAlloy : MaterialId.Titanium;
            for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 4; k++)
            {
                float z = Mathf.Lerp(-half.z + 1.5f, half.z - 1.5f, k / 3f);
                Vein(centre + rotation * new Vector3(side * (half.x + .25f), -half.y, z),
                    centre + rotation * new Vector3(side * (half.x + .25f), half.y, z), .75f, metal);
            }
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? -half.y * .2f : half.y * .5f;
                Vein(centre + rotation * new Vector3(-half.x + 1, y, half.z + .25f),
                    centre + rotation * new Vector3(half.x - 1, y, half.z + .25f), .55f, metal);
            }
        }

        // ------------------------------------------------------------------ deep domes and the heart view

        private void TryDome(int attempt)
        {
            Vector3 d = Direction(attempt, 520);
            if (!Clear(d, 10) || !DeepClear(d)) return;
            float radius = Mathf.Lerp(DomeRadiusMin, DomeRadiusMax, Hash(attempt, 0, 0, 521));
            float depth = Mathf.Lerp(DomeMin, DomeMax, Hash(attempt, 0, 0, 522));
            Vector3 centre = At(d, depth);
            float room = centre.magnitude - CoreRadius - 4;
            if (room < DomeRadiusMin * .75f) return;
            radius = Mathf.Min(radius, room);
            float reach = radius + 24 * Size;
            if (!Free(centre, reach)) return;
            taken.Add((centre, reach));
            Vector3 up = centre.normalized;
            Vector3 axis = TangentOf(up, Direction(attempt, 523));
            // An elongated dome: a capsule along a tangent.
            Carve(centre - axis * (radius * .45f), centre + axis * (radius * .45f), radius, Dome);
            Site?.Invoke("cave.dome", centre, Quaternion.LookRotation(axis, up));
            Vector3 side = Vector3.Cross(up, axis);
            if (Hash(attempt, 0, 0, 524) < .5f) Ruin(5000 + attempt, centre, radius, up, side);
            if (Hash(attempt, 0, 0, 525) < .7f) Nest(1000 + attempt, centre + axis * (radius * .45f), radius);
            // Inclined shaft up to the nearest hall, and a tunnel to the nearest earlier dome.
            int hall = Nearest(halls, centre, 40);
            if (hall >= 0)
                Tunnel(halls[hall].centre - halls[hall].centre.normalized * (halls[hall].radius * .5f), centre + up * (radius * .85f), 2.6f * Size);
            int other = Nearest(domes, centre, 55);
            if (other >= 0) Tunnel(domes[other].centre, centre, 3f * Size);
            domes.Add((centre, radius));
        }

        /// <summary>Chamber in the core shell below the deepest dome; a narrow window shaft looks down onto the heart.</summary>
        private void AddHeartView()
        {
            if (domes.Count == 0) return;
            var deepest = domes[0];
            foreach (var dome in domes) if (dome.centre.magnitude < deepest.centre.magnitude) deepest = dome;
            Vector3 up = deepest.centre.normalized;
            float view = Mathf.Clamp(CoreRadius * .3f, 3, 7);
            Vector3 chamber = up * (CoreRadius + 2);
            Carve(chamber, chamber, view, HeartView);
            Carve(chamber - up * (view - 1), up * (HeartRadius + .3f), Mathf.Max(1.2f, view * .2f), Shaft);
            Carve(chamber + up * (view - 1), deepest.centre - up * (deepest.radius - 1.5f), 2.2f * Size, Shaft);
            Site?.Invoke("cave.heart", chamber, Quaternion.LookRotation(TangentOf(up, Vector3.forward), up));
        }

        /// <summary>Capsules along a slerped path (radius interpolated, so it never dips towards the core); skipped
        /// entirely if a waypoint comes near the elevator axis or the surface.</summary>
        private void Tunnel(Vector3 a, Vector3 b, float width)
        {
            float ra = a.magnitude, rb = b.magnitude;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 24));
            var points = new Vector3[steps + 1];
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                Vector3 p = Vector3.Slerp(a / ra, b / rb, t) * Mathf.Lerp(ra, rb, t);
                if (s > 0 && s < steps && (!DeepClear(p.normalized) || DepthOf(p) < 20)) return;
                points[s] = p;
            }
            for (int s = 1; s <= steps; s++) Carve(points[s - 1], points[s], width, Shaft);
        }

        // ------------------------------------------------------------------ helpers

        private int Nearest(List<(Vector3 centre, float radius)> list, Vector3 p, float maxDegrees)
        {
            int best = -1;
            float bestAngle = maxDegrees;
            for (int i = 0; i < list.Count; i++)
            {
                float angle = Vector3.Angle(list[i].centre, p);
                if (angle < bestAngle) { bestAngle = angle; best = i; }
            }
            return best;
        }

        private bool Free(Vector3 p, float reach)
        {
            foreach (var (centre, other) in taken)
                if ((centre - p).sqrMagnitude < (other + reach) * (other + reach)) return false;
            return true;
        }

        private Vector3 Direction(int index, int salt)
        {
            float z = Hash(index, 0, 0, salt) * 2 - 1, a = Hash(index, 0, 0, salt + 100) * Mathf.PI * 2;
            float ring = Mathf.Sqrt(Mathf.Max(0, 1 - z * z));
            return new Vector3(ring * Mathf.Cos(a), z, ring * Mathf.Sin(a));
        }

        private Vector3 At(Vector3 direction, float depth)
        {
            Vector3 n = direction.normalized;
            return n * (Surface(n) - depth);
        }

        private float DepthOf(Vector3 p) => Surface(p.normalized) - p.magnitude;

        private static Vector3 TangentOf(Vector3 up, Vector3 hint)
        {
            Vector3 t = Vector3.ProjectOnPlane(hint, up);
            if (t.sqrMagnitude < 1e-4f) t = Vector3.ProjectOnPlane(Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward, up);
            return t.normalized;
        }
    }
}
