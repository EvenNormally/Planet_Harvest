using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Characters;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Character screen (title screen "Charakter", inventory tab "Charakter"): choice of the five playable miners on the
    /// left with the player's face presets, a live 3D preview in the middle (render texture of
    /// <see cref="CharacterPreview"/>, drag turns, wheel zooms, helmet close-up) with the face templates below, and the
    /// pixel face editor on the right. Everything edits a draft; "Übernehmen" hands it to <see cref="CharacterProfile"/>
    /// (saved, sent to the crew), "Abbrechen" and Esc drop it, "Zurücksetzen" brings back the character's own face.
    /// "Gehäuse" look: figures, faces, templates and colours lie open as tiles on glass, nothing is paged through.
    /// Purely cosmetic: nothing here touches the world, physics or the expedition save.
    /// </summary>
    public sealed class CharacterScreen : MonoBehaviour
    {
        public enum Tool { Brush, Eraser }

        private const float Width = 1160, Height = 660, BodyHeight = Height - CasingFrame.PlainHead - CasingKit.Gap - CasingKit.Pad;
        private const float LeftWidth = 260, MiddleX = LeftWidth + CasingKit.Gap, MiddleWidth = 400, RightX = MiddleX + MiddleWidth + CasingKit.Gap;
        private const float RightWidth = Width - CasingKit.Pad * 2 - RightX, Cell = 26, GridX = 18, GridY = 40;
        private const int UndoDepth = 64;

        private EarthMining mining;
        private CasingWindow window;
        private RectTransform left, grid, previewRect, hueRect, shadeRect;
        private Canvas canvas;
        private CharacterPreview preview;
        private RawImage previewImage, faceImage, customSwatch, shadeImage;
        private Image hover;
        private Texture2D faceTexture, hueTexture, shadeTexture;
        private readonly Color32[] faceBuffer = new Color32[PixelFace.PixelCount];
        private readonly Color32[] shadeBuffer = new Color32[64];
        private TextMeshProUGUI chooseHeading, cosmetic, presetHeading, faceHeading, templateHeading, colours, message, keys;
        private readonly List<(TextMeshProUGUI label, string key)> captions = new List<(TextMeshProUGUI, string)>();
        private readonly List<(CasingKey control, string key)> keyCaptions = new List<(CasingKey, string)>();

        private readonly StationTile[] characterTiles = new StationTile[CharacterLook.CharacterCount];
        private readonly TextMeshProUGUI[] characterNames = new TextMeshProUGUI[CharacterLook.CharacterCount];
        private readonly TextMeshProUGUI[] characterNotes = new TextMeshProUGUI[CharacterLook.CharacterCount];
        private readonly StationTile[] presetTiles = new StationTile[CharacterProfile.PresetCount];
        private readonly TextMeshProUGUI[] presetLabels = new TextMeshProUGUI[CharacterProfile.PresetCount];
        private readonly Texture2D[] presetTextures = new Texture2D[CharacterProfile.PresetCount];
        private readonly List<Texture2D> templateTextures = new List<Texture2D>();
        private readonly Image[] swatchLights = new Image[FaceTemplates.Palette.Length + 1];
        private CasingSwitch toolSwitch;
        private CasingKey closeUpKey;

        private readonly List<PixelFace> undo = new List<PixelFace>(UndoDepth);
        private readonly List<PixelFace> redo = new List<PixelFace>(UndoDepth);
        private CharacterLook draft;
        private int shownCharacter = -1, shownRevision = -1, presetSlot, language = -1, shownHints = -1;
        private float customHue = .55f, customSaturation = .8f, customValue = 1;
        private bool open, painting, turning;
        private Vector2 lastMouse;

        /// <summary>The look being edited (tests).</summary>
        public CharacterLook Draft => draft;
        public Tool CurrentTool { get; private set; }
        public Color32 CurrentColor { get; private set; } = FaceTemplates.Cyan;
        public bool IsOpen => open;
        public CharacterPreview Preview => preview;
        public int PresetSlot => presetSlot;
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public string Message => message ? message.text : string.Empty;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            canvas = screen.GetComponentInParent<Canvas>();
            Build(screen);
        }

        // ------------------------------------------------------------------ building

        private void Build(RectTransform screen)
        {
            window = CasingFrame.Window(screen, "Charakter", new Vector2(Width, Height), WindowPlace.Centre, Cancel);
            left = CasingKit.Pane(window.Main, "Figuren", 0, 0, LeftWidth, BodyHeight, false).rectTransform;
            BuildCharacters();
            BuildPresets();
            BuildPreview();
            BuildTemplates();
            BuildEditor();
            BuildFooter();
        }

        private static TextMeshProUGUI Heading(RectTransform parent, float x, float y, float w) =>
            CasingKit.Text(parent, "Überschrift", x, y, w, 24, 15, CasingKit.Dim, TextRole.Heading, true);

        private CasingKey Key(RectTransform parent, string name, float x, float y, float w, float h, UnityEngine.Events.UnityAction action, string caption,
            KeyLook look = KeyLook.Plain, ButtonVoice voice = ButtonVoice.Click, float size = 14)
        {
            var key = CasingControls.Key(parent, name, x, y, w, h, action, look, voice, size);
            if (caption != null) keyCaptions.Add((key, caption));
            return key;
        }

        private void BuildCharacters()
        {
            chooseHeading = Heading(left, 16, 10, LeftWidth - 32);
            for (int i = 0; i < characterTiles.Length; i++)
            {
                int index = i;
                var tile = new StationTile(left, "Figur " + (i + 1), 10, 40 + i * 51, LeftWidth - 20, 48, () => ChooseCharacter(index), null, ButtonVoice.Tab);
                CasingKit.Picture(tile.Rect, "Anzugfarbe", CasingArt.Light, 11, 12, 24, 24, Suit(index));
                characterNames[i] = CasingKit.Text(tile.Rect, "Name", 46, 2, LeftWidth - 76, 18, 15, CasingKit.Cream, TextRole.Value, true);
                characterNotes[i] = CasingKit.Text(tile.Rect, "Beschreibung", 46, 19, LeftWidth - 72, 28, 11, CasingKit.Dim, TextRole.Hint, false,
                    TextAlignmentOptions.TopLeft);
                characterTiles[i] = tile;
            }
        }

        private void BuildPresets()
        {
            const float half = (LeftWidth - 28) * .5f;
            presetHeading = Heading(left, 16, 298, LeftWidth - 32);
            for (int i = 0; i < presetTiles.Length; i++)
            {
                int index = i;
                var tile = new StationTile(left, "Platz " + (i + 1), 10 + (i % 2) * (half + 8), 324 + (i / 2) * 38, half, 34, () => ChoosePreset(index), null,
                    ButtonVoice.Tab);
                presetLabels[i] = CasingKit.Text(tile.Rect, "Nummer", 12, 0, 26, 34, 15, CasingKit.Cream, TextRole.Value, true);
                var frame = CasingKit.Sunk(tile.Rect, "Gesichtsrahmen", 42, 5, 64, 24);
                presetTextures[i] = FaceTexture("Platz " + (i + 1));
                Raw(frame.rectTransform, "Gesicht", 4, 2, 56, 20, presetTextures[i]);
                presetTiles[i] = tile;
            }
            Key(left, "Gesicht:Speichern", 10, 480, half, 36, SavePreset, "char.presetSave");
            Key(left, "Gesicht:Löschen", 18 + half, 480, half, 36, DeletePreset, "char.presetDelete");
            cosmetic = CasingKit.Text(left, "Hinweis", 16, 524, LeftWidth - 32, 42, 12, CasingKit.Dim, TextRole.Hint);
        }

        private void BuildPreview()
        {
            const float half = (MiddleWidth - CasingKit.Gap) * .5f;
            var panel = CasingKit.Pane(window.Main, "Vorschau", MiddleX, 0, MiddleWidth, 330, false);
            previewRect = panel.rectTransform;
            panel.raycastTarget = true;
            var models = mining && mining.Elevator ? mining.Elevator.Models : null;
            preview = CharacterPreview.Create(models, CharacterProfile.Current.Look);
            preview.transform.SetParent(transform, true);
            previewImage = Raw(previewRect, "Figur", 4, 4, MiddleWidth - 8, 320, preview.Texture);
            keys = CasingKit.Text(previewRect, "Tasten", 14, 292, MiddleWidth - 28, 32, 12, CasingKit.Dim, TextRole.Hint);
            closeUpKey = Key(window.Main, "Ansicht:Nah", MiddleX, 338, half, 36, ToggleCloseUp, null, KeyLook.Plain, ButtonVoice.None);
            Key(window.Main, "Ansicht:Zurück", MiddleX + half + CasingKit.Gap, 338, half, 36, () => preview.ResetView(), "char.resetView");
        }

        private void BuildTemplates()
        {
            // Twelve faces for everybody and the earned ones (Progression/Rewards) at the end of each row.
            const int across = 5, free = across - 1;
            const float top = 382, wide = (MiddleWidth - 20 - (across - 1) * 6) / across;
            var glass = CasingKit.Pane(window.Main, "Vorlagen", MiddleX, top, MiddleWidth, BodyHeight - top, false).rectTransform;
            templateHeading = Heading(glass, 16, 8, MiddleWidth - 32);
            int count = FaceTemplates.All.Length;
            for (int i = 0; i < count + FaceTemplates.Earned.Length; i++)
            {
                int reward = i - count;
                var template = reward < 0 ? FaceTemplates.All[i] : FaceTemplates.Earned[reward];
                int column = reward < 0 ? i % free : free, line = reward < 0 ? i / free : reward;
                var tile = new StationTile(glass, "Vorlage " + template.Key, 10 + column * (wide + 6), 36 + line * 51, wide, 47, () =>
                {
                    if (reward < 0 || Rewards.FaceUnlocked(reward)) ApplyTemplate(template);
                    else Say(Localization.Format("face.locked", Localization.Text(Achievements.TitleKey(Rewards.FaceDeed(reward)))));
                }, null, ButtonVoice.Click);
                var texture = FaceTexture(template.Key);
                Write(texture, template.Create());
                templateTextures.Add(texture);
                var picture = Raw(tile.Rect, "Vorlage", (wide - 38) * .5f, 5, 38, 24, texture);
                var label = CasingKit.Text(tile.Rect, "Name", 3, 30, wide - 6, 15, 11, CasingKit.Cream, TextRole.Caption, false, TextAlignmentOptions.Center);
                label.enableAutoSizing = true;
                label.fontSizeMin = 9;
                label.fontSizeMax = 11;
                captions.Add((label, template.NameKey));
                if (reward < 0) continue;
                earnedPictures[reward] = picture;
                earnedNames[reward] = label;
            }
        }

        private readonly RawImage[] earnedPictures = new RawImage[FaceTemplates.Earned.Length];
        private readonly TextMeshProUGUI[] earnedNames = new TextMeshProUGUI[FaceTemplates.Earned.Length];

        /// <summary>Faces that are not earned yet stand there dimmed; a press says what brings them.</summary>
        private void ShowEarned()
        {
            for (int i = 0; i < earnedPictures.Length; i++)
            {
                bool there = Rewards.FaceUnlocked(i);
                earnedPictures[i].color = there ? Color.white : new Color(1, 1, 1, .25f);
                earnedNames[i].color = there ? CasingKit.Cream : CasingKit.Dim;
            }
        }

        private void BuildEditor()
        {
            const float gridWidth = PixelFace.Width * Cell, gridHeight = PixelFace.Height * Cell, inner = RightWidth - 24;
            var glass = CasingKit.Pane(window.Main, "Editor", RightX, 0, RightWidth, BodyHeight - CasingKit.KeyHeight - CasingKit.Gap, false).rectTransform;
            faceHeading = Heading(glass, 18, 8, 250);
            colours = CasingKit.Text(glass, "Farbenzahl", RightWidth - 178, 9, 160, 22, 14, CasingKit.Readout, TextRole.Caption, true,
                TextAlignmentOptions.MidlineRight);

            CasingKit.Sunk(glass, "Visier", GridX - 6, GridY - 6, gridWidth + 12, gridHeight + 12);
            var cells = Raw(glass, "Raster", GridX, GridY, gridWidth, gridHeight, CellTexture());
            cells.uvRect = new Rect(0, 0, PixelFace.Width, PixelFace.Height);
            grid = cells.rectTransform;
            faceTexture = FaceTexture("Editor");
            faceImage = Raw(grid, "Gesicht", 0, 0, gridWidth, gridHeight, faceTexture);
            hover = CasingKit.Box(grid, 0, 0, Cell, Cell, CasingKit.Cream);
            hover.name = "Zeiger";
            hover.sprite = CasingArt.Ring;
            hover.type = Image.Type.Sliced;
            hover.pixelsPerUnitMultiplier = 2.2f;
            hover.gameObject.SetActive(false);

            float y = GridY + gridHeight + 14;
            toolSwitch = CasingControls.Switch(glass, "Werkzeug", 12, y, 188, 38, 2, index => SetTool(index == 0 ? Tool.Brush : Tool.Eraser));
            captions.Add((toolSwitch.Labels[0], "face.brush"));
            captions.Add((toolSwitch.Labels[1], "face.eraser"));
            const float step = (inner - 188 - 16) * .5f, third = (inner - 16) / 3;
            Key(glass, "Gesicht:Rückgängig", 208, y, step, 38, Undo, "face.undo");
            Key(glass, "Gesicht:Wiederholen", 216 + step, y, step, 38, Redo, "face.redo");
            y += 46;
            Key(glass, "Gesicht:Leeren", 12, y, third, 36, ClearFace, "face.clear");
            Key(glass, "Gesicht:Spiegeln", 20 + third, y, third, 36, MirrorFace, "face.mirror");
            Key(glass, "Gesicht:Zentrieren", 28 + third * 2, y, third, 36, CenterFace, "face.center");

            y += 46;
            for (int i = 0; i < swatchLights.Length; i++)
            {
                int index = i;
                bool custom = i == FaceTemplates.Palette.Length;
                float x = GridX + i * 42;
                var tile = new StationTile(glass, custom ? "Eigene Farbe" : "Farbe " + FaceTemplates.PaletteKeys[i], x, y, 36, 36, () => PickSwatch(index), null,
                    ButtonVoice.Click);
                var paint = Raw(tile.Rect, "Farbe", 6, 6, 24, 24, Texture2D.whiteTexture);
                if (custom) customSwatch = paint;
                else paint.color = FaceTemplates.Palette[i];
                // Light strip under the chosen colour (a frame would vanish beside a cyan or white one).
                swatchLights[i] = CasingKit.Box(glass, x + 3, y + 39, 30, 3, CasingKit.Readout);
                swatchLights[i].name = "Leuchte";
                swatchLights[i].gameObject.SetActive(!custom && PixelFace.Same(FaceTemplates.Palette[i], CurrentColor));
            }

            y += 48;
            hueTexture = new Texture2D(64, 1, TextureFormat.RGBA32, false) { name = "Farbton", wrapMode = TextureWrapMode.Clamp };
            var hues = new Color32[64];
            for (int i = 0; i < hues.Length; i++) hues[i] = Color.HSVToRGB(i / 63f, .85f, 1);
            hueTexture.SetPixels32(hues);
            hueTexture.Apply(false, true);
            var hue = Raw(glass, "Farbton", GridX, y, gridWidth, 16, hueTexture);
            hue.raycastTarget = true;
            hueRect = hue.rectTransform;
            shadeTexture = new Texture2D(64, 1, TextureFormat.RGBA32, false) { name = "Helligkeit", wrapMode = TextureWrapMode.Clamp };
            shadeImage = Raw(glass, "Helligkeit", GridX, y + 20, gridWidth, 16, shadeTexture);
            shadeImage.raycastTarget = true;
            shadeRect = shadeImage.rectTransform;
            RefreshShade();

            message = CasingKit.Text(glass, "Meldung", GridX, y + 39, gridWidth, 24, 13, CasingKit.LampOk, TextRole.Hint);
        }

        private void BuildFooter()
        {
            const float third = (RightWidth - CasingKit.Gap * 2) / 3, y = BodyHeight - CasingKit.KeyHeight;
            Key(window.Main, "Figur:Zurücksetzen", RightX, y, third, CasingKit.KeyHeight, ResetFace, "char.reset", size: 16);
            Key(window.Main, "Figur:Abbrechen", RightX + third + CasingKit.Gap, y, third, CasingKit.KeyHeight, Cancel, "char.cancel", KeyLook.Plain,
                ButtonVoice.Back, 16);
            Key(window.Main, "Figur:Übernehmen", RightX + (third + CasingKit.Gap) * 2, y, third, CasingKit.KeyHeight, Apply, "char.apply", KeyLook.Primary,
                size: 16);
        }

        // The figure is turned and zoomed with the mouse on every device.
        private static readonly string MouseDrag = "[" + InputHints.Short("<Mouse>/leftButton") + "]", MouseZoom = "[" + InputHints.Short("<Mouse>/scroll") + "]";
        private static readonly string[] NameKeys = { "char.orange", "char.blue", "char.yellow", "char.green", "char.red" };
        private static readonly string[] NoteKeys = { "char.orange.desc", "char.blue.desc", "char.yellow.desc", "char.green.desc", "char.red.desc" };

        private static Color Suit(int index) => index switch
        {
            0 => new Color32(232, 116, 42, 255), 1 => new Color32(125, 166, 210, 255), 2 => new Color32(242, 174, 28, 255), 3 => new Color32(124, 154, 76, 255),
            _ => new Color32(194, 36, 42, 255)
        };

        private static RawImage Raw(RectTransform parent, string name, float x, float y, float w, float h, Texture texture)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private static Texture2D FaceTexture(string name) =>
            new Texture2D(PixelFace.Width, PixelFace.Height, TextureFormat.RGBA32, false, false)
            {
                name = "Pixelgesicht " + name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };

        /// <summary>One editor cell: dark LED with a darker gap, repeated 16 × 10 by the raw image's uv rect.</summary>
        private Texture2D CellTexture()
        {
            const int size = 14;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rasterzelle", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = x == 0 || y == 0 ? CasingKit.Slot : CasingKit.GlassTile;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            templateTextures.Add(texture);
            return texture;
        }

        private readonly Color32[] miniBuffer = new Color32[PixelFace.PixelCount];

        private void Write(Texture2D texture, PixelFace face)
        {
            if (face == null)
            {
                for (int i = 0; i < miniBuffer.Length; i++) miniBuffer[i] = default;
            }
            else face.WriteTexture(miniBuffer);
            texture.SetPixels32(miniBuffer);
            texture.Apply(false, false);
        }

        // ------------------------------------------------------------------ opening, closing

        private void LateUpdate()
        {
            bool wanted = mining && mining.Menu == FieldMenu.Character;
            if (wanted != open)
            {
                open = wanted;
                if (!open) window.Reset();
                window.Root.gameObject.SetActive(open);
                preview.Show(open);
                if (open) Begin();
                else End();
            }
            if (!open) return;
            Translate();
            ReadPointer();
            ShowDraft();
        }

        private void Begin()
        {
            draft = CharacterProfile.Current.Look.Clone();
            undo.Clear();
            redo.Clear();
            shownCharacter = shownRevision = -1;
            presetSlot = Mathf.Max(0, CharacterProfile.Current.ActivePreset);
            painting = turning = false;
            preview.ResetView();
            SetTool(Tool.Brush);
            Say(string.Empty);
            RefreshPresets();
            ShowEarned();
            language = -1;
        }

        private void End()
        {
            painting = turning = false;
            draft = null;
            // the preview drops back to the saved look
            preview.Apply(CharacterProfile.Current.Look);
        }

        private void Translate()
        {
            if (language == Localization.Revision && shownHints == InputHints.Revision) return;
            language = Localization.Revision;
            shownHints = InputHints.Revision;
            window.SetTitle(Localization.Text("char.heading"));
            chooseHeading.text = Localization.Text("char.choose");
            presetHeading.text = Localization.Text("char.presets");
            faceHeading.text = Localization.Text("char.face");
            templateHeading.text = Localization.Text("char.templates");
            cosmetic.text = Localization.Text("char.cosmetic");
            keys.text = UiText.Keys(Localization.Format("field.keysCharacter", MenuKeys.Of(GuideKey.Pause), MouseDrag, MouseZoom));
            for (int i = 0; i < characterNames.Length; i++)
            {
                characterNames[i].text = Localization.Text(NameKeys[i]);
                characterNotes[i].text = Localization.Text(NoteKeys[i]);
            }
            foreach (var (label, key) in captions) label.text = Localization.Text(key);
            foreach (var (control, key) in keyCaptions) control.SetText(Localization.Text(key));
            closeUpKey.SetText(Localization.Text(preview.CloseUp ? "char.fullView" : "char.closeUp"));
            shownRevision = -1;
        }

        // ------------------------------------------------------------------ input

        private bool Local(RectTransform rect, Vector2 screen, out Vector2 local)
        {
            var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, camera, out local) && rect.rect.Contains(local);
        }

        private void ReadPointer()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 at = mouse.position.ReadValue();
            bool left = mouse.leftButton.isPressed, right = mouse.rightButton.isPressed;
            bool leftDown = mouse.leftButton.wasPressedThisFrame, rightDown = mouse.rightButton.wasPressedThisFrame;

            // face grid: paint with the left button (eraser tool: erase), erase with the right one; a drag is one undo step
            bool overGrid = GridCell(at, out int cx, out int cy);
            hover.gameObject.SetActive(overGrid);
            if (overGrid) hover.rectTransform.anchoredPosition = new Vector2(cx * Cell, -cy * Cell);
            if ((leftDown || rightDown) && overGrid)
            {
                painting = true;
                Remember();
            }
            if (painting && !left && !right) painting = false;
            if (painting && overGrid)
            {
                bool erase = right || CurrentTool == Tool.Eraser;
                if (erase) draft.Face.Erase(cx, cy);
                else if (!draft.Face.Set(cx, cy, CurrentColor) && !draft.Face.CanUse(CurrentColor))
                    Say(Localization.Format("face.paletteFull", PixelFace.MaxColors));
            }

            // colour strips
            if (left && Local(hueRect, at, out var hueAt))
            {
                customHue = Mathf.Clamp01(hueAt.x / hueRect.rect.width + hueRect.pivot.x);
                RefreshShade();
                PickSwatch(swatchLights.Length - 1);
            }
            else if (left && Local(shadeRect, at, out var shadeAt))
            {
                float t = Mathf.Clamp01(shadeAt.x / shadeRect.rect.width + shadeRect.pivot.x);
                ShadeAt(t, out customSaturation, out customValue);
                PickSwatch(swatchLights.Length - 1);
            }

            // preview: drag turns, wheel zooms
            bool overPreview = Local(previewRect, at, out _);
            if (leftDown && overPreview) turning = true;
            if (!left) turning = false;
            if (turning) preview.Rotate((at.x - lastMouse.x) * .45f);
            float wheel = mouse.scroll.ReadValue().y;
            if (overPreview && Mathf.Abs(wheel) > .01f) preview.Zoom(Mathf.Sign(wheel) * .35f);
            lastMouse = at;

            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.leftCommandKey.isPressed))
            {
                if (keyboard.zKey.wasPressedThisFrame) { if (keyboard.leftShiftKey.isPressed) Redo(); else Undo(); }
                if (keyboard.yKey.wasPressedThisFrame) Redo();
            }
        }

        private bool GridCell(Vector2 screen, out int x, out int y)
        {
            x = y = -1;
            if (!Local(grid, screen, out var local)) return false;
            // the grid's pivot is its top left corner: local x runs 0..w to the right, y 0..-h downwards
            x = Mathf.FloorToInt(local.x / Cell);
            y = Mathf.FloorToInt(-local.y / Cell);
            return PixelFace.InRange(x, y);
        }

        // ------------------------------------------------------------------ editing (public for tests)

        public void ChooseCharacter(int character)
        {
            if (draft == null || !CharacterLook.ValidCharacter(character) || character == draft.Character) return;
            // a face still equal to the old character's own face follows the new character
            if (draft.Face.Equals(FaceTemplates.Default(draft.Character)))
            {
                Remember();
                draft.Face.CopyFrom(FaceTemplates.Default(character));
            }
            draft.SetCharacter(character);
        }

        public void SetTool(Tool tool)
        {
            CurrentTool = tool;
            toolSwitch.Set((int)tool);
        }

        /// <summary>Paints (or erases) one pixel as one undo step.</summary>
        public bool Paint(int x, int y, bool erase = false)
        {
            if (draft == null || !PixelFace.InRange(x, y)) return false;
            var before = draft.Face.Clone();
            bool changed = erase ? draft.Face.Erase(x, y) : draft.Face.Set(x, y, CurrentColor);
            if (changed) Push(before);
            return changed;
        }

        public void PickColor(Color32 color)
        {
            color.a = 255;
            CurrentColor = color;
            if (CurrentTool == Tool.Eraser) SetTool(Tool.Brush);
            for (int i = 0; i < swatchLights.Length; i++)
            {
                bool custom = i == swatchLights.Length - 1;
                bool chosen = custom ? !IsPalette(color) : PixelFace.Same(FaceTemplates.Palette[i], color);
                swatchLights[i].gameObject.SetActive(chosen);
            }
        }

        private static bool IsPalette(Color32 color)
        {
            foreach (var p in FaceTemplates.Palette) if (PixelFace.Same(p, color)) return true;
            return false;
        }

        private void PickSwatch(int index)
        {
            if (index < FaceTemplates.Palette.Length) PickColor(FaceTemplates.Palette[index]);
            else
            {
                Color32 custom = Color.HSVToRGB(customHue, customSaturation, customValue);
                customSwatch.color = (Color)custom;
                PickColor(custom);
            }
        }

        private void RefreshShade()
        {
            for (int i = 0; i < shadeBuffer.Length; i++)
            {
                ShadeAt(i / (shadeBuffer.Length - 1f), out float s, out float v);
                shadeBuffer[i] = Color.HSVToRGB(customHue, s, v);
            }
            shadeTexture.SetPixels32(shadeBuffer);
            shadeTexture.Apply(false, false);
        }

        /// <summary>Shade strip: pale on the left, full colour in the middle, dark on the right.</summary>
        private static void ShadeAt(float t, out float saturation, out float value)
        {
            saturation = t < .5f ? Mathf.Lerp(.12f, 1, t * 2) : 1;
            value = t < .5f ? 1 : Mathf.Lerp(1, .38f, (t - .5f) * 2);
        }

        public void ApplyTemplate(FaceTemplates.Template template)
        {
            if (draft == null || template == null) return;
            var face = template.Create();
            if (face.Equals(draft.Face)) return;
            Remember();
            draft.Face.CopyFrom(face);
        }

        public void ClearFace() => Edit(f => { f.Clear(); return true; });
        public void MirrorFace() => Edit(f => { f.MirrorHorizontal(); return true; });
        public void CenterFace() => Edit(f => f.Center());

        private void Edit(System.Func<PixelFace, bool> change)
        {
            if (draft == null) return;
            var before = draft.Face.Clone();
            if (change(draft.Face) && !before.Equals(draft.Face)) Push(before);
        }

        /// <summary>Remembers the current face before a change (paint strokes, templates).</summary>
        private void Remember() => Push(draft.Face.Clone());

        private void Push(PixelFace before)
        {
            if (undo.Count > 0 && undo[undo.Count - 1].Equals(before) && before.Equals(draft.Face)) return;
            if (undo.Count == UndoDepth) undo.RemoveAt(0);
            undo.Add(before);
            redo.Clear();
        }

        public void Undo()
        {
            if (draft == null) return;
            // a stroke that changed nothing leaves an equal state behind: skip those
            while (undo.Count > 0)
            {
                var previous = undo[undo.Count - 1];
                undo.RemoveAt(undo.Count - 1);
                if (previous.Equals(draft.Face)) continue;
                redo.Add(draft.Face.Clone());
                draft.Face.CopyFrom(previous);
                return;
            }
        }

        public void Redo()
        {
            if (draft == null || redo.Count == 0) return;
            var next = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            undo.Add(draft.Face.Clone());
            draft.Face.CopyFrom(next);
        }

        public void ResetFace()
        {
            if (draft == null) return;
            var face = FaceTemplates.Default(draft.Character);
            if (face.Equals(draft.Face)) return;
            Remember();
            draft.Face.CopyFrom(face);
        }

        private void ToggleCloseUp()
        {
            preview.SetCloseUp(!preview.CloseUp);
            UiSound.Toggle(preview.CloseUp);
            closeUpKey.SetText(Localization.Text(preview.CloseUp ? "char.fullView" : "char.closeUp"));
        }

        // ------------------------------------------------------------------ presets

        public void ChoosePreset(int slot)
        {
            presetSlot = Mathf.Clamp(slot, 0, CharacterProfile.PresetCount - 1);
            var profile = CharacterProfile.Current;
            var face = profile.Preset(presetSlot);
            if (face != null && draft != null)
            {
                if (!face.Equals(draft.Face))
                {
                    Remember();
                    draft.Face.CopyFrom(face);
                }
                profile.MarkPreset(presetSlot);
                Say(Localization.Format("char.presetLoaded", presetSlot + 1));
            }
            else Say(Localization.Format("char.presetEmpty", presetSlot + 1));
            RefreshPresets();
        }

        public void SavePreset()
        {
            if (draft == null) return;
            var profile = CharacterProfile.Current;
            profile.SavePreset(presetSlot, draft.Face, string.Empty);
            Say(Localization.Format(profile.Save() ? "char.presetSaved" : "char.presetSaveFailed", presetSlot + 1));
            RefreshPresets();
        }

        public void DeletePreset()
        {
            var profile = CharacterProfile.Current;
            if (!profile.HasPreset(presetSlot)) return;
            profile.DeletePreset(presetSlot);
            profile.Save();
            Say(Localization.Format("char.presetDeleted", presetSlot + 1));
            RefreshPresets();
        }

        private void RefreshPresets()
        {
            var profile = CharacterProfile.Current;
            for (int i = 0; i < presetTiles.Length; i++)
            {
                presetLabels[i].text = (i + 1).ToString();
                Write(presetTextures[i], profile.Preset(i));
                presetTiles[i].Mark(i == presetSlot, CasingKit.Readout);
            }
        }

        // ------------------------------------------------------------------ footer

        public void Apply()
        {
            if (draft == null) return;
            CharacterProfile.Current.Apply(draft);
            mining.CloseMenu();
        }

        public void Cancel() => mining.CloseMenu();

        private void Say(string text)
        {
            if (message) message.text = text;
        }

        // ------------------------------------------------------------------ showing

        private void ShowDraft()
        {
            if (draft == null) return;
            if (draft.Character != shownCharacter)
            {
                shownCharacter = draft.Character;
                for (int i = 0; i < characterTiles.Length; i++) characterTiles[i].Mark(i == shownCharacter, CasingKit.Readout);
                shownRevision = -1;
            }
            if (draft.Face.Revision == shownRevision && preview.Avatar && preview.Avatar.Look != null
                && preview.Avatar.Look.Character == draft.Character) return;
            shownRevision = draft.Face.Revision;
            draft.Face.WriteTexture(faceBuffer);
            faceTexture.SetPixels32(faceBuffer);
            faceTexture.Apply(false, false);
            colours.text = Localization.Format("face.colors", draft.Face.ColorCount, PixelFace.MaxColors);
            preview.Apply(draft);
        }

        private void OnDestroy()
        {
            if (faceTexture) Destroy(faceTexture);
            if (hueTexture) Destroy(hueTexture);
            if (shadeTexture) Destroy(shadeTexture);
            foreach (var texture in presetTextures) if (texture) Destroy(texture);
            foreach (var texture in templateTextures) if (texture) Destroy(texture);
        }
    }
}
