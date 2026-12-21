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
        private readonly List<Mesh> lakeMeshes = new List<Mesh>();
        /// <summary>Water surfaces of the large lakes (index 1.. of EarthPlanetField.Lakes).</summary>
        public IReadOnlyList<Mesh> LakeMeshes => lakeMeshes;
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
        /// <summary>Instanced 3D grass on the turf near the camera (visual only).</summary>
        public GrassRenderer Grass { get; private set; }
        /// <summary>The three cities of the coast planet (baked worlds only).</summary>
        public CoastSettlements Settlements { get; private set; }
        /// <summary>
        /// Water surface parents per entry of <see cref="EarthPlanetField.Lakes"/>. Each sits at the planet centre and is
        /// scaled uniformly, which moves its surface along the radial as the body is pumped (<see cref="Water"/>).
        /// </summary>
        public readonly List<Transform> WaterBodies = new List<Transform>();
        /// <summary>Current water line of every body: the one source for swimming, placement and the surfaces.</summary>
        public WaterLevels Water { get; private set; }
        private int shownRevision = -1;
        /// <summary>One material per water body (colours, swell, level), in the order of <see cref="WaterBodies"/>.</summary>
        private readonly List<Material> waterMaterials = new List<Material>();
        private static readonly int LevelId = Shader.PropertyToID("_Level"), WaterTimeId = Shader.PropertyToID("_PH_WaterTime"),
            WorldToPlanetId = Shader.PropertyToID("_PH_WorldToPlanet");

        /// <summary>
        /// Material of a water body: the shared shader with the body's colours, swell scale and texture axes (the tangent
        /// plane at its centre, so the small ripples have no seam). <paramref name="shell"/>: the mesh is a planet shell
        /// with ground radii in UV1 (baked worlds) and gets the real swell.
        /// </summary>
        private Material WaterMaterial(LakeBasin basin, int body, float top, bool shell)
        {
            var material = new Material(water) { name = "Wasser " + (basin.Name ?? body.ToString()) };
            Vector3 up = basin.Direction;
            Vector3 u = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            material.SetVector("_AxisU", u);
            material.SetVector("_AxisV", Vector3.Cross(up, u));
            material.SetTexture("_Detail", WaterTextures.Detail);
            material.SetFloat("_Top", top);
            material.SetFloat(LevelId, top);
            material.SetFloat("_Radial", shell ? 1 : 0);
            material.SetFloat("_WaveScale", WaterWaves.ScaleOf(basin.Kind));
            if (basin.Kind == WaterKind.Sea)
            {
                material.SetColor("_Shallow", new Color(.30f, .90f, .84f));
                material.SetColor("_Deep", new Color(.04f, .30f, .86f));
                material.SetFloat("_Clarity", .26f);
            }
            else if (body == 0)
            {
                // Mountain lake: cold and clear, one sees the bed for a long way.
                material.SetColor("_Shallow", new Color(.42f, .92f, .90f));
                material.SetColor("_Deep", new Color(.06f, .40f, .78f));
                material.SetFloat("_Clarity", .16f);
                material.SetVector("_Absorb", new Vector4(.34f, .10f, .08f, 0));
                material.SetFloat("_Foam", .7f);
            }
            else
            {
                // Spore lake: milky jade over violet depth.
                material.SetColor("_Shallow", new Color(.46f, .92f, .70f));
                material.SetColor("_Deep", new Color(.20f, .26f, .74f));
                material.SetFloat("_Clarity", .42f);
                material.SetVector("_Absorb", new Vector4(.36f, .16f, .20f, 0));
                material.SetFloat("_Foam", .6f);
            }
            waterMaterials.Add(material);
            return material;
        }

        /// <summary>Lotus and lily pads: they ride on their body's surface and settle on the bed when it runs dry there.</summary>
        private readonly struct Floater
        {
            public readonly Transform Body;
            public readonly Vector3 Direction;
            public readonly float Ground;
            public readonly int Lake;

            public Floater(Transform body, Vector3 direction, float ground, int lake)
            {
                Body = body;
                Direction = direction;
                Ground = ground;
                Lake = lake;
            }
        }

        private readonly List<Floater> floaters = new List<Floater>();
        private const float FloatLift = .02f;

        private void Float(Transform pad, Vector3 local, int lake)
        {
            Vector3 direction = local.normalized;
            floaters.Add(new Floater(pad, direction, planet.Earth.SurfaceRadius(direction), lake));
        }

        /// <summary>Sea, mountain lake (pumpable: <see cref="LakeSurface"/>) and spore lake from the baked water map.</summary>
        private void BuildBakedWater(EarthPlanetField field, GameObject lotus)
        {
            for (int l = 0; l < field.Lakes.Count; l++)
            {
                var parent = new GameObject(field.Lakes[l].Name ?? $"Wasser {l}").transform;
                parent.SetParent(transform, false);
                var material = WaterMaterial(field.Lakes[l], l, field.LevelOf(l), true);
                foreach (var mesh in WaterSurfaces.Build(field, l))
                {
                    lakeMeshes.Add(mesh);
                    // The swell lifts the vertices out of the still mesh's bounds.
                    var bounds = mesh.bounds;
                    bounds.Expand(2);
                    mesh.bounds = bounds;
                    Model(mesh.name, mesh, material).transform.SetParent(parent, false);
                }
                WaterBodies.Add(parent);
                if (l == 0) LakeSurface = parent;
                if (!lotus || field.Lakes[l].Kind != WaterKind.Lake || l == 0) continue;
                // Floating alien lotus on the spore lake.
                var basin = field.Lakes[l];
                var turn = Quaternion.FromToRotation(Vector3.up, basin.Direction);
                for (int i = 0; i < 40; i++)
                {
                    float angle = i * 2.399963f + l;
                    float r = 60 * Mathf.Sqrt((i + .5f) / 40);
                    Vector3 local = (basin.Direction * basin.Level + turn * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * r).normalized;
                    if (field.WaterBodyAt(local) != l || field.SurfaceRadius(local) > basin.Level - .4f) continue;
                    local *= basin.Level + FloatLift;
                    var pad = ModelLibrary.Spawn(lotus, parent, foliage);
                    Float(pad, local, l);
                    pad.localPosition = local;
                    pad.localRotation = Quaternion.FromToRotation(Vector3.up, local.normalized) * Quaternion.Euler(0, i * 47, 0);
                    pad.localScale = Vector3.one * (.9f + .25f * (i % 3));
                }
            }
        }
        public int ConfettiPops { get; private set; }
        private Mining.MiningDebris confetti;
        private float squash;

        private Placement.PlanetPlacement placement;

        public void Populate(VoxelPlanet moon, Camera camera, ModelLibrary models = null, Placement.PlanetPlacement placement = null)
        {
            this.placement = placement;
            planet = moon;
            view = camera;
            transform.SetPositionAndRotation(moon.transform.position, moon.transform.rotation);
            foliage = FieldProps.Finish();
            water = new Material(Resources.Load<Shader>("LakeWater"));
            sky = new Material(Resources.Load<Shader>("EarthSky"));
            var sun = RenderSettings.sun;
            if (!sun) sun = FindFirstObjectByType<Light>();
            PlanetAtmosphere.Apply(sun);
            sunLight = sun;
            sky.SetVector("_SunDirection", sun ? -sun.transform.forward : Vector3.up);
            Grass = gameObject.AddComponent<GrassRenderer>();
            Grass.Initialize(moon, camera);
            var backdrop = view.gameObject.AddComponent<Skybox>();
            backdrop.material = sky;
            view.clearFlags = CameraClearFlags.Skybox;
            var lotus = models ? models.Prop(PropModel.AlienLakeLotus) : null;
            Water = new WaterLevels(moon.Earth) { Swell = 1 };
            if (camera && !camera.GetComponent<UnderwaterView>()) camera.gameObject.AddComponent<UnderwaterView>().Initialize(this);
            Shader.SetGlobalVectorArray("_PH_WaveVectors", Water.Waves.Vectors);
            var amplitudes = Water.Waves.Amplitudes;
            Shader.SetGlobalVector("_PH_WaveAmplitudes", new Vector4(amplitudes[0], amplitudes[1], amplitudes[2], amplitudes[3]));
            Shader.SetGlobalFloat("_PH_WaveRadius", Water.Waves.Radius);
            if (moon.Earth.Baked != null) BuildBakedWater(moon.Earth, lotus);
            else
            {
                lakeMesh = Lake(moon.Earth, moon.Earth.Lakes[0]);
                LakeSurface = Model("Bergsee", lakeMesh, WaterMaterial(moon.Earth.Lakes[0], 0, moon.Earth.LevelOf(0), false)).transform;
                WaterBodies.Add(LakeSurface);
            }
            // Generator 6: large lakes with their own water surface and floating alien lotus.
            for (int l = 1; l < moon.Earth.Lakes.Count && moon.Earth.Baked == null; l++)
            {
                var basin = moon.Earth.Lakes[l];
                var mesh = Lake(moon.Earth, basin);
                lakeMeshes.Add(mesh);
                var surface = Model($"Großsee {l}", mesh, WaterMaterial(basin, l, moon.Earth.LevelOf(l), false)).transform;
                WaterBodies.Add(surface);
                if (!lotus) continue;
                var turn = Quaternion.FromToRotation(Vector3.up, basin.Direction);
                int count = Mathf.RoundToInt(basin.Radius * .6f);
                for (int i = 0; i < count; i++)
                {
                    float angle = i * 2.399963f + l;
                    float r = basin.Radius * .55f * Mathf.Sqrt((i + .5f) / count);
                    var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * r;
                    Vector3 local = (basin.Direction * moon.Earth.WaterLevel + turn * offset).normalized * (moon.Earth.WaterLevel + FloatLift);
                    var pad = ModelLibrary.Spawn(lotus, surface, foliage);
                    Float(pad, local, l);
                    pad.localPosition = local;
                    pad.localRotation = Quaternion.FromToRotation(Vector3.up, local.normalized) * Quaternion.Euler(0, i * 47, 0);
                    pad.localScale = Vector3.one * (.9f + .25f * (i % 3));
                }
            }
            treeMesh = Pine();
            var round = models ? models.PropMesh(PropModel.TreeRound) : null;
            var spire = models ? models.PropMesh(PropModel.TreeSpire) : null;
            treeMeshes = round && spire ? new[] { round, spire } : new[] { treeMesh };
            // v2 trees add variety; which mesh a tree uses is cosmetic, its key (cell) stays the same.
            if (round && spire)
            {
                var extra = new List<Mesh>(treeMeshes);
                foreach (var kind in new[] { PropModel.TreeBulb, PropModel.TreePalm, PropModel.TreeSpiral })
                {
                    var mesh = models.PropMesh(kind);
                    if (mesh) extra.Add(mesh);
                }
                treeMeshes = extra.ToArray();
            }
            Physics.SyncTransforms();
            // Trees scale with the surface (200 on the 120-m planet).
            int treeCount = Mathf.RoundToInt(200 * moon.Earth.Radius * moon.Earth.Radius / (120f * 120f));
            for (int i = 0; i < treeCount; i++)
            {
                float y = 1 - 2 * (i + .5f) / treeCount;
                float ring = Mathf.Sqrt(1 - y * y);
                float angle = i * 2.399963f;
                Plant(new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)), i);
            }
            // A small grove frames the lake from the landing site (prototype planets).
            for (int i = 0; i < 10 && moon.Earth.Baked == null; i++)
            {
                float angle = i * 2.399963f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (moon.Earth.Lakes[0].Radius + .5f + i % 3);
                Plant((EarthPlanetField.LakeDirection * moon.Earth.Radius + offset).normalized, i);
            }
            // Berry bushes are a second, smaller biomass source (one harvest each, same rules as trees).
            var berry = models ? models.PropMesh(PropModel.BushBerry) : null;
            if (berry)
                for (int i = 0; i < 40; i++)
                {
                    float y = 1 - 2 * (i + .37f) / 40;
                    float ring = Mathf.Sqrt(1 - y * y);
                    float angle = i * 2.399963f + 1.1f;
                    Plant(new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)), i, berry, .32f);
                }
            PlaceMushroom(moon.Earth, models);
            PlaceFlags(moon, models);
            Decoration = new GameObject("Dekoration").AddComponent<PlanetDecoration>();
            Decoration.transform.SetParent(transform, false);
            Decoration.Placement = placement;
            Decoration.Scatter(moon, models, IsReserved, IsBuiltUp);
            PlaceBaseProps(moon, models);
            PlaceLilyPads(moon, models);
            if (moon.Earth.Baked != null && models && models.Coast)
            {
                Settlements = new GameObject("Küstenstädte").AddComponent<CoastSettlements>();
                Settlements.transform.SetParent(transform, false);
                Settlements.Build(moon, models.Coast, foliage);
            }
            planet.CellMined += RemoveUnsupportedTree;
            planet.CellRestored += RestoreTree;
        }

        // Easter egg: a confetti mushroom on the floor of the crystal cave.
        private void PlaceMushroom(EarthPlanetField field, ModelLibrary models)
        {
            Vector3 up = field.CrystalUp;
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
                if (!Physics.Raycast(ray, out var hit, moon.Earth.Extent, Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<VoxelPlanet>() != moon) continue;
                // Flags stand beside the base, never on the platform, the bridge or the pad.
                if (placement != null && (placement.IsKept(hit.point) || placement.IsProtected(hit.point - hit.normal * .3f))) continue;
                var instance = ModelLibrary.Spawn(flag, transform, foliage);
                instance.SetPositionAndRotation(hit.point - hit.normal * .1f, Quaternion.FromToRotation(Vector3.up, hit.normal));
            }
        }

        /// <summary>
        /// Furniture of the landing base (planet-local offsets from the spawn point) and a jetty at the lake. Bound to
        /// their cells like all decoration, so mining under them removes them.
        /// </summary>
        private void PlaceBaseProps(VoxelPlanet moon, ModelLibrary models)
        {
            if (!models) return;
            Vector3 spawn = moon.Earth.SpawnDirection * moon.Earth.Radius;
            (PropModel model, Vector3 offset, float yaw, bool solid)[] layout =
            {
                (PropModel.CrateSupply, new Vector3(-7.5f, 0, -1.5f), 15, true),
                (PropModel.CrateSupply, new Vector3(-8.6f, 0, -.4f), 40, true),
                (PropModel.BarrelFuel, new Vector3(-7.2f, 0, .4f), 0, true),
                (PropModel.BarrelFuel, new Vector3(-8.1f, 0, 1.3f), 0, true),
                (PropModel.LampPost, new Vector3(-2.5f, 0, -3.5f), 0, true),
                (PropModel.LampPost, new Vector3(3.5f, 0, 2.5f), 0, true),
                (PropModel.LampPost, new Vector3(-1.5f, 0, 12.5f), 0, true),
                (PropModel.Signpost, new Vector3(1.5f, 0, -4.5f), 200, true),
                (PropModel.FenceSegment, new Vector3(-10.5f, 0, 3.5f), 90, true),
                (PropModel.FenceSegment, new Vector3(-10.5f, 0, .5f), 90, true),
            };
            foreach (var (model, offset, yaw, solid) in layout)
                Decoration.PlaceLandmark(models, model, spawn + offset, yaw, 1, solid, model == PropModel.FenceSegment ? .15f : .08f);
            // Jetty: a small arch bridge reaching from the shore over the lake (walkable; prototype planets only).
            if (moon.Earth.Baked != null) return;
            Vector3 lakeUp = EarthPlanetField.LakeDirection;
            Vector3 side = Vector3.Cross(lakeUp, Vector3.right).normalized;
            Vector3 shore = (lakeUp * moon.Earth.Radius + side * (moon.Earth.Lakes[0].Radius * .65f)).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(Quaternion.FromToRotation(Vector3.up, shore) * Vector3.forward, shore);
            Vector3 toLake = Vector3.ProjectOnPlane(lakeUp - shore, shore);
            Decoration.PlaceWalkable(models, PropModel.BridgeSmall, shore, Vector3.SignedAngle(forward, toLake, shore), .25f);
        }

        /// <summary>Lily pads float on the lake surface and sink with it while the lake is pumped dry.</summary>
        private void PlaceLilyPads(VoxelPlanet moon, ModelLibrary models)
        {
            var pad = models ? models.Prop(PropModel.LilyPad) : null;
            if (!pad || !LakeSurface) return;
            Vector3 up = moon.Earth.PumpLakeDirection;
            float level = moon.Earth.LevelOf(0);
            var turn = Quaternion.FromToRotation(Vector3.up, up);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 2.399963f;
                var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (1.6f + (i % 4) * 1.1f);
                Vector3 local = (up * level + turn * offset).normalized * (level + FloatLift);
                var lily = ModelLibrary.Spawn(pad, LakeSurface, foliage);
                Float(lily, local, 0);
                lily.localPosition = local;
                lily.localRotation = Quaternion.FromToRotation(Vector3.up, local.normalized) * Quaternion.Euler(0, i * 53, 0);
                lily.localScale = Vector3.one * (.8f + .1f * (i % 3));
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
            if (Water != null)
            {
                Water.WaveTime = Time.time;
                Shader.SetGlobalFloat(WaterTimeId, Water.WaveTime);
                Shader.SetGlobalMatrix(WorldToPlanetId, transform.worldToLocalMatrix);
                WaterRipples.Publish(Water.WaveTime);
                Water.Step(Time.deltaTime);
                if (Water.ShownRevision != shownRevision) ShowWater();
                FloatPads();
            }
            if (view) RefreshView(view.transform.position);
        }

        /// <summary>
        /// Moves every water surface to its shown level: the body's parent sits at the planet centre, so a uniform scale
        /// lowers the surface along the radial. An empty body has no surface. Floating plants stay on the surface and
        /// settle on the bed where it falls dry.
        /// </summary>
        private static readonly int ShoreLinesId = Shader.PropertyToID("_PHShoreLines");
        private readonly Vector4[] shoreLines = new Vector4[4];

        private void ShowWater()
        {
            shownRevision = Water.ShownRevision;
            // The terrain shader wets the sand at the current lines (original line, shown line).
            for (int l = 0; l < shoreLines.Length; l++)
                shoreLines[l] = l < Water.Count ? new Vector4(Water.Basins.Top(l), Water.Empty(l) ? 0 : Water.Shown(l), 0, 0) : Vector4.zero;
            Shader.SetGlobalVectorArray(ShoreLinesId, shoreLines);
            for (int l = 0; l < WaterBodies.Count && l < Water.Count; l++)
            {
                var body = WaterBodies[l];
                if (!body) continue;
                bool wet = !Water.Empty(l);
                if (body.gameObject.activeSelf != wet) body.gameObject.SetActive(wet);
                body.localScale = Vector3.one * Water.Scale(l);
                if (l < waterMaterials.Count) waterMaterials[l].SetFloat(LevelId, Water.Shown(l));
            }
            FloatPads();
        }

        /// <summary>Material of a water body (colours and texture axes; the underwater view reads them). Null for unknown bodies.</summary>
        public Material WaterMaterialOf(int body) => body >= 0 && body < waterMaterials.Count ? waterMaterials[body] : null;

        /// <summary>Lotus and lily pads ride on the swell of their body and lie on the bed where it has fallen dry. No allocation.</summary>
        private void FloatPads()
        {
            for (int i = 0; i < floaters.Count; i++)
            {
                var floater = floaters[i];
                if (!floater.Body) continue;
                float line = Water.Shown(floater.Lake) + Water.WaveAt(floater.Lake, floater.Direction, floater.Ground);
                float radius = Mathf.Max(line, floater.Ground) + FloatLift;
                // The parent is scaled; the pad's local position is given in its unscaled space.
                floater.Body.localPosition = floater.Direction * (radius / Water.Scale(floater.Lake));
            }
        }

        /// <summary>Applies the shown levels at once (after loading), without waiting for the next frame.</summary>
        public void SnapWater()
        {
            if (Water == null) return;
            Water.Snap();
            ShowWater();
        }

        /// <summary>Sky up vector and the local afternoon sun for a viewer position (visual only, see PlanetAtmosphere).</summary>
        public void RefreshView(Vector3 viewPosition)
        {
            if (!sky) return;
            sky.SetVector("_LocalUp", (viewPosition - transform.position).normalized);
            Vector3 toSun = PlanetAtmosphere.UpdateView(sunLight, transform, viewPosition, planet ? planet.Earth.Radius : 0);
            sky.SetVector("_SunDirection", toSun);
        }

        private Light sunLight;

        private void Plant(Vector3 normal, int index) => Plant(normal, index, null, 1);

        /// <summary>Trunk height factor of each plant for the harvest ray (trees 1, bushes ~0.3).</summary>
        private readonly Dictionary<Vector3Int, float> plantHeight = new Dictionary<Vector3Int, float>();

        private void Plant(Vector3 normal, int index, Mesh mesh, float height)
        {
            var field = planet.Earth;
            Vector3 point = normal * field.SurfaceRadius(normal);
            if (IsReserved(point)) return;
            if (planet.Streaming)
            {
                // Streamed worlds: ground from the voxel data (no colliders far away at start).
                if (!planet.TryGround(normal, out var local, out var groundNormal, out var groundCell) || Vector3.Dot(groundNormal, normal) < .7f
                    || trees.ContainsKey(groundCell) || field.InLakeBasin(normal, out _)) return;
                var plant = Model(mesh ? "Beerenbusch" : "Kiefer", mesh ? mesh : treeMeshes[index % treeMeshes.Length], foliage);
                plant.transform.localPosition = local - normal * .09f;
                plant.transform.localRotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, index * 37, 0);
                plant.transform.localScale = Vector3.one * (mesh ? 1.1f + .1f * (index % 3) : .72f + .13f * (index % 6));
                trees.Add(groundCell, plant);
                plantHeight[groundCell] = height;
                return;
            }
            var ray = new Ray(transform.TransformPoint(normal * (field.Extent + 3)), transform.TransformDirection(-normal));
            if (!Physics.Raycast(ray, out var hit, 23, Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore) ||
                hit.collider.GetComponentInParent<VoxelPlanet>() != planet ||
                Vector3.Dot(hit.normal, -ray.direction) < .7f) return;
            Vector3Int cell = planet.CellAt(hit);
            if (trees.ContainsKey(cell)) return;
            var tree = Model(mesh ? "Beerenbusch" : "Kiefer", mesh ? mesh : treeMeshes[index % treeMeshes.Length], foliage);
            tree.transform.position = hit.point + ray.direction * .09f;
            tree.transform.localRotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0,index * 37,0);
            tree.transform.localScale = Vector3.one * (mesh ? 1.1f + .1f * (index % 3) : .72f + .13f * (index % 6));
            trees.Add(cell, tree);
            plantHeight[cell] = height;
        }

        /// <summary>Lake basin and the landing base stay free of plants and decoration (planet-local point).</summary>
        public bool IsReserved(Vector3 point)
        {
            var field = planet.Earth;
            Vector3 normal = point.normalized;
            return (field.InLakeBasin(normal, out int basin) && point.magnitude < field.LevelOf(basin) + 1.5f) ||
                IsBuiltUp(point);
        }

        /// <summary>Settlements, the landing base and player buildings (planet-local point), also on the sea floor.</summary>
        private bool IsBuiltUp(Vector3 point)
        {
            var field = planet.Earth;
            return (Settlements != null && Settlements.IsReserved(point)) ||
                (TestWorldGenerator.Is(field) && TestWorld.TestWorldLayout.InCap(point)) ||
                (point.y > field.Radius * .55f && point.z > -14 && point.z < 31 && point.x > -6 && point.x < 16) ||
                (placement != null && (placement.IsProtected(transform.TransformPoint(point)) || placement.IsKept(transform.TransformPoint(point))));
        }

        /// <summary>
        /// Metres of water above a world point (negative above the surface). False outside every water body. Every body
        /// uses the level of its visible surface, so swimming and picture always agree (host and guest).
        /// </summary>
        public bool TryWaterDepth(Vector3 world, out float depth)
        {
            depth = 0;
            return planet && Water != null && Water.TryDepth(transform.InverseTransformPoint(world), out depth);
        }

        /// <summary>
        /// True if a world point lies in a water body below its current water line (placement rule). Ground laid dry by
        /// pumping is land.
        /// </summary>
        public bool InLake(Vector3 world) => planet && Water != null && Water.InWater(transform.InverseTransformPoint(world));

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
                float scale = tree.localScale.x * plantHeight[pair.Key];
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
            var renderer = obj.GetComponent<MeshRenderer>();
            // Merged v2 props carry their glow parts (berries, lanterns) as a second submesh.
            if (mesh.subMeshCount > 1) renderer.sharedMaterials = new[] { finish, ModelLibrary.Glow };
            else renderer.sharedMaterial = finish;
            return obj;
        }

        private static Mesh Lake(EarthPlanetField field, LakeBasin basin)
        {
            const int sides = 48, rings = 10;
            var up = basin.Direction;
            float spacing = basin.Radius / rings;
            var rotation = Quaternion.FromToRotation(Vector3.up, up);
            var vertices = new Vector3[1 + sides * rings];
            var uv = new Vector2[vertices.Length];
            var triangles = new List<int>();
            vertices[0] = up * field.WaterLevel;
            for (int ring = 0; ring < rings; ring++)
            for (int j = 0; j < sides; j++)
            {
                float angle = j * 2 * Mathf.PI / sides;
                var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ((ring + 1) * spacing);
                int a = 1 + ring * sides + j, b = 1 + ring * sides + (j + 1) % sides;
                vertices[a] = (up * field.WaterLevel + rotation * offset).normalized * field.WaterLevel;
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
            foreach (var mesh in lakeMeshes) Destroy(mesh);
            Destroy(foliage); Destroy(water); Destroy(sky);
            foreach (var material in waterMaterials) Destroy(material);
        }
    }
}
