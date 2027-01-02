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
    /// Renders the pictures of the interface from the game's own models, in one isolated preview scene: the same camera
    /// angle and light for all, the finish of the game (<see cref="ModelLibrary.Spawn(GameObject, Transform, Material, bool)"/>
    /// with the worn metal of <see cref="IndustrialPalette"/> and the factory look, #482), a dark outline and no drop
    /// shadow (#328). Every picture is fitted to what was actually drawn: the whole model lies in the frame and fills
    /// <see cref="Fill"/> of its longer side. Writes Art/Icons/*.png (sprites) and fills the IconLibrary asset, which the
    /// ModelLibrary references. Painted outputs in Icons.tsv are never overwritten. Menu: Planet Harvest/Icons backen.
    /// <para>Pictures: materials (Material_*), all hand tools in the pose the player holds them (Tool_*), the scanner, the
    /// dynamite stick as it is thrown, the build plan (Tool_Blueprint, a sheet with a pen), vehicles (Vehicle_*) and one
    /// three-quarter view per build plan entry (Build_&lt;id&gt;: building catalogue, beam licence, construction kit),
    /// built through the same model builders as the build preview and the placed object.</para>
    /// <para>Silhouettes (Glyph_&lt;Icon&gt;.png, 96 px, readable): one per thing symbol of <see cref="Icon"/>, taken from
    /// the same render (red: shade of the model, green: body with outline, alpha: body). <see cref="IconKit"/> draws its
    /// one-colour symbols from them.</para>
    /// No camera exists at runtime.
    /// </summary>
    public static class IconBaker
    {
        private const string Folder = "Assets/_Game/Art/Icons";
        internal const string LibraryPath = "Assets/_Game/ScriptableObjects/IconLibrary.asset";
        private const string ModelLibraryPath = "Assets/_Game/ScriptableObjects/ModelLibrary.asset";
        /// <summary>The build plan prop (Tools/Blender/werkzeuge/t13_bauplan.py): only pictured, never spawned in the game.</summary>
        private const string BlueprintModel = "Assets/_Game/Art/Models/Tools/Blueprint.fbx";
        /// <summary>File prefix of the build plan pictures.</summary>
        public const string BuildPrefix = "Build_";
        /// <summary>File prefix of the silhouettes behind the thing symbols.</summary>
        public const string GlyphPrefix = "Glyph_";
        /// <summary>File prefix of the vehicle pictures (workshop cards).</summary>
        public const string VehiclePrefix = "Vehicle_";
        public const string BlueprintName = "Tool_Blueprint", DynamiteName = "Dynamite", ScannerName = "Scanner";
        /// <summary>Card of the beam licence in the build panel (no catalogue entry; pictured with the tractor mast).</summary>
        public const string LicenceId = "beam";
        private const int Size = 256;
        /// <summary>Share of the frame the drawn model fills along its longer side (outline included).</summary>
        public const float Fill = .86f;
        /// <summary>Grid buildings and robots face +z: turned so the front with its door, lamp and console faces the camera.</summary>
        private const float BuildingYaw = 145, ModuleYaw = 35, DeviceYaw = -30, RobotYaw = 145, VehicleYaw = 145, ToolYaw = 120;
        private static readonly Color32 Outline = UiKit.InkLine;

        /// <summary>One picture: builds its model under the given root (returns false when there is nothing to show).</summary>
        private readonly struct Job
        {
            public readonly string Name;
            public readonly Func<Transform, bool> Build;
            public readonly float Yaw;
            /// <summary>Thing symbol whose silhouette this render also gives, or null.</summary>
            public readonly Icon? Glyph;
            /// <summary>False: only the silhouette is written (a thing without a picture of its own).</summary>
            public readonly bool Picture;
            /// <summary>True: only the lower part is pictured, as wide as it is high (the cannon with its barrel).</summary>
            public readonly bool Foot;
            /// <summary>Degrees the model is tipped towards the camera (a flat thing that lies on a table: the build plan).</summary>
            public readonly float Tip;

            public Job(string name, Func<Transform, bool> build, float yaw, Icon? glyph = null, bool picture = true, bool foot = false, float tip = 0)
            {
                Tip = tip;
                Name = name;
                Build = build;
                Yaw = yaw;
                Glyph = glyph;
                Picture = picture;
                Foot = foot;
            }
        }

        [MenuItem("Planet Harvest/Icons backen")]
        public static void BakeAll()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            AddBasicJobs(models, jobs);
            AddBuildJobs(models, jobs);
            AddVehicleJobs(models, jobs);
            Finish(models, Render(jobs), "Icons");
        }

        /// <summary>Bakes only the build plan pictures (Build_&lt;id&gt;.png) and stores them in the IconLibrary.</summary>
        [MenuItem("Planet Harvest/Bauplan-Bilder backen")]
        public static void BakeBuildIcons()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            AddBuildJobs(models, jobs);
            Finish(models, Render(jobs), "Bauplan-Bilder");
        }

        /// <summary>Bakes only the build plan pictures that do not exist yet (a new card), the others stay as they are.</summary>
        [MenuItem("Planet Harvest/Fehlende Bauplan-Bilder backen")]
        public static void BakeMissingBuildIcons()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            AddBuildJobs(models, jobs);
            jobs.RemoveAll(job => File.Exists($"{Folder}/{job.Name}.png"));
            Finish(models, Render(jobs), "fehlende Bauplan-Bilder");
        }

        /// <summary>Bakes one picture per vehicle from its model (Vehicle_&lt;Kind&gt;.png) and stores them in the IconLibrary.</summary>
        [MenuItem("Planet Harvest/Fahrzeug-Bilder backen")]
        public static void BakeVehicleIcons()
        {
            var models = LoadModels();
            var jobs = new List<Job>();
            AddVehicleJobs(models, jobs);
            Finish(models, Render(jobs), "Fahrzeug-Bilder");
        }

        /// <summary>Imports what was written and fills the library from every picture that lies in the folder.</summary>
        private static void Finish(ModelLibrary models, List<string> written, string what)
        {
            AssetDatabase.Refresh();
            foreach (var path in written) Import(path);
            var library = LoadOrCreateLibrary();
            Assign(library);
            Store(models, library);
            IconKit.Clear();
            Debug.Log($"IconBaker: {written.Count} {what} nach {Folder} gebacken.");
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

        /// <summary>
        /// A model prefab with the finish it has in the game; tools in the pose the player sees while holding them (hidden
        /// effect parts stay hidden).
        /// </summary>
        private static Job PrefabJob(string name, GameObject prefab, ModelLibrary models, float yaw, Icon? glyph = null, bool picture = true, float tip = 0) =>
            new Job(name, root =>
            {
                var instance = ModelLibrary.Spawn(prefab, root, finishMaterial);
                if (!instance) return false;
                instance.localPosition = Vector3.zero;
                instance.localRotation = Quaternion.identity;
                foreach (GameModel model in Enum.GetValues(typeof(GameModel)))
                    if (models.Prefab(model) == prefab && ToolRigs.For(model) is { } rig)
                        ToolRigBinding.ApplyIdle(rig, instance);
                return true;
            }, yaw, glyph, picture, false, tip);

        /// <summary>Materials, every hand tool, the scanner, the dynamite stick, the build plan and the transport drone.</summary>
        private static void AddBasicJobs(ModelLibrary models, List<Job> jobs)
        {
            for (int i = 1; i < HarvestInventory.MaterialSlots; i++)
            {
                var material = (MaterialId)i;
                var prefab = models.Resource(material);
                if (prefab) jobs.Add(PrefabJob("Material_" + material, prefab, models, -30));
            }
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                jobs.Add(PrefabJob("Tool_" + tool, models.Prefab(FieldEquipment.HandModel(tool).model), models, ToolYaw, GameIcons.Symbol(tool)));
            }
            jobs.Add(PrefabJob(ScannerName, models.Prefab(GameModel.ResidueScanner), models, 200));
            jobs.Add(new Job(DynamiteName, root =>
            {
                var stick = FieldEquipment.DynamiteStick(root, finishMaterial);
                stick.SetActive(true);
                return true;
            }, 0, Icon.Dynamite));
            jobs.Add(PrefabJob(BlueprintName, AssetDatabase.LoadAssetAtPath<GameObject>(BlueprintModel), models, 192, Icon.Blueprint, true, 42));
            jobs.Add(PrefabJob("Drone", models.Prefab(GameModel.TowDrone), models, RobotYaw, Icon.Drone, false));
        }

        private static void AddVehicleJobs(ModelLibrary models, List<Job> jobs)
        {
            for (int i = 0; i < Vehicles.VehicleBay.Count; i++)
            {
                var kind = (Vehicles.VehicleKind)i;
                jobs.Add(PrefabJob(VehiclePrefix + kind, models.Prefab(Vehicles.VehicleBay.Spec(kind).Model), models, VehicleYaw, GameIcons.Symbol(kind)));
            }
        }

        /// <summary>
        /// One job per build plan entry through the builders of preview and placed object: grid buildings with
        /// <c>BuildingModels.Build</c> (level 1, no colliders),
        /// devices with the model the build ghost shows (<c>BuildPlanner</c>), construction parts with
        /// <see cref="ModuleModels.Build"/>. The precision robot and the teleporter also give the silhouettes of their symbols.
        /// </summary>
        private static void AddBuildJobs(ModelLibrary models, List<Job> jobs)
        {
            foreach (var entry in BuildingCatalog.Entries)
            {
                var kind = entry.Kind;
                if (kind != BuildingKind.None)
                {
                    jobs.Add(new Job(BuildPrefix + entry.Id, root =>
                    {
                        var built = BuildingModels.Build(kind, 0, root, finishMaterial, models, string.Empty, false, out _);
                        return built && built.GetComponentInChildren<Renderer>();
                    }, BuildingYaw, entry.Id == "teleporter" ? Icon.Teleport : (Icon?)null));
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
                    entry.Id == "robot" || entry.Id == "sweeper" || entry.Id == "giant" ? RobotYaw : DeviceYaw,
                    entry.Id == "robot" ? Icon.Robot : (Icon?)null, true, device == GameModel.SpaceElevator));
            }
            jobs.Add(new Job(BuildPrefix + LicenceId, root => models.Spawn(GameModel.TractorMast, root, finishMaterial) != null, 30));
            foreach (var module in ConstructionCatalog.Entries)
            {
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
        private static ShaderLookSettings grade;
        private static readonly int PlanetCentreId = Shader.PropertyToID("_PH_PlanetCenter"), SkyAmbientId = Shader.PropertyToID("_PH_SkyAmbient"),
            GroundAmbientId = Shader.PropertyToID("_PH_GroundAmbient"), ShadowTintId = Shader.PropertyToID("_PH_ShadowTint");

        /// <summary>
        /// The grade the game lays over every picture (Art/PostEffects: exposure, contrast, saturation of the shipped look),
        /// on one sRGB pixel: the icon camera renders without post-processing.
        /// </summary>
        public static Color Grade(Color colour, ShaderLookSettings look)
        {
            if (look == null) return colour;
            Color linear = colour.linear * Mathf.Pow(2, look.exposure);
            Color c = new Color(Mathf.Clamp01(linear.r), Mathf.Clamp01(linear.g), Mathf.Clamp01(linear.b)).gamma;
            float contrast = 1 + look.contrast * .01f, saturation = 1 + look.saturation * .01f;
            c.r = (c.r - .5f) * contrast + .5f;
            c.g = (c.g - .5f) * contrast + .5f;
            c.b = (c.b - .5f) * contrast + .5f;
            float luma = c.r * .2126f + c.g * .7152f + c.b * .0722f;
            return new Color(Mathf.Clamp01(luma + (c.r - luma) * saturation), Mathf.Clamp01(luma + (c.g - luma) * saturation),
                Mathf.Clamp01(luma + (c.b - luma) * saturation), colour.a);
        }

        /// <summary>Renders the jobs and returns the asset paths that were written (pictures and silhouettes).</summary>
        private static List<string> Render(List<Job> jobs)
        {
            var painted = new PaintedIcons();
            var scene = EditorSceneManager.NewPreviewScene();
            finishMaterial = new Material(Resources.Load<Shader>("FieldFinish")) { hideFlags = HideFlags.HideAndDontSave };
            // The pictures show the look the game ships with, not the one this machine happens to have chosen.
            var chosen = ShaderLook.Current.Clone();
            // Baked while the game runs, the pictures would take the building colours the player chose (#510).
            var colours = BuildingPalette.Current;
            BuildingPalette.Current = BuildingPalette.Default;
            ShaderLook.Load(ShaderLook.Factory);
            ShaderLook.Push();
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
            // The sun and the sky of the planet (Planets/PlanetAtmosphere), so a tool has the colours it has in the hand:
            // a white lamp without sky light drew painted parts grey (#509).
            key.color = Planets.PlanetAtmosphere.SunColor;
            key.intensity = ShaderLook.Factory.sunIntensity;
            key.shadows = LightShadows.None;
            key.transform.rotation = Quaternion.Euler(42, -35, 0);
            Vector4 centre = Shader.GetGlobalVector(PlanetCentreId), sky = Shader.GetGlobalVector(SkyAmbientId),
                ground = Shader.GetGlobalVector(GroundAmbientId), shadowTint = Shader.GetGlobalVector(ShadowTintId);
            // Models stand at the origin with +y up: a planet centre far below gives the hemisphere light its "up".
            Shader.SetGlobalVector(PlanetCentreId, new Vector4(0, -1000, 0, 1));
            Shader.SetGlobalVector(SkyAmbientId, Planets.PlanetAtmosphere.SkyFill.linear);
            Shader.SetGlobalVector(GroundAmbientId, Planets.PlanetAtmosphere.GroundFill.linear);
            Shader.SetGlobalVector(ShadowTintId, (Vector4)ShaderLook.Factory.shadowTint.linear + new Vector4(0, 0, 0, 1));
            grade = ShaderLook.Factory.Clone();
            var written = new List<string>();
            try
            {
                foreach (var job in jobs)
                {
                    var outputs = painted.BakeOutputs(job.Name, job.Picture, job.Glyph);
                    if (!outputs.picture && !outputs.glyph) continue;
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
                        root.transform.rotation = Quaternion.Euler(job.Tip, 0, 0) * Quaternion.Euler(0, job.Yaw, 0);
                        NearestDetailOnly(root);
                        bool whole = !job.Foot;
                        if (!Frame(camera, root, whole)) { Debug.LogWarning($"IconBaker: {job.Name} hat nichts Sichtbares."); continue; }
                        camera.Render();
                        var pixels = Read(target);
                        // Fit to what was drawn: twice, the second pass corrects what the perspective changed in the first.
                        for (int pass = 0; whole && pass < 2; pass++)
                        {
                            if (!Refit(camera, pixels, target.width)) break;
                            camera.Render();
                            pixels = Read(target);
                        }
                        if (!Drawn(pixels)) { Debug.LogWarning($"IconBaker: {job.Name} blieb leer."); continue; }
                        if (outputs.picture)
                        {
                            string path = $"{Folder}/{job.Name}.png";
                            Write(path, Picture(pixels, target.width), Size);
                            written.Add(path);
                        }
                        if (outputs.glyph && job.Glyph is Icon glyph)
                        {
                            string path = $"{Folder}/{GlyphPrefix}{glyph}.png";
                            Write(path, Silhouette(pixels, target.width), IconKit.Size);
                            written.Add(path);
                        }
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
                grade = null;
                Shader.SetGlobalVector(PlanetCentreId, centre);
                Shader.SetGlobalVector(SkyAmbientId, sky);
                Shader.SetGlobalVector(GroundAmbientId, ground);
                Shader.SetGlobalVector(ShadowTintId, shadowTint);
                BuildingPalette.Current = colours;
                ShaderLook.Load(chosen);
                ShaderLook.Push();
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

        /// <summary>
        /// Three-quarter view from above on the renderer bounds, as a first guess (<see cref="Refit"/> then fits the frame
        /// to what was drawn). Without <paramref name="whole"/> the model is framed on its lower part, as wide as it is
        /// high (the cannon with its barrel). False without visible renderers.
        /// </summary>
        private static bool Frame(Camera camera, GameObject instance, bool whole)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (any) bounds.Encapsulate(renderer.bounds);
                else bounds = renderer.bounds;
                any = true;
            }
            if (!any) return false;
            float wide = Mathf.Max(bounds.size.x, bounds.size.z);
            if (!whole && wide > .01f && bounds.size.y > wide * 1.2f)
            {
                var low = bounds.min;
                bounds = new Bounds(new Vector3(bounds.center.x, low.y + wide * .6f, bounds.center.z), new Vector3(bounds.size.x, wide * 1.2f, bounds.size.z));
            }
            float radius = Mathf.Max(.05f, bounds.extents.magnitude);
            float distance = radius / Mathf.Sin(camera.fieldOfView * .5f * Mathf.Deg2Rad) * (whole ? 1 : .8f);
            camera.transform.position = bounds.center + Quaternion.Euler(24, 0, 0) * Vector3.back * distance;
            camera.transform.LookAt(bounds.center);
            camera.nearClipPlane = Mathf.Max(.01f, distance - radius * 2);
            camera.farClipPlane = distance + radius * 2;
            frameCentre = bounds.center;
            frameRadius = radius;
            return true;
        }

        private static Vector3 frameCentre;
        private static float frameRadius;

        /// <summary>
        /// Moves the camera so that what the last render drew lies in the middle and fills <see cref="Fill"/> of the frame
        /// along its longer side (less the outline that is added afterwards). False when nothing was drawn.
        /// </summary>
        private static bool Refit(Camera camera, Color32[] pixels, int width)
        {
            int minX = width, minY = width, maxX = -1, maxY = -1;
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a < 24) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (maxX < 0) return false;
            var view = camera.transform;
            float distance = Vector3.Dot(frameCentre - view.position, view.forward);
            float perPixel = 2 * distance * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) / width;
            Vector3 shift = view.right * (((minX + maxX + 1) * .5f - width * .5f) * perPixel) + view.up * (((minY + maxY + 1) * .5f - width * .5f) * perPixel);
            float drawn = Mathf.Max(maxX - minX + 1, maxY - minY + 1) / (float)width;
            float wanted = Fill - 2f * Rim / Size;
            float closer = distance * drawn / wanted;
            frameCentre += shift;
            view.position = frameCentre - view.forward * closer;
            camera.nearClipPlane = Mathf.Max(.01f, closer - frameRadius * 2);
            camera.farClipPlane = closer + frameRadius * 2;
            return true;
        }

        private static Color32[] Read(RenderTexture source)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = source;
            var big = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, false);
            big.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            big.Apply();
            RenderTexture.active = previous;
            var pixels = big.GetPixels32();
            Object.DestroyImmediate(big);
            return pixels;
        }

        private static bool Drawn(Color32[] pixels)
        {
            int solid = 0;
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a > 128) solid++;
            return solid > pixels.Length / 400;
        }

        /// <summary>Width of the dark outline in pixels of the finished picture.</summary>
        private const int Rim = 4;

        /// <summary>Averages the render down to <paramref name="n"/> pixels a side (colour weighted by coverage).</summary>
        private static Color[] Shrink(Color32[] hi, int width, int n)
        {
            var colour = new Color[n * n];
            float step = width / (float)n;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int x0 = Mathf.FloorToInt(x * step), x1 = Mathf.Max(x0 + 1, Mathf.FloorToInt((x + 1) * step));
                int y0 = Mathf.FloorToInt(y * step), y1 = Mathf.Max(y0 + 1, Mathf.FloorToInt((y + 1) * step));
                Color sum = Color.clear;
                int count = 0;
                for (int sy = y0; sy < y1 && sy < width; sy++)
                for (int sx = x0; sx < x1 && sx < width; sx++)
                {
                    Color c = hi[sy * width + sx];
                    sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                    count++;
                }
                if (count > 0) sum /= count;
                colour[y * n + x] = sum.a > 0 ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
            }
            return colour;
        }

        /// <summary>Largest coverage within <paramref name="rim"/> pixels: the body grown by its outline.</summary>
        private static float Near(Color[] colour, int n, int x, int y, int rim)
        {
            float near = 0;
            for (int dy = -rim; dy <= rim && near < 1; dy++)
            for (int dx = -rim; dx <= rim; dx++)
            {
                if (dx * dx + dy * dy > rim * rim) continue;
                int sx = x + dx, sy = y + dy;
                if (sx < 0 || sy < 0 || sx >= n || sy >= n) continue;
                near = Mathf.Max(near, colour[sy * n + sx].a);
            }
            return near;
        }

        /// <summary>The picture: the render at half size with the dark outline around it. No drop shadow (#328).</summary>
        private static Color32[] Picture(Color32[] hi, int width)
        {
            int n = Size;
            var colour = Shrink(hi, width, n);
            // The camera clears to transparent black; anything drawn has alpha 1 from the opaque shader.
            var result = new Color32[n * n];
            Color outline = Outline;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = Grade(colour[y * n + x], grade);
                float near = Near(colour, n, x, y, Rim);
                Color mixed = Color.Lerp(new Color(outline.r, outline.g, outline.b, 1), new Color(c.r, c.g, c.b, 1), c.a);
                mixed.a = Mathf.Max(near, c.a);
                result[y * n + x] = mixed;
            }
            return result;
        }

        /// <summary>
        /// The silhouette for <see cref="IconKit"/>: red is the shade of the model (its brightness, spread between the dark
        /// and the bright tenth of the body), green the body with its outline, alpha the body.
        /// </summary>
        internal static Color32[] Silhouette(Color32[] hi, int width, bool emblem = false)
        {
            int n = IconKit.Size;
            var colour = Shrink(hi, width, n);
            var levels = new List<float>();
            for (int i = 0; i < colour.Length; i++)
                if (colour[i].a > .5f) levels.Add(colour[i].grayscale);
            levels.Sort();
            float dark = levels.Count > 0 ? levels[levels.Count / 10] : 0, bright = levels.Count > 0 ? levels[levels.Count * 9 / 10] : 1;
            if (bright - dark < .02f) bright = dark + .02f;
            // Keep the dominant enamel colour at the role tint. Only the bevel should turn lighter.
            float middle = levels.Count > 0 ? levels[levels.Count / 2] : .5f;
            int rim = Mathf.Max(2, Mathf.RoundToInt(Rim * n / (float)Size * 1.6f));
            var result = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = colour[y * n + x];
                float gray = c.grayscale;
                float shade = emblem
                    ? .5f + .5f * Mathf.Clamp((gray - middle) / Mathf.Max(.18f, gray < middle ? middle - dark : bright - middle), -1f, 1f)
                    : Mathf.Clamp01((gray - dark) / (bright - dark));
                result[y * n + x] = new Color(shade, Mathf.Max(Near(colour, n, x, y, rim), c.a), 0, c.a);
            }
            return result;
        }

        private static void Write(string path, Color32[] pixels, int n)
        {
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        // ------------------------------------------------------------------ assets

        /// <summary>Pictures become plain sprites; silhouettes stay readable and keep their channels as written.</summary>
        internal static void Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer) return;
            bool glyph = Path.GetFileName(path).StartsWith(GlyphPrefix, StringComparison.Ordinal);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = !glyph;
            importer.sRGBTexture = !glyph;
            importer.isReadable = glyph;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = glyph ? IconKit.Size : Size;
            if (glyph)
            {
                // The outline lies outside the body: a tight sprite mesh would cut it away for anyone who draws the sprite.
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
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

        private static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");

        /// <summary>
        /// Fills the library from the pictures in the folder, including painted sprites: a bake of one group never empties
        /// another, and a picture that failed this time keeps the file of an earlier bake.
        /// </summary>
        private static void Assign(IconLibrary library)
        {
            var materials = new Sprite[HarvestInventory.MaterialSlots];
            for (int i = 1; i < materials.Length; i++) materials[i] = Load("Material_" + (MaterialId)i);
            var tools = new Sprite[MiningTools.Count];
            for (int i = 0; i < tools.Length; i++)
            {
                tools[i] = Load("Tool_" + (MiningTool)i);
                if (!tools[i]) Debug.LogWarning($"IconBaker: kein Bild für das Werkzeug {(MiningTool)i}.");
            }
            library.Assign(materials, tools, Load(ScannerName), Load(BlueprintName), Load(DynamiteName));

            var ids = BuildIds();
            var sprites = new Sprite[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                sprites[i] = Load(BuildPrefix + ids[i]);
                if (!sprites[i]) Debug.LogWarning($"IconBaker: kein Bauplan-Bild für {ids[i]}.");
            }
            library.AssignBuild(ids.ToArray(), sprites);

            var vehicles = new Sprite[Vehicles.VehicleBay.Count];
            for (int i = 0; i < vehicles.Length; i++)
            {
                vehicles[i] = Load(VehiclePrefix + (Vehicles.VehicleKind)i);
                if (!vehicles[i]) Debug.LogWarning($"IconBaker: kein Fahrzeugbild für {(Vehicles.VehicleKind)i}.");
            }
            library.AssignVehicles(vehicles);
            AssignGlyphs(library);
        }

        /// <summary>Updates just the silhouette references after new painted symbols have been imported.</summary>
        internal static void RefreshGlyphs()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            if (!library) throw new FileNotFoundException(LibraryPath);
            AssignGlyphs(library);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }

        private static void AssignGlyphs(IconLibrary library)
        {
            var names = new List<string>();
            var glyphs = new List<Sprite>();
            foreach (Icon icon in Enum.GetValues(typeof(Icon)))
            {
                var sprite = Load(GlyphPrefix + icon);
                if (!sprite) continue;
                names.Add(icon.ToString());
                glyphs.Add(sprite);
            }
            library.AssignGlyphs(names.ToArray(), glyphs.ToArray());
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
