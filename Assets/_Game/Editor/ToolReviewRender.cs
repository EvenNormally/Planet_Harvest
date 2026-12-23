using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Review renders of a tool prefab with the game's shader, from the three angles of its design references
    /// (Werkzeuge/bilder_neu: _1_vorne-schraeg, _2_seite, _3_hinten-oben). Camera Euler(pitch, yaw, 0), FOV 25°, the
    /// same framing as Tools/Blender/werkzeuge/werkzeug_kit.render_views. Renders in a temporary additive scene that is
    /// closed again; nothing in the project changes.
    /// </summary>
    public static class ToolReviewRender
    {
        public static readonly string[] Views = { "1_vorne-schraeg", "2_seite", "3_hinten-oben" };
        private static readonly float[] DefaultYaw = { 145, 90, 35 }, DefaultPitch = { 33, 2, 42 };

        /// <summary>Renders a tool from its manifest (prefab of the same name, the manifest's review views).</summary>
        public static string[] RenderTool(string manifestName, string outDir)
        {
            var tool = ToolModelImport.Find(manifestName) ?? throw new FileNotFoundException(manifestName);
            string prefab = AssetDatabase.FindAssets(manifestName + " t:Prefab", new[] { ModelImportTool.PrefabRoot })
                .Select(AssetDatabase.GUIDToAssetPath).First(p => Path.GetFileNameWithoutExtension(p) == manifestName);
            bool views = tool.view_tags.Length == 3 && tool.view_yaw.Length == 3 && tool.view_pitch.Length == 3;
            var rig = System.Enum.TryParse(tool.game_model, out Art.GameModel model) ? Player.ToolRigs.For(model) : null;
            return Render(prefab, outDir, manifestName, 0, views ? tool.view_tags : null, views ? tool.view_yaw : null,
                views ? tool.view_pitch : null, rig);
        }

        /// <summary>Writes &lt;outDir&gt;/&lt;name&gt;_&lt;view&gt;.png (1024×768) and returns the paths.</summary>
        public static string[] Render(string prefabPath, string outDir, string name, float time = 0,
            string[] tags = null, float[] yaw = null, float[] pitch = null, Player.ToolRigSpec rig = null)
        {
            var Views = tags ?? ToolReviewRender.Views;
            var Yaw = yaw ?? DefaultYaw;
            var Pitch = pitch ?? DefaultPitch;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!prefab) throw new FileNotFoundException(prefabPath);
            Directory.CreateDirectory(outDir);
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var paths = new string[Views.Length];
            // Apple GPUs stop at four samples; an unsupported count renders nothing at all.
            var wanted = new RenderTextureDescriptor(2048, 1536, RenderTextureFormat.ARGB32, 24) { msaaSamples = 8 };
            var rt = new RenderTexture(2048, 1536, 24, RenderTextureFormat.ARGB32)
                { antiAliasing = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(wanted)) };
            var small = new RenderTexture(1024, 768, 0);
            var big = new Texture2D(2048, 1536, TextureFormat.RGB24, false);
            var output = new Texture2D(1024, 768, TextureFormat.RGB24, false);
            try
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.40f, .42f, .48f);
                RenderSettings.ambientEquatorColor = new Color(.28f, .28f, .31f);
                RenderSettings.ambientGroundColor = new Color(.15f, .14f, .15f);
                RenderSettings.reflectionIntensity = .45f;
                var root = new GameObject("Review");
                SceneManager.MoveGameObjectToScene(root, scene);
                var tool = (GameObject)Object.Instantiate(prefab, root.transform);
                var animator = tool.GetComponentInChildren<Animator>();
                if (animator && animator.runtimeAnimatorController && time > 0)
                {
                    animator.Update(0);
                    animator.Update(time);
                }
                foreach (var a in tool.GetComponentsInChildren<Animator>()) a.enabled = false;
                // v3 tools: the pose the player sees while holding it (hidden effect parts stay hidden)
                if (rig != null) Player.ToolRigBinding.ApplyIdle(rig, tool.transform);
                Light("Key", root, 1.15f, new Color(1f, .97f, .92f), Quaternion.Euler(48, 160, 0), LightShadows.Soft);
                Light("Fill", root, .35f, new Color(.8f, .88f, 1f), Quaternion.Euler(30, -60, 0), LightShadows.None);
                var bounds = new Bounds(tool.transform.position, Vector3.zero);
                foreach (var r in tool.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.transform.SetParent(root.transform);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(.149f, .176f, .243f);
                cam.fieldOfView = 25;
                cam.nearClipPlane = .01f;
                cam.farClipPlane = 50;
                cam.scene = scene;
                cam.targetTexture = rt;
                float dist = bounds.extents.magnitude / Mathf.Tan(12.5f * Mathf.Deg2Rad) * .86f;
                for (int i = -1; i < Views.Length; i++)
                {
                    int v = Mathf.Max(0, i);
                    var rot = Quaternion.Euler(Pitch[v], Yaw[v], 0);
                    cam.transform.SetPositionAndRotation(bounds.center - rot * Vector3.forward * dist, rot);
                    cam.Render();
                    if (i < 0) continue; // the first render of a fresh scene comes out empty under URP
                    // Blit resolves the multisampled target; reading it back directly comes out black on Metal.
                    Graphics.Blit(rt, small);
                    RenderTexture.active = small;
                    output.ReadPixels(new Rect(0, 0, 1024, 768), 0, 0);
                    output.Apply();
                    RenderTexture.active = null;
                    paths[i] = Path.Combine(outDir, name + "_" + Views[i] + ".png");
                    File.WriteAllBytes(paths[i], output.EncodeToPNG());
                }
                cam.targetTexture = null;
            }
            finally
            {
                RenderTexture.active = null;
                rt.Release();
                small.Release();
                Object.DestroyImmediate(big);
                Object.DestroyImmediate(output);
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            return paths;
        }

        private static void Light(string name, GameObject root, float intensity, Color color, Quaternion rotation, LightShadows shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(root.transform);
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = color;
            light.transform.rotation = rotation;
            light.shadows = shadows;
        }
    }
}
