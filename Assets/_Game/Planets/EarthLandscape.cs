using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    public sealed class EarthLandscape : MonoBehaviour
    {
        private VoxelPlanet planet;
        private Camera view;
        private Material sky, water, foliage;
        private Mesh treeMesh, lakeMesh;
        // Final Blender trees when assigned; the generated pine stays as fallback (and is the only mesh we own).
        private Mesh[] treeMeshes;
        private readonly Dictionary<Vector3Int, GameObject> trees = new Dictionary<Vector3Int, GameObject>();
        private readonly HashSet<Vector3Int> harvested = new HashSet<Vector3Int>();
        public Transform LakeSurface { get; private set; }
        public int PlantCount => trees.Count;
        public int HarvestRevision { get; private set; }
        public IEnumerable<Vector3Int> Harvested => harvested;
        public int HarvestedCount => harvested.Count;
        public IEnumerable<Vector3Int> PlantKeys => trees.Keys;
        public Transform Mushroom { get; private set; }
        public PlanetDecoration Decoration { get; private set; }
        public int ConfettiPops { get; private set; }
        private Mining.MiningDebris confetti;
        private float squash;

        public void Populate(VoxelPlanet moon, Camera camera, ModelLibrary models = null)
        {
            planet = moon;
            view = camera;
            transform.SetPositionAndRotation(moon.transform.position, moon.transform.rotation);
            foliage = FieldProps.Finish();
            water = new Material(Resources.Load<Shader>("LakeWater"));
            sky = new Material(Resources.Load<Shader>("EarthSky"));
            var sun = RenderSettings.sun;
            if (!sun) sun = FindFirstObjectByType<Light>();
            PlanetAtmosphere.Apply(sun);
            sky.SetVector("_SunDirection", sun ? -sun.transform.forward : Vector3.up);
            var backdrop = view.gameObject.AddComponent<Skybox>();
            backdrop.material = sky;
            view.clearFlags = CameraClearFlags.Skybox;
            lakeMesh = Lake(moon.Earth);
            LakeSurface = Model("Bergsee", lakeMesh, water).transform;
            treeMesh = Pine();
            var round = models ? models.PropMesh(PropModel.TreeRound) : null;
            var spire = models ? models.PropMesh(PropModel.TreeSpire) : null;
            treeMeshes = round && spire ? new[] { round, spire } : new[] { treeMesh };
            Physics.SyncTransforms();
            for (int i = 0; i < 200; i++)
            {
                float y = 1 - 2 * (i + .5f) / 200;
                float ring = Mathf.Sqrt(1 - y * y);
                float angle = i * 2.399963f;
                Plant(new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)), i);
            }
            // A small grove frames the lake from the landing site.
            for (int i = 0; i < 10; i++)
            {
                float angle = i * 2.399963f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (8.5f + i % 3);
                Plant((EarthPlanetField.LakeDirection * moon.Earth.Radius + offset).normalized, i);
            }
            PlaceMushroom(moon.Earth, models);
            PlaceFlags(moon, models);
            Decoration = new GameObject("Dekoration").AddComponent<PlanetDecoration>();
            Decoration.transform.SetParent(transform, false);
            Decoration.Scatter(moon, models, IsReserved);
            planet.CellMined += RemoveUnsupportedTree;
            planet.CellRestored += RestoreTree;
        }

        // Easter egg: a confetti mushroom on the floor of the crystal cave.
        private void PlaceMushroom(EarthPlanetField field, ModelLibrary models)
        {
            Vector3 up = EarthPlanetField.CrystalDirection;
            Vector3 floor = field.CrystalCave - up * (EarthPlanetField.CrystalCaveRadius - .05f);
            Mushroom = new GameObject("Konfetti-Pilz").transform;
            Mushroom.SetParent(transform, false);
            Mushroom.localPosition = floor;
            Mushroom.localRotation = Quaternion.FromToRotation(Vector3.up, up);
            var model = models ? ModelLibrary.Spawn(models.Prop(PropModel.ConfettiMushroom), Mushroom, foliage) : null;
            if (model)
            {
                // Final model is 1.23 m; the easter egg stays knee-high so the pop radius still fits the cap.
                model.localScale = Vector3.one * .6f;
            }
            else BuildMushroomFallback();
            confetti = new GameObject("Konfetti").AddComponent<Mining.MiningDebris>();
            confetti.transform.SetParent(transform, false);
            confetti.Prepare(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        }

        private void BuildMushroomFallback()
        {
            FieldProps.Part(Mushroom, "Stiel", PrimitiveType.Cylinder, Vector3.up * .25f, new Vector3(.18f, .25f, .18f), new Color(.96f, .94f, .88f), foliage);
            FieldProps.Part(Mushroom, "Hut", PrimitiveType.Sphere, Vector3.up * .55f, new Vector3(.62f, .32f, .62f), new Color(.62f, .38f, .95f), foliage);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 72 * Mathf.Deg2Rad;
                FieldProps.Part(Mushroom, "Tupfen", PrimitiveType.Sphere, new Vector3(Mathf.Cos(angle) * .2f, .66f, Mathf.Sin(angle) * .2f),
                    Vector3.one * .08f, Color.white, foliage);
            }
        }

        /// <summary>Company flags mark the landing base (design: "intergalaktische Rohstofffirma").</summary>
        private void PlaceFlags(VoxelPlanet moon, ModelLibrary models)
        {
            var flag = models ? models.Prop(PropModel.CompanyFlag) : null;
            if (!flag) return;
            var spots = new[] { new Vector3(4, 0, 9), new Vector3(-3, 0, 12), new Vector3(9, 0, 15) };
            foreach (var offset in spots)
            {
                Vector3 normal = (moon.Earth.SpawnDirection * moon.Earth.Radius + offset).normalized;
                var ray = new Ray(transform.TransformPoint(normal * (moon.Earth.Extent + 3)), transform.TransformDirection(-normal));
                if (!Physics.Raycast(ray, out var hit, moon.Earth.Extent, ~0, QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<VoxelPlanet>() != moon) continue;
                var instance = ModelLibrary.Spawn(flag, transform, foliage);
                instance.SetPositionAndRotation(hit.point - hit.normal * .1f, Quaternion.FromToRotation(Vector3.up, hit.normal));
            }
        }

        /// <summary>Pops the mushroom if the view ray passes its cap within reach.</summary>
        public bool TryPopMushroom(Vector3 origin, Vector3 direction, float reach)
        {
            if (!Mushroom || squash > 0) return false;
            Vector3 cap = Mushroom.position + Mushroom.up * .5f;
            float along = Vector3.Dot(cap - origin, direction);
            if (along <= 0 || along > reach || (cap - (origin + direction * along)).sqrMagnitude > .45f * .45f) return false;
            ConfettiPops++;
            squash = 1;
            confetti.Confetti(cap, Mushroom.up);
            return true;
        }

        private void LateUpdate()
        {
            if (Mushroom)
            {
                squash = Mathf.Max(0, squash - Time.deltaTime * .8f);
                float bounce = Mathf.Sin(squash * Mathf.PI * 4) * squash * .35f;
                Mushroom.localScale = new Vector3(1 + bounce, 1 - bounce, 1 + bounce);
            }
            if (view) sky.SetVector("_LocalUp", (view.transform.position - transform.position).normalized);
        }

        private void Plant(Vector3 normal, int index)
        {
            var field = planet.Earth;
            Vector3 point = normal * field.SurfaceRadius(normal);
            if (IsReserved(point)) return;
            var ray = new Ray(transform.TransformPoint(normal * (field.Extent + 3)), transform.TransformDirection(-normal));
            if (!Physics.Raycast(ray, out var hit, 23) || hit.collider.GetComponentInParent<VoxelPlanet>() != planet ||
                Vector3.Dot(hit.normal, -ray.direction) < .7f) return;
            Vector3Int cell = planet.CellAt(hit);
            if (trees.ContainsKey(cell)) return;
            var tree = Model("Kiefer", treeMeshes[index % treeMeshes.Length], foliage);
            tree.transform.position = hit.point + ray.direction * .09f;
            tree.transform.localRotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0,index * 37,0);
            tree.transform.localScale = Vector3.one * (.72f + .13f * (index % 6));
            trees.Add(cell, tree);
        }

        /// <summary>Lake basin and the landing base stay free of plants and decoration (planet-local point).</summary>
        public bool IsReserved(Vector3 point)
        {
            var field = planet.Earth;
            Vector3 normal = point.normalized;
            return (normal - EarthPlanetField.LakeDirection).sqrMagnitude * field.Radius * field.Radius < 53 ||
                (point.y > field.Radius * .55f && point.z > -14 && point.z < 31 && point.x > -6 && point.x < 16);
        }

        public bool IsPlant(Vector3Int key) => trees.ContainsKey(key);

        /// <summary>Finds the nearest standing plant whose trunk passes the view ray within reach.</summary>
        public bool TryFindPlant(Vector3 origin, Vector3 direction, float reach, out Vector3Int key)
        {
            key = default;
            float best = reach;
            foreach (var pair in trees)
            {
                var tree = pair.Value.transform;
                if (!pair.Value.activeSelf) continue;
                float scale = tree.localScale.x;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 point = tree.position + tree.up * (.6f + i * 1.1f) * scale;
                    float along = Vector3.Dot(point - origin, direction);
                    if (along <= 0 || along >= best) continue;
                    if ((point - (origin + direction * along)).sqrMagnitude > (.75f * scale) * (.75f * scale)) continue;
                    best = along;
                    key = pair.Key;
                }
            }
            return best < reach;
        }

        /// <summary>Removes a standing plant for good. Returns false if it does not exist or is gone.</summary>
        public bool Harvest(Vector3Int key)
        {
            if (!trees.TryGetValue(key, out var tree) || !tree.activeSelf || !harvested.Add(key)) return false;
            tree.SetActive(false);
            HarvestRevision++;
            return true;
        }

        /// <summary>Applies the harvested set of a save; other plants stand again where their ground exists.</summary>
        public void ApplyHarvested(Vector3Int[] keys)
        {
            harvested.Clear();
            if (keys != null) foreach (var key in keys) if (trees.ContainsKey(key)) harvested.Add(key);
            foreach (var pair in trees) pair.Value.SetActive(!harvested.Contains(pair.Key) && planet.Data.IsSolid(pair.Key));
            HarvestRevision++;
        }

        private void RemoveUnsupportedTree(Vector3Int cell)
        {
            if (!trees.TryGetValue(cell, out var tree)) return;
            tree.SetActive(false);
        }

        private void RestoreTree(Vector3Int cell)
        {
            if (trees.TryGetValue(cell, out var tree) && !harvested.Contains(cell)) tree.SetActive(true);
        }

        private GameObject Model(string label, Mesh mesh, Material finish)
        {
            var obj = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(transform, false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial = finish;
            return obj;
        }

        private static Mesh Lake(EarthPlanetField field)
        {
            const int sides = 48, rings = 8;
            var up = EarthPlanetField.LakeDirection;
            var rotation = Quaternion.FromToRotation(Vector3.up, up);
            var vertices = new Vector3[1 + sides * rings];
            var uv = new Vector2[vertices.Length];
            var triangles = new List<int>();
            vertices[0] = up * field.WaterRadius;
            for (int ring = 0; ring < rings; ring++)
            for (int j = 0; j < sides; j++)
            {
                float angle = j * 2 * Mathf.PI / sides;
                var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (ring + 1);
                int a = 1 + ring * sides + j, b = 1 + ring * sides + (j + 1) % sides;
                vertices[a] = (up * field.WaterRadius + rotation * offset).normalized * field.WaterRadius;
                uv[a] = new Vector2(offset.x, offset.z);
                int inner = ring == 0 ? 0 : a - sides;
                triangles.Add(inner); triangles.Add(b); triangles.Add(a);
                if (ring == 0) continue;
                triangles.Add(inner); triangles.Add(b - sides); triangles.Add(b);
            }
            var mesh = new Mesh { name = "Seeoberfläche", vertices = vertices, uv = uv, triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh Pine()
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            void Tier(float bottom, float top, float width, float tip, Color color, float twist)
            {
                for (int j = 0; j < 7; j++)
                {
                    Vector3 Ring(int k) => new Vector3(Mathf.Cos(k * 2 * Mathf.PI / 7 + twist), 0,
                        Mathf.Sin(k * 2 * Mathf.PI / 7 + twist));
                    Vector3 a = Ring(j), b = Ring(j + 1);
                    int n = vertices.Count;
                    vertices.Add(a * width + Vector3.up * bottom);
                    vertices.Add(a * tip + Vector3.up * top);
                    vertices.Add(b * tip + Vector3.up * top);
                    vertices.Add(b * width + Vector3.up * bottom);
                    for (int k = 0; k < 4; k++) colors.Add(color);
                    indices.Add(n); indices.Add(n+1); indices.Add(n+3);
                    if (tip > 0) { indices.Add(n+1); indices.Add(n+2); indices.Add(n+3); }
                }
            }
            Tier(0,1.8f,.17f,.1f,new Color(.36f,.21f,.11f),0);
            Tier(.85f,2.55f,1.05f,0,new Color(.09f,.34f,.21f),0);
            Tier(1.49f,3.08f,.85f,0,new Color(.12f,.44f,.27f),.39f);
            Tier(2.13f,3.66f,.61f,0,new Color(.23f,.55f,.32f),.14f);
            var mesh = new Mesh { name = "Etagenkiefer" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            if (planet) { planet.CellMined -= RemoveUnsupportedTree; planet.CellRestored -= RestoreTree; }
            Destroy(treeMesh); Destroy(lakeMesh);
            Destroy(foliage); Destroy(water); Destroy(sky);
        }
    }
}
