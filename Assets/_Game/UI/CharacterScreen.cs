using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Characters;
using PlanetHarvest.Mining;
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
    /// Purely cosmetic: nothing here touches the world, physics or the expedition save.
    /// </summary>
    public sealed class CharacterScreen : MonoBehaviour
    {
        public enum Tool { Brush, Eraser }

        public const float Width = 1220, Height = 660;
        private const float Cell = 28, GridX = 732, GridY = 112;
        private const int UndoDepth = 64;

        private EarthMining mining;
        private RectTransform veil, card, grid, previewRect, hueRect, shadeRect;
        private Canvas canvas;
        private CharacterPreview preview;
        private RawImage previewImage, faceImage, customSwatch, shadeImage;
        private Image hover;
        private Texture2D faceTexture, hueTexture, shadeTexture;
        private readonly Color32[] faceBuffer = new Color32[PixelFace.PixelCount];
        private readonly Color32[] shadeBuffer = new Color32[64];
        private TextMeshProUGUI title, subtitle, chooseHeading, cosmetic, presetHeading, faceHeading, templateHeading, colours, message, keys;
        private readonly List<(TextMeshProUGUI label, string key)> captions = new List<(TextMeshProUGUI, string)>();

        private readonly Button[] characterButtons = new Button[CharacterLook.CharacterCount];
        private readonly TextMeshProUGUI[] characterNames = new TextMeshProUGUI[CharacterLook.CharacterCount];
        private readonly TextMeshProUGUI[] characterNotes = new TextMeshProUGUI[CharacterLook.CharacterCount];
        private readonly Button[] presetButtons = new Button[CharacterProfile.PresetCount];
        private readonly TextMeshProUGUI[] presetLabels = new TextMeshProUGUI[CharacterProfile.PresetCount];
        private readonly RawImage[] presetFaces = new RawImage[CharacterProfile.PresetCount];
        private readonly Texture2D[] presetTextures = new Texture2D[CharacterProfile.PresetCount];
        private readonly List<Texture2D> templateTextures = new List<Texture2D>();
        private readonly Image[] swatches = new Image[FaceTemplates.Palette.Length + 1];
        private readonly Image[] swatchLights = new Image[FaceTemplates.Palette.Length + 1];
        private Button brushButton, eraserButton, closeUpButton;
        private TextMeshProUGUI brushLabel, eraserLabel, closeUpLabel;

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
            veil = ScreenKit.Veil(screen, "Charakter", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);

            var logo = UiKit.Box(card, 26, 16, 48, 48, Color.white);
            logo.name = "Logo";
            logo.sprite = IconKit.Get(Icon.Radius, UiKit.Orange);
            UiKit.Box(card, 84, 20, 2, 40, UiKit.Steel).name = "Trenner";
            title = UiKit.Label(card, UiKit.Font, 96, 12, 400, 38, 30, UiKit.Paper, TextRole.Title, true);
            subtitle = UiKit.Label(card, UiKit.Font, 98, 51, 400, 18, 11, UiKit.Muted, TextRole.Caption, true);
            subtitle.characterSpacing = 18;

            BuildCharacters();
            BuildPresets();
            BuildPreview();
            BuildTemplates();
            BuildEditor();
            BuildFooter();
            veil.gameObject.SetActive(false);
        }

        private void BuildCharacters()
        {
            ScreenKit.Panel(card, "Figuren", 20, 84, 268, 262);
            chooseHeading = ScreenKit.Heading(card, null, 36, 92, 236);
            for (int i = 0; i < characterButtons.Length; i++)
            {
                int index = i;
                var (button, label) = ScreenKit.Pill(card, 32, 122 + i * 44, 244, 41, 16, () => ChooseCharacter(index), ButtonVoice.Tab);
                label.alignment = TextAlignmentOptions.TopLeft;
                label.rectTransform.anchoredPosition = new Vector2(46, -2);
                label.rectTransform.sizeDelta = new Vector2(190, 24);
                var dot = UiKit.Box(button.GetComponent<RectTransform>(), 12, 9, 23, 23, Suit(index));
                dot.name = "Anzugfarbe";
                UiKit.Round(dot, 11);
                var note = UiKit.Label(button.GetComponent<RectTransform>(), UiKit.Font, 46, 21, 192, 18, 10.5f, UiKit.Muted, TextRole.Caption, false);
                note.enableAutoSizing = true;
                note.fontSizeMin = 8;
                note.fontSizeMax = 10.5f;
                characterButtons[i] = button;
                characterNames[i] = label;
                characterNotes[i] = note;
            }
        }

        private void BuildPresets()
        {
            ScreenKit.Panel(card, "Gesichter", 20, 354, 268, 222);
            presetHeading = ScreenKit.Heading(card, null, 36, 362, 236);
            for (int i = 0; i < presetButtons.Length; i++)
            {
                int index = i;
                var (button, label) = ScreenKit.Pill(card, 32 + (i % 2) * 124, 394 + (i / 2) * 40, 118, 34, 13, () => ChoosePreset(index), ButtonVoice.Tab);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.rectTransform.anchoredPosition = new Vector2(12, -1);
                label.rectTransform.sizeDelta = new Vector2(30, 32);
                var frame = UiKit.Box(button.GetComponent<RectTransform>(), 44, 5, 64, 24, UiKit.Ink);
                frame.name = "Gesichtsrahmen";
                UiKit.Round(frame, 6);
                presetTextures[i] = FaceTexture("Platz " + (i + 1));
                presetFaces[i] = Raw(frame.rectTransform, "Gesicht", 4, 2, 56, 20, presetTextures[i]);
                presetButtons[i] = button;
                presetLabels[i] = label;
            }
            var save = ScreenKit.Pill(card, 32, 554, 118, 30, 13, SavePreset);
            captions.Add((save.label, "char.presetSave"));
            var delete = ScreenKit.Pill(card, 156, 554, 118, 30, 13, DeletePreset);
            captions.Add((delete.label, "char.presetDelete"));
        }

        private void BuildPreview()
        {
            var panel = ScreenKit.Panel(card, "Vorschau", 300, 84, 404, 330);
            previewRect = panel.rectTransform;
            panel.raycastTarget = true;
            var models = mining && mining.Elevator ? mining.Elevator.Models : null;
            preview = CharacterPreview.Create(models, CharacterProfile.Current.Look);
            preview.transform.SetParent(transform, true);
            previewImage = Raw(previewRect, "Figur", 2, 2, 400, 326, preview.Texture);
            cosmetic = UiKit.Label(previewRect, UiKit.Font, 14, 300, 376, 22, 11, UiKit.Muted, TextRole.Caption, false);
            (closeUpButton, closeUpLabel) = ScreenKit.Pill(card, 300, 422, 198, 32, 14, ToggleCloseUp, ButtonVoice.None);
            var reset = ScreenKit.Pill(card, 506, 422, 198, 32, 14, () => preview.ResetView());
            captions.Add((reset.label, "char.resetView"));
        }

        private void BuildTemplates()
        {
            templateHeading = ScreenKit.Heading(card, null, 302, 460, 300);
            for (int i = 0; i < FaceTemplates.All.Length; i++)
            {
                var template = FaceTemplates.All[i];
                var (button, label) = ScreenKit.Pill(card, 300 + (i % 4) * 102, 490 + (i / 4) * 30, 98, 27, 10, () => ApplyTemplate(template));
                label.alignment = TextAlignmentOptions.MidlineRight;
                label.rectTransform.anchoredPosition = new Vector2(30, -1);
                label.rectTransform.sizeDelta = new Vector2(62, 25);
                label.enableAutoSizing = true;
                label.fontSizeMin = 7;
                label.fontSizeMax = 10;
                var texture = FaceTexture(template.Key);
                Write(texture, template.Create());
                templateTextures.Add(texture);
                var frame = UiKit.Box(button.GetComponent<RectTransform>(), 6, 4, 30, 19, UiKit.Ink);
                UiKit.Round(frame, 4);
                Raw(frame.rectTransform, "Vorlage", 1, 1, 28, 17, texture);
                captions.Add((label, template.NameKey));
            }
        }

        private void BuildEditor()
        {
            ScreenKit.Panel(card, "Editor", 716, 84, 484, 492);
            faceHeading = ScreenKit.Heading(card, null, 732, 88, 300);
            colours = UiKit.Label(card, UiKit.Font, 1000, 88, 186, 22, 13, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);

            var visor = UiKit.Box(card, GridX - 6, GridY - 6, PixelFace.Width * Cell + 12, PixelFace.Height * Cell + 12, UiKit.Ink);
            visor.name = "Visier";
            UiKit.Round(visor, 14);
            var cells = Raw(card, "Raster", GridX, GridY, PixelFace.Width * Cell, PixelFace.Height * Cell, CellTexture());
            cells.uvRect = new Rect(0, 0, PixelFace.Width, PixelFace.Height);
            grid = cells.rectTransform;
            faceTexture = FaceTexture("Editor");
            faceImage = Raw(grid, "Gesicht", 0, 0, PixelFace.Width * Cell, PixelFace.Height * Cell, faceTexture);
            hover = UiKit.Box(grid, 0, 0, Cell, Cell, UiKit.Paper);
            hover.name = "Zeiger";
            UiKit.Outline(hover, 20);
            hover.gameObject.SetActive(false);

            float y = GridY + PixelFace.Height * Cell + 12;
            string[] toolKeys = { "face.brush", "face.eraser", "face.undo", "face.redo", "face.clear", "face.mirror", "face.center" };
            UnityEngine.Events.UnityAction[] actions =
            {
                () => SetTool(Tool.Brush), () => SetTool(Tool.Eraser), Undo, Redo, ClearFace, MirrorFace, CenterFace
            };
            for (int i = 0; i < toolKeys.Length; i++)
            {
                var (button, label) = ScreenKit.Pill(card, GridX - 4 + i * 66, y, 62, 32, 12, actions[i]);
                label.enableAutoSizing = true;
                label.fontSizeMin = 8;
                label.fontSizeMax = 12;
                label.rectTransform.anchoredPosition = new Vector2(4, -1);
                label.rectTransform.sizeDelta = new Vector2(54, 30);
                captions.Add((label, toolKeys[i]));
                if (i == 0) (brushButton, brushLabel) = (button, label);
                if (i == 1) (eraserButton, eraserLabel) = (button, label);
            }

            y += 44;
            for (int i = 0; i < swatches.Length; i++)
            {
                int index = i;
                bool custom = i == FaceTemplates.Palette.Length;
                var swatch = UiKit.Box(card, GridX + i * 44, y, 38, 38, custom ? Color.white : (Color)FaceTemplates.Palette[i]);
                swatch.name = custom ? "Eigene Farbe" : "Farbe " + FaceTemplates.PaletteKeys[i];
                UiKit.Round(swatch, 10);
                swatch.raycastTarget = true;
                var button = swatch.gameObject.AddComponent<Button>();
                button.targetGraphic = swatch;
                ButtonSound.Give(button);
                button.onClick.AddListener(() => PickSwatch(index));
                swatches[i] = swatch;
                // Light strip under the chosen colour (a frame would vanish on a cyan or white one).
                swatchLights[i] = UiKit.Box(card, GridX + i * 44 + 3, y + 40, 32, 3, UiKit.Cyan);
                swatchLights[i].name = "Leuchte";
                swatchLights[i].gameObject.SetActive(!custom && PixelFace.Same(FaceTemplates.Palette[i], CurrentColor));
            }
            customSwatch = Raw(swatches[swatches.Length - 1].rectTransform, "Farbe", 6, 6, 26, 26, Texture2D.whiteTexture);

            y += 48;
            hueTexture = new Texture2D(64, 1, TextureFormat.RGBA32, false) { name = "Farbton", wrapMode = TextureWrapMode.Clamp };
            var hues = new Color32[64];
            for (int i = 0; i < hues.Length; i++) hues[i] = Color.HSVToRGB(i / 63f, .85f, 1);
            hueTexture.SetPixels32(hues);
            hueTexture.Apply(false, true);
            var hue = Raw(card, "Farbton", GridX, y, 448, 18, hueTexture);
            hue.raycastTarget = true;
            hueRect = hue.rectTransform;
            shadeTexture = new Texture2D(64, 1, TextureFormat.RGBA32, false) { name = "Helligkeit", wrapMode = TextureWrapMode.Clamp };
            shadeImage = Raw(card, "Helligkeit", GridX, y + 24, 448, 18, shadeTexture);
            shadeImage.raycastTarget = true;
            shadeRect = shadeImage.rectTransform;
            RefreshShade();

            message = UiKit.Label(card, UiKit.Font, GridX, y + 48, 448, 22, 12, UiKit.Mint, TextRole.Hint, false);
        }

        private void BuildFooter()
        {
            keys = ScreenKit.KeyHint(card, 24, Height - 64, 520, TextAlignmentOptions.MidlineLeft);
            var reset = ScreenKit.Pill(card, 716, Height - 70, 150, 46, 16, ResetFace);
            captions.Add((reset.label, "char.reset"));
            var cancel = ScreenKit.Pill(card, 874, Height - 70, 150, 46, 16, Cancel, ButtonVoice.Back);
            captions.Add((cancel.label, "char.cancel"));
            var apply = ScreenKit.Pill(card, 1032, Height - 70, 168, 46, 17, Apply);
            // Main action: the ochre plate.
            var main = apply.button.colors;
            main.normalColor = UiKit.Selection;
            main.highlightedColor = main.selectedColor = Color.Lerp(UiKit.Selection, UiKit.Paper, .35f);
            main.pressedColor = UiKit.Orange;
            apply.button.colors = main;
            apply.label.color = UiKit.OnBright;
            captions.Add((apply.label, "char.apply"));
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
                    pixels[y * size + x] = x == 0 || y == 0 ? ScreenKit.Well : UiKit.DeepTile;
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
                veil.gameObject.SetActive(open);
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
            title.text = Localization.Text("char.heading").ToUpperInvariant();
            subtitle.text = Localization.Text("char.subtitle");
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
            closeUpLabel.text = Localization.Text(preview.CloseUp ? "char.fullView" : "char.closeUp");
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
                PickSwatch(swatches.Length - 1);
            }
            else if (left && Local(shadeRect, at, out var shadeAt))
            {
                float t = Mathf.Clamp01(shadeAt.x / shadeRect.rect.width + shadeRect.pivot.x);
                ShadeAt(t, out customSaturation, out customValue);
                PickSwatch(swatches.Length - 1);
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
            ScreenKit.SetActive(brushButton, brushLabel, tool == Tool.Brush);
            ScreenKit.SetActive(eraserButton, eraserLabel, tool == Tool.Eraser);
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
            for (int i = 0; i < swatches.Length; i++)
            {
                bool custom = i == swatches.Length - 1;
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
            closeUpLabel.text = Localization.Text(preview.CloseUp ? "char.fullView" : "char.closeUp");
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
            for (int i = 0; i < presetButtons.Length; i++)
            {
                presetLabels[i].text = (i + 1).ToString();
                Write(presetTextures[i], profile.Preset(i));
                ScreenKit.SetActive(presetButtons[i], presetLabels[i], i == presetSlot);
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
                for (int i = 0; i < characterButtons.Length; i++)
                    ScreenKit.SetActive(characterButtons[i], characterNames[i], i == shownCharacter);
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
