using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Editor play-mode helper for the UI report: captures HUD, pause, settings and the upgrade bank in German and
    /// English at 1920×1080 and 2560×1080 (21:9). It switches the game view to a fixed resolution and uses the normal
    /// screen capture, so the UI is recorded exactly as players see it (overlay canvas, no post-processing on the UI).
    /// PNGs are re-encoded as JPG. Runs as a step list on <see cref="EditorApplication.update"/>.
    /// Start in play mode: <c>UiScreenshotRunner.Run("Docs/Reports/UI")</c>.
    /// </summary>
    public static class UiScreenshotRunner
    {
        private static readonly Queue<(float seconds, Action action)> Steps = new Queue<(float, Action)>();
        private static double due;
        private static string folder;
        private static GameLanguage previousLanguage;

        public static bool Busy => Steps.Count > 0;
        public static string Report { get; private set; } = string.Empty;

        public static void Run(string outputFolder)
        {
            if (Busy || !Application.isPlaying) return;
            folder = outputFolder;
            Report = string.Empty;
            Directory.CreateDirectory(folder);
            var mining = UnityEngine.Object.FindFirstObjectByType<EarthMining>();
            var bank = mining.GetComponent<BankMenu>();
            previousLanguage = Localization.Language;
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(2560, 1080) })
            foreach (var lang in new[] { GameLanguage.German, GameLanguage.English })
            {
                string suffix = $"{(lang == GameLanguage.German ? "de" : "en")}_{(size.x == 1920 ? "1080p" : "21x9")}";
                Add(.2f, () =>
                {
                    SetGameViewSize(size.x, size.y);
                    Localization.Language = lang;
                    mining.CloseMenu();
                    if (mining.Location != Station.CrewLocation.Planet) mining.ArriveAt(Station.CrewLocation.Planet);
                });
                Capture(2.5f, $"hud_{suffix}");
                Add(.2f, () => mining.OpenMenu(FieldMenu.Pause));
                Capture(1.2f, $"pause_{suffix}");
                Add(.2f, () => mining.OpenMenu(FieldMenu.Settings));
                Capture(1.2f, $"einstellungen_{suffix}");
                Add(.2f, () =>
                {
                    mining.CloseMenu();
                    mining.ArriveAt(Station.CrewLocation.Station);
                    var stand = mining.Hub.StandPose(Station.StationDesk.ToolStages);
                    mining.Place(Station.CrewLocation.Station, stand.position, stand.rotation);
                });
                // The tool wall has no window (#524): the first picture is the desk of the tool stages.
                Add(1.5f, () => { mining.OpenDesk(Station.StationDesk.ToolStages); });
                Capture(1.2f, $"upgradebank_werkzeugstufen_{suffix}");
                Add(.2f, () => bank.ShowDesk(Station.StationDesk.Vehicles));
                Capture(1f, $"upgradebank_fahrzeuge_{suffix}");
                Add(.2f, () => { mining.CloseMenu(); mining.ArriveAt(Station.CrewLocation.Planet); });
            }
            Add(.2f, () => { Localization.Language = previousLanguage; mining.CloseMenu(); });
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Add(float seconds, Action action) => Steps.Enqueue((seconds, action));

        /// <summary>Takes a screen capture; the next step converts it to JPG once the file exists.</summary>
        private static void Capture(float seconds, string name)
        {
            string png = Path.Combine("Temp", "UI-" + name + ".png");
            Add(seconds, () =>
            {
                if (File.Exists(png)) File.Delete(png);
                ScreenCapture.CaptureScreenshot(png);
            });
            Add(.6f, () =>
            {
                if (!File.Exists(png)) { Report += "fehlt: " + name + "\n"; return; }
                var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
                image.LoadImage(File.ReadAllBytes(png));
                string path = Path.Combine(folder, name + ".jpg");
                File.WriteAllBytes(path, image.EncodeToJPG(86));
                Report += $"{path} {image.width}×{image.height}\n";
                UnityEngine.Object.Destroy(image);
            });
        }

        /// <summary>Selects (or adds) a fixed game view resolution through the editor's internal size list.</summary>
        public static void SetGameViewSize(int width, int height)
        {
            var assembly = typeof(UnityEditor.Editor).Assembly;
            var sizesType = assembly.GetType("UnityEditor.GameViewSizes");
            var instance = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
            var group = sizesType.GetMethod("GetGroup").Invoke(instance, new object[] { (int)GameViewSizeGroupType.Standalone });
            var groupType = group.GetType();
            var sizeType = assembly.GetType("UnityEditor.GameViewSize");
            var kindType = assembly.GetType("UnityEditor.GameViewSizeType");
            int total = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
            int index = -1;
            for (int i = 0; i < total; i++)
            {
                var size = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                if ((int)sizeType.GetProperty("width").GetValue(size) == width && (int)sizeType.GetProperty("height").GetValue(size) == height &&
                    sizeType.GetProperty("sizeType").GetValue(size).ToString() == "FixedResolution") { index = i; break; }
            }
            if (index < 0)
            {
                var created = sizeType.GetConstructor(new[] { kindType, typeof(int), typeof(int), typeof(string) })
                    .Invoke(new[] { Enum.Parse(kindType, "FixedResolution"), width, height, $"Planet Harvest {width}x{height}" });
                groupType.GetMethod("AddCustomSize").Invoke(group, new[] { created });
                index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            }
            var viewType = assembly.GetType("UnityEditor.GameView");
            var view = EditorWindow.GetWindow(viewType, false, null, false);
            viewType.GetMethod("SizeSelectionCallback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(view, new object[] { index, null });
        }

        private static void Tick()
        {
            if (!Application.isPlaying) { Steps.Clear(); EditorApplication.update -= Tick; return; }
            if (Steps.Count == 0) { EditorApplication.update -= Tick; return; }
            double now = EditorApplication.timeSinceStartup;
            if (due <= 0) due = now + Steps.Peek().seconds;
            if (now < due) return;
            due = 0;
            var (_, action) = Steps.Dequeue();
            try { action(); }
            catch (Exception e) { Report += "Fehler: " + e + "\n"; Steps.Clear(); }
        }
    }
}
