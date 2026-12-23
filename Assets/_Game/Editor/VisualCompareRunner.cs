using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Reproducible comparison shots for the visual overhaul. Camera presets live in
    /// <c>Docs/Art/Vergleich/ansichten.json</c> (site frame or the developer pit frame, eye/target in metres, FOV).
    /// <see cref="Shoot"/> renders a preset in play mode to <c>Docs/Art/Vergleich/&lt;preset&gt;/&lt;stage&gt;.png</c>
    /// and rebuilds the strip "reference | vorher | nachher" plus colour metrics for every stage present.
    /// </summary>
    public static class VisualCompareRunner
    {
        public const string Folder = "Docs/Art/Vergleich";
        public const int Width = 1920, Height = 1080;

        [Serializable]
        public class Preset
        {
            public string name;
            public string title;
            public string reference;
            /// <summary>"site" (baked site frame) or "pit" (developer pit, see <see cref="ShowcaseScenario"/>).</summary>
            public string frame = "site";
            public string site;
            public Vector3 eye;
            public Vector3 target;
            public float fov = 60;
            /// <summary>&gt; 0: the eye stands this high above the terrain under it (a real player eye is 1.9 m).</summary>
            public float eyeHeight;
        }

        [Serializable]
        private class PresetFile { public List<Preset> presets = new List<Preset>(); }

        public static List<Preset> Load()
        {
            string path = Path.Combine(Folder, "ansichten.json");
            return File.Exists(path) ? JsonUtility.FromJson<PresetFile>(File.ReadAllText(path)).presets : new List<Preset>();
        }

        public static Preset Find(string name) => Load().Find(p => p.name == name);

        private static int preparedPit;

        /// <summary>Renders one preset; stage is "vorher" or "nachher" (or any label). Play mode only.</summary>
        public static string Shoot(string presetName, string stage)
        {
            if (!Application.isPlaying) return "nur im Play Mode";
            var preset = Find(presetName);
            if (preset == null) return "Preset fehlt: " + presetName;
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            if (!mining) return "kein Spiel";
            var planet = mining.Planet;
            Vector3 origin;
            Quaternion frame;
            if (preset.frame == "pit")
            {
                if (preparedPit != mining.GetInstanceID())
                {
                    Debug.Log("[Vergleich] " + ShowcaseScenario.Prepare(mining));
                    preparedPit = mining.GetInstanceID();
                }
                if (!ShowcaseScenario.TryPitFrame(mining, out origin, out frame)) return "kein Grubenort";
            }
            else
            {
                if (!planet.Earth.Baked.TryGetSite(preset.site, out var s)) return "Ort fehlt: " + preset.site;
                origin = s.Position;
                frame = s.Rotation;
            }
            Vector3 eyeLocal = origin + frame * preset.eye;
            if (preset.eyeHeight > 0)
            {
                Vector3 n = eyeLocal.normalized;
                eyeLocal = n * (planet.Earth.SurfaceRadius(n) + preset.eyeHeight);
            }
            Vector3 eye = planet.transform.TransformPoint(eyeLocal);
            Vector3 target = planet.transform.TransformPoint(origin + frame * preset.target);
            Vector3 up = (eye - planet.transform.position).normalized;
            // The player stands just behind the camera so towns, decoration and the near range activate as in play.
            Vector3 feet = eye - up * 1.75f;
            Vector3 look = Vector3.ProjectOnPlane(target - eye, up);
            mining.Place(Station.CrewLocation.Planet, feet, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : Vector3.Cross(up, Vector3.right), up));
            var landscape = UnityEngine.Object.FindFirstObjectByType<EarthLandscape>();
            if (landscape)
            {
                if (landscape.Settlements) landscape.Settlements.Refresh();
                if (landscape.Decoration) landscape.Decoration.RefreshNow();
            }
            planet.EnsureLoadedAround(eye, 104);
            planet.FlushAllNow();
            if (landscape) landscape.RefreshView(eye);
            // Under water the picture depends on where the lens is: evaluate it for this eye (the next frame resets it).
            var diving = Camera.main ? Camera.main.GetComponent<PlanetHarvest.Art.UnderwaterView>() : null;
            if (diving) diving.Show(eye, true);
            // Instanced layers are queued per frame; queue them again for this off-frame render.
            if (landscape && landscape.Grass) landscape.Grass.DrawFor(eye);
            if (landscape && landscape.Flora && landscape.Flora.Renderer) landscape.Flora.Renderer.DrawFor(eye);
            string dir = Path.Combine(Folder, preset.name);
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, stage + ".png");
            Render(eye, target, up, preset.fov, file);
            Compose(preset);
            return file;
        }

        private static void Render(Vector3 eye, Vector3 target, Vector3 up, float fov, string file)
        {
            var main = Camera.main;
            var go = new GameObject("Vergleichskamera");
            var camera = go.AddComponent<Camera>();
            if (main) camera.CopyFrom(main);
            camera.fieldOfView = fov;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 2500;
            go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, up));
            var data = camera.GetUniversalAdditionalCameraData();
            if (main && main.TryGetComponent(out UniversalAdditionalCameraData source))
            {
                data.renderPostProcessing = source.renderPostProcessing;
                data.antialiasing = source.antialiasing;
                data.renderShadows = source.renderShadows;
                data.requiresDepthOption = source.requiresDepthOption;
                data.requiresColorOption = source.requiresColorOption;
            }
            var sky = main ? main.GetComponent<Skybox>() : null;
            if (sky) go.AddComponent<Skybox>().material = sky.material;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing) };
            camera.targetTexture = rt;
            // Shaders reading the camera position (sky up vector, local sun) see this view.
            ViewOverride?.Invoke(camera);
            // The first-person tool hangs at the player's eye camera: hidden, the comparison camera has its own pose.
            var hidden = new List<Renderer>();
            if (main)
                foreach (var r in main.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hidden.Add(r); }
            camera.Render();
            foreach (var r in hidden) if (r) r.enabled = true;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            camera.targetTexture = null;
            ViewOverride?.Invoke(null);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(go);
        }

        private static readonly List<float> frameTimes = new List<float>();
        private static double measureUntil;
        private static int lastFrame;
        /// <summary>Result of the last <see cref="MeasureFrames"/> run (editor play mode, indicative only).</summary>
        public static string LastMeasurement { get; private set; } = "keine Messung";

        /// <summary>Samples unscaled frame times of the running game for some seconds (editor, indicative only).</summary>
        public static string MeasureFrames(float seconds)
        {
            frameTimes.Clear();
            measureUntil = EditorApplication.timeSinceStartup + seconds;
            lastFrame = Time.frameCount;
            LastMeasurement = "läuft";
            EditorApplication.update -= SampleFrame;
            EditorApplication.update += SampleFrame;
            return "gestartet";
        }

        private static void SampleFrame()
        {
            if (!Application.isPlaying) { EditorApplication.update -= SampleFrame; return; }
            if (Time.frameCount != lastFrame) { lastFrame = Time.frameCount; frameTimes.Add(Time.unscaledDeltaTime * 1000); }
            if (EditorApplication.timeSinceStartup < measureUntil) return;
            EditorApplication.update -= SampleFrame;
            var sorted = new List<float>(frameTimes);
            sorted.Sort();
            float Pct(float p) => sorted.Count == 0 ? 0 : sorted[Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1)];
            float mean = 0;
            foreach (var f in frameTimes) mean += f;
            mean /= Mathf.Max(1, frameTimes.Count);
            var c = CultureInfo.InvariantCulture;
            var landscape = UnityEngine.Object.FindFirstObjectByType<EarthLandscape>();
            LastMeasurement = $"Frames {frameTimes.Count} · Mittel {mean.ToString("F2", c)} ms · Median {Pct(.5f).ToString("F2", c)} · P95 {Pct(.95f).ToString("F2", c)} · " +
                $"P99 {Pct(.99f).ToString("F2", c)} · Max {Pct(1).ToString("F2", c)} ms · Grasbüschel gesamt {(landscape && landscape.Grass ? landscape.Grass.Clumps : 0)}, " +
                $"gezeichnet {(landscape && landscape.Grass ? landscape.Grass.DrawnClumps : 0)}";
        }

        /// <summary>Hook for view-dependent globals (set before rendering a comparison camera, null afterwards).</summary>
        public static Action<Camera> ViewOverride;

        private static Texture2D LoadImage(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            tex.LoadImage(File.ReadAllBytes(path));
            return tex;
        }

        /// <summary>Strip reference | vorher | nachher (each 540 px high) and the metrics table.</summary>
        public static void Compose(Preset preset)
        {
            string dir = Path.Combine(Folder, preset.name);
            var images = new List<(string label, Texture2D tex)>();
            var reference = LoadImage(preset.reference);
            if (reference) images.Add(("Referenz", reference));
            foreach (var stage in new[] { "vorher", "nachher" })
            {
                var tex = LoadImage(Path.Combine(dir, stage + ".png"));
                if (tex) images.Add((stage, tex));
            }
            if (images.Count == 0) return;
            const int h = 540, gap = 12;
            int total = 0;
            foreach (var (_, tex) in images) total += Mathf.RoundToInt(tex.width * h / (float)tex.height) + gap;
            var target = RenderTexture.GetTemporary(total - gap, h, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, new Color(.08f, .1f, .2f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, target.width, target.height, 0);
            int x = 0;
            foreach (var (_, tex) in images)
            {
                int w = Mathf.RoundToInt(tex.width * h / (float)tex.height);
                Graphics.DrawTexture(new Rect(x, 0, w, h), tex);
                x += w + gap;
            }
            GL.PopMatrix();
            var strip = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            strip.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            strip.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes(Path.Combine(Folder, preset.name + "_vergleich.jpg"), strip.EncodeToJPG(88));
            UnityEngine.Object.DestroyImmediate(strip);

            var text = new StringBuilder();
            text.AppendLine($"# Metriken · {preset.title}");
            text.AppendLine();
            text.AppendLine("Palette: k-Means (8 Farben, CIELAB) auf 160×90 verkleinert. ΔE = gewichtetes mittleres ΔE76 der Referenzfarben zur nächsten Bildfarbe (symmetrisch gemittelt).");
            text.AppendLine("Helligkeit: Anteil ausgebrannter Pixel (L* > 97), 5-%-Perzentil von L*, Mittel von L* und Chroma.");
            text.AppendLine();
            text.AppendLine("| Bild | ΔE zur Referenz | ausgebrannt | L* P5 | L* Mittel | Chroma Mittel |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- |");
            var c = CultureInfo.InvariantCulture;
            var refPalette = reference ? Palette(reference) : null;
            foreach (var (label, tex) in images)
            {
                var stats = Stats(tex);
                var palette = Palette(tex);
                string delta = refPalette != null && tex != reference ? PaletteDistance(refPalette, palette).ToString("F1", c) : "–";
                text.AppendLine($"| {label} | {delta} | {(stats.clipped * 100).ToString("F2", c)} % | {stats.p5.ToString("F1", c)} | {stats.mean.ToString("F1", c)} | {stats.chroma.ToString("F1", c)} |");
            }
            File.WriteAllText(Path.Combine(dir, "metriken.md"), text.ToString());
            foreach (var (_, tex) in images) UnityEngine.Object.DestroyImmediate(tex);
        }

        private static Vector3 Lab(Color c)
        {
            float R = c.linear.r, G = c.linear.g, B = c.linear.b;
            float X = (.4124f * R + .3576f * G + .1805f * B) / .95047f;
            float Y = .2126f * R + .7152f * G + .0722f * B;
            float Z = (.0193f * R + .1192f * G + .9505f * B) / 1.08883f;
            float F(float t) => t > .008856f ? Mathf.Pow(t, 1f / 3) : 7.787f * t + 16f / 116;
            return new Vector3(116 * F(Y) - 16, 500 * (F(X) - F(Y)), 200 * (F(Y) - F(Z)));
        }

        private static List<Vector3> Samples(Texture2D tex)
        {
            var list = new List<Vector3>(160 * 90);
            for (int y = 0; y < 90; y++)
            for (int x = 0; x < 160; x++)
                list.Add(Lab(tex.GetPixelBilinear((x + .5f) / 160, (y + .5f) / 90)));
            return list;
        }

        private static (float clipped, float p5, float mean, float chroma) Stats(Texture2D tex)
        {
            var samples = Samples(tex);
            var l = new List<float>(samples.Count);
            float sum = 0, chroma = 0;
            int clipped = 0;
            foreach (var s in samples)
            {
                l.Add(s.x);
                sum += s.x;
                chroma += new Vector2(s.y, s.z).magnitude;
                if (s.x > 97) clipped++;
            }
            l.Sort();
            return (clipped / (float)samples.Count, l[l.Count / 20], sum / samples.Count, chroma / samples.Count);
        }

        private static List<(Vector3 colour, float weight)> Palette(Texture2D tex)
        {
            var samples = Samples(tex);
            samples.Sort((a, b) => a.x.CompareTo(b.x));
            const int k = 8;
            var centres = new Vector3[k];
            for (int i = 0; i < k; i++) centres[i] = samples[(int)((i + .5f) / k * samples.Count)];
            var sums = new Vector3[k];
            var counts = new int[k];
            for (int iteration = 0; iteration < 12; iteration++)
            {
                Array.Clear(sums, 0, k);
                Array.Clear(counts, 0, k);
                foreach (var s in samples)
                {
                    int best = 0;
                    float bestD = float.MaxValue;
                    for (int i = 0; i < k; i++)
                    {
                        float d = (s - centres[i]).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = i; }
                    }
                    sums[best] += s;
                    counts[best]++;
                }
                for (int i = 0; i < k; i++) if (counts[i] > 0) centres[i] = sums[i] / counts[i];
            }
            var result = new List<(Vector3, float)>();
            for (int i = 0; i < k; i++) if (counts[i] > 0) result.Add((centres[i], counts[i] / (float)samples.Count));
            return result;
        }

        private static float PaletteDistance(List<(Vector3 colour, float weight)> a, List<(Vector3 colour, float weight)> b)
        {
            float Directed(List<(Vector3 colour, float weight)> from, List<(Vector3 colour, float weight)> to)
            {
                float total = 0;
                foreach (var (colour, weight) in from)
                {
                    float best = float.MaxValue;
                    foreach (var (other, _) in to) best = Mathf.Min(best, Vector3.Distance(colour, other));
                    total += best * weight;
                }
                return total;
            }
            return (Directed(a, b) + Directed(b, a)) * .5f;
        }
    }
}
