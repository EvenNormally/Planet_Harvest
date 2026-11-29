using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>Surface region a prop belongs to. Derived from the generator, so host and guest agree.</summary>
    public enum Biome { Meadow, Shore, Highland, Cave, Any }

    /// <summary>
    /// Scatters the Blender decoration set (grass, flowers, mushrooms, rocks, crystals, landscape pieces) over the
    /// surface, biome by biome. Purely visual: no resources, and colliders only on walkable pieces (rock arch,
    /// bridge). Every prop stands on one terrain cell and disappears when that cell is mined, and returns when a load
    /// restores it. Placement is deterministic, so host and guest see the same planet.
    /// </summary>
    public sealed class PlanetDecoration : MonoBehaviour
    {
        private readonly struct Entry
        {
            public readonly PropModel Model;
            public readonly int Attempts;
            public readonly float MinScale, MaxScale;
            public readonly Biome Biome;
            public readonly bool Shadows, Walkable;
            /// <summary>Metres the pivot sinks below the contact point (bigger for wide pieces on curved ground).</summary>
            public readonly float Sink;

            public Entry(PropModel model, int attempts, float min, float max, Biome biome, bool shadows = true,
                float sink = .06f, bool walkable = false)
            {
                Model = model; Attempts = attempts; MinScale = min; MaxScale = max; Biome = biome;
                Shadows = shadows; Sink = sink; Walkable = walkable;
            }
        }

        /// <summary>How many props of each kind are attempted; rejected spots (base, lake, steep, wrong biome) are skipped.</summary>
        private static readonly Entry[] Plan =
        {
            // v1 set, authored at reference size (tall mushroom ~3 m, tuft 0.4 m).
            new Entry(PropModel.GrassTuft, 420, 2.4f, 4f, Biome.Any, false),
            new Entry(PropModel.Bush, 70, .9f, 1.6f, Biome.Meadow, false),
            new Entry(PropModel.MushroomOrange, 36, .9f, 1.7f, Biome.Meadow),
            new Entry(PropModel.MushroomRed, 20, .6f, 1.1f, Biome.Meadow),
            new Entry(PropModel.MushroomCluster, 22, .8f, 1.3f, Biome.Meadow),
            new Entry(PropModel.Rock, 46, .7f, 1.5f, Biome.Any),
            new Entry(PropModel.RockCluster, 24, .7f, 1.3f, Biome.Any),
            new Entry(PropModel.Boulder, 8, .6f, 1f, Biome.Highland, true, .3f),
            new Entry(PropModel.CrystalMagenta, 10, .6f, 1.1f, Biome.Highland),
            new Entry(PropModel.CrystalCyan, 10, .6f, 1.1f, Biome.Highland),
            // v2 vegetation
            new Entry(PropModel.GrassPatch, 150, .9f, 1.4f, Biome.Meadow, false),
            new Entry(PropModel.GrassTall, 50, .8f, 1.2f, Biome.Meadow, false),
            new Entry(PropModel.FlowerGlow, 36, .9f, 1.3f, Biome.Meadow, false),
            new Entry(PropModel.FlowerStar, 30, .9f, 1.3f, Biome.Meadow, false),
            new Entry(PropModel.FlowerBell, 26, .9f, 1.3f, Biome.Meadow, false),
            new Entry(PropModel.Fern, 40, .8f, 1.3f, Biome.Meadow, false),
            new Entry(PropModel.BushRound, 30, .8f, 1.2f, Biome.Meadow),
            new Entry(PropModel.PlantPod, 18, .9f, 1.2f, Biome.Meadow),
            new Entry(PropModel.PlantTentacle, 14, .9f, 1.2f, Biome.Meadow),
            new Entry(PropModel.Sapling, 20, .8f, 1.2f, Biome.Meadow),
            new Entry(PropModel.TreeSpiral, 8, .8f, 1.1f, Biome.Meadow, true, .15f),
            new Entry(PropModel.TreeGiantMushroom, 3, .7f, .9f, Biome.Meadow, true, .3f),
            new Entry(PropModel.ReedCluster, 40, .8f, 1.3f, Biome.Shore, false),
            new Entry(PropModel.MossClump, 30, .9f, 1.4f, Biome.Shore, false),
            new Entry(PropModel.CactusAlien, 24, .8f, 1.2f, Biome.Highland),
            // v2 landscape
            new Entry(PropModel.RockPebbles, 40, .9f, 1.4f, Biome.Any, false),
            new Entry(PropModel.RockLayered, 10, .6f, 1f, Biome.Highland, true, .45f),
            new Entry(PropModel.RockPillar, 6, .7f, 1f, Biome.Highland, true, .4f),
            new Entry(PropModel.CliffChunk, 3, .6f, .8f, Biome.Highland, true, .9f),
            new Entry(PropModel.RockArch, 2, .7f, .8f, Biome.Highland, true, .5f, true),
            new Entry(PropModel.GeyserVent, 3, .8f, 1f, Biome.Highland, false, .2f),
            new Entry(PropModel.BeaconTower, 2, 1f, 1f, Biome.Highland, true, .2f),
            new Entry(PropModel.LogFallen, 6, .8f, 1f, Biome.Meadow, true, .2f),
            new Entry(PropModel.TreeStump, 8, .7f, 1f, Biome.Meadow, true, .15f),
            new Entry(PropModel.PondRim, 2, .8f, .9f, Biome.Meadow, false, .25f),
            new Entry(PropModel.PathStones, 4, 1f, 1f, Biome.Shore, false, .02f),
            new Entry(PropModel.ParkingMeter, 1, 1f, 1f, Biome.Highland),
        };

        /// <summary>Crystal cave interior (rays from the cave centre to its walls).</summary>
        private static readonly Entry[] CavePlan =
        {
            new Entry(PropModel.TreeCrystal, 4, .6f, .8f, Biome.Cave),
            new Entry(PropModel.CrystalGeode, 3, .6f, .8f, Biome.Cave, true, .2f),
            new Entry(PropModel.CrystalCyan, 6, .6f, 1f, Biome.Cave),
            new Entry(PropModel.CrystalMagenta, 6, .6f, 1f, Biome.Cave),
            new Entry(PropModel.MossClump, 10, .8f, 1.2f, Biome.Cave, false),
        };

        private readonly Dictionary<Vector3Int, List<GameObject>> byCell = new Dictionary<Vector3Int, List<GameObject>>();
        private readonly List<Transform> floating = new List<Transform>();
        private readonly List<Vector3> floatingRest = new List<Vector3>();
        private VoxelPlanet planet;
        private Material finish;
        private Material[] lit;
        public int Count { get; private set; }

        public void Scatter(VoxelPlanet moon, ModelLibrary models, System.Func<Vector3, bool> reserved)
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
            foreach (var entry in Plan)
            {
                var mesh = models.PropMesh(entry.Model);
                seedOffset += 7919;
                if (!mesh) continue;
                for (int i = 0; i < entry.Attempts; i++)
                {
                    float y = 1 - 2 * (i + Hash(i, seedOffset, 1)) / entry.Attempts;
                    float ring = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                    float angle = i * 2.399963f + Hash(i, seedOffset, 2) * 6.2832f;
                    var normal = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)).normalized;
                    Vector3 surface = normal * field.SurfaceRadius(normal);
                    if (reserved(surface) || !Matches(entry.Biome, BiomeAt(field, normal))) continue;
                    var ray = new Ray(transform.TransformPoint(normal * (field.Extent + 3)), transform.TransformDirection(-normal));
                    if (!Physics.Raycast(ray, out var hit, field.Extent, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                        || hit.collider.GetComponentInParent<VoxelPlanet>() != moon
                        || Vector3.Dot(hit.normal, -ray.direction) < .78f) continue;
                    // Wide pieces follow planet-up so they do not tip on a single facet; small ones follow the ground.
                    Vector3 up = entry.Sink > .1f ? -ray.direction : hit.normal;
                    Place(entry, mesh, moon.CellAt(hit), hit.point, up, i, seedOffset);
                }
            }
            ScatterCave(moon, models);
            PlaceFloatingIslands(moon, models);
            moon.CellMined += Hide;
            moon.CellRestored += Show;
        }

        /// <summary>Region of a surface direction (planet-local unit vector).</summary>
        public static Biome BiomeAt(EarthPlanetField field, Vector3 normal)
        {
            float lake = (normal - EarthPlanetField.LakeDirection).magnitude * field.Radius;
            if (lake < 15) return Biome.Shore;
            return field.SurfaceRadius(normal) - field.Radius > 2.2f ? Biome.Highland : Biome.Meadow;
        }

        private static bool Matches(Biome wanted, Biome actual) =>
            wanted == actual || (wanted == Biome.Any && actual != Biome.Shore);

        private void ScatterCave(VoxelPlanet moon, ModelLibrary models)
        {
            var field = moon.Earth;
            Vector3 centre = transform.TransformPoint(field.CrystalCave);
            Vector3 caveUp = transform.TransformDirection(EarthPlanetField.CrystalDirection);
            int seedOffset = 104729;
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
                    if (!Physics.Raycast(centre, world, out var hit, EarthPlanetField.CrystalCaveRadius + 2, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                        || hit.collider.GetComponentInParent<VoxelPlanet>() != moon) continue;
                    Place(entry, mesh, moon.CellAt(hit), hit.point, hit.normal, i, seedOffset);
                }
            }
        }

        /// <summary>Floating islands hang in the sky above the meadow (intended), bound to no cell.</summary>
        private void PlaceFloatingIslands(VoxelPlanet moon, ModelLibrary models)
        {
            var prefab = models.Prop(PropModel.FloatingIsland);
            if (!prefab) return;
            var field = moon.Earth;
            Vector3[] spots = { new Vector3(.8f, .35f, -.5f), new Vector3(-.7f, .1f, -.7f), new Vector3(.1f, -.6f, .8f) };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 normal = spots[i].normalized;
                var island = ModelLibrary.Spawn(prefab, transform, finish);
                island.localPosition = normal * (field.SurfaceRadius(normal) + 14 + i * 3);
                island.localRotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, i * 77, 0);
                island.localScale = Vector3.one * (1.1f - i * .1f);
                floating.Add(island);
                floatingRest.Add(island.localPosition);
                Count++;
            }
        }

        private Transform Place(in Entry entry, Mesh mesh, Vector3Int cell, Vector3 point, Vector3 up, int i, int seedOffset)
        {
            var prop = new GameObject(entry.Model.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            prop.transform.SetParent(transform, false);
            prop.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = prop.GetComponent<MeshRenderer>();
            if (mesh.subMeshCount > 1) renderer.sharedMaterials = lit;
            else renderer.sharedMaterial = finish;
            // Small props do not need to cast shadows; trees, mushrooms and rocks do.
            renderer.shadowCastingMode = entry.Shadows
                ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            float scale = Mathf.Lerp(entry.MinScale, entry.MaxScale, Hash(i, seedOffset, 4));
            prop.transform.SetPositionAndRotation(point - up * entry.Sink * scale,
                Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, Hash(i, seedOffset, 3) * 360, 0));
            prop.transform.localScale = Vector3.one * scale;
            if (entry.Walkable)
            {
                var walk = new GameObject("Begehbar");
                walk.transform.SetParent(prop.transform, false);
                walk.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            if (!byCell.TryGetValue(cell, out var list)) byCell.Add(cell, list = new List<GameObject>(2));
            list.Add(prop);
            Count++;
            return prop.transform;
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
            var entry = new Entry(model, 1, scale, scale, Biome.Any, true, sink, false);
            var placed = Place(entry, mesh, planet.CellAt(hit), hit.point, up, 0, 0);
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

        /// <summary>Walkable piece with an exact mesh collider (bridge, arch).</summary>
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

        /// <summary>Number of placed props of one kind (used by tests).</summary>
        public int CountOf(PropModel model)
        {
            string label = model.ToString();
            int count = 0;
            foreach (var list in byCell.Values) foreach (var prop in list) if (prop.name == label) count++;
            return count;
        }

        private void Hide(Vector3Int cell)
        {
            if (byCell.TryGetValue(cell, out var list)) foreach (var prop in list) prop.SetActive(false);
        }

        private void Show(Vector3Int cell)
        {
            if (byCell.TryGetValue(cell, out var list)) foreach (var prop in list) prop.SetActive(true);
        }

        private void Update()
        {
            // Floating islands bob gently; three transforms, no allocation.
            for (int i = 0; i < floating.Count; i++)
                floating[i].localPosition = floatingRest[i] + floatingRest[i].normalized * (Mathf.Sin(Time.time * .4f + i * 2.1f) * .6f);
        }

        private void OnDestroy()
        {
            if (planet) { planet.CellMined -= Hide; planet.CellRestored -= Show; }
            if (finish) Destroy(finish);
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
