using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the orbital cannon (Tools/Blender/kanone, k_build.py; the same conventions as the space elevator v4 it
    /// replaced): uniform scale
    /// <see cref="SpaceElevatorModel.Scale"/>, Blender custom properties (ph_*) as <see cref="ModelPart"/>, collider
    /// proxies (COL_*) as Box/convex Mesh colliders without renderer, the keep-out volume as bounds only. The meshes that
    /// draw all unmoved parts together (<see cref="CannonMerge"/>) become part of the imported file.
    /// </summary>
    public sealed class SpaceElevatorImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!SpaceElevatorModel.IsElevatorAsset(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = SpaceElevatorModel.ScaleFor(assetPath);
            importer.useFileScale = true;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.isReadable = true;
        }

        private void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] names, object[] values)
        {
            if (!SpaceElevatorModel.IsElevatorAsset(assetPath)) return;
            var part = go.GetComponent<ModelPart>() ?? go.AddComponent<ModelPart>();
            float scale = SpaceElevatorModel.ScaleFor(assetPath);
            for (int i = 0; i < names.Length; i++) part.Set(names[i], values[i], scale);
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!SpaceElevatorModel.IsElevatorAsset(assetPath)) return;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root.transform) continue;
                var filter = child.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                var part = child.GetComponent<ModelPart>() ?? child.gameObject.AddComponent<ModelPart>();
                if (mesh) part.SetBounds(mesh.bounds);
                if (!child.name.StartsWith("COL_")) continue;
                // Collider proxies: never rendered. Boxes (12 triangles) become BoxColliders, cylinders convex mesh colliders.
                if (!part.Keepout && mesh)
                {
                    if (IsAxisBox(mesh))
                    {
                        var box = child.gameObject.AddComponent<BoxCollider>();
                        box.center = mesh.bounds.center;
                        box.size = mesh.bounds.size;
                    }
                    else
                    {
                        var hull = child.gameObject.AddComponent<MeshCollider>();
                        hull.sharedMesh = mesh;
                        hull.convex = true;
                    }
                }
                var renderer = child.GetComponent<MeshRenderer>();
                if (renderer) Object.DestroyImmediate(renderer);
                if (filter) Object.DestroyImmediate(filter);
            }
            if (!CannonMerge.Applies(assetPath)) return;
            foreach (var group in CannonMerge.Groups(root.GetComponentsInChildren<MeshRenderer>(true), root.transform))
            {
                var merged = CannonMerge.Build(group);
                context.AddObjectToAsset(merged.name, merged);
            }
        }

        /// <summary>True when every vertex sits on a corner of the mesh bounds (an axis-aligned box, not a sloped ramp).</summary>
        private static bool IsAxisBox(Mesh mesh)
        {
            if (mesh.triangles.Length / 3 > 12) return false;
            var bounds = mesh.bounds;
            const float e = .002f;
            foreach (var v in mesh.vertices)
            {
                bool x = Mathf.Abs(v.x - bounds.min.x) < e || Mathf.Abs(v.x - bounds.max.x) < e;
                bool y = Mathf.Abs(v.y - bounds.min.y) < e || Mathf.Abs(v.y - bounds.max.y) < e;
                bool z = Mathf.Abs(v.z - bounds.min.z) < e || Mathf.Abs(v.z - bounds.max.z) < e;
                if (!(x && y && z)) return false;
            }
            return true;
        }

        public const string PrefabPath = ModelImportTool.PrefabRoot + "/Base/" + SpaceElevatorModel.AssetName + ".prefab";
        private const string ModelFolder = ModelImportTool.ModelRoot + "/Base/";

        /// <summary>FBX of one level of detail (0 = full detail).</summary>
        public static string LevelPath(int level) =>
            ModelFolder + SpaceElevatorModel.AssetName + (level > 0 ? "_LOD" + level : "") + ".fbx";

        /// <summary>
        /// Builds the gameplay prefab: LOD0 with colliders, LOD1/LOD2 parts parented under their LOD0 part (so code-driven
        /// motion moves every LOD), parts that follow a moving part (ph_follows) parented to it, one LODGroup, and every
        /// material slot on the shared finish (glow slots SE_Glow_* / PH_glow_* on the emissive glow material, see-through
        /// field slots SE_Field_* on <see cref="VeilPath"/>, without shadows). Parts nobody moves, hides or colours are drawn
        /// by merged meshes (<see cref="CannonMerge"/>); their transforms and colliders stay.
        /// </summary>
        [MenuItem("Planet Harvest/Modelle/Orbitalkanone Prefab bauen")]
        public static void BuildPrefab()
        {
            var finish = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.FinishPath);
            var glow = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.GlowPath);
            var veil = FieldVeil();
            var lod0 = AssetDatabase.LoadAssetAtPath<GameObject>(LevelPath(0));
            if (!lod0 || !finish || !glow) throw new FileNotFoundException("Modell der Orbitalkanone oder Materialien fehlen.");
            for (int level = 0; level <= 2; level++) CannonMerge.EnsureImported(LevelPath(level));
            lod0 = AssetDatabase.LoadAssetAtPath<GameObject>(LevelPath(0));
            var root = new GameObject(SpaceElevatorModel.AssetName);
            try
            {
                var main = ((GameObject)PrefabUtility.InstantiatePrefab(lod0, root.transform)).transform;
                PrefabUtility.UnpackPrefabInstance(main.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var parts = new Dictionary<string, Transform>();
                foreach (Transform part in main) parts[part.name] = part;
                var levels = new List<Renderer>[3];
                levels[0] = main.GetComponentsInChildren<Renderer>(true).ToList();
                for (int level = 1; level <= 2; level++)
                {
                    levels[level] = new List<Renderer>();
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(LevelPath(level));
                    if (!asset) continue;
                    var instance = ((GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform)).transform;
                    PrefabUtility.UnpackPrefabInstance(instance.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    foreach (var child in instance.Cast<Transform>().ToList())
                    {
                        string baseName = child.name.Replace($"_LOD{level}", "");
                        if (parts.TryGetValue(baseName, out var owner)) child.SetParent(owner, true);
                        else child.SetParent(main, true);
                        var extra = child.GetComponent<ModelPart>();
                        if (extra) Object.DestroyImmediate(extra);
                        levels[level].AddRange(child.GetComponentsInChildren<Renderer>(true));
                    }
                    Object.DestroyImmediate(instance.gameObject);
                }
                // Collider proxies and details that ride on a moving part.
                foreach (var part in parts.Values.ToList())
                {
                    var info = part.GetComponent<ModelPart>();
                    string follows = info ? info.Follows : null;
                    if (string.IsNullOrEmpty(follows) && part.name.StartsWith("COL_Bridge_Rail_")) follows = "SE_Bridge_Straight";
                    if (!string.IsNullOrEmpty(follows) && parts.TryGetValue(follows, out var leader) && leader != part)
                        part.SetParent(leader, true);
                }
                // Read from the imported slot names, so before the slots are replaced below.
                var merged = levels.Select(level => CannonMerge.Groups(level, main)).ToArray();
                foreach (var level in levels)
                foreach (var renderer in level)
                {
                    var source = renderer.sharedMaterials;
                    var slots = new Material[Mathf.Max(1, source.Length)];
                    bool field = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string slotName = i < source.Length && source[i] ? source[i].name : null;
                        field |= IsField(slotName);
                        slots[i] = IsField(slotName) ? veil : IsGlow(slotName) ? glow : finish;
                    }
                    renderer.sharedMaterials = slots;
                    // Only the big structure casts shadows; small details, bridge rails and energy fields do not (QA budget).
                    var bounds = renderer.bounds;
                    // (The warning lamps of the shaft drive are six small lamps on a wide ring: their size is the ring's.)
                    bool lamps = renderer.name.StartsWith("SE_Shaft_Signal", System.StringComparison.Ordinal);
                    renderer.shadowCastingMode = bounds.size.magnitude > 4 && !field && !lamps ? UnityEngine.Rendering.ShadowCastingMode.On
                        : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                for (int level = 0; level < levels.Length; level++)
                    CannonMerge.Apply(merged[level], levels[level], main, level, finish, glow);
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(new[]
                {
                    new LOD(.22f, levels[0].ToArray()),
                    new LOD(.08f, levels[1].ToArray()),
                    new LOD(.015f, levels[2].ToArray())
                });
                group.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            var so = new SerializedObject(library);
            so.FindProperty("spaceElevator").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            var stages = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<LODGroup>().GetLODs();
            Debug.Log($"Orbitalkanone: Prefab {PrefabPath} gebaut und in der Modellbibliothek eingetragen. Renderer je Detailstufe: " +
                string.Join(", ", stages.Select(l => $"{l.renderers.Length} ({l.renderers.Count(CannonMerge.Casts)} mit Schatten)")));
        }

        /// <summary>See-through energy field material of the v5 model (teleporter light rings).</summary>
        public const string VeilPath = "Assets/_Game/Art/Materials/FieldVeil.mat";

        public static bool IsField(string materialName) => materialName != null && materialName.StartsWith("SE_Field");

        /// <summary>Loads the field material, creating it from the Field Veil shader on first use.</summary>
        private static Material FieldVeil()
        {
            var veil = AssetDatabase.LoadAssetAtPath<Material>(VeilPath);
            if (veil) return veil;
            var shader = Shader.Find("Planet Harvest/Field Veil");
            if (!shader) throw new FileNotFoundException("Shader Planet Harvest/Field Veil fehlt.");
            veil = new Material(shader) { name = "FieldVeil", enableInstancing = true };
            AssetDatabase.CreateAsset(veil, VeilPath);
            return veil;
        }

        public static bool IsGlow(string materialName) =>
            ModelImportTool.IsGlowName(materialName) || (materialName != null && materialName.StartsWith("SE_Glow"));
    }

    /// <summary>
    /// The parts of the orbital cannon that nobody moves, hides or colours, drawn together: one renderer costs the main
    /// thread the same whether it shows 60 or 60,000 triangles, and the cannon had 222 of them in every level of detail.
    /// <list type="bullet">
    /// <item>The fixed deck (platform, breech, plots, pedestals, teleporter, console ...) becomes <see cref="StaticName"/>, the
    /// fixed parts too small to cast a shadow <see cref="SmallName"/>.</item>
    /// <item>A part that always moves and hides together with its parent joins that parent's renderer (rail piece and barrel
    /// segment, sign and port).</item>
    /// </list>
    /// Everything Logistics/SpaceElevatorRig, LoaderArm, StageCapsule, BeamNetwork and Station/TeleportPad touch keeps its own
    /// renderer; <see cref="Target"/> names the merged parts one by one, so a new part of the model stays on its own until
    /// somebody has checked it. The meshes are built while the FBX is imported and live in it (about 45 MB as text assets
    /// otherwise). Each level casts its own shadow: the coarse levels stand up to 0.4 m proud of the full model and would
    /// draw false shadows on the deck.
    /// </summary>
    public static class CannonMerge
    {
        public const string StaticName = "Statisch", SmallName = "Statisch_Klein";
        /// <summary>Name prefix of the merged meshes in the FBX (the parts' own meshes carry the part names).</summary>
        public const string MeshPrefix = "Vereint_";
        /// <summary>
        /// Kept in the .meta of the FBX files, so a changed merge reimports them on every machine. Raise the number when
        /// <see cref="Target"/> or <see cref="Build"/> change.
        /// </summary>
        public const string ImportTag = "ph-merge-2";

        /// <summary>Fixed parts of the deck by name; pedestals (SE_Bay_XX) and plots (SE_Slot_XX) come on top.</summary>
        private static readonly HashSet<string> Deck = new HashSet<string>
        {
            "SE_Platform", "SE_Platform_Railing", "SE_Shaft_Drive", "SE_Details", "SE_ResourceDock", "SE_Buyer", "SE_FireConsole",
            "SE_Teleporter", "SE_Teleporter_Balcony", "SE_Tower_Base", "SE_Rail_Base", "SE_Ring_Rail", "SE_WaterRiser",
            "SE_Bridge_Connector", "SE_BridgeB_Connector"
        };

        /// <summary>
        /// What draws a part: <see cref="StaticName"/>, <see cref="SmallName"/>, the name of the part whose renderer it joins, or
        /// null for a part that keeps its own renderer. <paramref name="part"/> is the name without the level suffix.
        /// </summary>
        public static string Target(string part)
        {
            if (Deck.Contains(part) || Numbered(part, "SE_Bay_") || Numbered(part, "SE_Slot_")) return StaticName;
            if (part == "SE_Slot_Intake") return SmallName;
            if (Numbered(part, "SE_Rail_")) return "SE_Tower_Segment_" + part.Substring("SE_Rail_".Length);
            if (part == "SE_Rail_Crown") return "SE_Tower_Crown";
            if (part == "SE_Cabin_Pinion" || Numbered(part, "SE_Cabin_RingPinion_")) return "SE_Cabin";
            if (part == SpaceElevatorRig.WaterPortName + "_Sign" || (part.StartsWith("SE_Port_", StringComparison.Ordinal) &&
                part.EndsWith("_Sign", StringComparison.Ordinal))) return part.Substring(0, part.Length - "_Sign".Length);
            return null;
        }

        private static bool Numbered(string name, string prefix) =>
            name.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(name.Substring(prefix.Length), out _);

        /// <summary>Part name without the suffix of its level of detail.</summary>
        public static string BaseName(string name)
        {
            int at = name.IndexOf("_LOD", StringComparison.Ordinal);
            return at < 0 ? name : name.Substring(0, at);
        }

        public static bool Casts(Renderer renderer) => renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off;

        /// <summary>Parts of one level that become one mesh, in the space of <see cref="Space"/>.</summary>
        public sealed class Group
        {
            public string Name;
            public Transform Space;
            /// <summary>The renderer that shows the mesh; null for the two fixed groups, which get an object of their own.</summary>
            public MeshRenderer Host;
            public readonly List<MeshRenderer> Parts = new List<MeshRenderer>();
            /// <summary>Submeshes of the mesh: colour slots first, then glow slots; each only when a part has it.</summary>
            public bool Finish, Glow;
            public string MeshName => MeshPrefix + Name;
        }

        /// <summary>True for the FBX files of the current cannon (not the first elevator model).</summary>
        public static bool Applies(string path) => path.Replace('\\', '/').Contains("/" + SpaceElevatorModel.AssetName);

        /// <summary>
        /// The merge groups of one level, read from part names and imported material names. Parts with a see-through slot
        /// stay out (they are sorted and cast no shadow).
        /// </summary>
        public static List<Group> Groups(IEnumerable<Renderer> level, Transform root)
        {
            var parts = new Dictionary<string, MeshRenderer>();
            foreach (var renderer in level)
                if (renderer is MeshRenderer mesh && Slots(mesh).All(kind => kind != SlotKind.Field)) parts[BaseName(mesh.name)] = mesh;
            var groups = new Dictionary<string, Group>();
            foreach (string name in parts.Keys.OrderBy(n => n, StringComparer.Ordinal))
            {
                string target = Target(name);
                if (target == null) continue;
                bool own = target == StaticName || target == SmallName;
                if (!own && !parts.ContainsKey(target)) continue;
                if (!groups.TryGetValue(target, out var group))
                {
                    groups[target] = group = new Group { Name = target, Host = own ? null : parts[target] };
                    group.Space = own ? root : group.Host.transform;
                    if (!own) group.Parts.Add(group.Host);
                }
                group.Parts.Add(parts[name]);
            }
            foreach (var group in groups.Values)
            foreach (var part in group.Parts)
            foreach (var kind in Slots(part))
            {
                group.Finish |= kind == SlotKind.Finish;
                group.Glow |= kind == SlotKind.Glow;
            }
            return groups.Values.ToList();
        }

        private enum SlotKind { Finish, Glow, Field }

        /// <summary>Kind of every drawn submesh of a part, by the material names of the export.</summary>
        private static List<SlotKind> Slots(MeshRenderer renderer)
        {
            var kinds = new List<SlotKind>();
            var filter = renderer.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh) return kinds;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
            {
                string name = i < materials.Length && materials[i] ? materials[i].name : null;
                kinds.Add(SpaceElevatorImport.IsField(name) ? SlotKind.Field : SpaceElevatorImport.IsGlow(name) ? SlotKind.Glow : SlotKind.Finish);
            }
            return kinds;
        }

        /// <summary>
        /// The mesh of a group: positions, normals, vertex colours and the surface channel uv1 (class, edge), which is all the
        /// finish shaders read (Art/Shaders/FieldFinish.hlsl).
        /// </summary>
        public static Mesh Build(Group group)
        {
            List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>(), read = new List<Vector3>();
            var colours = new List<Color32>();
            var surface = new List<Vector2>();
            List<int> finish = new List<int>(), glow = new List<int>(), corners = new List<int>();
            var partColours = new List<Color32>();
            var partSurface = new List<Vector2>();
            foreach (var part in group.Parts)
            {
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                var matrix = group.Space.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var normalMatrix = matrix.inverse.transpose;
                bool mirrored = matrix.determinant < 0;
                int first = positions.Count, count = mesh.vertexCount;
                mesh.GetVertices(read);
                foreach (var p in read) positions.Add(matrix.MultiplyPoint3x4(p));
                mesh.GetNormals(read);
                mesh.GetColors(partColours);
                mesh.GetUVs(1, partSurface);
                if (read.Count != count || partColours.Count != count || partSurface.Count != count)
                    throw new InvalidDataException($"{part.name}: Normalen, Vertexfarben oder Oberflächenkanal (uv1) fehlen.");
                foreach (var n in read) normals.Add(normalMatrix.MultiplyVector(n).normalized);
                colours.AddRange(partColours);
                surface.AddRange(partSurface);
                var kinds = Slots(part);
                for (int s = 0; s < kinds.Count; s++)
                {
                    mesh.GetTriangles(corners, s);
                    var into = kinds[s] == SlotKind.Glow ? glow : finish;
                    for (int i = 0; i < corners.Count; i += 3)
                    {
                        into.Add(first + corners[i]);
                        into.Add(first + corners[mirrored ? i + 2 : i + 1]);
                        into.Add(first + corners[mirrored ? i + 1 : i + 2]);
                    }
                }
            }
            var merged = new Mesh { name = group.MeshName };
            if (positions.Count > ushort.MaxValue) merged.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            merged.SetVertices(positions);
            merged.SetNormals(normals);
            merged.SetColors(colours);
            merged.SetUVs(1, surface);
            merged.subMeshCount = (group.Finish ? 1 : 0) + (group.Glow ? 1 : 0);
            int slot = 0;
            if (group.Finish) merged.SetTriangles(finish, slot++);
            if (group.Glow) merged.SetTriangles(glow, slot);
            merged.RecalculateBounds();
            return merged;
        }

        /// <summary>Reimports an FBX once when its merged meshes come from an older rule or do not exist yet.</summary>
        public static void EnsureImported(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer || importer.userData == ImportTag) return;
            importer.userData = ImportTag;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Puts the merged meshes of one level into the prefab under construction: fixed groups on objects of their own below
        /// <paramref name="main"/>, the others on their host. The merged parts lose filter and renderer and leave
        /// <paramref name="level"/>.
        /// </summary>
        public static void Apply(List<Group> groups, List<Renderer> level, Transform main, int index, Material finish, Material glow)
        {
            var meshes = new Dictionary<string, Mesh>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(SpaceElevatorImport.LevelPath(index)))
                if (asset is Mesh mesh && mesh.name.StartsWith(MeshPrefix, StringComparison.Ordinal)) meshes[mesh.name] = mesh;
            foreach (var group in groups)
            {
                var materials = new List<Material>();
                if (group.Finish) materials.Add(finish);
                if (group.Glow) materials.Add(glow);
                if (!meshes.TryGetValue(group.MeshName, out var merged) || merged.subMeshCount != materials.Count)
                    throw new InvalidDataException($"{SpaceElevatorImport.LevelPath(index)}: vereintes Mesh {group.MeshName} fehlt oder passt nicht, bitte die Datei neu importieren.");
                bool casts = group.Parts.Any(Casts);
                var host = group.Host;
                if (!host)
                {
                    // No SE_ prefix: SpaceElevatorRig collects its parts by it.
                    var fixedParts = new GameObject(index > 0 ? $"{group.Name}_LOD{index}" : group.Name);
                    fixedParts.transform.SetParent(main, false);
                    fixedParts.AddComponent<MeshFilter>();
                    host = fixedParts.AddComponent<MeshRenderer>();
                    level.Add(host);
                }
                foreach (var part in group.Parts)
                {
                    if (part == host) continue;
                    level.Remove(part);
                    var filter = part.GetComponent<MeshFilter>();
                    Object.DestroyImmediate(part);
                    Object.DestroyImmediate(filter);
                }
                host.GetComponent<MeshFilter>().sharedMesh = merged;
                host.sharedMaterials = materials.ToArray();
                host.shadowCastingMode = casts ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
