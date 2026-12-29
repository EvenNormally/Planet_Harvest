using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The Esc pause menu (resume, save, load, settings, save and return to the title, quit) with the crew section
    /// (host, join by address, disconnect); it also creates the start screen (<see cref="TitleScreen"/>).
    /// Solo games freeze while either is open; a connected crew keeps running (see EarthMining.FreezesTime).
    /// </summary>
    public sealed class GameMenus : MonoBehaviour
    {
        private EarthMining mining;
        private TMP_FontAsset font;
        private RectTransform pause;
        private TextMeshProUGUI pauseStatus, pauseTitle;
        private bool leaveUnsaved;

        /// <summary>The start screen (title, save slots).</summary>
        public TitleScreen Title { get; private set; }
        private readonly System.Collections.Generic.List<(TextMeshProUGUI label, string key)> captions =
            new System.Collections.Generic.List<(TextMeshProUGUI, string)>();
        private int language = -1, hints = -1;
        private readonly RectTransform[] keyCaps = new RectTransform[3];
        private readonly TextMeshProUGUI[] keyedLabels = new TextMeshProUGUI[3];
        private Button pauseFirst;
        private TMP_InputField address;
        private TextMeshProUGUI crewStatus, crewButton, crewHeading, crewHint;
        private Image crewLamp;
        private float nextCrewRefresh;

        /// <summary>True while the crew address field has the keyboard (keys must not close the menu).</summary>
        public bool EditingAddress => address && address.isFocused;
        private FieldMenu shown = (FieldMenu)(-1);

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            font = typeface;
            Title = gameObject.AddComponent<TitleScreen>();
            Title.Initialize(mining, screen);
            pause = BuildPause(screen);
            if (GameBoot.ShowTitle)
            {
                GameBoot.ShowTitle = false;
                mining.OpenMenu(FieldMenu.Title);
            }
        }

        private const float CardWidth = 460, Side = 30, Inner = CardWidth - 2 * Side, FirstTile = 58, TileStep = 44, TileHeight = 38;

        private RectTransform BuildPause(RectTransform screen)
        {
            var veil = Fullscreen(screen, "Pause", FrameKit.Fade(UiKit.InkLine, 150));
            var card = UiKit.Panel(veil, "Pausekarte", new Vector2(CardWidth, 616), UiKit.Deep);
            card.gameObject.AddComponent<FitToScreen>();
            UiKit.Raster(card);
            pauseTitle = UiKit.Label(card, font, Side, 14, Inner, 36, 26, UiKit.Paper, TextRole.Title, true);
            pauseFirst = MenuButton(card, 0, Icon.ActWalk, "pause.resume", () => mining.CloseMenu(), voice: ButtonVoice.Back);
            MenuButton(card, 1, Icon.ActLoad, "frame.save", () => { mining.Crew.Save(); pauseStatus.text = mining.Crew.LastFailed || mining.Crew.IsGuest ? mining.Crew.Status : Localization.Text("msg.saved"); }, 0);
            MenuButton(card, 2, Icon.ActUnload, "frame.load", () => { mining.Crew.Load(); mining.CloseMenu(); }, 1);
            MenuButton(card, 3, Icon.ActList, "settings.title", () => mining.OpenMenu(FieldMenu.Settings), 2);
            MenuButton(card, 4, Icon.StateQuestion, "frame.tutorial", () => mining.OpenMenu(FieldMenu.Tutorial));
            MenuButton(card, 5, Icon.ActOpen, "pause.title2", LeaveToTitle);
            MenuButton(card, 6, Icon.ActPower, "pause.quit", Application.Quit);
            pauseStatus = UiKit.Label(card, font, Side, 368, Inner, 40, 13, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.MidlineLeft);
            BuildCrew(card);
            veil.gameObject.SetActive(false);
            return veil;
        }

        /// <summary>
        /// "Save and title screen": the game is saved to the slot's autosave and the planet loads again with the title.
        /// When saving fails the menu says so and a second press leaves anyway.
        /// </summary>
        private void LeaveToTitle()
        {
            if (mining.Crew.LeaveToTitle(leaveUnsaved)) return;
            leaveUnsaved = true;
            pauseStatus.text = mining.Crew.Status + "\n" + Localization.Text("pause.titleUnsaved");
        }

        /// <summary>Crew section of the pause card: status, address, join, host/disconnect, save hint.</summary>
        private void BuildCrew(RectTransform card)
        {
            UiGauges.Seam(card, Side, 414, Inner).name = "Trenner";
            crewHeading = UiKit.Label(card, font, Side, 422, Inner, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            crewHeading.characterSpacing = 2;
            crewLamp = UiGauges.Lamp(card, "Crewlampe", Side, 451);
            crewStatus = UiKit.Label(card, font, Side + 20, 446, Inner - 20, 22, 13, UiKit.Paper, TextRole.Value);
            var field = UiKit.Box(card, Side, 474, 214, 38, ScreenKit.Well);
            field.name = "Adresse";
            UiKit.Round(field, 19);
            field.raycastTarget = true;
            address = field.gameObject.AddComponent<TMP_InputField>();
            var value = UiKit.Label(field.rectTransform, font, 14, 0, 190, 38, 16, UiKit.Paper, TextRole.Value);
            address.textViewport = field.rectTransform;
            address.textComponent = value;
            address.lineType = TMP_InputField.LineType.SingleLine;
            address.characterValidation = TMP_InputField.CharacterValidation.None;
            address.characterLimit = 45;
            address.text = "127.0.0.1";
            var (_, joinLabel) = FrameKit.Tile(card, Side + 224, 474, 176, 38, 15, Icon.ActLink, () => mining.Crew.Join(address.text));
            captions.Add((joinLabel, "inv.join"));
            joinLabel.text = Localization.Text("inv.join");
            (_, crewButton) = FrameKit.Tile(card, Side, 518, Inner, 38, 15, Icon.ActScan, () =>
            {
                if (mining.Crew.Hosting || mining.Crew.IsGuest) mining.Crew.StopSession();
                else mining.Crew.Host();
            });
            crewHint = UiKit.Label(card, font, Side, 564, Inner, 34, 12, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.MidlineLeft);
        }

        /// <summary>
        /// Menu tile whose caption is a localization key (re-translated when the language changes);
        /// <paramref name="keyed"/> is the index of its key cap (save, load, settings), -1 without a key.
        /// </summary>
        private Button MenuButton(RectTransform card, int row, Icon icon, string key, UnityEngine.Events.UnityAction action, int keyed = -1,
            ButtonVoice voice = ButtonVoice.Click)
        {
            var (button, label) = FrameKit.Tile(card, Side, FirstTile + row * TileStep, Inner, TileHeight, 17, icon, action, voice);
            captions.Add((label, key));
            label.text = Localization.Text(key);
            if (keyed < 0) return button;
            keyCaps[keyed] = UiGauges.KeyCap((RectTransform)button.transform, "Tastenkappe", Inner - 34, 9);
            keyedLabels[keyed] = label;
            return button;
        }

        /// <summary>Key names on the tiles and in the footer: the keys of the device used last (a gamepad has none for save and load).</summary>
        private void ShowKeys()
        {
            if (hints == InputHints.Revision) return;
            hints = InputHints.Revision;
            bool pad = InputHints.Scheme == InputScheme.Gamepad;
            for (int i = 0; i < keyCaps.Length; i++)
            {
                string key = i == 0 ? SaveKey : i == 1 ? LoadKey : InputHints.Raw(GuideKey.Settings);
                bool shown = !pad && key != InputHints.Unbound;
                keyCaps[i].gameObject.SetActive(shown);
                float cap = shown ? UiGauges.SetKeyCap(keyCaps[i], key) + 12 : 0;
                keyCaps[i].anchoredPosition = new Vector2(Inner - cap, -9);
                var caption = keyedLabels[i].rectTransform;
                caption.sizeDelta = new Vector2(Inner - FrameKit.TextLeft - 12 - cap, caption.sizeDelta.y);
            }
            crewHint.text = UiText.Keys(Localization.Format("frame.pauseHint", InputHints.Raw(GuideKey.Pause)));
        }

        /// <summary>Read directly by ExpeditionCrew, not through an input action.</summary>
        private const string SaveKey = "F5", LoadKey = "F9";

        private static RectTransform Fullscreen(RectTransform screen, string name, Color32 color)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(screen, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return rect;
        }

        private void Translate()
        {
            if (language == Localization.Revision) return;
            language = Localization.Revision;
            foreach (var (label, key) in captions) label.text = Localization.Text(key);
            pauseTitle.text = Localization.Text("pause.title");
            crewHeading.text = Localization.Text("pause.crewTitle");
            hints = -1;
        }

        private void LateUpdate()
        {
            Translate();
            if (pause.gameObject.activeSelf) ShowKeys();
            if (mining && mining.Menu == FieldMenu.Pause && Time.unscaledTime >= nextCrewRefresh && mining.Crew)
            {
                nextCrewRefresh = Time.unscaledTime + .2f;
                crewStatus.text = mining.Crew.Paired
                    ? Localization.Format("inv.crewLine", mining.Crew.Status, mining.Crew.CrewNames(),
                        mining.Crew.PartnerLoad / HarvestInventory.CubicMetre)
                    : mining.Crew.Status;
                bool linked = mining.Crew.Hosting || mining.Crew.IsGuest;
                UiGauges.SetLamp(crewLamp, mining.Crew.Paired ? UiKit.Mint : linked ? UiKit.Selection : UiKit.Steel, false);
                crewButton.text = Localization.Text(linked ? "inv.disconnect" : "inv.host");
            }
            if (!mining || mining.Menu == shown) return;
            shown = mining.Menu;
            pause.gameObject.SetActive(shown == FieldMenu.Pause);
            if (shown == FieldMenu.Pause)
            {
                leaveUnsaved = false;
                ShowKeys();
                pauseStatus.text = Localization.Text(mining.Crew != null && mining.Crew.Paired ? "pause.crew" : "pause.solo");
                EventSystem.current?.SetSelectedGameObject(pauseFirst.gameObject);
            }
        }
    }

    /// <summary>
    /// Pieces shared by the frame menus (pause, settings, title, ending, lobby), assembled from the "Feldgerät" kit:
    /// a menu tile with a symbol whose light strip follows the keyboard, pad and mouse selection.
    /// </summary>
    internal static class FrameKit
    {
        /// <summary>Left end of the caption behind the symbol.</summary>
        public const float TextLeft = 42;

        public static (Button button, TextMeshProUGUI label) Tile(RectTransform parent, float x, float y, float w, float h, float size, Icon icon,
            UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var (button, label) = ScreenKit.Pill(parent, x, y, w, h, size, action, voice);
            UiKit.Picture((RectTransform)button.transform, "Symbol", IconKit.Get(icon, UiKit.Paper), 14, (h - 18) / 2, 18, 18);
            label.rectTransform.anchoredPosition = new Vector2(TextLeft, -1);
            label.rectTransform.sizeDelta = new Vector2(w - TextLeft - 12, h - 2);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            button.gameObject.AddComponent<FocusLight>().Label = label;
            return (button, label);
        }

        /// <summary>A kit colour with another alpha (veils, fades).</summary>
        public static Color32 Fade(Color32 colour, byte alpha)
        {
            colour.a = alpha;
            return colour;
        }
    }

    /// <summary>Light strip of a tile while it is the selected control. Changes something only on select and deselect.</summary>
    internal sealed class FocusLight : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public TextMeshProUGUI Label;
        private Button button;

        public void OnSelect(BaseEventData _) => Show(true);
        public void OnDeselect(BaseEventData _) => Show(false);
        private void OnDisable() => Show(false);

        /// <summary>A control that was still selected when its menu closed gets no new select event.</summary>
        private void OnEnable()
        {
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject == gameObject) Show(true);
        }

        private void Show(bool on)
        {
            if (!button) button = GetComponent<Button>();
            if (button && Label) ScreenKit.SetActive(button, Label, on);
        }
    }
}
