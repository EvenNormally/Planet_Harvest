using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Short control check of the build plan in a player build (QA-011): start the game with <c>-ph-check-bauplan</c>
    /// (development build or <c>-ph-dev</c>). It plays the sequence V → category → card → "Platzieren" → preview →
    /// LMB → RMB with queued keyboard and mouse events on its own devices (the same path as real input, UI clicks
    /// included), writes a screenshot per step and "report.txt" into "&lt;save folder&gt;/bauplan-check" and quits with
    /// exit code 0 (all steps passed) or 1. It never saves or loads an expedition.
    /// </summary>
    public sealed class BuildPanelCheck : MonoBehaviour
    {
        public const string Switch = "-ph-check-bauplan";
        public const string Folder = "bauplan-check";
        private const string Part = "floor";

        private readonly StringBuilder report = new StringBuilder();
        private Keyboard keys;
        private Mouse mouse;
        private EarthMining mining;
        private string folder;
        private int step, failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), Switch) < 0 || !DeveloperMode.Allowed) return;
            DontDestroyOnLoad(new GameObject("Bauplan-Bediencheck").AddComponent<BuildPanelCheck>());
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            folder = Path.Combine(Application.persistentDataPath, Folder);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();

            for (float end = Time.realtimeSinceStartup + 120; !mining && Time.realtimeSinceStartup < end;)
            {
                mining = FindFirstObjectByType<EarthMining>();
                yield return null;
            }
            if (!mining) { Note(false, "Spielszene geladen", "keine Spielszene nach 120 s"); yield return Finish(); yield break; }
            // Waits use real time: the title screen of the player build freezes Time.timeScale until it is closed.
            yield return new WaitForSecondsRealtime(3);
            // The title is not the subject: it is closed, the kit is unlocked and paid by the developer preset.
            if (mining.Menu != FieldMenu.Closed) mining.CloseMenu();
            var developer = mining.GetComponent<DeveloperMode>();
            bool prepared = developer && developer.ApplyPreset("mid") && developer.SetCredits(5000);
            yield return new WaitForSecondsRealtime(1);
            Note(prepared, "Vorbereitung (Entwickler-Preset mid, 5000 Cr)", prepared ? "ok" : "Preset nicht verfügbar");
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "Bildschirm {0}×{1}, Version {2}, Development-Build {3}",
                Screen.width, Screen.height, Application.version, Debug.isDebugBuild));

            // 1. V opens the build plan.
            yield return Press(Key.V);
            yield return new WaitForSecondsRealtime(.4f);
            bool open = mining.Menu == FieldMenu.Build && Find(UI.BuildPanel.ObjectName);
            yield return Shot("1_bauplan_offen");
            Note(open, "V öffnet den Bauplan", "Menü " + mining.Menu);

            // 2. A click on the category tab.
            var panel = FindFirstObjectByType<UI.BuildPanel>();
            yield return Click(UI.BuildPanel.CategoryPrefix + "construction");
            bool category = panel && panel.ActiveCategory == UI.BuildPanel.Categories - 1;
            yield return Shot("2_kategorie_konstruktion");
            Note(category, "Mausklick auf den Reiter Konstruktion", "aktive Kategorie " + (panel ? panel.ActiveCategory : -1));

            // 3. A click on the card selects it (it does not place yet).
            yield return Click(UI.BuildPanel.EntryPrefix + Part);
            bool selected = panel && panel.SelectedId == Part && mining.Menu == FieldMenu.Build;
            yield return Shot("3_karte_bodenplatte");
            Note(selected, "Mausklick wählt die Karte Bodenplatte, das Panel bleibt offen", "gewählt " + (panel ? panel.SelectedId : null));

            // 4. "Platzieren" starts the preview.
            yield return Click(UI.BuildPanel.PlaceName);
            yield return new WaitForSecondsRealtime(.6f);
            var planner = mining.Planner;
            bool preview = mining.Menu == FieldMenu.Closed && planner && planner.Active != BuildChoice.None;
            yield return Shot("4_vorschau");
            Note(preview, "Platzieren schließt das Panel und zeigt die Vorschau",
                planner ? planner.Title + " · " + planner.Status : "kein Bauplaner");

            // 5. LMB builds exactly one part and charges once.
            int parts = mining.Modules ? mining.Modules.Count : -1;
            long credits = mining.Elevator.Freight.Credits;
            yield return PressMouse(MouseButton.Left);
            yield return new WaitForSecondsRealtime(.6f);
            int built = (mining.Modules ? mining.Modules.Count : -1) - parts;
            long paid = credits - mining.Elevator.Freight.Credits;
            int price = Construction.ConstructionCatalog.Get(Construction.ModuleKind.Floor).Price;
            yield return Shot("5_gebaut");
            Note(built == 1 && paid == price, "Linksklick baut genau ein Teil und bucht einmal",
                built + " Teil(e), " + paid + " Cr (Preis " + price + " Cr)" +
                (built != 1 && mining.Modules ? " · " + mining.Modules.LastReason : string.Empty));

            // 6. RMB ends the preview.
            yield return PressMouse(MouseButton.Right);
            yield return new WaitForSecondsRealtime(.4f);
            bool ended = planner && planner.Active == BuildChoice.None && mining.Menu == FieldMenu.Closed;
            yield return Shot("6_vorschau_beendet");
            Note(ended, "Rechtsklick beendet die Vorschau", planner ? "aktiv " + planner.Active : "kein Bauplaner");

            yield return Finish();
        }

        private void Note(bool passed, string what, string detail)
        {
            step++;
            if (!passed) failed++;
            report.AppendLine((passed ? "OK    " : "FEHLER ") + step + ". " + what + " — " + detail);
        }

        private IEnumerator Finish()
        {
            report.AppendLine(failed == 0 ? "Ergebnis: alle Schritte bestanden" : "Ergebnis: " + failed + " Schritt(e) fehlgeschlagen");
            File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString());
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        private static GameObject Find(string name)
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == name && t.gameObject.activeInHierarchy) return t.gameObject;
            return null;
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            yield return null;
        }

        private IEnumerator PressMouse(MouseButton button)
        {
            mouse.MakeCurrent();
            Vector2 at = mouse.position.ReadValue();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            yield return null;
        }

        /// <summary>Moves the pointer onto a named UI element and clicks it with the left button.</summary>
        private IEnumerator Click(string name)
        {
            var target = Find(name);
            if (!target) { report.AppendLine("       (Element fehlt: " + name + ")"); yield break; }
            var rect = (RectTransform)target.transform;
            var canvas = target.GetComponentInParent<Canvas>();
            Camera camera = canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            Vector2 at = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(.4f);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), image.EncodeToJPG(86));
            Destroy(image);
            yield return null;
        }
    }
}
