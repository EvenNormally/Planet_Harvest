using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the ruins of the coast civilisation (Tools/Blender/staedte exports every model straight to
    /// Assets/_Game/Art/Models/Coast and writes a manifest with its measures). Order after a new export:
    /// 1. "Maße aus Manifesten übernehmen" writes the measures into <see cref="StructureSpecs"/> (recompile follows),
    /// 2. "Küstenstädte importieren" builds the prefabs (finish/glow materials, one LODGroup over <c>&lt;Model&gt;</c>,
    ///    <c>__L1</c>, <c>__L2</c>; <c>_Reveal</c> and <c>_Lines</c> stay children of their own; <c>COL_*</c> become
    ///    BoxColliders where the mesh is a plain box, else MeshColliders, without a renderer) and fills ScriptableObjects/CoastModels.asset,
    /// 3. the bake (<see cref="WorldBakeTool"/>), because footprints and burial depths shape the terrain.
    /// The landmarks of the sea floor (<see cref="SeabedSpecs"/>) come from the same kit and take steps 1 and 2 only: they
    /// are placed at run time (<see cref="SeabedFinds"/>) and never change the bake.
    /// </summary>
    public static class CoastModelImport
    {
        public const string ModelFolder = ModelImportTool.ModelRoot + "/Coast";
        public const string PrefabFolder = ModelImportTool.PrefabRoot + "/Coast";
        public const string SetPath = "Assets/_Game/ScriptableObjects/CoastModels.asset";
        public const string ManifestFolder = "Tools/Blender/staedte/manifest";
        public const string SpecsPath = "Assets/_Game/Planets/StructureSpecs.cs", SeabedSpecsPath = "Assets/_Game/Planets/SeabedSpecs.cs";
        public const string FirstSuffix = "__L1", SecondSuffix = "__L2", RevealSuffix = "_Reveal", LinesSuffix = "_Lines";
        /// <summary>Screen height (0..1) down to which LOD 0, 1 and 2 are shown; the last one stays until the city is switched off.</summary>
        private static readonly float[] Heights = { .22f, .06f, .002f };
        private const string TableStart = "// <specs>", TableEnd = "// </specs>";

        /// <summary>Everything the kit exports: the ruins of the bake and the landmarks of the sea floor.</summary>
        private static IEnumerable<StructureSpec> AllSpecs => StructureSpecs.All.Concat(SeabedSpecs.All);
        private static int AllCount => StructureSpecs.All.Count + SeabedSpecs.All.Count;

        // ------------------------------------------------------------------ prefabs

        [MenuItem("Planet Harvest/Modelle/Küstenstädte importieren")]
        public static void ImportMenu() => Debug.Log(Import());

        /// <summary>Builds the prefabs of all models of <see cref="StructureSpecs"/> and <see cref="SeabedSpecs"/> and the model set; returns a report.</summary>
        public static string Import()
        {
            EnsureFolder(ModelImportTool.ModelRoot, "Coast");
            EnsureFolder(ModelImportTool.PrefabRoot, "Coast");
            AssetDatabase.Refresh();
            var finish = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.FinishPath);
            var glow = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.GlowPath);
            var prefabs = new List<GameObject>();
            var notes = new List<string>();
            int colliders = 0, boxes = 0;
            foreach (var spec in AllSpecs)
            {
                string path = $"{ModelFolder}/{spec.Model}.fbx";
                if (!File.Exists(Path.GetFullPath(path))) { notes.Add("fehlt: " + path); continue; }
                Configure(path);
                prefabs.Add(BuildPrefab(path, spec, finish, glow, ref colliders, ref boxes, notes));
            }
            var set = AssetDatabase.LoadAssetAtPath<CoastModelSet>(SetPath);
            if (!set)
            {
                set = ScriptableObject.CreateInstance<CoastModelSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.Assign(prefabs.ToArray());
            EditorUtility.SetDirty(set);
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            if (library)
            {
                var so = new SerializedObject(library);
                so.FindProperty("coast").objectReferenceValue = set;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(library);
            }
            AssetDatabase.SaveAssets();
            notes.AddRange(CompareManifests());
            return $"Küstenmodelle: {prefabs.Count} von {AllCount} Prefabs, {colliders} Kollisionskörper, davon {boxes} Quader" +
                   (notes.Count > 0 ? "\n" + string.Join("\n", notes) : "");
        }

        /// <summary>
        /// Deletes every model and prefab in the coast folders that neither <see cref="StructureSpecs"/> nor <see cref="SeabedSpecs"/> knows (the 37 models of
        /// the first cities in their sub-folders). Prefabs whose name is used again keep their file and GUID.
        /// </summary>
        [MenuItem("Planet Harvest/Modelle/Küstenmodelle: alte Modelle entfernen")]
        public static void RemoveOldMenu() => Debug.Log(RemoveOld());

        public static string RemoveOld()
        {
            var removed = new List<string>();
            foreach (var folder in AssetDatabase.GetSubFolders(ModelFolder))
                if (AssetDatabase.DeleteAsset(folder)) removed.Add(folder);
            foreach (var folder in new[] { ModelFolder, PrefabFolder })
            foreach (var path in AssetDatabase.FindAssets("t:GameObject", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList())
                if (!StructureSpecs.TryGet(Path.GetFileNameWithoutExtension(path), out _) &&
                    !SeabedSpecs.TryGet(Path.GetFileNameWithoutExtension(path), out _) && AssetDatabase.DeleteAsset(path)) removed.Add(path);
            return $"Küstenmodelle: {removed.Count} alte Einträge entfernt\n" + string.Join("\n", removed);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void Configure(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;
            bool changed = false;
            void Set<T>(T current, T wanted, Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                changed = true;
            }
            Set(importer.globalScale, 1f, v => importer.globalScale = v);
            Set(importer.useFileScale, true, v => importer.useFileScale = v);
            Set(importer.bakeAxisConversion, false, v => importer.bakeAxisConversion = v);
            Set(importer.addCollider, false, v => importer.addCollider = v);
            Set(importer.importNormals, ModelImporterNormals.Import, v => importer.importNormals = v);
            Set(importer.materialImportMode, ModelImporterMaterialImportMode.ImportStandard, v => importer.materialImportMode = v);
            Set(importer.materialLocation, ModelImporterMaterialLocation.InPrefab, v => importer.materialLocation = v);
            // Collision proxies become MeshColliders at run time on every platform.
            Set(importer.isReadable, true, v => importer.isReadable = v);
            Set(importer.importAnimation, false, v => importer.importAnimation = v);
            Set(importer.animationType, ModelImporterAnimationType.None, v => importer.animationType = v);
            if (changed) importer.SaveAndReimport();
        }

        private static GameObject BuildPrefab(string fbxPath, in StructureSpec spec, Material finish, Material glow, ref int colliders, ref int boxes,
            List<string> notes)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            string name = spec.Model;
            var root = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                // The scene sets pose and scale on the root, so a rotation or scale of the export needs a node of its own.
                if (Quaternion.Angle(root.transform.localRotation, Quaternion.identity) > .01f || (root.transform.localScale - Vector3.one).magnitude > 1e-4f)
                {
                    var wrapper = new GameObject(name);
                    root.transform.SetParent(wrapper.transform, true);
                    root.name = name + "_Mesh";
                    root = wrapper;
                }
                root.name = name;
                root.transform.localPosition = Vector3.zero;
                List<Renderer> full = new List<Renderer>(), first = new List<Renderer>(), second = new List<Renderer>();
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var go = filter.gameObject;
                    if (go.name.StartsWith("COL_", StringComparison.Ordinal))
                    {
                        // A box needs no cooking and is the cheapest body to test against.
                        if (IsAxisBox(filter.sharedMesh))
                        {
                            var box = go.AddComponent<BoxCollider>();
                            box.center = filter.sharedMesh.bounds.center;
                            box.size = filter.sharedMesh.bounds.size;
                            boxes++;
                        }
                        else go.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                        Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
                        Object.DestroyImmediate(filter);
                        colliders++;
                        continue;
                    }
                    var renderer = go.GetComponent<MeshRenderer>();
                    if (!renderer) continue;
                    var names = renderer.sharedMaterials;
                    var slots = new Material[Mathf.Max(1, names.Length)];
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = i < names.Length && names[i] && ModelImportTool.IsGlowName(names[i].name) ? glow : finish;
                    renderer.sharedMaterials = slots;
                    // The game generates the observatory relief from the baked terrain.
                    if (go.name == "Relief") { go.SetActive(false); continue; }
                    if (go.name.EndsWith(FirstSuffix, StringComparison.Ordinal)) first.Add(renderer);
                    else if (go.name.EndsWith(SecondSuffix, StringComparison.Ordinal)) second.Add(renderer);
                    else
                    {
                        full.Add(renderer);
                        // Moving part and water lines have no coarse version: they show in every stage.
                        if (go.name != name + RevealSuffix && !go.name.StartsWith(name + LinesSuffix, StringComparison.Ordinal)) continue;
                        first.Add(renderer);
                        second.Add(renderer);
                    }
                }
                if (spec.IsSite && !ModelLibrary.Find(root.transform, name + RevealSuffix)) notes.Add(name + ": kein bewegliches Teil " + name + RevealSuffix);
                bool coarse = first.Any(r => r.name.EndsWith(FirstSuffix, StringComparison.Ordinal)) &&
                    second.Any(r => r.name.EndsWith(SecondSuffix, StringComparison.Ordinal));
                if (coarse)
                {
                    var group = root.AddComponent<LODGroup>();
                    group.SetLODs(new[] { new LOD(Heights[0], full.ToArray()), new LOD(Heights[1], first.ToArray()), new LOD(Heights[2], second.ToArray()) });
                    group.RecalculateBounds();
                }
                else notes.Add($"{name}: keine Detailstufen ({FirstSuffix}, {SecondSuffix})");
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>
        /// True for a closed box along the axes of its own space: twelve triangles, every vertex on a corner of the bounds and
        /// the whole volume filled (a ramp or a leaning block misses one of the three).
        /// </summary>
        private static bool IsAxisBox(Mesh mesh)
        {
            if (!mesh) return false;
            const float tolerance = .002f;
            var triangles = mesh.triangles;
            var vertices = mesh.vertices;
            Vector3 min = mesh.bounds.min, max = mesh.bounds.max, size = mesh.bounds.size;
            if (triangles.Length != 36 || Mathf.Min(size.x, size.y, size.z) < tolerance * 4) return false;
            foreach (var v in vertices)
                for (int axis = 0; axis < 3; axis++)
                    if (Mathf.Min(Mathf.Abs(v[axis] - min[axis]), Mathf.Abs(v[axis] - max[axis])) > tolerance) return false;
            float volume = 0;
            for (int i = 0; i < triangles.Length; i += 3)
                volume += Vector3.Dot(vertices[triangles[i]] - min, Vector3.Cross(vertices[triangles[i + 1]] - min, vertices[triangles[i + 2]] - min)) / 6;
            return Mathf.Abs(volume) > size.x * size.y * size.z * .99f;
        }

        // ------------------------------------------------------------------ measures

        [Serializable] private sealed class Manifest
        {
            public string model;
            public float[] half;
            public float height, foundation, bury;
            public bool site;
            public RevealPart reveal;
        }

        [Serializable] private sealed class RevealPart { public string kind; public float amount; }

        [MenuItem("Planet Harvest/Modelle/Küstenmodelle: Maße aus Manifesten übernehmen")]
        public static void UpdateSpecsMenu() => Debug.Log(UpdateSpecs());

        /// <summary>
        /// Writes the measures of all manifests into the tables of <see cref="StructureSpecs"/> and <see cref="SeabedSpecs"/>
        /// (rows of models without a manifest stay as they are). Scripts are recompiled when something changed; the world has
        /// to be baked again only when a row of <see cref="StructureSpecs"/> did.
        /// </summary>
        public static string UpdateSpecs() =>
            UpdateTable(SpecsPath, StructureSpecs.All) + "\n" + UpdateTable(SeabedSpecsPath, SeabedSpecs.All);

        private static string UpdateTable(string path, IReadOnlyList<StructureSpec> specs)
        {
            string file = Path.GetFileNameWithoutExtension(path), full = Path.GetFullPath(path), source = File.ReadAllText(full);
            int start = source.IndexOf(TableStart, StringComparison.Ordinal), end = source.IndexOf(TableEnd, StringComparison.Ordinal);
            if (start < 0 || end < start) return file + ": Markierungen fehlen";
            string newLine = source.Contains("\r\n") ? "\r\n" : "\n";
            var table = new StringBuilder(TableStart).Append(newLine);
            var missing = new List<string>();
            int changed = 0;
            foreach (var spec in specs)
            {
                bool found = TryRead(spec.Model, out var measured);
                if (!found) missing.Add(spec.Model);
                string row = Row(found ? measured : spec);
                if (row != Row(spec)) changed++;
                table.Append("            ").Append(row).Append(newLine);
            }
            table.Append("            ");
            string updated = source.Substring(0, start) + table + source.Substring(end);
            if (updated != source)
            {
                File.WriteAllText(full, updated, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(path);
            }
            return $"{file}: {changed} von {specs.Count} Zeilen geändert" +
                   (missing.Count > 0 ? ", ohne Manifest: " + string.Join(", ", missing) : "");
        }

        /// <summary>Differences between the manifests and the two tables (empty = the table is up to date).</summary>
        public static List<string> CompareManifests()
        {
            var notes = new List<string>();
            foreach (var spec in StructureSpecs.All)
                if (!TryRead(spec.Model, out var measured)) notes.Add("Manifest fehlt: " + spec.Model);
                else if (Row(measured) != Row(spec)) notes.Add($"{spec.Model}: Maße weichen vom Manifest ab, bitte übernehmen und neu backen");
            foreach (var spec in SeabedSpecs.All)
                if (!TryRead(spec.Model, out var measured)) notes.Add("Manifest fehlt: " + spec.Model);
                else if (Row(measured) != Row(spec)) notes.Add($"{spec.Model}: Maße weichen vom Manifest ab, bitte übernehmen (ohne Backen)");
            return notes;
        }

        private static bool TryRead(string model, out StructureSpec spec)
        {
            spec = default;
            string path = Path.GetFullPath($"{ManifestFolder}/{model}.json");
            if (!File.Exists(path)) return false;
            string text = File.ReadAllText(path);
            var manifest = JsonUtility.FromJson<Manifest>(text);
            if (manifest?.half == null || manifest.half.Length != 2 || manifest.model != model) return false;
            if (!Enum.TryParse(manifest.reveal?.kind ?? "", true, out RevealKind kind)) kind = RevealKind.None;
            spec = new StructureSpec(model, manifest.half[0], manifest.half[1], manifest.height, manifest.foundation, manifest.bury,
                manifest.site, kind, kind == RevealKind.None ? 0 : manifest.reveal.amount, Rooms(text));
            return true;
        }

        /// <summary>The rooms of a manifest; JsonUtility does not read lists of lists.</summary>
        private static Bounds[] Rooms(string text)
        {
            int at = text.IndexOf("\"interior\"", StringComparison.Ordinal);
            int open = at < 0 ? -1 : text.IndexOf('[', at);
            if (open < 0) return Array.Empty<Bounds>();
            int depth = 0, close = open;
            for (; close < text.Length; close++)
            {
                if (text[close] == '[') depth++;
                else if (text[close] == ']' && --depth == 0) break;
            }
            var numbers = Regex.Matches(text.Substring(open, close - open), @"-?\d+(\.\d+)?([eE][-+]?\d+)?").Cast<Match>()
                .Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
            var rooms = new Bounds[numbers.Length / 6];
            for (int i = 0; i < rooms.Length; i++)
                rooms[i] = new Bounds(new Vector3(numbers[i * 6], numbers[i * 6 + 1], numbers[i * 6 + 2]),
                    new Vector3(numbers[i * 6 + 3], numbers[i * 6 + 4], numbers[i * 6 + 5]));
            return rooms;
        }

        private static string Row(in StructureSpec spec)
        {
            var row = new StringBuilder($"new StructureSpec(\"{spec.Model}\", {F(spec.HalfX)}, {F(spec.HalfZ)}, {F(spec.Height)}, {F(spec.Foundation)}, {F(spec.Bury)}, " +
                $"{(spec.IsSite ? "true" : "false")}, RevealKind.{spec.Reveal}, {F(spec.RevealAmount)}");
            foreach (var room in spec.Interior)
                row.Append($", Room({F(room.center.x)}, {F(room.center.y)}, {F(room.center.z)}, {F(room.size.x)}, {F(room.size.y)}, {F(room.size.z)})");
            return row.Append("),").ToString();
        }

        private static string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture) + "f";
    }
}
