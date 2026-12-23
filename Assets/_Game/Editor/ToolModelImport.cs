using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Hand tools from Tools/Blender/werkzeuge (one baked take per tool, sections marked on the timeline). For every
    /// manifest/&lt;Name&gt;.json: splits the take into its clips (Idle, Anlauf, Betrieb, Auslauf or Einsatz …), applies the
    /// model import rules, updates the prefab in place (GUIDs and references stay) and refills the tool's animator
    /// controller in place. In the player's hand the motion is driven by <see cref="Player.ToolRig"/> from the same
    /// manifest (ToolRigs.cs); the clips serve previews and other viewers. Tools built with levels of detail (the alien
    /// tools) get their LODGroup from <see cref="ToolModelLevels"/> with every import.
    /// </summary>
    public static class ToolModelImport
    {
        public const string ManifestFolder = "Tools/Blender/werkzeuge/manifest";

        [Serializable]
        public sealed class ToolEntry
        {
            public string name;
            public string fbx;
            public string game_model;
            public ClipEntry[] clips = new ClipEntry[0];
            public string[] view_tags = new string[0];
            public float[] view_yaw = new float[0], view_pitch = new float[0];
        }

        [Serializable] public sealed class ClipEntry { public string name; public int first; public int last; public bool loop; }

        [MenuItem("Planet Harvest/Modelle/Werkzeuge aus Manifest übernehmen")]
        public static void ApplyAll() => Apply(Load().Select(t => t.name).ToArray());

        /// <summary>Clips, import rules, prefab and controller for the named tools (manifest names, e.g. "TwinRotorDrill").</summary>
        public static string Apply(params string[] names)
        {
            ToolModelLevels.Forget();
            var tools = Load().Where(t => names.Contains(t.name)).ToList();
            var done = new List<string>();
            foreach (var tool in tools)
                if (SetClips(tool)) done.Add(tool.fbx);
            var report = ModelImportTool.Refresh(done);
            foreach (var tool in tools.Where(t => done.Contains(t.fbx))) RefillController(tool);
            AssetDatabase.SaveAssets();
            int leveled = done.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).Count(m => m && m.GetComponent<LODGroup>());
            string message = $"Werkzeugimport: {done.Count}/{names.Length} Werkzeuge, {leveled} mit Detailstufen, " +
                             $"{report.prefabsUpdated} Prefabs aktualisiert, {report.prefabsCreated} neu, {report.glowSlots} Leuchtslots.";
            Debug.Log(message);
            return message;
        }

        public static List<ToolEntry> Load()
        {
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), ManifestFolder);
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
            return Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => JsonUtility.FromJson<ToolEntry>(File.ReadAllText(p))).Where(t => t != null && !string.IsNullOrEmpty(t.fbx))
                .ToList();
        }

        public static ToolEntry Find(string name) => Load().FirstOrDefault(t => t.name == name);

        /// <summary>
        /// Models from the werkzeug kit and from the robot kit (<see cref="RobotModelImport"/>) are exported in Blender's Z-up
        /// space; Unity bakes the axis conversion (ModelImporter.bakeAxisConversion) so every part and clip ends up in the
        /// game's axes.
        /// </summary>
        public static bool IsKitModel(string path)
        {
            path = path.Replace('\\', '/');
            return RobotModelImport.IsRobotModel(path) || Load().Any(t => t.fbx.Replace('\\', '/') == path);
        }

        private static bool SetClips(ToolEntry tool)
        {
            var importer = AssetImporter.GetAtPath(tool.fbx) as ModelImporter;
            if (importer == null || tool.clips.Length == 0)
            {
                Debug.LogWarning($"Werkzeugimport: {tool.name} – kein Modell unter {tool.fbx} oder keine Clips.");
                return false;
            }
            var take = importer.defaultClipAnimations.FirstOrDefault();
            if (take == null)
            {
                Debug.LogWarning($"Werkzeugimport: {tool.fbx} enthält keine Animation.");
                return false;
            }
            importer.importAnimation = true;
            if (importer.animationType == ModelImporterAnimationType.None) importer.animationType = ModelImporterAnimationType.Generic;
            importer.clipAnimations = tool.clips.Select(c => new ModelImporterClipAnimation
            {
                name = c.name,
                takeName = take.takeName,
                firstFrame = c.first,
                lastFrame = c.last,
                loopTime = c.loop,
                wrapMode = c.loop ? WrapMode.Loop : WrapMode.ClampForever,
            }).ToArray();
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>One state per clip; the first clip (Idle) is the default; one-shot sections lead to the next one.</summary>
        private static void RefillController(ToolEntry tool)
        {
            string path = ModelImportTool.AnimationRoot + "/" + Path.GetFileNameWithoutExtension(tool.fbx) + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var clips = AssetDatabase.LoadAllAssetsAtPath(tool.fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            var machine = controller.layers[0].stateMachine;
            foreach (var child in machine.states.ToArray()) machine.RemoveState(child.state);
            AnimatorState previous = null, first = null;
            ClipEntry previousClip = null;
            foreach (var entry in tool.clips)
            {
                if (!clips.TryGetValue(entry.name, out var clip)) continue;
                var state = machine.AddState(entry.name);
                state.motion = clip;
                first ??= state;
                if (previous != null && !previousClip.loop)
                {
                    var next = previous.AddTransition(state);
                    next.hasExitTime = true;
                    next.exitTime = 1f;
                    next.duration = 0f;
                }
                previous = state;
                previousClip = entry;
            }
            // the last one-shot section (spin-down, use) returns to the first (idle) loop
            if (previous != null && first != null && previous != first && !previousClip.loop)
            {
                var back = previous.AddTransition(first);
                back.hasExitTime = true;
                back.exitTime = 1f;
                back.duration = 0f;
            }
            if (first != null) machine.defaultState = first;
            EditorUtility.SetDirty(controller);
            // the prefab gets the controller if it had none yet (alien tools had no animation before)
            var prefab = AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(tool.fbx) + " t:Prefab", new[] { ModelImportTool.PrefabRoot })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == Path.GetFileNameWithoutExtension(tool.fbx));
            if (prefab == null) return;
            var root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var animator = root.GetComponent<Animator>();
                if (animator && animator.runtimeAnimatorController == controller) return;
                if (!animator) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    /// <summary>
    /// Tools with levels of detail carry the simpler meshes as <c>&lt;Part&gt;__L1</c> and <c>__L2</c> below the moving parts, like
    /// the robots (<see cref="RobotModelImport"/>): one LODGroup on the root of the model itself, so the FBX stays the asset the
    /// model library refers to. The rig moves the parts, every level follows. Tools without such parts stay as they are.
    /// </summary>
    public sealed class ToolModelLevels : AssetPostprocessor
    {
        /// <summary>Share of the screen height a level is shown down to (lodBias 1). A tool in the own hand fills far more than
        /// the first step; the lower ones serve the hands of the other players.</summary>
        private static readonly float[] Heights = { .12f, .04f, .005f };
        private static HashSet<string> paths;

        /// <summary>The manifests are read once per domain; the menu entry reads them again.</summary>
        public static void Forget() => paths = null;

        private static bool IsTool(string path)
        {
            if (paths == null)
            {
                string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), ToolModelImport.ManifestFolder);
                paths = new HashSet<string>(StringComparer.Ordinal);
                if (Directory.Exists(folder)) paths.UnionWith(ToolModelImport.Load().Select(t => t.fbx.Replace('\\', '/')));
            }
            return paths.Contains(path.Replace('\\', '/'));
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsTool(assetPath)) return;
            var levels = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                levels[renderer.name.EndsWith(RobotModelImport.FirstSuffix, StringComparison.Ordinal) ? 1
                    : renderer.name.EndsWith(RobotModelImport.SecondSuffix, StringComparison.Ordinal) ? 2 : 0].Add(renderer);
            if (levels.Any(l => l.Count == 0)) return;
            var group = root.GetComponent<LODGroup>();
            if (!group) group = root.AddComponent<LODGroup>();
            group.SetLODs(levels.Select((l, i) => new LOD(Heights[i], l.ToArray())).ToArray());
            group.RecalculateBounds();
        }
    }
}
