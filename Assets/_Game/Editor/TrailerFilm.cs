using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace PlanetHarvest.Editor
{
    /// <summary>One shot of the trailer: what is set up, where the camera is and what happens at a time.</summary>
    public sealed class Shot
    {
        public string Name;
        public float Seconds = 4;
        /// <summary>Seconds the action runs before the first picture is kept (machines get going, dust is in the air).</summary>
        public float PreRoll = 1;
        /// <summary>Seconds the world runs before the pre-roll in coarse steps (robots walk to work, chains fill with parcels).</summary>
        public float WarmUp;
        /// <summary>Builds the scene of the shot (once, before anything is loaded).</summary>
        public Action Setup;
        /// <summary>Camera at a time of the shot. Null with <see cref="GameCamera"/>.</summary>
        public Func<float, Cam> Camera;
        /// <summary>Action per picture; the time is negative during the pre-roll.</summary>
        public Action<float> Act;
        public Action Done;
        /// <summary>The game moves the camera (first person, cutscene); the film only records.</summary>
        public bool GameCamera;
        public bool Hud;
        /// <summary>0 = sky of the planet, 1 = open space.</summary>
        public float Space;
        /// <summary>Share of the haze that stays (1 = as in the game).</summary>
        public float Haze = 1;
        /// <summary>Pictures rendered and averaged per film picture (motion blur of a whole picture time); 1 = none.</summary>
        public int Blur = 1;
        /// <summary>Direction towards the sun; unset = the afternoon sun of the place the camera looks at in the middle of the shot.</summary>
        public Vector3? Sun;
        /// <summary>Metres of ground meshed round the way of the camera; 0 = from the height of the eye.</summary>
        public float Reach;
        /// <summary>The ground is not loaded and the far view stays as the shot left it (orbit with the stand-in planet).</summary>
        public bool NoGround;
        public float TimeScale = 1;
    }

    /// <summary>
    /// Records shots (play mode): every film picture is rendered on a fixed clock and written as a numbered JPG, so the
    /// speed of the computer never shows. Before the first picture the whole way of the camera is loaded and frozen
    /// (<see cref="TrailerDetail"/>) and flown once without recording; each picture is checked for anything still loading.
    /// </summary>
    public static class TrailerFilm
    {
        public static string Root = "Builds/Trailer2/shots";
        public static int Width = 3840, Height = 2160, Fps = 60, Quality = 96;
        public static bool Busy { get; private set; }
        public static string Log = string.Empty;
        public static string Last = string.Empty;
        private static bool hooked;
        private static int errors;
        private static string firstError;

        public static void Begin()
        {
            TrailerKit.Begin(Width, Height);
            TrailerDetail.Begin();
            if (!hooked)
            {
                Application.onBeforeRender += TrailerDetail.BeforeRender;
                Application.logMessageReceived += Heard;
                hooked = true;
            }
            UI.ShotShow.CameraOn = false;
            Log = string.Empty;
            Busy = false;
        }

        public static void End()
        {
            if (hooked)
            {
                Application.onBeforeRender -= TrailerDetail.BeforeRender;
                Application.logMessageReceived -= Heard;
                hooked = false;
            }
            Time.captureFramerate = 0;
            Time.timeScale = 1;
            TrailerDetail.End();
        }

        private static void Heard(string text, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errors++;
            firstError ??= text;
        }

        public static void Run(Shot shot) => TrailerKit.Miner.StartCoroutine(Record(shot));

        private static void Look(Shot shot, float time)
        {
            if (shot.Camera == null) return;
            var cam = shot.Camera(Mathf.Max(0, time));
            TrailerKit.Eye = cam.Eye;
            TrailerKit.Target = cam.Target;
            TrailerKit.Fov = cam.Fov;
            TrailerKit.Roll = cam.Roll;
            TrailerKit.UpHint = cam.Up;
        }

        /// <summary>Spheres of ground the camera sees on its way: under the eye, as far as the horizon and what stands behind it.</summary>
        private static List<Vector4> Ground(Shot shot)
        {
            var spheres = new List<Vector4>();
            var planet = TrailerKit.Miner.Planet;
            Vector3 centre = planet.transform.position;
            const int samples = 8;
            for (int i = 0; i < samples; i++)
            {
                Vector3 eye = shot.Camera != null ? shot.Camera(shot.Seconds * i / (samples - 1)).Eye : TrailerKit.View.transform.position;
                Vector3 up = (eye - centre).normalized;
                float ground = planet.Earth.SurfaceRadius(planet.transform.InverseTransformDirection(up));
                float height = Mathf.Max(2, (eye - centre).magnitude - ground);
                // Horizon of the eye plus the distance at which a 25-m hill or tree behind it still shows.
                float reach = shot.Reach > 0 ? shot.Reach : Mathf.Clamp(Mathf.Sqrt(height * (2 * ground + height)) + 134, 170, 420);
                Vector3 foot = centre + up * ground;
                bool known = false;
                foreach (var s in spheres) if (((Vector3)s - foot).magnitude < 12 && Mathf.Abs(s.w - reach) < 12) known = true;
                if (!known) spheres.Add(new Vector4(foot.x, foot.y, foot.z, reach));
                if (shot.Camera == null) break;
            }
            return spheres;
        }

        private static IEnumerator Record(Shot shot)
        {
            while (Busy) yield return null;
            Busy = true;
            Last = shot.Name;
            string folder = Path.Combine(Root, shot.Name);
            if (Directory.Exists(folder)) foreach (var old in Directory.GetFiles(folder, "*.jpg")) File.Delete(old);
            Directory.CreateDirectory(folder);
            var real = System.Diagnostics.Stopwatch.StartNew();
            var problems = new List<string>();
            var cues = new List<string>();
            errors = 0;
            firstError = null;
            bool failed = false;
            var c = CultureInfo.InvariantCulture;

            void Safe(Action action, string what)
            {
                if (failed || action == null) return;
                try { action(); }
                catch (Exception e) { failed = true; problems.Add($"{what}: {(e.InnerException ?? e).Message}"); Debug.LogException(e); }
            }

            // Scene, ground, sun.
            Time.captureFramerate = Fps;
            Time.timeScale = 0;
            TrailerKit.Hud(shot.Hud);
            // No tool of the living player in a picture of the film camera; a first-person shot takes the player back in its setup.
            TrailerKit.Freeze(true);
            TrailerKit.Space = shot.Space;
            TrailerKit.Haze = shot.Haze;
            // The scene is built with a living ground (probes far away load what they stand on); it is frozen again below.
            TrailerDetail.Freeze(false);
            // After a shot from outside the ground of the game comes back.
            if (!shot.NoGround && TrailerPlanet.Built && TrailerPlanet.Shown)
            {
                TrailerPlanet.Show(false);
                TrailerDetail.Flora(700, 320, 520);
            }
            Safe(shot.Setup, "Aufbau");
            if (!shot.GameCamera) TrailerKit.Freeze(true);
            TrailerKit.OwnCamera = !shot.GameCamera;
            Look(shot, 0);
            TrailerKit.Apply();
            int meshed = 0;
            if (!shot.NoGround)
            {
                var ground = Ground(shot);
                Safe(() => meshed = TrailerDetail.Load(ground), "Gelände");
                TrailerDetail.ShowShell(true);
                TrailerDetail.PinShell(ground);
            }
            Safe(TrailerDetail.Towns, "Orte");
            Vector3 subject = shot.Camera != null ? shot.Camera(shot.Seconds * .5f).Target : TrailerKit.View.transform.position;
            if (shot.Sun.HasValue) TrailerDetail.PinSun(shot.Sun.Value, shot.Space < .5f);
            else TrailerDetail.PinSun(TrailerDetail.SunAt(subject));
            if (shot.NoGround) TrailerDetail.Freeze(true);
            yield return null;

            // Once along the way without recording: whatever the game still wants to build for it is built now.
            int frames = Mathf.RoundToInt(shot.Seconds * Fps);
            for (int i = 0; i <= frames && !failed; i += 6)
            {
                Look(shot, i / (float)Fps);
                TrailerKit.Apply();
                Safe(() => TrailerDetail.Complete(TrailerKit.View.transform.position), "Probelauf");
                yield return null;
            }
            TrailerDetail.Lods();
            Look(shot, 0);
            TrailerKit.Apply();
            yield return null;

            // The world runs ahead in coarse steps: ten pictures a second are enough for machines to get going.
            if (shot.WarmUp > 0 && !failed)
            {
                Time.captureFramerate = 10;
                Time.timeScale = 1;
                int coarse = Mathf.RoundToInt(shot.WarmUp * 10);
                for (int i = 0; i < coarse && !failed; i++)
                {
                    yield return null;
                    float time = -shot.PreRoll - (coarse - i) / 10f;
                    Safe(() => shot.Act?.Invoke(time), "Anlauf");
                    Safe(TrailerDetail.Flush, "Gelände");
                    Look(shot, 0);
                    TrailerKit.Apply();
                    Safe(() => TrailerDetail.Complete(TrailerKit.View.transform.position), "Laden");
                }
            }

            // Pre-roll and the shot itself.
            int blur = Mathf.Max(1, shot.Blur), rate = Fps * blur;
            Time.captureFramerate = rate;
            Time.timeScale = shot.TimeScale;
            // One physics step per picture: at the game's 50 steps a second every sixth picture would stand still.
            float stepBefore = Time.fixedDeltaTime;
            Time.fixedDeltaTime = shot.TimeScale / rate;
            void Step(float time)
            {
                Safe(() => shot.Act?.Invoke(time), "Ablauf");
                // What was dug in this picture shows in this picture, with its lumps.
                Safe(TrailerDetail.Flush, "Gelände");
                Look(shot, time);
                TrailerKit.Apply();
                Safe(() => TrailerDetail.Complete(TrailerKit.View.transform.position), "Laden");
            }
            int before = Mathf.RoundToInt(shot.PreRoll * rate);
            for (int i = 0; i < before && !failed; i++) { yield return null; Step((i - before) / (float)rate); }
            TrailerDetail.ResetGate();
            int heard = Audio.SoundBoard.PlayedTotal;
            var end = new WaitForEndOfFrame();
            var writers = new List<Task>();
            using var slots = new SemaphoreSlim(6);
            float[] sum = null;
            int kept = 0, width = 0, height = 0;
            float shownUnscaled = 0;
            // What the camera really did, also where the game or a followed machine moved it.
            var flown = new List<Cam>();
            for (int i = 0; i < frames && !failed; i++)
            {
                for (int sub = 0; sub < blur; sub++)
                {
                    yield return null;
                    float time = (i * blur + sub) / (float)rate;
                    Step(time);
                    for (int total = Audio.SoundBoard.PlayedTotal; heard < total; heard++)
                        cues.Add($"[{time.ToString("0.000", c)}, \"{Audio.SoundBoard.Recent(total - 1 - heard)}\"]");
                    yield return end;
                    shownUnscaled = Time.unscaledDeltaTime;
                    string wrong = TrailerDetail.Problems();
                    if (wrong != null && problems.Count < 200) problems.Add($"Bild {i}:{wrong}");
                    var picture = ScreenCapture.CaptureScreenshotAsTexture();
                    width = picture.width;
                    height = picture.height;
                    var format = picture.graphicsFormat;
                    byte[] raw = picture.GetRawTextureData<byte>().ToArray();
                    UnityEngine.Object.Destroy(picture);
                    if (blur > 1)
                    {
                        sum ??= new float[raw.Length];
                        if (sub == 0) Array.Clear(sum, 0, sum.Length);
                        for (int k = 0; k < raw.Length; k++) sum[k] += Linear[raw[k]];
                        if (sub < blur - 1) continue;
                        float share = 1f / blur;
                        for (int k = 0; k < raw.Length; k++) raw[k] = Gamma(sum[k] * share);
                    }
                    var seen = TrailerKit.View.transform;
                    flown.Add(Cam.Look(seen.position, seen.position + seen.forward * 10, TrailerKit.View.fieldOfView));
                    string file = Path.Combine(folder, kept.ToString("D5") + ".jpg");
                    kept++;
                    int w = width, h = height;
                    slots.Wait();
                    writers.Add(Task.Run(() =>
                    {
                        try { File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(raw, format, (uint)w, (uint)h, 0, Quality)); }
                        finally { slots.Release(); }
                    }));
                }
            }
            Task.WaitAll(writers.ToArray());
            Time.fixedDeltaTime = stepBefore;
            Time.captureFramerate = 0;
            Time.timeScale = 1;
            Safe(shot.Done, "Abbau");

            var motion = flown.Count > 4
                ? TrailerPath.Measure(t => flown[Mathf.Clamp(Mathf.RoundToInt(t * Fps), 0, flown.Count - 1)], flown.Count / (float)Fps, Fps)
                : default;
            bool good = !failed && problems.Count == 0 && errors == 0 && kept == frames;
            var json = new StringBuilder();
            json.Append("{\n");
            json.Append($"  \"shot\": \"{shot.Name}\",\n  \"ok\": {(good ? "true" : "false")},\n  \"frames\": {kept},\n  \"wanted\": {frames},\n");
            json.Append($"  \"size\": [{width}, {height}],\n  \"fps\": {Fps},\n  \"blur\": {blur},\n  \"chunks\": {meshed},\n");
            json.Append($"  \"realSeconds\": {real.Elapsed.TotalSeconds.ToString("0.0", c)},\n");
            json.Append($"  \"unscaledDelta\": {shownUnscaled.ToString("0.00000", c)},\n");
            json.Append($"  \"motion\": \"{motion}\",\n");
            json.Append($"  \"errors\": {errors},\n  \"firstError\": \"{Escape(firstError)}\",\n");
            json.Append("  \"problems\": [");
            for (int i = 0; i < problems.Count; i++) json.Append(i > 0 ? ", " : "").Append('"').Append(Escape(problems[i])).Append('"');
            json.Append("],\n  \"sounds\": [").Append(string.Join(", ", cues)).Append("]\n}\n");
            File.WriteAllText(Path.Combine(Root, shot.Name + ".json"), json.ToString());
            Log += $"{shot.Name}: {(good ? "gut" : "MANGEL")}, {kept}/{frames} Bilder {width}x{height}, {real.Elapsed.TotalSeconds:0} s, {problems.Count} Meldungen, {errors} Fehler; {motion}\n";
            Busy = false;
        }

        private static string Escape(string text) =>
            text == null ? "" : text.Replace("\\", "/").Replace("\"", "'").Replace("\n", " ").Replace("\r", " ");

        // sRGB bytes are averaged as light, not as numbers: blur of bright things stays bright.
        private static readonly float[] Linear = Table();

        private static float[] Table()
        {
            var table = new float[256];
            for (int i = 0; i < 256; i++) table[i] = Mathf.GammaToLinearSpace(i / 255f);
            return table;
        }

        private static byte Gamma(float linear) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(linear) * 255), 0, 255);
    }
}
