using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// The untouched vegetation of one world (handle for <see cref="FloraField"/>): ground, world identity, species and the
    /// areas that stay clear. Immutable; the same arguments give the same plants on every machine.
    /// </summary>
    public sealed class FloraMap
    {
        public readonly EarthPlanetField Ground;
        public readonly uint Seed;
        /// <summary>Sectors per edge of one cube face; <see cref="SectorCount"/> = 6 of them squared.</summary>
        public readonly int Edge;
        public readonly int SectorCount;
        internal readonly FloraTraits[] Traits;
        internal readonly Func<Vector3, bool> Reserved;
        /// <summary>The beds of seas and lakes carry plants. Off = land only; the land grows the same either way.</summary>
        public readonly bool Seabed;
        private readonly Vector3[] centres;
        /// <summary>Per sector the points of the old trail (the baked walking route) that pass through or close by; null = none.</summary>
        private readonly List<Vector3>[] trail;
        /// <summary>Per sector the named places (planet-local positions) in or close to it; null = none.</summary>
        private readonly List<Vector3>[] spots;

        /// <param name="ground">Untouched density field of the planet.</param>
        /// <param name="worldKey">World identity of saves and network (<c>VoxelPlanet.WorldKey</c>).</param>
        /// <param name="traits">Species table; null = <see cref="FloraTraits.Defaults"/>.</param>
        /// <param name="reserved">Planet-local ground point → keeps free (ruins, platform). Must not depend on play.</param>
        /// <param name="seabed">Plants on the beds of seas and lakes as well (<see cref="Seabed"/>).</param>
        public FloraMap(EarthPlanetField ground, string worldKey, FloraTraits[] traits = null, Func<Vector3, bool> reserved = null, bool seabed = true)
        {
            Seabed = seabed;
            Ground = ground ?? throw new ArgumentNullException(nameof(ground));
            Traits = new FloraTraits[FloraField.SpeciesCount];
            foreach (var row in traits ?? FloraTraits.Defaults())
                if ((int)row.Species < Traits.Length) Traits[(int)row.Species] = row;
            Reserved = reserved;
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in worldKey ?? "") h = (h ^ c) * 16777619;
                Seed = h;
            }
            Edge = Mathf.Max(1, Mathf.RoundToInt(ground.Radius * Mathf.PI * .5f / FloraField.SectorSize));
            SectorCount = 6 * Edge * Edge;
            centres = new Vector3[SectorCount];
            for (int s = 0; s < SectorCount; s++)
                centres[s] = FloraField.Direction(s / (Edge * Edge), (s % Edge + .5f) / Edge, (s / Edge % Edge + .5f) / Edge);
            trail = new List<Vector3>[SectorCount];
            spots = new List<Vector3>[SectorCount];
            var touched = new List<int>();
            // Named places of the baked world (view points, gates, arrival points) keep standing room.
            for (int i = 0; ground.Baked != null && i < ground.Baked.Sites.Count; i++)
            {
                Vector3 place = ground.Baked.Sites[i].Position;
                touched.Clear();
                SectorsAround(place, FloraField.SpotClearing + 3, touched);
                foreach (int sector in touched) (spots[sector] ??= new List<Vector3>()).Add(place);
            }
            var route = ground.Baked != null ? ground.Baked.Route : null;
            if (route == null || route.Count < 2) return;
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 from = route[i].normalized, to = route[(i + 1) % route.Count].normalized;
                int steps = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude * ground.Radius / FloraField.TrailStep));
                for (int k = 0; k < steps; k++)
                {
                    Vector3 point = Vector3.Slerp(from, to, (float)k / steps);
                    touched.Clear();
                    SectorsAround(point * ground.Radius, FloraField.TrailReach, touched);
                    foreach (int sector in touched) (trail[sector] ??= new List<Vector3>()).Add(point);
                }
            }
        }

        /// <summary>True within <paramref name="metres"/> of a named place of the baked world (places under ground do not count).</summary>
        internal bool NearSpot(int sector, Vector3 foot, float metres)
        {
            var points = spots[sector];
            if (points == null) return false;
            for (int i = 0; i < points.Count; i++)
                if ((points[i] - foot).sqrMagnitude < metres * metres) return true;
            return false;
        }

        /// <summary>True within <paramref name="metres"/> (on the ground) of the old trail; looks only at the points of the sector.</summary>
        internal bool OnTrail(int sector, Vector3 up, float metres)
        {
            var points = trail[sector];
            if (points == null) return false;
            // The points lie TrailStep apart: the chord to the nearest one is at most half a step longer than the distance to the line.
            float limit = (metres + FloraField.TrailStep * .5f) / Ground.Radius;
            limit *= limit;
            for (int i = 0; i < points.Count; i++)
                if ((points[i] - up).sqrMagnitude < limit) return true;
            return false;
        }

        /// <summary>Unit direction of a sector's middle.</summary>
        public Vector3 Centre(int sector) => centres[sector];

        /// <summary>Sector of a planet-local direction (need not be normalised).</summary>
        public int SectorOf(Vector3 direction)
        {
            BakedWorld.Project(direction.normalized, Edge, out int face, out float x, out float y);
            return (face * Edge + Mathf.Min((int)y, Edge - 1)) * Edge + Mathf.Min((int)x, Edge - 1);
        }

        /// <summary>
        /// Adds every sector a ball round a planet-local point touches, each once (the list is not cleared); near the corners
        /// of the cube faces also one or two that lie just outside.
        /// </summary>
        public void SectorsAround(Vector3 local, float radius, List<int> into)
        {
            float height = local.magnitude;
            if (height < 1) return;
            Vector3 up = local / height;
            // Clamping into a cell finds its nearest point up to the skew of the grid (at most 60 degrees at a face corner).
            float limit = (radius * 1.16f + .5f) / height, cells = limit * Ground.Radius / 17 + .1f;
            for (int face = 0; face < 6; face++)
            {
                if (!FloraField.OnFace(face, up, out float u, out float v)) continue;
                int left = Mathf.Max(0, Mathf.FloorToInt(u * Edge - cells)), right = Mathf.Min(Edge - 1, Mathf.FloorToInt(u * Edge + cells));
                int low = Mathf.Max(0, Mathf.FloorToInt(v * Edge - cells)), high = Mathf.Min(Edge - 1, Mathf.FloorToInt(v * Edge + cells));
                for (int y = low; y <= high; y++)
                for (int x = left; x <= right; x++)
                {
                    Vector3 nearest = FloraField.Direction(face, Mathf.Clamp(u, (float)x / Edge, (x + 1f) / Edge), Mathf.Clamp(v, (float)y / Edge, (y + 1f) / Edge));
                    if ((nearest - up).sqrMagnitude <= limit * limit) into.Add((face * Edge + y) * Edge + x);
                }
            }
        }

        public FloraTraits TraitsOf(int species) => Traits[species];
        internal ref readonly FloraTraits Row(int species) => ref Traits[species];
    }

    /// <summary>
    /// The vegetation as a pure, deterministic function of the world: a cube sphere split into sectors of about
    /// <see cref="SectorSize"/> metres, each with a fixed set of slots (a coarse grid for trees, a fine one for the
    /// undergrowth). A slot's number is the plant's <see cref="PlantId.Index"/>, whether something grows there follows from
    /// hash, biome, noise, water, slope and the reserved areas. Nothing here knows what was felled or dug away
    /// (<see cref="FloraState"/>, <see cref="FloraWorld"/>). The beds of seas and lakes are planted by a rule of their own
    /// (<c>FloraFieldSea.cs</c>) that never touches a draw, a noise or a trunk of the land.
    /// </summary>
    public static partial class FloraField
    {
        public const int SpeciesCount = 23, Variants = 6;
        public const float SectorSize = 28;
        /// <summary>Slots along a sector edge: trees every 2.5 m, undergrowth every 1.4 m.</summary>
        public const int TreeSlots = 11, UnderSlots = 20;
        public const int SlotsPerSector = TreeSlots * TreeSlots + UnderSlots * UnderSlots;
        /// <summary>Clearing round the landing site and round the cannon platform beside it (metres along the ground).</summary>
        public const float LandingClearing = 35, PlatformClearing = 40;
        /// <summary>
        /// The old trail along the baked walking route: no trunk, log or thicket within this many metres of its middle (plus the
        /// plant's own girth), so the way round the planet stays open; soft undergrowth grows over it.
        /// </summary>
        public const float TrailHalf = 1.5f;
        internal const float TrailStep = 1f, TrailReach = 4.5f;
        /// <summary>Metres round a named place of the world (view point, gate, arrival point) without trunk, log or thicket.</summary>
        public const float SpotClearing = 3f;
        /// <summary>Steepest ground (rise per metre) trees and undergrowth root on.</summary>
        public const float TreeSlope = .85f, UnderSlope = 1.1f;
        /// <summary>Metres above the water line that count as dry ground, and the depth reeds and mangroves still wade in.</summary>
        private const float DryLine = .35f, WadeDepth = .8f, WadeTop = 1.1f;
        /// <summary>Largest shift of a plant out of the middle of its slot (share of the slot).</summary>
        private const float Jitter = .22f, RowShift = .2f;

        /// <summary>Plants per square metre inside a thorn band (nearly every slot).</summary>
        private const float ThicketDensity = .5f;

        /// <summary>Plants per square metre and the mix of species of one biome (before noise).</summary>
        private readonly struct Stand
        {
            public readonly float Trees, Under, Thicket;
            public readonly float[] TreeMix, UnderMix;

            public Stand(float trees, float under, float thicket, (FloraSpecies, float)[] treeMix, (FloraSpecies, float)[] underMix)
            {
                Trees = trees;
                Under = under;
                Thicket = thicket;
                TreeMix = Mix(treeMix);
                UnderMix = Mix(underMix);
            }

            private static float[] Mix((FloraSpecies species, float weight)[] rows)
            {
                var mix = new float[SpeciesCount];
                foreach (var (species, weight) in rows) mix[(int)species] = weight;
                return mix;
            }
        }

        private static readonly Stand[] Stands = BuildStands();

        private static Stand[] BuildStands()
        {
            const FloraSpecies umbrella = FloraSpecies.Tree_Umbrella, bulb = FloraSpecies.Tree_Bulb, spiral = FloraSpecies.Tree_Spiral,
                giant = FloraSpecies.Shroom_Giant, tower = FloraSpecies.Shroom_Tower, shelf = FloraSpecies.Shroom_Shelf,
                mangrove = FloraSpecies.Mangrove, vine = FloraSpecies.Vine_Arch, fern = FloraSpecies.Fern_Giant,
                bush = FloraSpecies.Bush_Broadleaf, flower = FloraSpecies.Flower_Panicle, thorn = FloraSpecies.Thicket_Thorn,
                pod = FloraSpecies.Pod_Glow, log = FloraSpecies.Log_Fallen, sapling = FloraSpecies.Sapling, reed = FloraSpecies.Reed_Clump;
            var stands = new Stand[16];
            // Thicket = half width of the thorn bands (share of the noise range); 0 = no bands.
            stands[(int)SurfaceBiome.Meadow] = new Stand(.012f, .055f, 0,
                new[] { (umbrella, 3f), (bulb, 3f), (log, .5f) }, new[] { (flower, 4f), (bush, 3f), (sapling, 2f), (fern, 1f) });
            stands[(int)SurfaceBiome.Highland] = new Stand(.011f, .04f, 0,
                new[] { (spiral, 4f), (bulb, 1f), (log, .7f) }, new[] { (bush, 3f), (sapling, 2f), (flower, 1.5f), (thorn, .6f) });
            stands[(int)SurfaceBiome.MushroomForest] = new Stand(.115f, .35f, .035f,
                new[] { (giant, 4f), (tower, 3f), (shelf, 1.6f), (vine, .8f), (log, .5f) },
                new[] { (fern, 4f), (pod, 2.5f), (bush, 1.5f), (sapling, .6f), (thorn, .5f) });
            stands[(int)SurfaceBiome.RockField] = new Stand(.003f, .014f, 0,
                new[] { (spiral, 2f), (log, 1f) }, new[] { (thorn, 2f), (bush, 2f), (pod, 1f) });
            stands[(int)SurfaceBiome.Shore] = new Stand(.004f, .03f, 0,
                new[] { (umbrella, 1f), (mangrove, 2f) }, new[] { (bush, 2f), (reed, 2f), (flower, 1f), (sapling, 1f) });
            stands[(int)SurfaceBiome.CrystalSteppe] = new Stand(.003f, .014f, 0,
                new[] { (spiral, 1f), (tower, 1f) }, new[] { (pod, 3f), (thorn, 1.5f) });
            stands[(int)SurfaceBiome.GlowMarsh] = new Stand(.085f, .35f, .03f,
                new[] { (mangrove, 4f), (tower, 1.5f), (bulb, 1f), (vine, .7f), (log, .5f) },
                new[] { (reed, 3f), (pod, 3f), (fern, 2.5f), (bush, 1f), (thorn, .4f) });
            stands[(int)SurfaceBiome.TentacleJungle] = new Stand(.12f, .4f, .05f,
                new[] { (spiral, 3.5f), (vine, 2f), (umbrella, 1.5f), (bulb, 1f), (log, .5f) },
                new[] { (fern, 3f), (thorn, 1.5f), (pod, 1.5f), (bush, 1.5f), (flower, 1f), (sapling, 1f) });
            stands[(int)SurfaceBiome.SporeFields] = new Stand(.085f, .32f, .025f,
                new[] { (giant, 2.5f), (bulb, 2.5f), (shelf, 1.5f), (umbrella, 1f), (log, .4f) },
                new[] { (flower, 3f), (pod, 2f), (bush, 2f), (fern, 2f), (sapling, .7f) });
            // Primeval forest: the wall of green one cuts a way through.
            stands[(int)SurfaceBiome.DeepForest] = new Stand(.135f, .45f, .055f,
                new[] { (umbrella, 4f), (bulb, 2f), (spiral, 1.8f), (vine, 1.1f), (giant, .8f), (log, .7f), (shelf, .4f) },
                new[] { (fern, 4f), (bush, 3f), (sapling, 1.6f), (flower, 1.3f), (thorn, .8f), (pod, .4f) });
            return stands;
        }

        /// <summary>Design density of a biome (plants per square metre on flat, dry ground, averaged over the noise).</summary>
        public static void Density(SurfaceBiome biome, out float trees, out float undergrowth)
        {
            var stand = Stands[(int)biome & 15];
            trees = stand.Trees;
            undergrowth = stand.Under;
        }

        /// <summary>Point of the cube sphere (same mapping as the baked world); u and v in 0..1 across the face.</summary>
        internal static Vector3 Direction(int face, float u, float v)
        {
            float a = Mathf.Tan((2 * u - 1) * Mathf.PI / 4), b = Mathf.Tan((2 * v - 1) * Mathf.PI / 4);
            // FaceN + FaceU * a + FaceV * b of BakedWorld.SampleDirection, written out.
            switch (face)
            {
                case 0: return new Vector3(1, b, a).normalized;
                case 1: return new Vector3(-1, b, -a).normalized;
                case 2: return new Vector3(a, 1, b).normalized;
                case 3: return new Vector3(a, -1, -b).normalized;
                case 4: return new Vector3(-a, b, 1).normalized;
                default: return new Vector3(a, b, -1).normalized;
            }
        }

        /// <summary>Inverse of <see cref="Direction"/> also beyond the rim of the face; false when the face looks away.</summary>
        internal static bool OnFace(int face, Vector3 d, out float u, out float v)
        {
            float n, a, b;
            switch (face)
            {
                case 0: n = d.x; a = d.z; b = d.y; break;
                case 1: n = -d.x; a = -d.z; b = d.y; break;
                case 2: n = d.y; a = d.x; b = d.z; break;
                case 3: n = -d.y; a = d.x; b = -d.z; break;
                case 4: n = d.z; a = -d.x; b = d.y; break;
                default: n = -d.z; a = d.x; b = d.y; break;
            }
            u = v = 0;
            if (n < .3f) return false;
            u = Mathf.Atan(a / n) * 2 / Mathf.PI + .5f;
            v = Mathf.Atan(b / n) * 2 / Mathf.PI + .5f;
            return true;
        }

        // Scratch of one call (main thread only): what stands on the tree slots of the sector being built.
        [ThreadStatic] private static Vector4[] trunks;

        /// <summary>
        /// Plants of one sector of the untouched world, ordered by <see cref="PlantId.Index"/>. Clears the list first;
        /// allocates nothing when the list is reused. Returns the number of plants.
        /// </summary>
        public static int Plants(FloraMap map, int sector, List<PlantInfo> into)
        {
            into.Clear();
            if (map == null || sector < 0 || sector >= map.SectorCount) return 0;
            trunks ??= new Vector4[TreeSlots * TreeSlots];
            Array.Clear(trunks, 0, trunks.Length);
            if (map.Seabed) ClearSeabed();
            int edge = map.Edge, face = sector / (edge * edge), row = sector / edge % edge, column = sector % edge;
            for (int slot = 0; slot < SlotsPerSector; slot++)
            {
                bool tree = slot < TreeSlots * TreeSlots;
                int grid = tree ? TreeSlots : UnderSlots, at = tree ? slot : slot - TreeSlots * TreeSlots;
                int sx = at % grid, sy = at / grid;
                uint random = Hash(map.Seed, sector, slot);
                float jx = (Next(ref random) - .5f) * 2 * Jitter + ((sy & 1) == 0 ? -.5f : .5f) * RowShift;
                float jy = (Next(ref random) - .5f) * 2 * Jitter;
                float chance = Next(ref random);
                float gu = (column + (sx + .5f + jx) / grid) / edge, gv = (row + (sy + .5f + jy) / grid) / edge;
                // Grids of two cube faces meet at an angle: a narrow strip along the face edges keeps trunks apart.
                if (tree && (Mathf.Min(gu, gv) * edge * grid < .4f || (1 - Mathf.Max(gu, gv)) * edge * grid < .4f)) continue;
                Vector3 up = Direction(face, gu, gv);
                // The sea floor first: it has its own hash, so what follows draws the same numbers with and without it.
                if (map.Seabed && OnSeabed(map, sector, slot, tree, sx, sy, up, SlotArea(gu, gv, map.Ground.Radius, edge * grid), out var under))
                {
                    if (under.Scale > 0) into.Add(under);
                    continue;
                }
                var biome = map.Ground.BiomeAt(up);
                var stand = Stands[(int)biome & 15];
                float wanted = tree ? stand.Trees : stand.Under;
                float area = SlotArea(gu, gv, map.Ground.Radius, edge * grid);
                Vector3 flat = up * map.Ground.Radius;
                // Shore plants are decided by the water, everything else by biome and noise. The cheap test first.
                bool maybeShore = chance < (tree ? .05f : .3f) * area;
                float most = !tree && stand.Thicket > 0 ? Mathf.Max(wanted * 1.35f, ThicketDensity) : wanted * 1.35f;
                if (chance >= most * area && !maybeShore) continue;

                float ground = map.Ground.SurfaceRadius(up);
                Vector3 foot = up * ground;
                float overWater = OverWater(map.Ground, up, foot, ground, out bool beach);
                if (overWater < -WadeDepth) continue;
                bool wading = overWater < DryLine || beach;
                float thicket = 0;
                if (wading)
                {
                    // Sand and shallows: only reeds and mangroves, close to the line, in loose groups.
                    if (overWater > WadeTop) continue;
                    float group = Noise(flat, 11, 71, map.Seed);
                    wanted = group < .45f ? 0 : tree ? .035f : .24f;
                }
                else
                {
                    if (biome != SurfaceBiome.Shore && wanted <= 0) continue;
                    wanted *= Mathf.Lerp(.72f, 1.32f, Noise(flat, 19, 17, map.Seed));
                    if (SurfaceBiomes.IsForest(biome))
                    {
                        // A few glades where the canopy opens.
                        float glade = Mathf.InverseLerp(.74f, .81f, Noise(flat, 34, 29, map.Seed));
                        wanted *= tree ? 1 - glade : 1 - .65f * glade;
                        if (!tree && stand.Thicket > 0)
                        {
                            // Bands of thorns wind through the wood like the contour line of a noise field.
                            float ridge = Mathf.Abs(Noise(flat, 41, 53, map.Seed) - .5f);
                            thicket = ridge < stand.Thicket ? 1 - glade : 0;
                            wanted = Mathf.Lerp(wanted, ThicketDensity, thicket);
                        }
                    }
                }
                if (chance >= wanted * area) continue;

                float pick = Next(ref random), size = Next(ref random), yaw = Next(ref random) * 360;
                int variant = (int)(Next(ref random) * Variants) % Variants;
                float leanX = Next(ref random) - .5f, leanZ = Next(ref random) - .5f;
                int species;
                if (wading) species = tree ? (int)FloraSpecies.Mangrove : (int)FloraSpecies.Reed_Clump;
                else if (thicket > 0 && pick < .85f) species = (int)FloraSpecies.Thicket_Thorn;
                else species = Pick(map.Traits, tree ? stand.TreeMix : stand.UnderMix, thicket > 0 ? (pick - .85f) / .15f : pick);
                if (species < 0 || !map.Traits[species].Available) continue;

                float slope = Slope(map.Ground, up, ground, out Vector3 normal);
                if (slope > (tree ? TreeSlope : UnderSlope)) continue;
                if (Cleared(map, foot)) continue;
                var traits = map.Traits[species];
                float scale = Mathf.Lerp(traits.MinScale, traits.MaxScale, size), radius = traits.TrunkRadius * scale;
                bool lying = traits.Category == FloraCategory.Log;
                if (tree || traits.Blocks)
                {
                    float girth = lying ? traits.LyingHalf * scale : traits.Category == FloraCategory.Vine ? 2.9f * scale : radius;
                    if (map.OnTrail(sector, up, TrailHalf + girth) || map.NearSpot(sector, foot, SpotClearing + girth)) continue;
                }
                if (tree)
                {
                    // A log needs room for its length, not only for its girth.
                    float room = lying ? Mathf.Max(radius, traits.LyingHalf * scale * .6f) : Mathf.Max(radius, .01f);
                    if (!Apart(trunks, foot, room, sx, sy, 1, lying ? .1f : .5f)) continue;
                    trunks[at] = new Vector4(foot.x, foot.y, foot.z, room);
                }
                else if (!Apart(trunks, foot, traits.Blocks ? radius : .15f, sx * TreeSlots / UnderSlots,
                    sy * TreeSlots / UnderSlots, 1, .1f)) continue;
                // Cave mouths and shafts open the ground under a plant.
                if (map.Ground.Density(foot - up * .6f) <= 0) continue;

                // Trees stand upright, low plants follow the slope a little, logs lie on it.
                Vector3 grow = Vector3.Lerp(up, normal, lying ? 1 : tree ? 0 : .45f);
                Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
                grow = (grow + (side * leanX + Vector3.Cross(up, side) * leanZ) * (lying ? 0 : tree ? .1f : .22f)).normalized;
                // The kit's roots reach half a metre down; the foot sinks as far as the slope falls away under it.
                float sink = lying ? .08f : Mathf.Min(.4f, .04f + radius * slope);
                bool solid = traits.Blocks;
                if (!solid && FloraShape.IsBigUndergrowth((FloraSpecies)species))
                {
                    // It grows over the old trail all the same, only nobody bumps into it there.
                    float bush = FloraShape.BushRadius(traits, scale);
                    solid = !map.OnTrail(sector, up, TrailHalf + bush) && !map.NearSpot(sector, foot, SpotClearing + bush);
                }
                into.Add(new PlantInfo
                {
                    Id = new PlantId(sector, slot), Species = species, Position = foot - up * sink, Up = grow, Scale = scale,
                    Radius = radius, Height = traits.HeightOf(variant) * scale, Blocks = traits.Blocks, Solid = solid,
                    Yield = Mathf.Lerp(traits.MinYield, traits.MaxYield, size),
                    Toughness = Mathf.Lerp(traits.MinToughness, traits.MaxToughness, size),
                    Variant = (byte)variant, Yaw = yaw
                });
            }
            return into.Count;
        }

        /// <summary>Metres of the ground over the nearest water line; large where there is no water. Sand counts as beach.</summary>
        private static float OverWater(EarthPlanetField field, Vector3 up, Vector3 foot, float ground, out bool beach)
        {
            beach = false;
            if (field.Baked == null) return field.InLakeBasin(up, out _) ? -100 : 100;
            float shore = field.Shore.Height(foot);
            beach = shore < ShoreMap.SandTop(foot);
            int body = field.WaterBodyAt(up);
            float over = body >= 0 ? ground - field.LevelOf(body) : 100;
            return beach ? Mathf.Min(over, shore) : over;
        }

        private static bool Cleared(FloraMap map, Vector3 foot)
        {
            var field = map.Ground;
            Vector3 up = foot.normalized;
            if (Near(up, field.SpawnDirection, LandingClearing / field.Radius)) return true;
            Vector3 platform = (field.SpawnDirection * field.Radius + Logistics.EarthElevator.BaseOffset).normalized;
            if (Near(up, platform, PlatformClearing / field.Radius)) return true;
            return map.Reserved != null && map.Reserved(foot);
        }

        private static bool Near(Vector3 a, Vector3 b, float angle) => (a - b).sqrMagnitude < angle * angle;

        /// <summary>No trunk of this sector closer than both radii plus a gap (looks at the neighbouring tree slots).</summary>
        private static bool Apart(Vector4[] trunks, Vector3 foot, float radius, int sx, int sy, int reach, float gap)
        {
            for (int y = Mathf.Max(0, sy - reach); y <= Mathf.Min(TreeSlots - 1, sy + reach); y++)
            for (int x = Mathf.Max(0, sx - reach); x <= Mathf.Min(TreeSlots - 1, sx + reach); x++)
            {
                Vector4 trunk = trunks[y * TreeSlots + x];
                if (trunk.w <= 0) continue;
                float apart = trunk.w + radius + gap;
                if (((Vector3)trunk - foot).sqrMagnitude < apart * apart) return false;
            }
            return true;
        }

        /// <summary>Rise per metre and surface normal from the ground a metre around.</summary>
        private static float Slope(EarthPlanetField field, Vector3 up, float ground, out Vector3 normal)
        {
            Vector3 a = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(up, a);
            float step = 1 / Mathf.Max(1, ground);
            float da = (field.SurfaceRadius(up + a * step) - field.SurfaceRadius(up - a * step)) * .5f;
            float db = (field.SurfaceRadius(up + b * step) - field.SurfaceRadius(up - b * step)) * .5f;
            normal = (up - a * da - b * db).normalized;
            return Mathf.Sqrt(da * da + db * db);
        }

        private static int Pick(FloraTraits[] traits, float[] mix, float value)
        {
            float sum = 0;
            for (int s = 0; s < SpeciesCount; s++) if (traits[s].Available) sum += mix[s];
            if (sum <= 0) return -1;
            value = Mathf.Clamp01(value) * sum;
            int last = -1;
            for (int s = 0; s < SpeciesCount; s++)
            {
                if (mix[s] <= 0 || !traits[s].Available) continue;
                last = s;
                value -= mix[s];
                if (value < 0) break;
            }
            return last;
        }

        /// <summary>Ground area of one slot (m²): the cube sphere's cells shrink towards the face corners.</summary>
        private static float SlotArea(float u, float v, float radius, int cells)
        {
            float a = Mathf.Tan((2 * u - 1) * Mathf.PI / 4), b = Mathf.Tan((2 * v - 1) * Mathf.PI / 4);
            float edge = radius * Mathf.PI * .5f / cells, w = 1 + a * a + b * b;
            return edge * edge * (1 + a * a) * (1 + b * b) / (w * Mathf.Sqrt(w));
        }

        /// <summary>Value noise over the ground in 0..1 with features of about <paramref name="size"/> metres.</summary>
        private static float Noise(Vector3 p, float size, int salt, uint seed)
        {
            p /= size;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float a = Mathf.Lerp(Mathf.Lerp(Lattice(x, y, z, salt, seed), Lattice(x + 1, y, z, salt, seed), fx),
                Mathf.Lerp(Lattice(x, y + 1, z, salt, seed), Lattice(x + 1, y + 1, z, salt, seed), fx), fy);
            float b = Mathf.Lerp(Mathf.Lerp(Lattice(x, y, z + 1, salt, seed), Lattice(x + 1, y, z + 1, salt, seed), fx),
                Mathf.Lerp(Lattice(x, y + 1, z + 1, salt, seed), Lattice(x + 1, y + 1, z + 1, salt, seed), fx), fy);
            return Mathf.Lerp(a, b, fz);
        }

        private static float Lattice(int x, int y, int z, int salt, uint seed)
        {
            unchecked
            {
                uint h = (uint)x * 0x8DA6B343u ^ (uint)y * 0xD8163841u ^ (uint)z * 0xCB1AB31Fu ^ (uint)salt * 0x9E3779B1u ^ seed;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        private static uint Hash(uint seed, int sector, int slot)
        {
            unchecked
            {
                uint h = seed ^ (uint)sector * 0x9E3779B1u ^ (uint)slot * 0x85EBCA77u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return h == 0 ? 1 : h;
            }
        }

        private static float Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0xFFFFFF) / 16777216f;
        }
    }
}
