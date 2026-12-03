using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Renders the UI icons from the game's own Blender models (Art/Models: resource samples, hand tools, scanner,
    /// buildings) in one isolated preview scene with the same camera angle, key/fill light, the field finish shader,
    /// a dark cartoon outline and a soft drop shadow. Writes Art/Icons/*.png (sprites) and fills the IconLibrary
    /// asset, which the ModelLibrary references. Menu: Planet Harvest/Icons backen.
    /// </summary>
    public static class IconBaker
    {
        private const string Folder = "Assets/_Game/Art/Icons";
        private const string LibraryPath = "Assets/_Game/ScriptableObjects/IconLibrary.asset";
        private const string ModelLibraryPath = "Assets/_Game/ScriptableObjects/ModelLibrary.asset";
        private const int Size = 256;
        private static readonly Color32 Outline = new Color32(20, 18, 48, 255);

        private static readonly GameModel[] ToolModels =
            { GameModel.HandDrill, GameModel.LaserPick, GameModel.DrillGlove, GameModel.SuctionTrunk, GameModel.PlasmaDrill, GameModel.TwinRotorDrill };

        [MenuItem("Planet Harvest/Icons backen")]
        public static void BakeAll()
        {
            var models = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelLibraryPath);
            if (!models) throw new FileNotFoundException(ModelLibraryPath);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art", "Icons");
            var jobs = new List<(string name, GameObject prefab, float yaw)>();
            for (int i = 1; i < HarvestInventory.MaterialSlots; i++)
            {
                var material = (MaterialId)i;
                var prefab = models.Resource(material);
                if (prefab) jobs.Add(("Material_" + material, prefab, -30));
            }
            for (int i = 0; i < ToolModels.Length; i++) jobs.Add(("Tool_" + (MiningTool)i, models.Prefab(ToolModels[i]), 120));
            jobs.Add(("Scanner", models.Prefab(GameModel.ResidueScanner), 200));
            jobs.Add(("Hopper", models.Prefab(GameModel.BeamHopper), -30));
            jobs.Add(("Mast", models.Prefab(GameModel.TractorMast), -30));
            jobs.Add(("Robot", models.Prefab(GameModel.DrillRobot), -40));
            jobs.Add(("Pump", models.Prefab(GameModel.Pump), -30));

            var scene = EditorSceneManager.NewPreviewScene();
            var finish = new Material(Resources.Load<Shader>("FieldFinish")) { hideFlags = HideFlags.HideAndDontSave };
            var target = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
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
                foreach (var (name, prefab, yaw) in jobs)
                {
                    if (!prefab) { Debug.LogWarning($"IconBaker: Modell für {name} fehlt."); continue; }
                    var instance = Object.Instantiate(prefab);
                    instance.hideFlags = HideFlags.HideAndDontSave;
                    SceneManager.MoveGameObjectToScene(instance, scene);
                    foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                    {
                        var source = renderer.sharedMaterials;
                        var slots = new Material[Mathf.Max(1, source.Length)];
                        for (int i = 0; i < slots.Length; i++) slots[i] = i < source.Length && ModelLibrary.IsGlow(source[i]) ? ModelLibrary.Glow : finish;
                        renderer.sharedMaterials = slots;
                    }
                    // v3 tools show the pose the player sees while holding them (hidden effect parts stay hidden)
                    foreach (GameModel model in System.Enum.GetValues(typeof(GameModel)))
                        if (models.Prefab(model) == prefab && Player.ToolRigs.For(model) is { } rig)
                            Player.ToolRigBinding.ApplyIdle(rig, instance.transform);
                    instance.transform.rotation = Quaternion.Euler(0, yaw, 0);
                    Frame(camera, instance);
                    camera.Render();
                    string path = $"{Folder}/{name}.png";
                    File.WriteAllBytes(path, Finish(target).EncodeToPNG());
                    written[name] = path;
                    Object.DestroyImmediate(instance);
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
                Object.DestroyImmediate(finish);
            }
            AssetDatabase.Refresh();
            foreach (var path in written.Values) ImportAsSprite(path);
            Assign(models, written);
            Debug.Log($"IconBaker: {written.Count} Icons nach {Folder} gebacken.");
        }

        /// <summary>Three-quarter view from above that fits the renderer bounds with a margin.</summary>
        private static void Frame(Camera camera, GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>();
            var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(instance.transform.position, Vector3.one);
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float radius = Mathf.Max(.05f, bounds.extents.magnitude);
            float distance = radius / Mathf.Sin(camera.fieldOfView * .5f * Mathf.Deg2Rad) * .8f;
            camera.transform.position = bounds.center + Quaternion.Euler(24, 0, 0) * Vector3.back * distance;
            camera.transform.LookAt(bounds.center);
            camera.nearClipPlane = Mathf.Max(.01f, distance - radius * 2);
            camera.farClipPlane = distance + radius * 2;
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

        private static void Assign(ModelLibrary models, Dictionary<string, string> written)
        {
            Sprite Load(string name) => written.TryGetValue(name, out var path) ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : null;
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<IconLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            var materials = new Sprite[HarvestInventory.MaterialSlots];
            for (int i = 1; i < materials.Length; i++) materials[i] = Load("Material_" + (MaterialId)i);
            var tools = new Sprite[MiningTools.Count];
            for (int i = 0; i < tools.Length; i++) tools[i] = Load("Tool_" + (MiningTool)i);
            library.Assign(materials, tools, Load("Scanner"), Load("Hopper"), Load("Mast"), Load("Robot"), Load("Pump"));
            EditorUtility.SetDirty(library);
            var serialized = new SerializedObject(models);
            serialized.FindProperty("icons").objectReferenceValue = library;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
