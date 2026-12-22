using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Renders the UI icons from the game's own Blender models (Art/Models: resource samples, hand tools, scanner,
    /// buildings) in one isolated preview scene with the same camera angle, key/fill light, the field finish shader,
    /// a dark cartoon outline and a soft drop shadow. Writes Art/Icons/*.png (sprites) and fills the IconLibrary
    /// asset, which the ModelLibrary references. Menu: Planet Harvest/Icons backen.
    /// <para>Build plan pictures (Build_&lt;id&gt;.png, 256²): one three-quarter view per entry of the building catalogue
    /// (display-only entries included), the beam licence card and every construction part, built through the same
    /// model builders as the build preview and the placed object (<c>BuildingModels.Build</c>,
    /// <see cref="ModuleModels.Build"/>, the device models of the ghost). Stored in the IconLibrary as id → sprite.
    /// Menu: Planet Harvest/Bauplan-Bilder backen (only these). No camera exists at runtime.</para>
    /// </summary>
    public static class IconBaker
    {
        private const string Folder = "Assets/_Game/Art/Icons";
        private const string LibraryPath = "Assets/_Game/ScriptableObjects/IconLibrary.asset";
        private const string ModelLibraryPath = "Assets/_Game/ScriptableObjects/ModelLibrary.asset";
        /// <summary>File prefix of the build plan pictures.</summary>
        public const string BuildPrefix = "Build_";
        /// <summary>Card of the beam licence in the build panel (no catalogue entry; pictured with the tractor mast).</summary>
        public const string LicenceId = "beam";
        private const int Size = 256;
        /// <summary>Grid buildings and robots face +z: turned so the front with its door, lamp and console faces the camera.</summary>
        private const float BuildingYaw = 145, ModuleYaw = 35, DeviceYaw = -30, RobotYaw = 145;
        private static readonly Color32 Outline = new Color32(20, 18, 48, 255);

        private static readonly GameModel[] ToolModels =
            { GameModel.HandDrill, GameModel.LaserPick, GameModel.DrillGlove, GameModel.SuctionTrunk, GameModel.PlasmaDrill, GameModel.TwinRotorDrill };

        /// <summary>One picture: builds its model under the given root (returns false when there is nothing to show).</summary>
        private readonly struct Job
        {
            public readonly string Name;
            public readonly Func<Transform, bool> Build;
            public readonly float Yaw;

            public Job(string name, Func<Transform, bool> build, float yaw)
            {
                Name = name;
                Build = build;
                Yaw = yaw;
            }
        }

        [MenuItem("Planet Harvest/Icons backen")]
        public static void BakeAll()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            for (int i = 1; i < HarvestInventory.MaterialSlots; i++)
            {
                var material = (MaterialId)i;
                var prefab = models.Resource(material);
                if (prefab) jobs.Add(PrefabJob("Material_" + material, prefab, models, -30));
            }
            for (int i = 0; i < ToolModels.Length; i++) jobs.Add(PrefabJob("Tool_" + (MiningTool)i, models.Prefab(ToolModels[i]), models, 120));
            jobs.Add(PrefabJob("Scanner", models.Prefab(GameModel.ResidueScanner), models, 200));
            jobs.Add(PrefabJob("Hopper", models.Prefab(GameModel.BeamHopper), models, -30));
            jobs.Add(PrefabJob("Mast", models.Prefab(GameModel.TractorMast), models, -30));
            jobs.Add(PrefabJob("Robot", models.Prefab(GameModel.DrillRobot), models, RobotYaw));
            jobs.Add(PrefabJob("Pump", models.Prefab(GameModel.Pump), models, -30));
            var buildIds = new List<string>();
            AddBuildJobs(models, jobs, buildIds);

            var written = Render(jobs);
            AssetDatabase.Refresh();
            foreach (var path in written.Values) ImportAsSprite(path);
            var library = LoadOrCreateLibrary();
            AssignBasics(library, written);
            AssignBuild(library, written, buildIds);
            Store(models, library);
            Debug.Log($"IconBaker: {written.Count} Icons nach {Folder} gebacken.");
        }

        /// <summary>Bakes only the build plan pictures (Build_&lt;id&gt;.png) and stores them in the IconLibrary.</summary>
        [MenuItem("Planet Harvest/Bauplan-Bilder backen")]
        public static void BakeBuildIcons()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            var buildIds = new List<string>();
            AddBuildJobs(models, jobs, buildIds);
            var written = Render(jobs);
            AssetDatabase.Refresh();
            foreach (var path in written.Values) ImportAsSprite(path);
            var library = LoadOrCreateLibrary();
            AssignBuild(library, written, buildIds);
            Store(models, library);
            Debug.Log($"IconBaker: {written.Count} Bauplan-Bilder nach {Folder} gebacken.");
        }

        /// <summary>Bakes only the build plan pictures that do not exist yet (a new card), the others stay as they are.</summary>
        [MenuItem("Planet Harvest/Fehlende Bauplan-Bilder backen")]
        public static void BakeMissingBuildIcons()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            var buildIds = new List<string>();
            AddBuildJobs(models, jobs, buildIds);
            jobs.RemoveAll(job => File.Exists($"{Folder}/{job.Name}.png"));
            var written = Render(jobs);
            AssetDatabase.Refresh();
            foreach (var path in written.Values) ImportAsSprite(path);
            var library = LoadOrCreateLibrary();
            AssignBuild(library, written, buildIds);
            Store(models, library);
            Debug.Log($"IconBaker: {written.Count} fehlende Bauplan-Bilder nach {Folder} gebacken.");
        }

        /// <summary>File prefix of the vehicle pictures (workshop cards).</summary>
        public const string VehiclePrefix = "Vehicle_";
        private const float VehicleYaw = 145;

        /// <summary>Bakes one picture per vehicle from its model (Vehicle_&lt;Kind&gt;.png) and stores them in the IconLibrary.</summary>
        [MenuItem("Planet Harvest/Fahrzeug-Bilder backen")]
        public static void BakeVehicleIcons()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            int count = Vehicles.VehicleBay.Count;
            for (int i = 0; i < count; i++)
                jobs.Add(PrefabJob(VehiclePrefix + (Vehicles.VehicleKind)i, models.Prefab(Vehicles.VehicleBay.Spec((Vehicles.VehicleKind)i).Model), models, VehicleYaw));
            var written = Render(jobs);
            AssetDatabase.Refresh();
            foreach (var path in written.Values) ImportAsSprite(path);
            var sprites = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string name = VehiclePrefix + (Vehicles.VehicleKind)i;
                sprites[i] = Load(written, name);
                if (!sprites[i]) sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");
                if (!sprites[i]) Debug.LogWarning($"IconBaker: kein Fahrzeugbild für {(Vehicles.VehicleKind)i}.");
            }
            var library = LoadOrCreateLibrary();
            library.AssignVehicles(sprites);
            Store(models, library);
            Debug.Log($"IconBaker: {written.Count} Fahrzeug-Bilder nach {Folder} gebacken.");
        }

        /// <summary>Every id the build panel shows a picture for, in panel order (catalogue, licence, construction kit).</summary>
        public static List<string> BuildIds()
        {
            var ids = new List<string>();
            foreach (var entry in BuildingCatalog.Entries) ids.Add(entry.Id);
            ids.Add(LicenceId);
            foreach (var module in ConstructionCatalog.Entries) ids.Add(module.Id);
            return ids;
        }

        private static ModelLibrary LoadModels()
        {
            var models = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelLibraryPath);
            if (!models) throw new FileNotFoundException(ModelLibraryPath);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art", "Icons");
            return models;
        }

        // ------------------------------------------------------------------ jobs

        /// <summary>A plain model prefab on the shared finish (glow slots kept), tools in the pose the player holds them.</summary>
        private static Job PrefabJob(string name, GameObject prefab, ModelLibrary models, float yaw) =>
            new Job(name, root =>
            {
                if (!prefab) return false;
                var instance = Object.Instantiate(prefab, root, false);
                instance.hideFlags = HideFlags.HideAndDontSave;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                ApplyFinish(instance, finishMaterial);
                // v3 tools show the pose the player sees while holding them (hidden effect parts stay hidden)
                foreach (GameModel model in Enum.GetValues(typeof(GameModel)))
                    if (models.Prefab(model) == prefab && ToolRigs.For(model) is { } rig)
                        ToolRigBinding.ApplyIdle(rig, instance.transform);
                return true;
            }, yaw);

        /// <summary>
        /// One job per build plan entry through the builders of preview and placed object: grid buildings with
        /// <c>BuildingModels.Build</c> (level 1, no colliders),
        /// devices with the model the build ghost shows (<c>BuildPlanner</c>), construction parts with
        /// <see cref="ModuleModels.Build"/>.
        /// </summary>
        private static void AddBuildJobs(ModelLibrary models, List<Job> jobs, List<string> ids)
        {
            foreach (var entry in BuildingCatalog.Entries)
            {
                ids.Add(entry.Id);
                var kind = entry.Kind;
                if (kind != BuildingKind.None)
                {
                    jobs.Add(new Job(BuildPrefix + entry.Id, root =>
                    {
                        var built = BuildingModels.Build(kind, 0, root, finishMaterial, models, string.Empty, false, out _);
                        return built && built.GetComponentInChildren<Renderer>();
                    }, BuildingYaw));
                    continue;
                }
                if (entry.Id == "route")
                {
                    jobs.Add(new Job(BuildPrefix + entry.Id, root => RouteModel(models, root), DeviceYaw));
                    continue;
                }
                var model = DeviceModel(entry.Id);
                if (model == null)
                {
                    Debug.LogWarning($"IconBaker: kein Modell für den Bauplan-Eintrag {entry.Id}.");
                    continue;
                }
                var device = model.Value;
                jobs.Add(new Job(BuildPrefix + entry.Id, root => models.Spawn(device, root, finishMaterial) != null,
                    entry.Id == "robot" || entry.Id == "sweeper" || entry.Id == "giant" ? RobotYaw : DeviceYaw));
            }
            ids.Add(LicenceId);
            jobs.Add(new Job(BuildPrefix + LicenceId, root => models.Spawn(GameModel.TractorMast, root, finishMaterial) != null, 30));
            foreach (var module in ConstructionCatalog.Entries)
            {
                ids.Add(module.Id);
                var kind = module.Kind;
                jobs.Add(new Job(BuildPrefix + module.Id, root =>
                {
                    var built = ModuleModels.Build(kind, root, finishMaterial, models, false);
                    return built && built.GetComponentInChildren<Renderer>();
                }, ModuleYaw));
            }
        }

        /// <summary>
        /// Model the build ghost shows for a device or display entry (mirrors <c>BuildPlanner</c>: hopper and mast, the
        /// robot classes of <see cref="RobotCatalog"/>, the pump at the lake, the space elevator). Null when unknown.
        /// </summary>
        private static GameModel? DeviceModel(string id)
        {
            switch (id)
            {
                case "hopper": return GameModel.BeamHopper;
                // the water beam card builds a suction mast: the hopper model (the ghost shows the same)
                case "waterbeam": return GameModel.BeamHopper;
                case "mast": return GameModel.TractorMast;
                case "hovernode": return GameModel.HoverNode;
                case "robot": return RobotCatalog.Precision.Model;
                case "sweeper": return RobotCatalog.Sweeper.Model;
                case "giant": return RobotCatalog.Giant.Model;
                case "pump": return GameModel.Pump;
                case "elevatorBase": return GameModel.SpaceElevator;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ rendering

        /// <summary>A short route: hopper and two masts with the beam between them.</summary>
        private static bool RouteModel(ModelLibrary models, Transform root)
        {
            const float step = 2.6f;
            Vector3 from = default;
            for (int i = 0; i < 3; i++)
            {
                var node = models.Spawn(i == 0 ? GameModel.BeamHopper : GameModel.TractorMast, root, finishMaterial);
                if (!node) return false;
                Vector3 foot = new Vector3((i - 1) * step, 0, 0);
                node.localPosition = foot;
                Vector3 orb = foot + Vector3.up * (i == 0 ? Logistics.BeamNetwork.HopperHeight : Logistics.BeamNetwork.OrbHeight);
                if (i > 0)
                {
                    var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    beam.hideFlags = HideFlags.HideAndDontSave;
                    Object.DestroyImmediate(beam.GetComponent<Collider>());
                    beam.transform.SetParent(root, false);
                    beam.transform.localPosition = (from + orb) / 2;
                    beam.transform.localRotation = Quaternion.FromToRotation(Vector3.up, orb - from);
                    beam.transform.localScale = new Vector3(.16f, Vector3.Distance(from, orb) / 2, .16f);
                    beam.GetComponent<Renderer>().sharedMaterial = ModelLibrary.Glow;
                }
                from = orb;
            }
            return true;
        }

        private static Material finishMaterial;

        private static Dictionary<string, string> Render(List<Job> jobs)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            finishMaterial = new Material(Resources.Load<Shader>("FieldFinish")) { hideFlags = HideFlags.HideAndDontSave };
            // The target must use the sample count of the active pipeline asset: URP refuses to resolve into a target with
            // more samples than it renders with (4 on the Mac quality level), and the picture stays empty.
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            int samples = pipeline ? Mathf.Max(1, pipeline.msaaSampleCount) : 8;
            var target = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32) { antiAliasing = samples };
            var camera = new GameObject("Icon-Kamera").AddComponent<Camera>();
            SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.scene = scene;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0, 0, 0, 0);
            camera.fieldOfView = 22;
            camera.targetTexture = target;
            camera.cameraType = CameraType.Game;
            var key = new GameObject("Hauptlicht").AddComponent<Light>();
            SceneManager.MoveGameObjectToScene(key.gameObject, scene);
            key.type = LightType.Directional;
            key.intensity = 1.25f;
            key.shadows = LightShadows.None;
            key.transform.rotation = Quaternion.Euler(42, -35, 0);
            var written = new Dictionary<string, string>();
            try
            {
                foreach (var job in jobs)
                {
                    var root = new GameObject("Icon-Modell");
                    root.hideFlags = HideFlags.HideAndDontSave;
                    SceneManager.MoveGameObjectToScene(root, scene);
                    try
                    {
                        bool built;
                        try { built = job.Build(root.transform); }
                        catch (Exception exception)
                        {
                            Debug.LogWarning($"IconBaker: {job.Name} ließ sich nicht aufbauen: {exception.Message}");
                            built = false;
                        }
                        if (!built) { Debug.LogWarning($"IconBaker: Modell für {job.Name} fehlt."); continue; }
                        root.transform.rotation = Quaternion.Euler(0, job.Yaw, 0);
                        NearestDetailOnly(root);
                        if (!Frame(camera, root)) { Debug.LogWarning($"IconBaker: {job.Name} hat nichts Sichtbares."); continue; }
                        camera.Render();
                        string path = $"{Folder}/{job.Name}.png";
                        var texture = Finish(target);
                        File.WriteAllBytes(path, texture.EncodeToPNG());
                        Object.DestroyImmediate(texture);
                        written[job.Name] = path;
                    }
                    finally { Object.DestroyImmediate(root); }
                }
            }
            finally
            {
                camera.targetTexture = null;
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(key.gameObject);
                EditorSceneManager.ClosePreviewScene(scene);
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(finishMaterial);
                finishMaterial = null;
            }
            return written;
        }

        /// <summary>
        /// Models with levels of detail show only their nearest level: the group is switched off (it would pick a level for
        /// the preview camera) and the renderers of the farther levels are hidden, so framing and picture use the full model.
        /// </summary>
        private static void NearestDetailOnly(GameObject instance)
        {
            foreach (var group in instance.GetComponentsInChildren<LODGroup>(true))
            {
                var levels = group.GetLODs();
                for (int level = 1; level < levels.Length; level++)
                    foreach (var renderer in levels[level].renderers)
                        if (renderer) renderer.enabled = false;
                group.enabled = false;
            }
        }

        /// <summary>Plain renderers on the shared finish; glow slots keep the shared glow material.</summary>
        private static void ApplyFinish(GameObject instance, Material finish)
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var source = renderer.sharedMaterials;
                var slots = new Material[Mathf.Max(1, source.Length)];
                for (int i = 0; i < slots.Length; i++) slots[i] = i < source.Length && ModelLibrary.IsGlow(source[i]) ? ModelLibrary.Glow : finish;
                renderer.sharedMaterials = slots;
            }
        }

        /// <summary>
        /// Three-quarter view from above that fits the renderer bounds with a margin. Very tall models (the space
        /// elevator with its tether) are framed on their lower part, as wide as they are high. False without renderers.
        /// </summary>
        private static bool Frame(Camera camera, GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float wide = Mathf.Max(bounds.size.x, bounds.size.z);
            if (wide > .01f && bounds.size.y > wide * 1.6f)
            {
                var low = bounds.min;
                bounds = new Bounds(new Vector3(bounds.center.x, low.y + wide * .6f, bounds.center.z), new Vector3(bounds.size.x, wide * 1.2f, bounds.size.z));
            }
            float radius = Mathf.Max(.05f, bounds.extents.magnitude);
            float distance = radius / Mathf.Sin(camera.fieldOfView * .5f * Mathf.Deg2Rad) * .8f;
            camera.transform.position = bounds.center + Quaternion.Euler(24, 0, 0) * Vector3.back * distance;
            camera.transform.LookAt(bounds.center);
            camera.nearClipPlane = Mathf.Max(.01f, distance - radius * 2);
            camera.farClipPlane = distance + radius * 2;
            return true;
        }

        /// <summary>Downsamples 2×, adds the dark outline (alpha dilation) and a soft shadow below.</summary>
        private static Texture2D Finish(RenderTexture source)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = source;
            var big = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, false);
            big.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            big.Apply();
            RenderTexture.active = previous;
            var hi = big.GetPixels32();
            Object.DestroyImmediate(big);
            int n = Size, w = source.width;
            var colour = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color sum = Color.clear;
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    Color c = hi[(y * 2 + dy) * w + x * 2 + dx];
                    sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                }
                sum /= 4;
                colour[y * n + x] = sum.a > 0 ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
            }
            // The camera clears to transparent black; anything drawn has alpha 1 from the opaque shader.
            var result = new Color32[n * n];
            const int rim = 4;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = colour[y * n + x];
                float near = 0;
                for (int dy = -rim; dy <= rim && near < 1; dy++)
                for (int dx = -rim; dx <= rim; dx++)
                {
                    if (dx * dx + dy * dy > rim * rim) continue;
                    int sx = x + dx, sy = y + dy;
                    if (sx < 0 || sy < 0 || sx >= n || sy >= n) continue;
                    near = Mathf.Max(near, colour[sy * n + sx].a);
                }
                float shadow = 0;
                int shy = y + 6;
                if (shy < n) shadow = colour[shy * n + Mathf.Clamp(x - 3, 0, n - 1)].a * .28f;
                Color under = near > 0 ? (Color)Outline : new Color(Outline.r / 255f, Outline.g / 255f, Outline.b / 255f, shadow);
                float underAlpha = near > 0 ? near : shadow;
                Color mixed = Color.Lerp(new Color(under.r, under.g, under.b, 1), new Color(c.r, c.g, c.b, 1), c.a);
                mixed.a = Mathf.Max(underAlpha, c.a);
                result[y * n + x] = mixed;
            }
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false, false);
            texture.SetPixels32(result);
            texture.Apply();
            return texture;
        }

        // ------------------------------------------------------------------ assets

        private static void ImportAsSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = Size;
            importer.SaveAndReimport();
        }

        private static IconLibrary LoadOrCreateLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            if (library) return library;
            library = ScriptableObject.CreateInstance<IconLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            return library;
        }

        private static Sprite Load(Dictionary<string, string> written, string name) =>
            written.TryGetValue(name, out var path) ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : null;

        private static void AssignBasics(IconLibrary library, Dictionary<string, string> written)
        {
            var materials = new Sprite[HarvestInventory.MaterialSlots];
            for (int i = 1; i < materials.Length; i++) materials[i] = Load(written, "Material_" + (MaterialId)i);
            var tools = new Sprite[MiningTools.Count];
            for (int i = 0; i < tools.Length; i++) tools[i] = Load(written, "Tool_" + (MiningTool)i);
            library.Assign(materials, tools, Load(written, "Scanner"), Load(written, "Hopper"), Load(written, "Mast"), Load(written, "Robot"),
                Load(written, "Pump"));
        }

        /// <summary>
        /// Stores the build pictures as id → sprite. A picture that failed this time keeps an earlier baked file if one
        /// exists (Build_&lt;id&gt;.png), so a missing model never wipes a working picture.
        /// </summary>
        private static void AssignBuild(IconLibrary library, Dictionary<string, string> written, List<string> ids)
        {
            var sprites = new Sprite[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                string name = BuildPrefix + ids[i];
                sprites[i] = Load(written, name);
                if (!sprites[i]) sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");
                if (!sprites[i]) Debug.LogWarning($"IconBaker: kein Bauplan-Bild für {ids[i]}.");
            }
            library.AssignBuild(ids.ToArray(), sprites);
        }

        private static void Store(ModelLibrary models, IconLibrary library)
        {
            EditorUtility.SetDirty(library);
            var serialized = new SerializedObject(models);
            serialized.FindProperty("icons").objectReferenceValue = library;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
