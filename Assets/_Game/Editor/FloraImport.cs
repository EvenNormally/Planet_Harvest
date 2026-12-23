using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PlanetHarvest.Art;
using PlanetHarvest.Planets.Flora;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the plant species (Tools/Blender/pflanzen exports <c>&lt;Species&gt;.fbx</c> to Art/Models/Flora and writes a
    /// manifest with its measures): sets the import options, collects the meshes <c>&lt;Species&gt;_V1__L0</c> …
    /// <c>_V6__L2</c> by name (six variants at every level) and fills ScriptableObjects/FloraCatalog.asset, which it hands
    /// to the ModelLibrary. Works with any number of species; missing ones simply do not grow. Yield and toughness tuned in
    /// the catalog survive a new import, measures always come from the kit.
    /// </summary>
    public static class FloraImport
    {
        public const string ModelFolder = ModelImportTool.ModelRoot + "/Flora";
        public const string ManifestFolder = "Tools/Blender/pflanzen/manifest";
        public const string CatalogPath = "Assets/_Game/ScriptableObjects/FloraCatalog.asset";
        public const string MaterialPath = "Assets/_Game/Art/Materials/Flora.mat";
        public const string ShaderName = "Planet Harvest/Flora";
        /// <summary>Material class + 1 of foliage in UV1.x (see Art/Shaders/Flora.hlsl).</summary>
        private const float FoliageClass = 9;

        [MenuItem("Planet Harvest/Modelle/Flora importieren")]
        public static void ImportMenu() => Debug.Log(Import());

        /// <summary>Imports every species that has a model; returns a report. No dialogs.</summary>
        public static string Import()
        {
            if (!AssetDatabase.IsValidFolder(ModelFolder)) AssetDatabase.CreateFolder(ModelImportTool.ModelRoot, "Flora");
            AssetDatabase.Refresh();
            var notes = new List<string>();
            var material = SharedMaterial(notes);
            var catalog = AssetDatabase.LoadAssetAtPath<FloraCatalog>(CatalogPath);
            if (!catalog)
            {
                catalog = ScriptableObject.CreateInstance<FloraCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            var entries = new List<FloraCatalog.Entry>();
            int species = 0, triangles = 0;
            foreach (var defaults in FloraTraits.Defaults())
            {
                string name = defaults.Species.ToString(), path = $"{ModelFolder}/{name}.fbx";
                var before = catalog.Find(defaults.Species);
                var entry = new FloraCatalog.Entry { Traits = before != null ? Tuned(defaults, before.Traits) : defaults };
                entry.Traits.Available = false;
                entries.Add(entry);
                if (!File.Exists(Path.GetFullPath(path))) { notes.Add("fehlt: " + path); continue; }
                Configure(path);
                Collect(path, name, entry, notes);
                if (!entry.MeshOf(0, 0)) { notes.Add(name + ": keine Meshes " + name + "_V1__L0 …"); continue; }
                Measure(name, entry, notes);
                entry.Leaf = LeafColour(entry.Near[0]);
                entry.Traits.Available = true;
                species++;
                foreach (var set in new[] { entry.Near, entry.Middle, entry.Far })
                    foreach (var mesh in set) if (mesh) triangles += (int)(mesh.GetIndexCount(0) / 3);
            }
            catalog.Assign(material, entries.ToArray());
            EditorUtility.SetDirty(catalog);
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            if (library)
            {
                var so = new SerializedObject(library);
                so.FindProperty("flora").objectReferenceValue = catalog;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(library);
            }
            else notes.Add("ModelLibrary fehlt: " + ModelImportTool.LibraryPath);
            AssetDatabase.SaveAssets();
            return $"Flora: {species} von {FloraField.SpeciesCount} Arten, {triangles} Dreiecke in allen Meshes" +
                   (notes.Count > 0 ? "\n" + string.Join("\n", notes) : "");
        }

        /// <summary>Kit measures start from the defaults; what is balanced by hand in the catalog stays.</summary>
        private static FloraTraits Tuned(FloraTraits defaults, FloraTraits before)
        {
            if (before.MaxYield > 0) { defaults.MinYield = before.MinYield; defaults.MaxYield = before.MaxYield; }
            if (before.MaxToughness > 0) { defaults.MinToughness = before.MinToughness; defaults.MaxToughness = before.MaxToughness; }
            if (before.MaxScale > 0) { defaults.MinScale = before.MinScale; defaults.MaxScale = before.MaxScale; }
            return defaults;
        }

        private static Material SharedMaterial(List<string> notes)
        {
            var shader = Shader.Find(ShaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!shader)
            {
                notes.Add("Shader fehlt oder kompiliert nicht: " + ShaderName);
                return material;
            }
            if (!material)
            {
                material = new Material(shader) { name = "Flora" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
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
            Set(importer.importTangents, ModelImporterTangents.None, v => importer.importTangents = v);
            // UV1 carries material class and bend weight, never lightmap coordinates.
            Set(importer.generateSecondaryUV, false, v => importer.generateSecondaryUV = v);
            Set(importer.materialImportMode, ModelImporterMaterialImportMode.None, v => importer.materialImportMode = v);
            Set(importer.isReadable, true, v => importer.isReadable = v);
            Set(importer.importAnimation, false, v => importer.importAnimation = v);
            Set(importer.animationType, ModelImporterAnimationType.None, v => importer.animationType = v);
            if (changed) importer.SaveAndReimport();
        }

        private static void Collect(string path, string name, FloraCatalog.Entry entry, List<string> notes)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model) return;
            var found = new Dictionary<string, Mesh>();
            bool turned = false;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                found[filter.gameObject.name] = filter.sharedMesh;
                found[filter.sharedMesh.name] = filter.sharedMesh;
                var pose = filter.transform.localToWorldMatrix;
                // Instances are drawn with the bare mesh, so nothing may hide in the nodes of the file.
                for (int i = 0; i < 16; i++) turned |= Mathf.Abs(pose[i] - Matrix4x4.identity[i]) > .001f;
            }
            if (turned) notes.Add(name + ": Knoten im FBX sind verschoben, gedreht oder skaliert; die Pflanze steht falsch (Export prüfen)");
            var near = new List<Mesh>();
            var middle = new List<Mesh>();
            // The far shapes keep their place by variant: a missing one stays empty and FloraCatalog.Entry.MeshOf falls back to
            // the middle mesh of the same variant, instead of every later variant getting the shape of another one.
            var far = new List<Mesh>();
            int farFound = 0;
            for (int v = 1; v <= FloraField.Variants; v++)
            {
                if (found.TryGetValue($"{name}_V{v}__L0", out var full)) near.Add(full);
                if (found.TryGetValue($"{name}_V{v}__L1", out var half)) middle.Add(half);
                found.TryGetValue($"{name}_V{v}__L2", out var low);
                far.Add(low);
                if (low) farFound++;
            }
            // Files from before the kit built all far shapes: A stands for the odd variants, B for the even ones.
            if (farFound == 0)
            {
                far.Clear();
                foreach (string shape in new[] { "A", "B" })
                    if (found.TryGetValue($"{name}_{shape}__L2", out var mesh)) { far.Add(mesh); farFound++; }
            }
            if (near.Count != FloraField.Variants || middle.Count != FloraField.Variants || farFound != FloraField.Variants)
                notes.Add($"{name}: {near.Count}/{middle.Count}/{farFound} Meshes statt 6/6/6");
            entry.Near = near.ToArray();
            entry.Middle = middle.ToArray();
            entry.Far = far.ToArray();
        }

        /// <summary>Heights, radii and collision capsules from the manifest, where it is missing from the meshes.</summary>
        private static void Measure(string name, FloraCatalog.Entry entry, List<string> notes)
        {
            ref var traits = ref entry.Traits;
            traits.Heights = new float[FloraField.Variants];
            for (int v = 0; v < traits.Heights.Length; v++) traits.Heights[v] = entry.MeshOf(v, 0).bounds.max.y;
            var box = entry.Near[0].bounds;
            if (traits.Category == FloraCategory.Log)
            {
                traits.LiesAlongX = box.size.x > box.size.z;
                traits.LyingHalf = Mathf.Max(box.size.x, box.size.z) * .5f;
            }
            string path = Path.Combine(ManifestFolder, name + ".json");
            if (!File.Exists(path))
            {
                notes.Add(name + ": kein Manifest, Maße aus den Meshes");
                traits.CrownRadius = Mathf.Max(box.extents.x, box.extents.z);
                return;
            }
            string text = File.ReadAllText(path);
            traits.TrunkRadius = Number(text, "trunk_radius", traits.TrunkRadius);
            traits.CrownRadius = Number(text, "crown_radius", traits.CrownRadius);
            var blocks = Regex.Match(text, "\"blocks\"\\s*:\\s*(true|false)");
            if (blocks.Success) traits.Blocks = blocks.Groups[1].Value == "true";
            traits.Capsules = Capsules(text).ToArray();
            for (int v = 0; v < traits.Heights.Length; v++)
                if (traits.Heights[v] < .2f || traits.Heights[v] > 25)
                    notes.Add($"{name}: Variante {v + 1} ist {traits.Heights[v].ToString("F2", CultureInfo.InvariantCulture)} m hoch (Maßstab prüfen)");
        }

        private static float Number(string text, string key, float fallback)
        {
            var match = Regex.Match(text, "\"" + key + "\"\\s*:\\s*(-?[0-9.eE+-]+)");
            return match.Success && float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;
        }

        /// <summary>"colliders": per variant a list of [x, z, radius, height] in model space (JsonUtility cannot read nested lists).</summary>
        internal static List<FloraCapsule> Capsules(string text)
        {
            var capsules = new List<FloraCapsule>();
            var start = Regex.Match(text, "\"colliders\"\\s*:\\s*");
            if (!start.Success) return capsules;
            var numbers = new List<float>();
            var word = new StringBuilder();
            int depth = 0, variant = -1;
            for (int i = start.Index + start.Length; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '[')
                {
                    depth++;
                    if (depth == 2) variant++;
                    if (depth == 3) numbers.Clear();
                }
                else if (c == ',' || c == ']')
                {
                    if (word.Length > 0 && float.TryParse(word.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) numbers.Add(value);
                    word.Clear();
                    if (c == ',') continue;
                    if (depth == 3 && numbers.Count >= 4)
                        capsules.Add(new FloraCapsule { Variant = variant, X = numbers[0], Z = numbers[1], Radius = numbers[2], Height = numbers[3] });
                    if (--depth == 0) break;
                }
                else if (!char.IsWhiteSpace(c))
                {
                    if (depth == 0) break;
                    word.Append(c);
                }
            }
            return capsules;
        }

        /// <summary>Mean colour of the foliage (or of the upper half where there is none): the leaves that fly when it falls.</summary>
        private static Color LeafColour(Mesh mesh)
        {
            var colors = mesh.colors;
            var surface = mesh.uv2;
            var vertices = mesh.vertices;
            if (colors.Length != vertices.Length) return new Color(.45f, .72f, .30f);
            Color leaves = Color.clear, top = Color.clear;
            int leafCount = 0, topCount = 0;
            for (int i = 0; i < colors.Length; i++)
            {
                if (surface.Length == colors.Length && Mathf.Abs(surface[i].x - FoliageClass) < .5f) { leaves += colors[i]; leafCount++; }
                if (vertices[i].y > mesh.bounds.max.y * .5f) { top += colors[i]; topCount++; }
            }
            Color mean = leafCount > 0 ? leaves / leafCount : top / Mathf.Max(1, topCount);
            mean.a = 1;
            return mean;
        }
    }
}
