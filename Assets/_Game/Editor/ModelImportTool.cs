using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Applies the import rules of E:\Planet_Miner\BlenderExports\README.md to every FBX below Art/Models and keeps one
    /// prefab variant per model under Prefabs/Models/&lt;Kategorie&gt;/. Glow slots (Blender materials PH_glow_*) get the
    /// emissive FieldGlow material, every other slot the shared vertex-colour FieldFinish. Existing prefab variants are
    /// updated in place, so their GUIDs and all references stay intact.
    /// </summary>
    public static class ModelImportTool
    {
        public const string ModelRoot = "Assets/_Game/Art/Models";
        public const string PrefabRoot = "Assets/_Game/Prefabs/Models";
        public const string AnimationRoot = "Assets/_Game/Art/Animations";
        public const string FinishPath = "Assets/_Game/Art/Materials/FieldFinish.mat";
        public const string GlowPath = "Assets/_Game/Art/Materials/FieldGlow.mat";
        private static readonly string[] LoopingClips = { "Work", "Rig|Idle", "Rig|Walk", "Rig|Dig", "Idle", "Walk", "Dig", "Betrieb" };
        /// <summary>Scenery whose submeshes are merged at runtime (needs CPU-readable meshes).</summary>
        private static readonly string[] ReadableFolders = { "/Props/", "/Vegetation/", "/Landscape/", "/Station/", "/Alien/" };

        [MenuItem("Planet Harvest/Modelle/Import-Einstellungen und Prefabs aktualisieren")]
        public static void RefreshAll()
        {
            var report = Run();
            Debug.Log($"Modellimport: {report.models} FBX, {report.reimported} neu importiert, {report.prefabsCreated} Prefabs neu, " +
                $"{report.prefabsUpdated} aktualisiert, {report.controllers} Animator-Controller neu, {report.glowSlots} Leuchtslots.");
        }

        public struct Report { public int models, reimported, prefabsCreated, prefabsUpdated, controllers, glowSlots; }

        /// <summary>Import rules and prefab update for the given FBX files only (used by <see cref="ToolModelImport"/>).</summary>
        public static Report Refresh(IReadOnlyList<string> fbxPaths)
        {
            var report = new Report();
            var glow = GlowMaterial();
            var finish = AssetDatabase.LoadAssetAtPath<Material>(FinishPath);
            if (!finish) throw new FileNotFoundException(FinishPath);
            foreach (var path in fbxPaths)
                if (ConfigureImporter(path)) report.reimported++;
            foreach (var path in fbxPaths)
            {
                report.models++;
                UpdatePrefab(path, finish, glow, ref report);
            }
            AssetDatabase.SaveAssets();
            return report;
        }

        public static Report Run()
        {
            var report = new Report();
            var glow = GlowMaterial();
            var finish = AssetDatabase.LoadAssetAtPath<Material>(FinishPath);
            if (!finish) throw new FileNotFoundException(FinishPath);
            var paths = AssetDatabase.FindAssets("t:Model", new[] { ModelRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                // The plants belong to FloraImport: several meshes per file, no prefab, and names the old props also use.
                .Where(p => !p.Contains("/Flora/")).OrderBy(p => p).ToList();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in paths)
                    if (!Logistics.SpaceElevatorModel.IsElevatorAsset(path) && ConfigureImporter(path)) report.reimported++;
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh();
            foreach (var path in paths)
            {
                report.models++;
                // The space elevator v3 has its own prefab with LODs and colliders (SpaceElevatorImport).
                if (Logistics.SpaceElevatorModel.IsElevatorAsset(path)) continue;
                UpdatePrefab(path, finish, glow, ref report);
            }
            FillLibrary();
            if (paths.Any(Logistics.SpaceElevatorModel.IsElevatorAsset)) SpaceElevatorImport.BuildPrefab();
            AssetDatabase.SaveAssets();
            return report;
        }

        public const string LibraryPath = "Assets/_Game/ScriptableObjects/ModelLibrary.asset";

        /// <summary>FBX/prefab base names for the appended enum values, in enum order.</summary>
        private static readonly string[] MoreModels =
        {
            "LaserPick", "DrillGlove", "SuctionTrunk", "ResidueScanner",
            "PlasmaDrill", "TwinRotorDrill", "TunnelBorer", "LaserDrillTower", "SeismicHammer", "CoreDrillRig",
            "MaterialSorter", "PowerCell",
            "SuctionTube_Straight", "SuctionTube_Bend", "SuctionTube_Inlet", "TowDrone", "GravitySling", "AntigravCart", "Rover",
            "HoverBike", "HoverHauler", "DrillTank", "MiningMech", "OrbitalHarvester",
            "CrawlerExcavator", "BucketWheelDrill", "MegaDrillRing",
            "SpaceStation", "TeleportPad", "FoundationBlock",
            // Alien tech (Tools/Blender/alien/models_alien_tech.py)
            "AlienTool_ResonanceFork", "AlienTool_PlasmaLash", "AlienTool_GravityGrapple", "AlienTool_PhaseSplitter",
            "AlienTool_NaniteHive", "AlienTool_SingularityLauncher",
            "AlienVehicle_DriftCollector", "AlienVehicle_CrystalCrawler", "AlienVehicle_Leviathan", "GravLift_Anchor",
            // Buildings wave (Tools/Blender/buildings/models_buildings.py)
            "Machine_AreaSweeper",
            // Hover node Mk IV (Tools/Blender/logistics/models_hover_node.py)
            "HoverNode", "HoverHopper",
            // Robot box (Tools/Blender/gebaeude/s05_roboterkiste.py)
            "RobotBox",
            // Orbital station (Tools/Blender/station/build_station.py)
            "OrbitalStation"
        };
        private static readonly string[] MoreContainers = { "Container_GoldVault", "Container_HeavyDuty", "Container_StasisRing", "Container_CoreField" };
        private static readonly string[] Props =
        {
            // Existing entries keep their assignment; these names are used for empty or new slots.
            "Mushroom_Short", "Mushroom_Tall", "Grass_Tuft", "Rock_A", "Rock_B", "CrystalCluster_Pink", "CrystalCluster_Cyan",
            "Mushroom_Cluster", "Bush_Leafy", "Rock_Boulder", "Tree_Alien_A", "Tree_Alien_B", "CompanyFlag", "Mushroom_Confetti",
            "ParkingMeter", "LastBoulder",
            "Grass_Patch", "Grass_Tall", "Flower_Glow", "Flower_Star", "Flower_Bell", "Fern", "Bush_Round", "Bush_Berry",
            "Plant_Tentacle", "Plant_Pod", "Cactus_Alien", "Reed_Cluster", "LilyPad", "Moss_Clump", "Sapling", "Tree_Bulb",
            "Tree_Palm", "Tree_Spiral", "Tree_GiantMushroom", "Tree_Crystal",
            "Rock_Arch", "Rock_Pillar", "Rock_Layered", "Rock_Pebbles", "Cliff_Chunk", "FloatingIsland", "Log_Fallen",
            "Tree_Stump", "Crystal_Geode", "Cave_Entrance", "Pond_Rim", "Geyser_Vent", "Lamp_Post", "Signpost",
            "Fence_Segment", "Crate_Supply", "Barrel_Fuel", "Path_Stones", "Bridge_Small", "Beacon_Tower",
            // Alien biome kit (models_alien.py)
            "Alien_CrystalSpire", "Alien_GlowPod", "Alien_TentacleTree", "Alien_SporePuff", "Alien_JellyTree", "Alien_CoralFan",
            "Alien_EyeStalk", "Alien_RibArch", "Alien_BubbleShroom", "Alien_LakeLotus"
        };
        private static readonly string[] Resources =
        {
            "Res_Soil", "Res_Stone", "Res_Iron", "Res_Copper", "Res_Quartz", "Res_Crystal", "Res_Water", "Res_Biomass",
            "Res_Gold", "Res_Titanium", "Res_AlienAlloy", "Res_CoreMaterial"
        };

        /// <summary>Assigns appended library slots by name. Gameplay models point at the FBX, scenery at its prefab.</summary>
        public static void FillLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<Art.ModelLibrary>(LibraryPath);
            if (!library) throw new FileNotFoundException(LibraryPath);
            var so = new SerializedObject(library);
            Fill(so.FindProperty("more"), MoreModels, FindModel);
            Fill(so.FindProperty("moreContainers"), MoreContainers, FindModel);
            Fill(so.FindProperty("props"), Props, FindPrefab);
            Fill(so.FindProperty("resources"), Resources, FindPrefab);
            var crew = so.FindProperty("crewController");
            if (!crew.objectReferenceValue) crew.objectReferenceValue = CrewController();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
        }

        private static void Fill(SerializedProperty list, string[] names, System.Func<string, GameObject> find)
        {
            int before = list.arraySize;
            if (before < names.Length)
            {
                // Growing a serialized array copies the last element into the new slots: clear them first.
                list.arraySize = names.Length;
                for (int i = before; i < names.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = null;
            }
            for (int i = 0; i < names.Length; i++)
            {
                var slot = list.GetArrayElementAtIndex(i);
                if (slot.objectReferenceValue) continue;
                slot.objectReferenceValue = find(names[i]);
            }
        }

        public const string CrewControllerPath = AnimationRoot + "/StationCrew.controller";

        /// <summary>Idle loop with a one-shot "Cheer" state that returns to idle (station crew).</summary>
        private static AnimatorController CrewController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CrewControllerPath);
            if (controller) return controller;
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelRoot + "/AlienCrew.fbx").OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();
            var idleClip = clips.FirstOrDefault(c => c.name.EndsWith("Idle"));
            var cheerClip = clips.FirstOrDefault(c => c.name.EndsWith("Cheer"));
            if (!idleClip || !cheerClip) return null;
            controller = AnimatorController.CreateAnimatorControllerAtPath(CrewControllerPath);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle");
            idle.motion = idleClip;
            var cheer = machine.AddState("Cheer");
            cheer.motion = cheerClip;
            machine.defaultState = idle;
            var back = cheer.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = .95f;
            back.duration = .15f;
            return controller;
        }

        private static GameObject FindModel(string name) => Find(name, "t:Model", ModelRoot);
        private static GameObject FindPrefab(string name) => Find(name, "t:Prefab", PrefabRoot);

        private static GameObject Find(string name, string filter, string root)
        {
            var path = AssetDatabase.FindAssets(name + " " + filter, new[] { root }).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
            return path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
        }

        public static bool IsGlowName(string materialName) =>
            materialName != null && (materialName.StartsWith("PH_glow") || materialName.StartsWith("FieldGlow") ||
                materialName.StartsWith("SE_Glow"));

        private static Material GlowMaterial()
        {
            var glow = AssetDatabase.LoadAssetAtPath<Material>(GlowPath);
            if (glow) return glow;
            glow = new Material(Shader.Find("Planet Harvest/Field Finish")) { name = "FieldGlow", enableInstancing = true };
            glow.SetFloat("_Glow", Art.ModelLibrary.GlowStrength);
            AssetDatabase.CreateAsset(glow, GlowPath);
            return glow;
        }

        private static bool ConfigureImporter(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = false;
            void Set<T>(T current, T wanted, System.Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                changed = true;
            }
            Set(importer.globalScale, 1f, v => importer.globalScale = v);
            Set(importer.useFileScale, true, v => importer.useFileScale = v);
            Set(importer.bakeAxisConversion, ToolModelImport.IsKitModel(path), v => importer.bakeAxisConversion = v);
            Set(importer.addCollider, false, v => importer.addCollider = v);
            Set(importer.importNormals, ModelImporterNormals.Import, v => importer.importNormals = v);
            // Materials are imported only to learn the slot names (PH_glow_*); the game replaces every slot anyway.
            Set(importer.materialImportMode, ModelImporterMaterialImportMode.ImportStandard, v => importer.materialImportMode = v);
            Set(importer.materialLocation, ModelImporterMaterialLocation.InPrefab, v => importer.materialLocation = v);
            bool readable = ReadableFolders.Any(f => path.Replace('\\', '/').Contains(f));
            if (readable) Set(importer.isReadable, true, v => importer.isReadable = v);
            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            if (clips.Length > 0)
            {
                Set(importer.importAnimation, true, v => importer.importAnimation = v);
                if (importer.animationType == ModelImporterAnimationType.None)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    changed = true;
                }
                bool clipChanged = importer.clipAnimations.Length == 0;
                foreach (var clip in clips)
                {
                    bool loop = LoopingClips.Contains(clip.name) || LoopingClips.Contains(clip.takeName);
                    if (clip.loopTime == loop) continue;
                    clip.loopTime = loop;
                    clipChanged = true;
                }
                if (clipChanged)
                {
                    importer.clipAnimations = clips;
                    changed = true;
                }
            }
            if (changed) importer.SaveAndReimport();
            return changed;
        }

        private static string Category(string fbxPath)
        {
            string folder = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
            return folder.Length > ModelRoot.Length ? folder.Substring(ModelRoot.Length + 1) : null;
        }

        private static string PrefabPath(string fbxPath)
        {
            string name = Path.GetFileNameWithoutExtension(fbxPath);
            var existing = AssetDatabase.FindAssets(name + " t:Prefab", new[] { PrefabRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
            if (existing != null) return existing;
            string category = Category(fbxPath) ?? "Base";
            string folder = PrefabRoot + "/" + category;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(PrefabRoot, category);
            return folder + "/" + name + ".prefab";
        }

        private static void UpdatePrefab(string fbxPath, Material finish, Material glow, ref Report report)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            string prefabPath = PrefabPath(fbxPath);
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(prefabPath) : (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderer);
                    var names = source ? source.sharedMaterials : renderer.sharedMaterials;
                    var slots = new Material[Mathf.Max(1, names.Length)];
                    for (int i = 0; i < slots.Length; i++)
                    {
                        bool lit = i < names.Length && names[i] && IsGlowName(names[i].name);
                        slots[i] = lit ? glow : finish;
                        if (lit) report.glowSlots++;
                    }
                    renderer.sharedMaterials = slots;
                }
                var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__")).ToList();
                if (clips.Count > 0)
                {
                    var animator = root.GetComponent<Animator>();
                    if (!animator) animator = root.AddComponent<Animator>();
                    if (!animator.runtimeAnimatorController)
                    {
                        string controllerPath = AnimationRoot + "/" + model.name + ".controller";
                        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                        if (!controller)
                        {
                            var clip = clips.FirstOrDefault(c => c.name == "Work" || c.name.EndsWith("Idle")) ?? clips[0];
                            controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);
                            report.controllers++;
                        }
                        animator.runtimeAnimatorController = controller;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                if (exists) report.prefabsUpdated++; else report.prefabsCreated++;
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }
    }
}
