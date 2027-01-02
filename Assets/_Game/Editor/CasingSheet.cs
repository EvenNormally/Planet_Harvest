using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using PlanetHarvest.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Control sheets of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594): every surface of <see cref="CasingArt"/> and every
    /// building block of the kit in each of its states, drawn over a bright ground like the sky and the grass of the
    /// planet, at twice the layout size. Writes Logs/ui-casing-N.png. For looking through after a change to the kit: the
    /// game need not run. Menu: Planet Harvest/UI/Kontrollblatt schreiben.
    /// </summary>
    public static class CasingSheet
    {
        private const string Folder = "Logs";
        private const int LayoutWidth = 1280, LayoutHeight = 720, Scale = 2;

        /// <summary>One page: its name and what stands on it.</summary>
        public static readonly List<(string name, Action<RectTransform> build)> Pages = new List<(string, Action<RectTransform>)>
        {
            ("Oberflächen", Surfaces),
            ("Bausteine", Blocks),
            ("Listen", Lists)
        };

        [MenuItem("Planet Harvest/UI/Kontrollblatt schreiben")]
        public static void Write()
        {
            var watch = Stopwatch.StartNew();
            int surfaces = CasingArt.Warm();
            double warm = watch.Elapsed.TotalMilliseconds;
            Directory.CreateDirectory(Folder);
            // Batch mode has no loaded game scene to provide the icon library.
            var before = GameIcons.Library;
            try
            {
                GameIcons.Library = AssetDatabase.LoadAssetAtPath<IconLibrary>(IconBaker.LibraryPath);
                for (int i = 0; i < Pages.Count; i++) Render($"{Folder}/ui-casing-{i + 1}.png", Pages[i].build);
            }
            finally { GameIcons.Library = before; }
            Debug.Log($"CasingSheet: {Pages.Count} Seiten nach {Folder}/ui-casing-N.png; {surfaces} Oberflächen in {warm:F1} ms gebaut.");
        }

        /// <summary>Draws one page (1280 × 720 layout pixels) into a picture file.</summary>
        public static void Render(string path, Action<RectTransform> build)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var target = new RenderTexture(LayoutWidth * Scale, LayoutHeight * Scale, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = pipeline ? Mathf.Max(1, pipeline.msaaSampleCount) : 4
            };
            try
            {
                var camera = new GameObject("Blatt-Kamera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.cameraType = CameraType.Game;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(120, 178, 232, 255);
                camera.orthographic = true;
                camera.orthographicSize = LayoutHeight * .5f;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 100;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.targetTexture = target;

                var canvasObject = new GameObject("Blatt", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                var page = (RectTransform)canvasObject.transform;
                page.sizeDelta = new Vector2(LayoutWidth, LayoutHeight);
                page.position = Vector3.zero;
                // The ground of the planet under the lower half: windows are read against sky and against grass.
                var grass = UiKit.Box(page, 0, LayoutHeight * .52f, LayoutWidth, LayoutHeight * .48f, new Color32(128, 196, 62, 255));
                grass.name = "Boden";
                build(page);
                Canvas.ForceUpdateCanvases();
                foreach (var text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var previous = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                picture.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        // ------------------------------------------------------------------ pages

        private static RectTransform Card(RectTransform page, string name, float x, float y, float w, float h)
        {
            var card = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            card.SetParent(page, false);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.up;
            card.anchoredPosition = new Vector2(x, -y);
            card.sizeDelta = new Vector2(w, h);
            CasingKit.Plate(card, name);
            return card;
        }

        private static void Surfaces(RectTransform page)
        {
            var window = Card(page, "Drohnensender", 40, 40, 600, 460);
            CasingKit.Text(window, "Titel", 22, 12, 400, 36, 28, CasingKit.Cream, TextRole.Title, true).text = "Drohnensender";
            var lamp = CasingKit.Lamp(window, "Lampe", 24, 50);
            CasingKit.SetLamp(lamp, CasingKit.LampOk, false);
            CasingKit.Text(window, "Zustand", 48, 46, 300, 24, 15, CasingKit.Cream, TextRole.Body, true).text = "Stufe 1 von 3";
            CasingKit.Seam(window, 18, CasingKit.Head, 564);
            var glass = CasingKit.Pane(window, "Glas", 16, 90, 568, 220);
            var tile = CasingKit.Tile(glass.rectTransform, "Ladung", 12, 160, 544, 48);
            CasingKit.Text(tile.rectTransform, "Name", 16, 0, 120, 48, 16, CasingKit.Cream, TextRole.Value, true).text = "Ladung";
            CasingKit.Text(tile.rectTransform, "Wert", 380, 0, 150, 48, 20, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.MidlineRight).text =
                "0 / 20 m³";
            Key(window, "Zeile", 16, 322, 278, CasingKit.Row, CasingArt.Key, "Bei voller Ladung", CasingKit.Cream);
            Key(window, "Zeile 2", 306, 322, 278, CasingKit.Row, CasingArt.Key, "Alles", CasingKit.Cream);
            Key(window, "Neben", 16, 394, 278, CasingKit.KeyHeight, CasingArt.Key, "Ausschalten", CasingKit.Cream);
            Key(window, "Haupt", 306, 394, 278, CasingKit.KeyHeight, CasingArt.Primary, "Empfänger bauen", CasingKit.OnPrimary);

            var small = Card(page, "Präzisionsroboter 1", 680, 40, 300, 220);
            CasingKit.Text(small, "Titel", 20, 12, 260, 30, 20, CasingKit.Cream, TextRole.Title, true).text = "Kleines Fenster";
            CasingKit.Seam(small, 16, 48, 268);
            CasingKit.Sunk(small, "Mulde", 16, 60, 268, 36);
            CasingKit.Pane(small, "Glas", 16, 106, 268, 96);

            var wide = Card(page, "Ladestand", 680, 290, 560, 300);
            CasingKit.Text(wide, "Titel", 22, 12, 400, 36, 26, CasingKit.Cream, TextRole.Title, true).text = "Ladestand";
            CasingKit.Seam(wide, 18, 60, 524);
            CasingKit.Pane(wide, "Glas", 16, 72, 528, 150);
            Key(wide, "A", 16, 236, 170, CasingKit.KeyHeight, CasingArt.Key, "Plattform", CasingKit.Cream);
            Key(wide, "B", 194, 236, 170, CasingKit.KeyHeight, CasingArt.Key, "Weltkarte", CasingKit.Cream);
            Key(wide, "C", 372, 236, 172, CasingKit.KeyHeight, CasingArt.Primary, "Feuer", CasingKit.OnPrimary);

            // The raw surfaces, large.
            float x = 40;
            foreach (var sprite in new[] { CasingArt.Bumper(0), CasingArt.Bumper(1), CasingArt.Bumper(2), CasingArt.Bumper(3) })
            {
                UiKit.Picture(page, sprite.name, sprite, x, 530, 132, 132);
                x += 142;
            }
            for (int i = 0; i < CasingArt.ChipKinds; i++) UiKit.Picture(page, "Abplatzer", CasingArt.Chip(i), 40 + i * 100, 672, 96, 48);
        }

        private static CasingWindow Window(RectTransform page, string name, float x, float y, float w, float h, string status)
        {
            var card = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            card.SetParent(page, false);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.up;
            card.anchoredPosition = new Vector2(x, -y);
            card.sizeDelta = new Vector2(w, h);
            var window = CasingFrame.Dress(card, name, () => { }, status != null);
            window.SetTitle(name);
            if (status != null) window.SetStatus(status, CasingKit.LampOk, false);
            return window;
        }

        private static readonly string[] Ores = { "Eisenerz", "Kupfererz", "Kohle", "Quarz", "Bauxit", "Schwefel", "Zinnerz", "Golderz", "Uranerz", "Kristall" };

        private static void Blocks(RectTransform page)
        {
            // A device with a pointer instrument, key figures, one setting and its actions.
            var robot = Window(page, "Präzisionsroboter 1", 30, 30, 440, 600, "Baut ab · Stufe 2 von 3");
            robot.More.Show(true);
            Vector2 room = robot.BodySize;
            var glass = CasingKit.Pane(robot.Main, "Glas", 0, 0, room.x, 330);
            var dial = CasingGauges.Dial(glass.rectTransform, "Fortschritt", 54, 14, room.x - 108, 190, 11, 240, 34);
            dial.Set(.37f, "37", "%", "Fortschritt");
            var depth = CasingGauges.Stat(glass.rectTransform, "Tiefe", 12, 214, (room.x - 32) * .5f, 56, IconKit.Get(Icon.Measure));
            depth.SetCaption("Tiefe");
            depth.Set("12 / 40 m");
            var load = CasingGauges.Stat(glass.rectTransform, "Inhalt", 20 + (room.x - 32) * .5f, 214, (room.x - 32) * .5f, 56, IconKit.Get(Icon.Backpack), true);
            load.SetCaption("Inhalt");
            load.Set("86 / 200 m³", .43f);
            var area = CasingGauges.Bar(glass.rectTransform, "Feld", 12, 286, room.x - 24, 14, 8, CasingKit.Readout);
            area.Set(.5f);
            CasingKit.Text(glass.rectTransform, "Feldname", 12, 302, 300, 18, 13, CasingKit.Dim, TextRole.Caption).text = "Abbaufeld 4 von 8";
            var options = CasingControls.Dropdown(robot.Main, "Optionen", 0, 338, room.x, CasingKit.Row, "Abbauoptionen");
            options.Write("8 × 8 m · alles");
            var filter = CasingControls.Dropdown(robot.Main, "Filter", 0, 338 + CasingKit.Row + 6, room.x, CasingKit.Row, "Filter", IconKit.Get(Icon.Gem));
            filter.Write("3 Materialien");
            float third = (room.x - CasingKit.Gap * 2) / 3, keyY = room.y - CasingKit.KeyHeight;
            CasingControls.Key(robot.Main, "Anhalten", 0, keyY, third, CasingKit.KeyHeight, null).SetText("Anhalten");
            CasingControls.Key(robot.Main, "Rückruf", third + CasingKit.Gap, keyY, third, CasingKit.KeyHeight, null).SetText("Rückruf");
            var main = CasingControls.Key(robot.Main, "Verbinden", (third + CasingKit.Gap) * 2, keyY, third, CasingKit.KeyHeight, null, KeyLook.Primary);
            main.SetText("Verbinden");
            main.SetKeyCap("E");

            // A device with a material flow and every kind of setting.
            var sorter = Window(page, "Sortierer", 500, 30, 540, 560, "Sortiert · 3 Ausgänge");
            room = sorter.BodySize;
            glass = CasingKit.Pane(sorter.Main, "Glas", 0, 0, room.x, 226);
            var pipe = CasingGauges.Path(glass.rectTransform, "Rohr", 20, 16, room.x - 40, 194, CasingKit.Track, false, 10);
            var flow = CasingGauges.Path(glass.rectTransform, "Fluss", 20, 16, room.x - 40, 194, CasingKit.Readout, true, 4);
            float[] xs = { .5f, .5f, .14f, .14f };
            float[] ys = { .12f, .5f, .5f, .86f };
            for (int i = 0; i < xs.Length; i++) { pipe.Shape.SetPoint(i, xs[i], ys[i]); flow.Shape.SetPoint(i, xs[i], ys[i]); }
            var right = CasingGauges.Path(glass.rectTransform, "Rohr rechts", 20, 16, room.x - 40, 194, CasingKit.Track, false, 10);
            right.Shape.SetPoint(0, .5f, .5f);
            right.Shape.SetPoint(1, .86f, .5f);
            right.Shape.SetPoint(2, .86f, .86f);
            var middle = CasingGauges.Path(glass.rectTransform, "Rohr Mitte", 20, 16, room.x - 40, 194, CasingKit.Track, false, 10);
            middle.Shape.SetPoint(0, .5f, .5f);
            middle.Shape.SetPoint(1, .5f, .86f);
            float span = room.x - 40;
            CasingGauges.Node(glass.rectTransform, "Eingang", 20 + span * .5f - 26, 12, 52, IconKit.Get(Icon.Collector));
            CasingGauges.Node(glass.rectTransform, "A", 20 + span * .14f - 22, 16 + 194 * .86f - 26, 44, IconKit.Get(Icon.Gem));
            CasingGauges.Node(glass.rectTransform, "B", 20 + span * .5f - 22, 16 + 194 * .86f - 26, 44, IconKit.Get(Icon.Gem));
            CasingGauges.Node(glass.rectTransform, "C", 20 + span * .86f - 22, 16 + 194 * .86f - 26, 44, IconKit.Get(Icon.ActFlow));
            var scale = CasingGauges.Scale(glass.rectTransform, "Skala", room.x - 40, 20, 26, 110);
            scale.Set(.62f);
            float y = 234;
            var mode = CasingControls.Switch(sorter.Main, "Modus", 0, y, room.x, CasingKit.Row, 2, _ => { });
            mode.SetText(0, "Sortieren");
            mode.SetText(1, "Splitten");
            mode.Set(0);
            y += CasingKit.Row + 6;
            float half = (room.x - CasingKit.Gap) * .5f;
            CasingControls.Dropdown(sorter.Main, "Ausgang A", 0, y, half, CasingKit.Row, "A").Write("Eisenerz");
            CasingControls.Dropdown(sorter.Main, "Ausgang B", half + CasingKit.Gap, y, half, CasingKit.Row, "B").Write("Kupfererz");
            y += CasingKit.Row + 6;
            CasingKit.Text(sorter.Main, "Takt", 6, y, 120, 36, 15, CasingKit.Cream, TextRole.Value, true).text = "Takt";
            var step = CasingControls.Stepper(sorter.Main, "Taktwert", 70, y, 150, 36, null, null);
            step.Write("4 m³/s");
            CasingKit.Text(sorter.Main, "Rest", 244, y, 120, 36, 15, CasingKit.Cream, TextRole.Value, true).text = "Rest durchlassen";
            CasingControls.Toggle(sorter.Main, "Schalter an", 392, y + 6, null).Set(true);
            CasingControls.Toggle(sorter.Main, "Schalter aus", 446, y + 6, null).Set(false);
            y += 44;
            CasingKit.Text(sorter.Main, "Lautstärke", 6, y, 120, 28, 15, CasingKit.Cream, TextRole.Value, true).text = "Menge";
            CasingControls.Slider(sorter.Main, "Schieber", 70, y + 2, 240, 24, 0, 1, false, null).SetValueWithoutNotify(.64f);
            var field = CasingControls.Field(sorter.Main, "Name", 326, y - 2, room.x - 326, 32, 24, out var hint);
            hint.text = "Name eingeben";
            field.SetTextWithoutNotify(string.Empty);
            keyY = room.y - CasingKit.KeyHeight;
            CasingControls.Key(sorter.Main, "Aus", 0, keyY, half, CasingKit.KeyHeight, null).SetText("Ausschalten");
            var open = CasingControls.Key(sorter.Main, "Karte", half + CasingKit.Gap, keyY, half, CasingKit.KeyHeight, null, KeyLook.Primary);
            open.SetText("Ziel verbinden");
            open.SetKeyCap("E");

            // Small parts in each state.
            var parts = Card(page, "Zustände", 1064, 30, 196, 560);
            var off = CasingControls.Key(parts, "Gesperrt", 16, 20, 164, CasingKit.KeyHeight, null);
            off.SetText("Gesperrt");
            off.Button.interactable = false;
            off.Plate.color = CasingKit.KeyOff;
            var hover = CasingControls.Key(parts, "Zeiger", 16, 74, 164, CasingKit.KeyHeight, null);
            hover.SetText("Zeiger darauf");
            hover.Plate.color = CasingKit.KeyHover;
            var down = CasingControls.Key(parts, "Gedrückt", 16, 128, 164, CasingKit.KeyHeight, null, KeyLook.Primary);
            down.SetText("Gedrückt");
            down.Plate.color = CasingKit.KeyDown;
            var glyphs = new[] { CasingGlyph.Back, CasingGlyph.More, CasingGlyph.Cross, CasingGlyph.Plus };
            for (int i = 0; i < glyphs.Length; i++) CasingControls.Glyph(parts, "Symbol", 16 + i * 42, 186, 36, glyphs[i], null);
            var small = CasingKit.Pane(parts, "Glas", 16, 236, 164, 300, false);
            var lamps = new[] { CasingKit.LampOk, CasingKit.LampWarn, CasingKit.LampFault, CasingKit.Track };
            for (int i = 0; i < lamps.Length; i++) CasingKit.SetLamp(CasingKit.Lamp(small.rectTransform, "Lampe", 14 + i * 36, 14), lamps[i], false);
            var half180 = CasingGauges.Dial(small.rectTransform, "Halb", 22, 40, 120, 112, 7, 180, 20);
            half180.Fill = CasingKit.LampWarn;
            half180.Set(.82f, "82", "%", "Füllung");
            CasingGauges.Bar(small.rectTransform, "Stufen", 14, 160, 136, 10, 5, CasingKit.LampOk).Set(.6f);
            CasingGauges.Bar(small.rectTransform, "Fluss", 14, 180, 136, 10, 1, CasingKit.Readout).Set(.35f);
            var read = CasingGauges.Readout(small.rectTransform, "Wert", 14, 200, 136, 30);
            read.Set("1 240", "m³", "Geliefert");
            var (frame, tick) = CasingControls.Check(small.rectTransform, "Haken", 14, 262);
            CasingControls.SetCheck(frame, tick, true);
            CasingControls.Check(small.rectTransform, "Leer", 46, 262);
            CasingGauges.SetPips(CasingGauges.Pips(parts, "Stufe", 16, 226, 72, 6, 3), 2, 3);
        }

        private static void Lists(RectTransform page)
        {
            // A list that is open under its row.
            var sender = Window(page, "Drohnensender", 30, 30, 600, 460, "Wartet auf Ladung · Stufe 1 von 3");
            Vector2 room = sender.BodySize;
            var glass = CasingKit.Pane(sender.Main, "Glas", 0, 0, room.x, 216);
            var pipe = CasingGauges.Path(glass.rectTransform, "Weg", 70, 40, room.x - 140, 60, CasingKit.Track, false, 6);
            var flow = CasingGauges.Path(glass.rectTransform, "Flug", 70, 40, room.x - 140, 60, CasingKit.Readout, true, 3);
            pipe.Shape.SetPoint(0, 0, .5f);
            pipe.Shape.SetPoint(1, 1, .5f);
            flow.Shape.SetPoint(0, 0, .5f);
            flow.Shape.SetPoint(1, 1, .5f);
            CasingGauges.Node(glass.rectTransform, "Sender", 30, 30, 80, IconKit.Get(Icon.Building));
            CasingGauges.Node(glass.rectTransform, "Drohne", room.x * .5f - 32, 38, 64, IconKit.Get(Icon.Drone));
            CasingGauges.Node(glass.rectTransform, "Empfänger", room.x - 110, 30, 80, IconKit.Get(Icon.Building));
            var charge = CasingKit.Tile(glass.rectTransform, "Ladung", 12, 150, room.x - 24, 54);
            CasingKit.Text(charge.rectTransform, "Name", 14, 0, 100, 54, 15, CasingKit.Cream, TextRole.Value, true).text = "Ladung";
            CasingGauges.Bar(charge.rectTransform, "Balken", 96, 20, room.x - 24 - 96 - 150, 14, 10, CasingKit.Readout).Set(.3f);
            CasingGauges.Readout(charge.rectTransform, "Wert", room.x - 24 - 140, 12, 126, 22, TextAlignmentOptions.MidlineRight, false).Set("6", "/ 20 m³");
            float half = (room.x - CasingKit.Gap) * .5f;
            string[] starts = { "Bei voller Ladung", "Ab halber Ladung", "Alle 30 Sekunden", "Nur von Hand" };
            var start = CasingControls.Dropdown(sender.Main, "Start", 0, 224, half, CasingKit.Row, "Start");
            start.Bind(() => starts.Length, i => starts[i], () => 0, _ => { });
            CasingControls.Dropdown(sender.Main, "Material", half + CasingKit.Gap, 224, half, CasingKit.Row, "Material").Write("Alles");
            float keyY = room.y - CasingKit.KeyHeight;
            CasingControls.Key(sender.Main, "Aus", 0, keyY, half, CasingKit.KeyHeight, null).SetText("Ausschalten");
            var build = CasingControls.Key(sender.Main, "Bauen", half + CasingKit.Gap, keyY, half, CasingKit.KeyHeight, null, KeyLook.Primary);
            build.SetText("Empfänger bauen");
            build.SetKeyCap("E");
            Canvas.ForceUpdateCanvases();
            start.Open();

            // A page that picks several entries.
            var pick = Window(page, "Drohnensender 2", 660, 30, 600, 460, "Wartet auf Ladung · Stufe 1 von 3");
            var chooser = new CasingPick(pick);
            chooser.Open("Material auswählen", Ores.Length, i => Ores[i], i => IconKit.Get(Icon.Gem), i => i == 0 || i == 2, (_, _) => { });

            // The same page for one choice, in a narrow window.
            var one = Window(page, "Empfänger wählen", 660, 510, 360, 200, null);
            new CasingPick(one).Open("Empfänger", 2, i => i == 0 ? "Empfänger Nord" : "Empfänger Kanone", null, i => i == 1, (_, _) => { }, true);
        }

        private static void Key(RectTransform parent, string name, float x, float y, float w, float h, Sprite sprite, string text, Color colour)
        {
            var image = CasingKit.Box(parent, x, y, w, h, Color.white);
            image.name = name;
            CasingKit.Slice(image, sprite);
            CasingKit.Text(image.rectTransform, "Text", 0, 0, w, h - 3, 17, colour, TextRole.Value, true, TextAlignmentOptions.Center).text = text;
        }
    }
}
