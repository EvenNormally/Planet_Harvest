using System.Collections.Generic;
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
    /// The Esc pause menu (resume, save, load, settings, guide, save and return to the title, quit); the crew (host, join by
    /// address, disconnect) stands on the page "Mehrspieler" of the same window. It also creates the start screen
    /// (<see cref="TitleScreen"/>). Solo games freeze while either is open; a connected crew keeps running (see
    /// EarthMining.FreezesTime).
    /// </summary>
    public sealed class GameMenus : MonoBehaviour
    {
        private const float Width = 500, Inner = Width - 2 * CasingKit.Pad, Step = CasingKit.KeyHeight + CasingKit.Gap,
            StateHeight = 52, CrewPane = 130;
        /// <summary>What a window needs around its body: head, gap below it, edge.</summary>
        private const float Around = CasingFrame.PlainHead + CasingKit.Gap + CasingKit.Pad;
        private static readonly Vector2 ListSize = new Vector2(Width, Around + StateHeight + 5 * Step),
            CrewSize = new Vector2(Width, Around + CrewPane + 2 * Step);

        private EarthMining mining;
        private CasingWindow window;
        private RectTransform crewPage;
        private TextMeshProUGUI pauseStatus;
        private Image pauseLamp;
        private bool leaveUnsaved;

        /// <summary>The start screen (title, save slots).</summary>
        public TitleScreen Title { get; private set; }
        /// <summary>Keys whose word never changes, with its localization key.</summary>
        private readonly List<(CasingKey key, string caption)> captions = new List<(CasingKey, string)>();
        private int language = -1, hints = -1;
        private CasingKey resume, save, load, settings, crew, host;
        private TMP_InputField address;
        private TextMeshProUGUI addressHint, crewStatus, crewHeading, crewHint;
        private Image crewLamp;
        private float nextCrewRefresh;

        /// <summary>True while the crew address field has the keyboard (keys must not close the menu).</summary>
        public bool EditingAddress => address && address.isFocused;
        private FieldMenu shown = (FieldMenu)(-1);

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            Title = gameObject.AddComponent<TitleScreen>();
            Title.Initialize(mining, screen);
            BuildPause(screen);
            if (GameBoot.ShowTitle)
            {
                GameBoot.ShowTitle = false;
                mining.OpenMenu(FieldMenu.Title);
            }
        }

        private void BuildPause(RectTransform screen)
        {
            window = CasingFrame.Window(screen, "Pause", ListSize, WindowPlace.Centre, () => mining.CloseMenu());
            window.PageChanged = PageChanged;
            var main = window.Main;
            var glass = CasingKit.Pane(main, "Lage", 0, 0, Inner, StateHeight).rectTransform;
            pauseLamp = CasingKit.Lamp(glass, "Lampe", 16, (StateHeight - 16) / 2);
            pauseStatus = CasingKit.Text(glass, "Zustand", 44, 0, Inner - 58, StateHeight, 14, CasingKit.Cream, TextRole.Hint);

            const float half = (Inner - CasingKit.Gap) / 2, narrow = 180, wide = Inner - narrow - CasingKit.Gap;
            float y = StateHeight + CasingKit.Gap;
            resume = MenuKey(main, "Pause:Weiter", 0, y, Inner, Icon.ActWalk, "pause.resume", () => mining.CloseMenu(), KeyLook.Primary, ButtonVoice.Back);
            y += Step;
            save = MenuKey(main, "Pause:Speichern", 0, y, narrow, Icon.ActLoad, "frame.save", SaveNow);
            load = MenuKey(main, "Pause:Laden", narrow + CasingKit.Gap, y, wide, Icon.ActUnload, "frame.load", () => { mining.Crew.Load(); mining.CloseMenu(); });
            y += Step;
            settings = MenuKey(main, "Pause:Einstellungen", 0, y, half, Icon.ActList, "settings.title", () => mining.OpenMenu(FieldMenu.Settings));
            MenuKey(main, "Pause:Anleitung", half + CasingKit.Gap, y, half, Icon.StateQuestion, "frame.tutorial", () => mining.OpenMenu(FieldMenu.Tutorial));
            y += Step;
            crew = MenuKey(main, "Pause:Mehrspieler", 0, y, half, Icon.ActLink, "pause.multiplayer", OpenCrew, KeyLook.Plain, ButtonVoice.Tab);
            MenuParts.Chevron(crew, half);
            MenuKey(main, "Pause:Logbuch", half + CasingKit.Gap, y, half, Icon.Star, "log.title", () => mining.OpenMenu(FieldMenu.Logbook));
            y += Step;
            MenuKey(main, "Pause:Titel", 0, y, wide, Icon.ActOpen, "pause.title2", LeaveToTitle);
            MenuKey(main, "Pause:Beenden", wide + CasingKit.Gap, y, narrow, Icon.ActPower, "pause.quit", Application.Quit);
            BuildCrew();
        }

        /// <summary>Page "Mehrspieler": state of the crew link, address and join, host or disconnect.</summary>
        private void BuildCrew()
        {
            crewPage = window.AddPage("Mehrspieler");
            var glass = CasingKit.Pane(crewPage, "Crew", 0, 0, Inner, CrewPane, false).rectTransform;
            crewHeading = MenuParts.PageHead(glass, "Mehrspieler:Zurück", Inner, CloseCrew);
            crewLamp = CasingKit.Lamp(glass, "Crewlampe", 18, 66);
            crewStatus = CasingKit.Text(glass, "Crewzustand", 46, 52, Inner - 60, 44, 14, CasingKit.Cream, TextRole.Body);
            crewHint = CasingKit.Text(glass, "Hinweis", 46, 98, Inner - 60, 22, 13, CasingKit.Dim, TextRole.Caption);

            const float joinWidth = 170, fieldWidth = Inner - joinWidth - CasingKit.Gap;
            float y = CrewPane + CasingKit.Gap;
            address = CasingControls.Field(crewPage, "Adresse", 0, y, fieldWidth, CasingKit.KeyHeight, 45, out addressHint);
            address.characterValidation = TMP_InputField.CharacterValidation.None;
            address.SetTextWithoutNotify("127.0.0.1");
            MenuKey(crewPage, "Crew:Beitreten", fieldWidth + CasingKit.Gap, y, joinWidth, Icon.ActLink, "inv.join", () => mining.Crew.Join(address.text));
            host = CasingControls.Key(crewPage, "Crew:Hosten", 0, y + Step, Inner, CasingKit.KeyHeight, () =>
            {
                if (mining.Crew.Hosting || mining.Crew.IsGuest) mining.Crew.StopSession();
                else mining.Crew.Host();
                nextCrewRefresh = 0;
            }, KeyLook.Primary);
        }

        /// <summary>
        /// Key of the menu whose word is a localization key. The word is written once the key is on the screen
        /// (<see cref="Write"/>): a key measures its content, which needs a label that is awake.
        /// </summary>
        private CasingKey MenuKey(RectTransform parent, string name, float x, float y, float w, Icon icon, string caption,
            UnityEngine.Events.UnityAction action, KeyLook look = KeyLook.Plain, ButtonVoice voice = ButtonVoice.Click)
        {
            var key = CasingControls.Key(parent, name, x, y, w, CasingKit.KeyHeight, action, look, voice);
            key.SetSymbol(IconKit.Get(icon, look == KeyLook.Primary ? CasingKit.OnPrimary : CasingKit.Cream));
            captions.Add((key, caption));
            return key;
        }

        private void OpenCrew() => window.Show(crewPage);
        private void CloseCrew() => window.Show(null);

        private void SaveNow()
        {
            mining.Crew.Save();
            bool failed = mining.Crew.LastFailed;
            SetState(failed || mining.Crew.IsGuest ? mining.Crew.Status : Localization.Text("msg.saved"), failed ? CasingKit.LampFault : CasingKit.LampOk);
        }

        /// <summary>
        /// "Save and title screen": the game is saved to the slot's autosave and the planet loads again with the title.
        /// When saving fails the menu says so and a second press leaves anyway.
        /// </summary>
        private void LeaveToTitle()
        {
            if (mining.Crew.LeaveToTitle(leaveUnsaved)) return;
            leaveUnsaved = true;
            SetState(mining.Crew.Status + "\n" + Localization.Text("pause.titleUnsaved"), CasingKit.LampFault);
        }

        private void SetState(string text, Color32 lamp)
        {
            if (pauseStatus.text != text) pauseStatus.text = text;
            CasingKit.SetLamp(pauseLamp, lamp, false);
        }

        /// <summary>Read directly by ExpeditionCrew, not through an input action.</summary>
        private const string SaveKey = "F5", LoadKey = "F9";

        /// <summary>
        /// Words and key caps in the current language and for the device used last (a gamepad has no key for save and load).
        /// Only what is on the screen is written, the rest when its page opens.
        /// </summary>
        private void Write()
        {
            language = Localization.Revision;
            hints = InputHints.Revision;
            window.SetTitle(Localization.Text("pause.title"));
            foreach (var (key, caption) in captions)
                if (key.Object.activeInHierarchy) key.SetText(Localization.Text(caption));
            crewHeading.text = Localization.Text("pause.multiplayer");
            crewHint.text = Localization.Text("pause.hostKeeps");
            addressHint.text = Localization.Text("pause.address");
            if (window.Page) return;
            bool pad = InputHints.Scheme == InputScheme.Gamepad;
            resume.SetKeyCap(Cap(InputHints.Raw(GuideKey.Pause)));
            save.SetKeyCap(pad ? null : SaveKey);
            load.SetKeyCap(pad ? null : LoadKey);
            settings.SetKeyCap(pad ? null : Cap(InputHints.Raw(GuideKey.Settings)));
        }

        private static string Cap(string key) => key == InputHints.Unbound ? null : key;

        private void WriteCrew()
        {
            nextCrewRefresh = Time.unscaledTime + .2f;
            var link = mining.Crew;
            string text = link.Paired
                ? Localization.Format("inv.crewLine", link.Status, link.CrewNames(), link.PartnerLoad / HarvestInventory.CubicMetre)
                : link.Status;
            if (crewStatus.text != text) crewStatus.text = text;
            bool linked = link.Hosting || link.IsGuest;
            CasingKit.SetLamp(crewLamp, link.Paired ? CasingKit.LampOk : linked ? CasingKit.LampWarn : CasingKit.Track, false);
            // Hosting is the main action of the page; leaving a session is not.
            host.SetLook(linked ? KeyLook.Plain : KeyLook.Primary);
            host.SetText(Localization.Text(linked ? "inv.disconnect" : "inv.host"));
        }

        private void PageChanged()
        {
            bool onCrew = window.Page == crewPage;
            window.Resize(onCrew ? CrewSize : ListSize);
            // Also called when the window closes with its page open: nothing to select then.
            if (!mining || mining.Menu != FieldMenu.Pause) return;
            Write();
            if (onCrew && mining.Crew) WriteCrew();
            MenuParts.Select(onCrew ? host.Object : crew.Object);
        }

        private void LateUpdate()
        {
            if (!mining) return;
            if (mining.Menu != shown)
            {
                shown = mining.Menu;
                bool open = shown == FieldMenu.Pause;
                window.Root.gameObject.SetActive(open);
                window.Reset();
                if (!open) return;
                leaveUnsaved = false;
                bool paired = mining.Crew != null && mining.Crew.Paired;
                SetState(Localization.Text(paired ? "pause.crew" : "pause.solo"), paired ? CasingKit.LampOk : CasingKit.Track);
                Write();
                MenuParts.Select(resume.Object);
                return;
            }
            if (shown != FieldMenu.Pause) return;
            if (language != Localization.Revision || hints != InputHints.Revision) Write();
            if (window.Page == crewPage && Time.unscaledTime >= nextCrewRefresh && mining.Crew) WriteCrew();
        }
    }

    /// <summary>Parts the pause menu and the settings share on top of the "Gehäuse" kit.</summary>
    internal static class MenuParts
    {
        /// <summary>Height of <see cref="PageHead"/> at the top of the glass of a page.</summary>
        public const float HeadHeight = 52;

        /// <summary>Head of a page inside a window: the back key and the name of the page, on its glass (like <see cref="CasingPick"/>).</summary>
        public static TextMeshProUGUI PageHead(RectTransform glass, string backName, float width, UnityEngine.Events.UnityAction back)
        {
            CasingControls.Glyph(glass, backName, 10, 10, 34, CasingGlyph.Back, back, ButtonVoice.Back);
            CasingKit.Hair(glass, 54, 14, 1.5f, 26);
            return CasingKit.Text(glass, "Seitentitel", 66, 9, width - 80, 34, 20, CasingKit.Cream, TextRole.Heading, true);
        }

        /// <summary>Arrow at the right end of a key that opens a page.</summary>
        public static void Chevron(CasingKey key, float width) => CasingKit.Picture(key.Rect, "Pfeil", CasingArt.Glyph(CasingGlyph.ChevronRight),
            width - 30, (CasingKit.KeyHeight - 3 - 16) / 2, 16, 16, CasingKit.Cream);

        /// <summary>What keyboard and gamepad stand on.</summary>
        public static void Select(GameObject target)
        {
            var events = EventSystem.current;
            if (events) events.SetSelectedGameObject(target);
        }
    }

    /// <summary>Small helpers for veils and fades over the whole picture.</summary>
    internal static class FrameKit
    {
        /// <summary>A kit colour with another alpha (veils, fades).</summary>
        public static Color32 Fade(Color32 colour, byte alpha)
        {
            colour.a = alpha;
            return colour;
        }
    }
}
