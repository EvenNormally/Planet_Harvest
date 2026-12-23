using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>Surface region a prop belongs to. Derived from the generator, so host and guest agree.</summary>
    public enum Biome { Meadow, Shore, Highland, Cave, Any, Mushroom, Rocks, CrystalSteppe, GlowMarsh, TentacleJungle, SporeFields, DeepForest }

    /// <summary>
    /// Scatters the Blender decoration set (rocks, crystals, landscape pieces, the plants of caves and lake beds) over the
    /// planet, biome by biome; the vegetation of the surface is <see cref="Flora.FloraWorld"/>. No resources. Big rocks,
    /// crystals and stems carry one coarse body that stops walkers but that tools and building previews look through;
    /// only landmarks and the bridge have colliders everything meets. Every prop stands on one terrain cell and disappears
    /// when that cell is mined, and returns when a load restores it. Placement is deterministic, so host and guest see the
    /// same planet.
    /// </summary>
    public sealed class PlanetDecoration : MonoBehaviour
    {
        private readonly struct Entry
        {
            public readonly PropModel Model;
            public readonly int Attempts;
            public readonly float MinScale, MaxScale;
            public readonly Biome Biome;
            public readonly bool Shadows;
            /// <summary>Metres the pivot sinks below the contact point (bigger for wide pieces on curved ground).</summary>
            public readonly float Sink;
            /// <summary>Girth of the coarse body as a share of the mesh's half width (see <see cref="AddBody"/>); 0 = one walks through.</summary>
            public readonly float Solid;
            /// <summary>Ore sign (#257): the prop glows in the colour of the ore that lies below it; None for scenery.</summary>
            public readonly MaterialId Ore;

            public Entry(PropModel model, int attempts, float min, float max, Biome biome, bool shadows = true,
                float sink = .06f, float solid = 0, MaterialId ore = MaterialId.None)
            {
                Model = model; Attempts = attempts; MinScale = min; MaxScale = max; Biome = biome;
                Shadows = shadows; Sink = sink; Solid = solid; Ore = ore;
            }
        }

        /// <summary>
        /// Girth of the coarse bodies (rough on purpose): rocks and crystal groups nearly fill their mesh, of the tree-like
        /// pieces only the stem stands in the way, never the crown overhead.
        /// </summary>
        private const float RockBody = .8f, CrystalStem = .35f, MushroomStem = .17f, JellyStem = .15f;
        /// <summary>Share of the mesh height the coarse body covers.</summary>
        private const float BodyHeight = .9f;

        /// <summary>
        /// Place of a prop that was taken out of the game. Every list entry steps the seed on, so the place stays in the list
        /// with nothing to scatter; without it all props behind it would move.
        /// </summary>
        private static readonly Entry Retired = new Entry(PropModel.Rock, 0, 1, 1, Biome.Any);

        /// <summary>How many props of each kind are attempted; rejected spots (base, lake, steep, wrong biome) are skipped.</summary>
        private static readonly Entry[] Plan =
        {
            // Everything that grows on the surface comes from Planets/Flora; these are the things that lie there.
            new Entry(PropModel.Rock, 46, .7f, 1.5f, Biome.Any),
            new Entry(PropModel.RockCluster, 24, .7f, 1.3f, Biome.Any),
            new Entry(PropModel.RockPebbles, 40, .9f, 1.4f, Biome.Any, false),
            new Entry(PropModel.Boulder, 8, .6f, 1f, Biome.Highland, true, .3f, solid: RockBody),
            new Entry(PropModel.CrystalMagenta, 10, .6f, 1.1f, Biome.Highland, solid: RockBody),
            new Entry(PropModel.CrystalCyan, 10, .6f, 1.1f, Biome.Highland, solid: RockBody),
            Retired,
            Retired,
            Retired,
            Retired,
            Retired,
            Retired,
            new Entry(PropModel.PathStones, 4, 1f, 1f, Biome.Shore, false, .02f),
            new Entry(PropModel.ParkingMeter, 1, 1f, 1f, Biome.Highland),
            new Entry(PropModel.Boulder, 60, .7f, 1.2f, Biome.Rocks, true, .3f, solid: RockBody),
            new Entry(PropModel.Boulder, 50, .7f, 1.2f, Biome.Rocks, true, .3f, solid: RockBody),
            new Entry(PropModel.Boulder, 40, .8f, 1.3f, Biome.Rocks, true, .3f, solid: RockBody),
            new Entry(PropModel.RockCluster, 100, .8f, 1.4f, Biome.Rocks),
            new Entry(PropModel.RockPebbles, 120, .9f, 1.4f, Biome.Rocks, false),
            Retired,
            // Alien biomes of generator 6 (models_alien.py): crystals and bones.
            new Entry(PropModel.AlienCrystalSpire, 70, .8f, 1.4f, Biome.CrystalSteppe, true, .2f, solid: RockBody),
            new Entry(PropModel.CrystalMagenta, 90, .8f, 1.5f, Biome.CrystalSteppe, solid: RockBody),
            new Entry(PropModel.CrystalCyan, 90, .8f, 1.5f, Biome.CrystalSteppe, solid: RockBody),
            Retired,
            new Entry(PropModel.AlienRibArch, 6, .9f, 1.2f, Biome.CrystalSteppe, true, .4f),
            new Entry(PropModel.AlienEyeStalk, 20, .9f, 1.2f, Biome.TentacleJungle),
            new Entry(PropModel.AlienEyeStalk, 12, .9f, 1.2f, Biome.SporeFields),
            new Entry(PropModel.AlienRibArch, 5, .9f, 1.2f, Biome.SporeFields, true, .4f),
            // Violet boulders between the trees, like the references.
            new Entry(PropModel.Boulder, 24, .5f, .9f, Biome.SporeFields, true, .3f, solid: RockBody),
            new Entry(PropModel.Boulder, 40, .5f, 1f, Biome.DeepForest, true, .3f, solid: RockBody),
            new Entry(PropModel.RockCluster, 30, .7f, 1.2f, Biome.DeepForest),
        };
        /// <summary>Planet radius the attempt counts were authored for; larger planets scale them by area.</summary>
        private const float AuthoredRadius = 48;
        /// <summary>
        /// Decoration sectors farther than this from the camera are switched off (render streaming). The least value: from
        /// high up the limit follows the horizon (<see cref="Flora.FloraSight.Props"/>).
        /// </summary>
        public const float SectorDistance = 95, SectorSize = 28;

        /// <summary>Crystal cave interior (rays from the cave centre to its walls).</summary>
        private static readonly Entry[] CavePlan =
        {
            new Entry(PropModel.TreeCrystal, 4, .6f, .8f, Biome.Cave, solid: CrystalStem),
            Retired,
            new Entry(PropModel.CrystalCyan, 6, .6f, 1f, Biome.Cave, solid: RockBody),
            new Entry(PropModel.CrystalMagenta, 6, .6f, 1f, Biome.Cave, solid: RockBody),
            new Entry(PropModel.MossClump, 10, .8f, 1.2f, Biome.Cave, false),
        };

        // Underworld places of generator 7 (EarthPlanetField.UndergroundPlaces). Glowing crystals, glow pods and spires
        // stand in for lights: no Light components underground.
        private static readonly Entry[] HallPlan =
        {
            new Entry(PropModel.MossClump, 8, .8f, 1.2f, Biome.Cave, false),
            new Entry(PropModel.MushroomCluster, 4, .7f, 1.1f, Biome.Cave),
            new Entry(PropModel.RockCluster, 3, .7f, 1.1f, Biome.Cave),
            new Entry(PropModel.AlienGlowPod, 4, .7f, 1.1f, Biome.Cave),
            new Entry(PropModel.CrystalCyan, 2, .6f, .9f, Biome.Cave, solid: RockBody),
        };

        private static readonly Entry[] DomePlan =
        {
            new Entry(PropModel.AlienCrystalSpire, 5, 1f, 1.8f, Biome.Cave, true, .2f, solid: RockBody),
            new Entry(PropModel.CrystalMagenta, 8, .8f, 1.6f, Biome.Cave, solid: RockBody),
            new Entry(PropModel.CrystalCyan, 8, .8f, 1.6f, Biome.Cave, solid: RockBody),
            Retired,
            new Entry(PropModel.AlienGlowPod, 10, .9f, 1.5f, Biome.Cave),
            new Entry(PropModel.TreeGiantMushroom, 2, .8f, 1.1f, Biome.Cave, true, .3f, solid: MushroomStem),
            new Entry(PropModel.MushroomOrange, 6, 1f, 1.8f, Biome.Cave),
            Retired,
            new Entry(PropModel.MossClump, 12, .9f, 1.4f, Biome.Cave, false),
            new Entry(PropModel.AlienJellyTree, 2, .8f, 1.1f, Biome.Cave, true, .15f, solid: JellyStem),
        };

        private static readonly Entry[] RuinPlan =
        {
            new Entry(PropModel.AlienRibArch, 2, .8f, 1f, Biome.Cave, true, .4f),
            new Entry(PropModel.AlienEyeStalk, 3, .8f, 1.1f, Biome.Cave),
            new Entry(PropModel.AlienGlowPod, 4, .7f, 1f, Biome.Cave),
            Retired,
            new Entry(PropModel.RockPebbles, 4, .9f, 1.3f, Biome.Cave, false),
        };

        private static readonly Entry[] HeartViewPlan =
        {
            new Entry(PropModel.CrystalMagenta, 6, .7f, 1.2f, Biome.Cave, solid: RockBody),
            new Entry(PropModel.AlienCrystalSpire, 2, .7f, 1f, Biome.Cave, true, .2f, solid: RockBody),
            Retired,
            new Entry(PropModel.AlienGlowPod, 3, .7f, 1f, Biome.Cave),
        };

        private readonly Dictionary<Vector3Int, List<GameObject>> byCell = new Dictionary<Vector3Int, List<GameObject>>();
        /// <summary>Cell of every spawned prop, and the props a building stands on (hidden while it stands there).</summary>
        private readonly Dictionary<GameObject, Vector3Int> cellOf = new Dictionary<GameObject, Vector3Int>();
        private readonly HashSet<GameObject> covered = new HashSet<GameObject>();
        private readonly List<Vector4> pendingCover = new List<Vector4>(8);
        private readonly List<int> pendingCoverFrames = new List<int>(8);
        private readonly Collider[] overlaps = new Collider[8];
        private readonly Dictionary<Vector3Int, Transform> sectors = new Dictionary<Vector3Int, Transform>();
        private readonly List<Transform> sectorList = new List<Transform>();
        private float nextSectorCheck;
        /// <summary>Active decoration sectors (diagnostics).</summary>
        public int ActiveSectors { get; private set; }
        public int SectorCount => sectorList.Count;
        private VoxelPlanet planet;
        private Material finish;
        private Material[] lit;
        public int Count { get; private set; }

        /// <summary>Sea floor and lake beds: corals, tentacles and moss in the light, stones everywhere, glowing pods in the dark.</summary>
        private static readonly (Entry entry, float from, float to)[] SeabedPlan =
        {
            (new Entry(PropModel.AlienCoralFan, 520, .7f, 1.8f, Biome.Any, false), 1.6f, 12),
            (new Entry(PropModel.AlienEyeStalk, 170, .5f, 1.1f, Biome.Any, false), 3, 14),
            (new Entry(PropModel.PlantTentacle, 420, .9f, 2.2f, Biome.Any, false), 2, 16),
            (new Entry(PropModel.MossClump, 420, 1f, 2.4f, Biome.Any, false), 1.2f, 14),
            (new Entry(PropModel.RockPebbles, 460, .9f, 1.7f, Biome.Any, false), .4f, 30),
            (new Entry(PropModel.RockCluster, 260, .8f, 1.9f, Biome.Any, false), 2, 30),
            (new Entry(PropModel.Boulder, 110, .7f, 1.7f, Biome.Any, false, .3f), 4, 30),
            (new Entry(PropModel.AlienGlowPod, 260, .7f, 1.5f, Biome.Any, false), 9, 30),
            (new Entry(PropModel.AlienRibArch, 16, .8f, 1.2f, Biome.Any, false, .4f), 9, 30),
        };

        private void ScatterSeabed(VoxelPlanet moon, ModelLibrary models, System.Func<Vector3, bool> builtUp, float area)
        {
            var field = moon.Earth;
            if (field.Baked == null) return;
            int seedOffset = 611953;
            foreach (var (entry, from, to) in SeabedPlan)
            {
                var mesh = models.PropMesh(entry.Model);
                seedOffset += 7919;
                if (!mesh) continue;
                int attempts = Mathf.RoundToInt(entry.Attempts * area);
                for (int i = 0; i < attempts; i++)
                {
                    float y = 1 - 2 * (i + Hash(i, seedOffset, 1)) / attempts;
                    float ring = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                    float angle = i * 2.399963f + Hash(i, seedOffset, 2) * 6.2832f;
                    var normal = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)).normalized;
                    int body = field.WaterBodyAt(normal);
                    if (body < 0) continue;
                    float ground = field.SurfaceRadius(normal), depth = field.LevelOf(body) - ground;
                    if (depth < from || depth > to || (builtUp != null && builtUp(normal * ground))) continue;
                    if (!Ground(moon, normal, out var point, out var groundNormal, out var cell)
                        || Vector3.Dot(groundNormal, transform.TransformDirection(normal)) < .78f) continue;
                    Place(entry, mesh, cell, point, entry.Sink > .1f ? transform.TransformDirection(normal) : groundNormal, i, seedOffset);
                }
            }
        }

        public void Scatter(VoxelPlanet moon, ModelLibrary models, System.Func<Vector3, bool> reserved, System.Func<Vector3, bool> builtUp = null)
        {
            planet = moon;
            if (!models) return;
            finish = FieldProps.Finish();
            finish.name = "Dekoration";
            finish.enableInstancing = true;
            lit = new[] { finish, ModelLibrary.Glow };
            transform.SetPositionAndRotation(moon.transform.position, moon.transform.rotation);
            var field = moon.Earth;
            Physics.SyncTransforms();
            int seedOffset = 0;
            float area = Mathf.Max(1, field.Radius / AuthoredRadius);
            area *= area;
            // Streamed (baked) worlds: props are planned now and instantiated per sector when it first comes into view;
            // the density is capped so a 340-m planet does not plan hundreds of thousands of props.
            lazy = moon.Streaming;
            if (lazy) area = Mathf.Min(area, MaxAreaFactor);
            foreach (var entry in Plan)
            {
                var mesh = models.PropMesh(entry.Model);
                seedOffset += 7919;
                if (!mesh) continue;
                int attempts = Mathf.RoundToInt(entry.Attempts * area);
                for (int i = 0; i < attempts; i++)
                {
                    float y = 1 - 2 * (i + Hash(i, seedOffset, 1)) / attempts;
                    float ring = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                    float angle = i * 2.399963f + Hash(i, seedOffset, 2) * 6.2832f;
                    var normal = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)).normalized;
                    Vector3 surface = normal * field.SurfaceRadius(normal);
                    if (reserved(surface) || !Matches(entry.Biome, BiomeAt(field, normal))) continue;
                    if (!Ground(moon, normal, out var point, out var groundNormal, out var cell)
                        || Vector3.Dot(groundNormal, transform.TransformDirection(normal)) < .78f) continue;
                    // Wide pieces follow planet-up so they do not tip on a single facet; small ones follow the ground.
                    Vector3 up = entry.Sink > .1f ? transform.TransformDirection(normal) : groundNormal;
                    Place(entry, mesh, cell, point, up, i, seedOffset);
                }
            }
            ScatterSeabed(moon, models, builtUp, area);
            ScatterOreSigns(moon, models, reserved, area);
            ScatterCave(moon, models);
            ScatterUnderground(moon, models);
            moon.CellMined += Hide;
            moon.CellRestored += Show;
        }

        /// <summary>Cap of the area factor on streamed worlds (about the density of a 180-m planet).</summary>
        public const float MaxAreaFactor = 14;
        private bool lazy;
        private readonly Dictionary<Transform, List<(Entry entry, Mesh mesh, Vector3Int cell, Vector3 point, Vector3 up, int i, int seed)>> planned =
            new Dictionary<Transform, List<(Entry, Mesh, Vector3Int, Vector3, Vector3, int, int)>>();
        /// <summary>Props planned but not yet instantiated (lazy sectors).</summary>
        public int Planned { get; private set; }

        /// <summary>Ground under a direction: the voxel data on streamed worlds, the terrain colliders otherwise (world space out).</summary>
        private bool Ground(VoxelPlanet moon, Vector3 localNormal, out Vector3 point, out Vector3 normal, out Vector3Int cell)
        {
            if (moon.Streaming)
            {
                bool found = moon.TryGround(localNormal, out var local, out var n, out cell);
                point = moon.transform.TransformPoint(local);
                normal = moon.transform.TransformDirection(n);
                return found;
            }
            var field = moon.Earth;
            var ray = new Ray(transform.TransformPoint(localNormal * (field.Extent + 3)), transform.TransformDirection(-localNormal));
            if (!Physics.Raycast(ray, out var hit, field.Extent, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                || hit.collider.GetComponentInParent<VoxelPlanet>() != moon)
            {
                point = normal = default;
                cell = default;
                return false;
            }
            point = hit.point;
            normal = hit.normal;
            cell = moon.CellAt(hit);
            return true;
        }

        /// <summary>Region of a surface direction (planet-local unit vector).</summary>
        public static Biome BiomeAt(EarthPlanetField field, Vector3 normal) => field.BiomeAt(normal) switch
        {
            SurfaceBiome.Shore => Biome.Shore,
            SurfaceBiome.Highland => Biome.Highland,
            SurfaceBiome.MushroomForest => Biome.Mushroom,
            SurfaceBiome.RockField => Biome.Rocks,
            SurfaceBiome.CrystalSteppe => Biome.CrystalSteppe,
            SurfaceBiome.GlowMarsh => Biome.GlowMarsh,
            SurfaceBiome.TentacleJungle => Biome.TentacleJungle,
            SurfaceBiome.SporeFields => Biome.SporeFields,
            SurfaceBiome.DeepForest => Biome.DeepForest,
            _ => field.SurfaceRadius(normal) - field.Radius > 2.2f ? Biome.Highland : Biome.Meadow
        };

        private static bool Matches(Biome wanted, Biome actual) =>
            wanted == actual || (wanted == Biome.Any && actual != Biome.Shore && actual != Biome.Mushroom);

        /// <summary>Crystal cave interiors (every crystal cavern of the field; rays from the centre to the walls).</summary>
        private void ScatterCave(VoxelPlanet moon, ModelLibrary models)
        {
            var field = moon.Earth;
            for (int cave = 0; cave < field.CrystalCaverns.Count; cave++)
            {
                var (local, size) = field.CrystalCaverns[cave];
                Vector3 centre = transform.TransformPoint(local);
                Vector3 caveUp = transform.TransformDirection(cave == 0 ? field.CrystalUp : local.normalized);
                int seedOffset = 104729 + cave * 31;
                foreach (var entry in CavePlan)
                {
                    var mesh = models.PropMesh(entry.Model);
                    seedOffset += 7919;
                    if (!mesh) continue;
                    for (int i = 0; i < entry.Attempts; i++)
                    {
                        // Lower hemisphere of the cave: floor and lower walls.
                        var dir = new Vector3(Hash(i, seedOffset, 1) * 2 - 1, -.35f - Hash(i, seedOffset, 2), Hash(i, seedOffset, 3) * 2 - 1).normalized;
                        var world = Quaternion.FromToRotation(Vector3.up, caveUp) * dir;
                        if (moon.Streaming)
                        {
                            if (!moon.TryVoxelRay(local, transform.InverseTransformDirection(world), size + 2, out var lp, out var ln, out var lc)) continue;
                            Place(entry, mesh, lc, moon.transform.TransformPoint(lp), moon.transform.TransformDirection(ln), i, seedOffset);
                            continue;
                        }
                        if (!Physics.Raycast(centre, world, out var hit, size + 2, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                            || hit.collider.GetComponentInParent<VoxelPlanet>() != moon) continue;
                        Place(entry, mesh, moon.CellAt(hit), hit.point, hit.normal, i, seedOffset);
                    }
                }
            }
        }

        /// <summary>
        /// Halls, domes, alien ruins and the heart-view chamber of the underworld: rays from each place's centre into
        /// its lower half put props on the floor and lower walls. Bound to cells like every prop; on streamed worlds they
        /// are only planned here and built when their sector first comes within view (deep sectors stay unbuilt until
        /// someone goes down there).
        /// </summary>
        private void ScatterUnderground(VoxelPlanet moon, ModelLibrary models)
        {
            var field = moon.Earth;
            for (int p = 0; p < field.UndergroundPlaces.Count; p++)
            {
                var place = field.UndergroundPlaces[p];
                var plan = place.Kind == CaveFeature.Dome ? DomePlan : place.Kind == CaveFeature.Ruin ? RuinPlan
                    : place.Kind == CaveFeature.HeartView ? HeartViewPlan : HallPlan;
                Quaternion frame = Quaternion.LookRotation(place.Forward, place.Up);
                float reach = place.Radius + 3;
                int seedOffset = 300007 + p * 53;
                foreach (var entry in plan)
                {
                    var mesh = models.PropMesh(entry.Model);
                    seedOffset += 7919;
                    if (!mesh) continue;
                    for (int i = 0; i < entry.Attempts; i++)
                    {
                        Vector3 local = frame * new Vector3(Hash(i, seedOffset, 1) * 2 - 1, -.35f - Hash(i, seedOffset, 2),
                            Hash(i, seedOffset, 3) * 2 - 1).normalized;
                        if (moon.Streaming)
                        {
                            if (!moon.TryVoxelRay(place.Centre, local, reach, out var lp, out var ln, out var lc)) continue;
                            Place(entry, mesh, lc, moon.transform.TransformPoint(lp), moon.transform.TransformDirection(ln), i, seedOffset);
                            continue;
                        }
                        if (!Physics.Raycast(transform.TransformPoint(place.Centre), transform.TransformDirection(local), out var hit, reach,
                                Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                            || hit.collider.GetComponentInParent<VoxelPlanet>() != moon) continue;
                        Place(entry, mesh, moon.CellAt(hit), hit.point, hit.normal, i, seedOffset);
                    }
                }
            }
        }

        private Transform Place(in Entry entry, Mesh mesh, Vector3Int cell, Vector3 point, Vector3 up, int i, int seedOffset)
        {
            if (lazy)
            {
                var sector = Sector(transform.InverseTransformPoint(point));
                if (!planned.TryGetValue(sector, out var list)) planned[sector] = list = new List<(Entry, Mesh, Vector3Int, Vector3, Vector3, int, int)>();
                // Stored planet-local so the plan survives a moving planet transform.
                list.Add((entry, mesh, cell, transform.InverseTransformPoint(point), transform.InverseTransformDirection(up), i, seedOffset));
                Planned++;
                Count++;
                return null;
            }
            return Spawn(entry, mesh, cell, point, up, i, seedOffset);
        }

        private Transform Spawn(in Entry entry, Mesh mesh, Vector3Int cell, Vector3 point, Vector3 up, int i, int seedOffset)
        {
            var prop = new GameObject(entry.Model.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            prop.transform.SetParent(Sector(transform.InverseTransformPoint(point)), false);
            prop.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = prop.GetComponent<MeshRenderer>();
            if (entry.Ore != MaterialId.None) renderer.sharedMaterials = OreFinish(entry.Ore, mesh.subMeshCount);
            else if (mesh.subMeshCount > 1) renderer.sharedMaterials = lit;
            else renderer.sharedMaterial = finish;
            // Small props do not need to cast shadows; trees, mushrooms and rocks do.
            renderer.shadowCastingMode = entry.Shadows
                ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            float scale = Mathf.Lerp(entry.MinScale, entry.MaxScale, Hash(i, seedOffset, 4));
            prop.transform.SetPositionAndRotation(point - up * entry.Sink * scale,
                Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, Hash(i, seedOffset, 3) * 360, 0));
            prop.transform.localScale = Vector3.one * scale;
            if (entry.Solid > 0)
            {
                var shape = mesh.bounds;
                float girth = (Mathf.Abs(shape.center.x) + shape.extents.x * entry.Solid) * scale;
                if (!OnPath(transform.InverseTransformPoint(point), girth)) AddBody(prop.transform, shape, entry.Solid);
            }
            if (!byCell.TryGetValue(cell, out var list)) byCell.Add(cell, list = new List<GameObject>(2));
            list.Add(prop);
            cellOf[prop] = cell;
            // A building placed after the scatter covers the spot: the prop waits hidden until it leaves.
            if (lazy && Covered(prop))
            {
                covered.Add(prop);
                prop.SetActive(false);
            }
            if (!lazy) Count++;
            else if (planet && !planet.Data.IsSolid(cell)) prop.SetActive(false);
            return prop.transform;
        }

        /// <summary>
        /// The old trail round the planet and the named places stay open like they do for plants
        /// (<see cref="Flora.FloraField.TrailHalf"/>): a prop this wide has no body there.
        /// </summary>
        private bool OnPath(Vector3 local, float girth)
        {
            var world = planet ? planet.Earth.Baked : null;
            if (world == null) return false;
            float spot = Flora.FloraField.SpotClearing + girth;
            for (int i = 0; i < world.Sites.Count; i++)
                if ((world.Sites[i].Position - local).sqrMagnitude < spot * spot) return true;
            float trail = (Flora.FloraField.TrailHalf + girth) / planet.Earth.Radius;
            Vector3 up = local.normalized;
            var route = world.Route;
            for (int i = 0; route != null && i < route.Count; i++)
            {
                Vector3 from = route[i].normalized, way = route[(i + 1) % route.Count].normalized - from;
                float share = Mathf.Clamp01(Vector3.Dot(up - from, way) / Mathf.Max(1e-12f, way.sqrMagnitude));
                if ((from + way * share - up).sqrMagnitude < trail * trail) return true;
            }
            return false;
        }

        /// <summary>
        /// One upright capsule as the rough body of a prop, on a child that comes and goes with it. Ignore Raycast like the
        /// trunks of the forest: it stops bodies, while aiming, drilling, build previews and <see cref="Covered"/> look
        /// through it. Stems stand on the pivot, everything else round the middle of its mesh.
        /// </summary>
        private static void AddBody(Transform prop, in Bounds shape, float girth)
        {
            var body = new GameObject("Körper") { layer = Planets.Placement.PhysicsLayers.IgnoreRaycast };
            body.transform.SetParent(prop, false);
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = (shape.extents.x + shape.extents.z) * .5f * girth;
            capsule.height = Mathf.Max(shape.size.y * BodyHeight, capsule.radius * 2);
            bool stem = girth < .5f;
            capsule.center = new Vector3(stem ? 0 : shape.center.x, shape.center.y, stem ? 0 : shape.center.z);
        }

        /// <summary>
        /// Places one hand-picked prop (base furniture, landmarks) on the ground below a planet-local direction. It is
        /// bound to its cell like every other prop. Solid pieces get a box collider on a child object.
        /// </summary>
        /// <summary>Shared placement rules; when set, landmarks avoid buildings, base zones, water and steep ground.</summary>
        public Planets.Placement.PlanetPlacement Placement { get; set; }

        public Transform PlaceLandmark(ModelLibrary models, PropModel model, Vector3 direction, float yaw, float scale = 1,
            bool solid = false, float sink = .06f, bool rules = true)
        {
            var mesh = models ? models.PropMesh(model) : null;
            if (!mesh || !planet) return null;
            var field = planet.Earth;
            Vector3 normal = direction.normalized;
            Vector3 up = transform.TransformDirection(normal);
            Quaternion rotation;
            RaycastHit hit;
            if (rules && Placement != null)
            {
                // Small props follow the ground plane; the site moves up to 1.5 m if the spot is taken or too steep.
                var site = Placement.Site(Planets.Placement.PlaceableKind.Landmark, normal, planet.transform.forward, yaw, 1.5f);
                if (!site.Valid) return null;
                up = site.Up;
                if (!Physics.Raycast(site.Pose.position + up, -up, out hit, 3, Planets.Placement.GroundLayer.GroundMask,
                        QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<VoxelPlanet>() != planet) return null;
                rotation = site.Pose.rotation;
            }
            else
            {
                var ray = new Ray(transform.TransformPoint(normal * (field.Extent + 3)), -up);
                if (!Physics.Raycast(ray, out hit, field.Extent, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<VoxelPlanet>() != planet) return null;
                rotation = Quaternion.AngleAxis(yaw, up) * Quaternion.FromToRotation(Vector3.up, up);
            }
            var entry = new Entry(model, 1, scale, scale, Biome.Any, true, sink);
            var placed = Spawn(entry, mesh, planet.CellAt(hit), hit.point, up, 0, 0);
            if (lazy) Count++;
            placed.rotation = rotation;
            if (solid)
            {
                var block = new GameObject("Begehbar");
                block.transform.SetParent(placed, false);
                var box = block.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
            }
            return placed;
        }

        /// <summary>Walkable piece with an exact mesh collider (bridge).</summary>
        public Transform PlaceWalkable(ModelLibrary models, PropModel model, Vector3 direction, float yaw, float sink)
        {
            // Walkable pieces bridge water or gaps on purpose: they use the plain ground ray, not the building rules.
            var placed = PlaceLandmark(models, model, direction, yaw, 1, false, sink, false);
            if (!placed) return null;
            var walk = new GameObject("Begehbar");
            walk.transform.SetParent(placed, false);
            walk.AddComponent<MeshCollider>().sharedMesh = placed.GetComponent<MeshFilter>().sharedMesh;
            return placed;
        }

        /// <summary>True if any prop stands on the cell (used by tests).</summary>
        public bool StandsOn(Vector3Int cell) => byCell.ContainsKey(cell);

        public int VisibleOn(Vector3Int cell)
        {
            if (!byCell.TryGetValue(cell, out var list)) return 0;
            int visible = 0;
            foreach (var prop in list) if (prop.activeSelf) visible++;
            return visible;
        }

        public IEnumerable<Vector3Int> Cells => byCell.Keys;

        /// <summary>Number of props of one kind, built or still planned (used by tests).</summary>
        public int CountOf(PropModel model)
        {
            string label = model.ToString();
            int count = 0;
            foreach (var list in byCell.Values) foreach (var prop in list) if (prop.name == label) count++;
            foreach (var plan in planned.Values) foreach (var p in plan) if (p.entry.Model == model) count++;
            foreach (var site in sites)
                for (int i = site.Next; i < site.Plan.Count; i++) if (site.Plan[i].entry.Model == model) count++;
            return count;
        }

        /// <summary>World position of the first prop of one kind that waits in a sector nobody has seen yet (used by tests).</summary>
        public bool TryFindPlanned(PropModel model, out Vector3 world)
        {
            foreach (var plan in planned.Values)
                foreach (var p in plan)
                {
                    if (p.entry.Model != model) continue;
                    world = transform.TransformPoint(p.point);
                    return true;
                }
            world = default;
            return false;
        }

        private void Hide(Vector3Int cell)
        {
            if (byCell.TryGetValue(cell, out var list)) foreach (var prop in list) prop.SetActive(false);
        }

        private void Show(Vector3Int cell)
        {
            if (byCell.TryGetValue(cell, out var list)) foreach (var prop in list) if (!covered.Contains(prop)) prop.SetActive(true);
        }

        /// <summary>
        /// A building appeared, moved or left near a world point: the props within <paramref name="radius"/> are checked
        /// again in the next frame (after its colliders are in place). Props under a hall floor or a building's box are
        /// hidden; props whose building left come back (unless their ground was mined).
        /// </summary>
        public void Invalidate(Vector3 world, float radius)
        {
            if (pendingCover.Count >= 64) return;
            pendingCover.Add(new Vector4(world.x, world.y, world.z, radius));
            pendingCoverFrames.Add(Time.frameCount);
        }

        private void ApplyCover()
        {
            int frame = Time.frameCount;
            bool synced = false;
            for (int i = pendingCover.Count - 1; i >= 0; i--)
            {
                if (pendingCoverFrames[i] >= frame) continue;
                // The building was posed this frame or the last: its colliders must be where it stands (once per batch).
                if (!synced) { Physics.SyncTransforms(); synced = true; }
                Vector4 spot = pendingCover[i];
                pendingCover.RemoveAt(i);
                pendingCoverFrames.RemoveAt(i);
                var centre = new Vector3(spot.x, spot.y, spot.z);
                float reach = spot.w + SectorSize;
                foreach (var sector in sectorList)
                {
                    if ((sector.position - centre).sqrMagnitude > reach * reach) continue;
                    for (int c = 0; c < sector.childCount; c++)
                    {
                        var prop = sector.GetChild(c).gameObject;
                        if ((prop.transform.position - centre).sqrMagnitude > spot.w * spot.w) continue;
                        if (Covered(prop))
                        {
                            covered.Add(prop);
                            prop.SetActive(false);
                        }
                        else if (covered.Remove(prop))
                            prop.SetActive(!planet || !cellOf.TryGetValue(prop, out var cell) || planet.Data.IsSolid(cell));
                    }
                }
            }
        }

        /// <summary>
        /// A building's collider overlaps a prop or stands on its foot (hall floor, box, quay): like the grass, everything but the terrain
        /// chunks, moving bodies and the decoration's own colliders counts.
        /// </summary>
        private bool Covered(GameObject prop)
        {
            if (!planet) return false;
            Vector3 world = prop.transform.position;
            Vector3 up = (world - planet.transform.position).normalized;
            // The prop's whole body counts (a rock beside a wall, a crown reaching into a hall), shrunk a little so
            // props merely touching a quay edge stay.
            var body = prop.GetComponent<MeshRenderer>().bounds;
            int hits = Physics.OverlapBoxNonAlloc(body.center, body.extents * .8f, overlaps, Quaternion.identity, ~(1 << 2),
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (Solid(overlaps[i])) return true;
            hits = Physics.OverlapSphereNonAlloc(world + up * .3f, .4f, overlaps, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (Solid(overlaps[i])) return true;
            // A floor above or just below the prop's foot (the hall floor rarely matches the terrain): a ray from above
            // that ends a metre under the foot finds it.
            hits = Physics.RaycastNonAlloc(world + up * CoverRay, -up, rays, CoverRay + 1, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (Solid(rays[i].collider)) return true;
            return false;
        }

        /// <summary>Height of the ray that looks for a building floor above a prop (metres).</summary>
        private const float CoverRay = 3;
        private readonly RaycastHit[] rays = new RaycastHit[8];

        private bool Solid(Collider hit)
        {
            if (hit.transform.parent == planet.transform || hit.transform.IsChildOf(transform)) return false;
            return !hit.attachedRigidbody || hit.attachedRigidbody.isKinematic;
        }

        /// <summary>Sector parent of a planet-local point: props of one 28-m patch are shown and hidden together.</summary>
        private Transform Sector(Vector3 local)
        {
            var key = Vector3Int.FloorToInt(local / SectorSize);
            if (sectors.TryGetValue(key, out var sector)) return sector;
            sector = new GameObject("Sektor " + key).transform;
            sector.SetParent(transform, false);
            sector.localPosition = ((Vector3)key + Vector3.one * .5f) * SectorSize;
            sectors.Add(key, sector);
            sectorList.Add(sector);
            return sector;
        }

        /// <summary>
        /// Render streaming of the decoration: sectors beyond the horizon of the camera are switched
        /// off a few times per second (a full scan of a few hundred sectors, no allocation).
        /// </summary>
        private void UpdateSectors()
        {
            if (Time.unscaledTime < nextSectorCheck) return;
            nextSectorCheck = Time.unscaledTime + .25f;
            var view = Camera.main;
            if (!view) return;
            Vector3 eye = view.transform.position;
            float limit = SightLimit(eye);
            float near = limit * limit, far = (limit + 10) * (limit + 10);
            int active = 0;
            foreach (var sector in sectorList)
            {
                float distance = (sector.position - eye).sqrMagnitude;
                bool show = sector.gameObject.activeSelf ? distance < far : distance < near;
                if (sector.gameObject.activeSelf != show) sector.gameObject.SetActive(show);
                if (show && planned.TryGetValue(sector, out var plan))
                {
                    // First view of a lazy sector: its props are built over the next frames. At once only when the scene
                    // starts and where somebody arrives in the middle of it.
                    planned.Remove(sector);
                    var site = new SectorSite { Sector = sector, Plan = plan };
                    if (!started || distance < AtOnceDistance * AtOnceDistance) Build(site, double.MaxValue);
                    else sites.Add(site);
                }
                if (show) active++;
            }
            started = true;
            ActiveSectors = active;
        }

        /// <summary>Drawing distance of the sectors for a camera position: far enough that rocks come up over the horizon.</summary>
        private float SightLimit(Vector3 eye)
        {
            var field = planet ? planet.Earth : null;
            if (field == null) return SectorDistance;
            Vector3 local = transform.InverseTransformPoint(eye);
            float height = Flora.FloraSight.EyeHeight(local.magnitude, field.SurfaceRadius(local.normalized), field.Radius);
            return Mathf.Max(SectorDistance, Flora.FloraSight.Props(field.Radius, height));
        }

        /// <summary>A sector whose planned props are being built.</summary>
        private sealed class SectorSite
        {
            public Transform Sector;
            public List<(Entry entry, Mesh mesh, Vector3Int cell, Vector3 point, Vector3 up, int i, int seed)> Plan;
            public int Next;
        }

        /// <summary>Milliseconds per frame for building the props of new sectors (at least one prop per frame).</summary>
        public const double BuildBudgetMs = 1;
        /// <summary>A new sector whose middle is this close (metres) stands complete at once.</summary>
        private const float AtOnceDistance = 50;
        private readonly List<SectorSite> sites = new List<SectorSite>(16);
        private readonly System.Diagnostics.Stopwatch buildClock = new System.Diagnostics.Stopwatch();
        private bool started;

        /// <summary>Builds props of one sector until the clock passes the budget; true when it is complete.</summary>
        private bool Build(SectorSite site, double budget)
        {
            while (site.Next < site.Plan.Count)
            {
                var p = site.Plan[site.Next++];
                // Ground mined and buildings placed since the plan are respected here (Spawn).
                Spawn(p.entry, p.mesh, p.cell, transform.TransformPoint(p.point), transform.TransformDirection(p.up), p.i, p.seed);
                Planned--;
                if (site.Next < site.Plan.Count && buildClock.Elapsed.TotalMilliseconds > budget) return false;
            }
            return true;
        }

        /// <summary>Goes on with the sectors in the order they came into view; those out of view again wait.</summary>
        private void BuildSites(double budget)
        {
            buildClock.Restart();
            for (int s = 0; s < sites.Count;)
            {
                if (!sites[s].Sector.gameObject.activeSelf) { s++; continue; }
                if (!Build(sites[s], budget)) return;
                sites.RemoveAt(s);
                if (buildClock.Elapsed.TotalMilliseconds > budget) return;
            }
        }

        /// <summary>Updates the sector visibility now and completes every sector in view (shots, tests).</summary>
        public void RefreshNow()
        {
            nextSectorCheck = 0;
            UpdateSectors();
            BuildSites(double.MaxValue);
        }

        private static readonly Unity.Profiling.ProfilerMarker UpdateMarker = new Unity.Profiling.ProfilerMarker("PH.Decoration");

        private void Update()
        {
            using var _ = UpdateMarker.Auto();
            if (pendingCover.Count > 0) ApplyCover();
            UpdateSectors();
            if (sites.Count > 0) BuildSites(BuildBudgetMs);
        }

        private void OnDestroy()
        {
            if (planet) { planet.CellMined -= Hide; planet.CellRestored -= Show; }
            if (finish) Destroy(finish);
            foreach (var pair in oreFinish) if (pair.Value != null && pair.Value.Length > 0 && pair.Value[0]) Destroy(pair.Value[0]);
        }

        // ------------------------------------------------------------------ ore signs (#257)

        /// <summary>Attempts per authored planet area, and the deepest ore a sign points to (metres below the surface).</summary>
        public const int OreSignAttempts = 300;
        public const float OreSignDepth = 8, OreSignStep = 1.5f;
        private const int OreSignSalt = 104729;

        /// <summary>Planned or placed ore signs (planet-local ground point, the ore below, its depth); deterministic.</summary>
        private readonly List<(Vector3 point, MaterialId ore, float depth)> oreSigns = new List<(Vector3, MaterialId, float)>();
        private readonly Dictionary<MaterialId, Material[]> oreFinish = new Dictionary<MaterialId, Material[]>();

        public int OreSignCount => oreSigns.Count;

        /// <summary>One planned ore sign: planet-local ground point, the ore below and its depth (tests, developer tools).</summary>
        public (Vector3 point, MaterialId ore, float depth) OreSign(int index) => oreSigns[index];

        /// <summary>
        /// The first ore within <see cref="OreSignDepth"/> straight below a surface direction (original terrain), or None.
        /// Shared by the scatter and the tests, so a sign never stands on barren ground.
        /// </summary>
        public static MaterialId OreBelow(EarthPlanetField field, Vector3 normal, out float depth)
        {
            float top = field.SurfaceRadius(normal);
            for (depth = 2.5f; depth <= OreSignDepth; depth += OreSignStep)
            {
                var material = field.MaterialAt(normal * (top - depth));
                if (Progression.OreBearing.IsOre(material)) return material;
            }
            depth = 0;
            return MaterialId.None;
        }

        /// <summary>
        /// Glowing rock piles in the ore's colour where a deposit lies close below (the in-world hint how to find ore):
        /// the sign stands on a terrain cell and disappears like any prop when the player digs it away.
        /// </summary>
        private void ScatterOreSigns(VoxelPlanet moon, ModelLibrary models, System.Func<Vector3, bool> reserved, float area)
        {
            var field = moon.Earth;
            var mesh = models.PropMesh(PropModel.RockCluster) ?? models.PropMesh(PropModel.Rock);
            if (!mesh || field == null) return;
            int attempts = Mathf.RoundToInt(OreSignAttempts * area);
            for (int i = 0; i < attempts; i++)
            {
                float y = 1 - 2 * (i + Hash(i, OreSignSalt, 1)) / attempts;
                float ring = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                float angle = i * 2.399963f + Hash(i, OreSignSalt, 2) * 6.2832f;
                var normal = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)).normalized;
                Vector3 surface = normal * field.SurfaceRadius(normal);
                // No signs under water (sea floor, lakes): nobody would see them there.
                int water = field.WaterBodyAt(normal);
                if (reserved(surface) || (water >= 0 && surface.magnitude < field.LevelOf(water))) continue;
                var ore = OreBelow(field, normal, out float depth);
                if (ore == MaterialId.None) continue;
                if (!Ground(moon, normal, out var point, out var groundNormal, out var cell)
                    || Vector3.Dot(groundNormal, transform.TransformDirection(normal)) < .78f) continue;
                var entry = new Entry(PropModel.RockCluster, 1, .55f, .8f, Biome.Any, false, .1f, 0, ore);
                Place(entry, mesh, cell, point, groundNormal, i, OreSignSalt);
                oreSigns.Add((transform.InverseTransformPoint(point), ore, depth));
            }
        }

        /// <summary>
        /// The nearest ore sign within <paramref name="range"/> metres of a planet-local point whose ground is still
        /// there; false if none. Allocation-free linear scan (a few hundred signs, called twice a second).
        /// </summary>
        public bool NearestOreSign(Vector3 local, float range, out MaterialId ore, out float depth)
        {
            ore = MaterialId.None;
            depth = 0;
            float best = range * range;
            for (int i = 0; i < oreSigns.Count; i++)
            {
                var sign = oreSigns[i];
                float d = (sign.point - local).sqrMagnitude;
                if (d >= best) continue;
                if (planet != null && !planet.Data.IsSolid(Vector3Int.FloorToInt(sign.point - sign.point.normalized * .5f))) continue;
                best = d;
                ore = sign.ore;
                depth = sign.depth;
            }
            return ore != MaterialId.None;
        }

        private Material[] OreFinish(MaterialId ore, int slots)
        {
            if (!oreFinish.TryGetValue(ore, out var set))
            {
                var material = new Material(Resources.Load<Shader>("FieldFinish")) { name = "Erzfindling " + ore, enableInstancing = true };
                material.SetColor("_Tint", (Color)UI.IconKit.MaterialColor(ore));
                material.SetFloat("_Glow", 1.4f);
                // One mesh (the rock cluster) for every sign: the slot count is the same for all of them.
                oreFinish[ore] = set = slots > 1 ? new[] { material, material } : new[] { material };
            }
            return set;
        }

        private static float Hash(int i, int salt, int channel)
        {
            unchecked
            {
                uint h = (uint)i * 0x9E3779B1u ^ (uint)salt * 0x85EBCA77u ^ (uint)channel * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
