using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Title screen over the live planet and the Esc pause menu (resume, save, load, settings, title, quit).
    /// Solo games freeze while either is open; a connected crew keeps running (see EarthMining.FreezesTime).
    /// </summary>
    public sealed class GameMenus : MonoBehaviour
    {
        private EarthMining mining;
        private TMP_FontAsset font;
        private RectTransform pause, title;
        private TextMeshProUGUI pauseStatus, titleStatus, tagline, pauseTitle;
        private readonly System.Collections.Generic.List<(TextMeshProUGUI label, string key)> captions =
            new System.Collections.Generic.List<(TextMeshProUGUI, string)>();
        private int language = -1;
        private Button pauseFirst, titleFirst;
        private FieldMenu shown = (FieldMenu)(-1);

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            font = typeface;
            title = BuildTitle(screen);
            pause = BuildPause(screen);
            if (GameBoot.ShowTitle)
            {
                GameBoot.ShowTitle = false;
                mining.OpenMenu(FieldMenu.Title);
            }
        }

        private RectTransform BuildTitle(RectTransform screen)
        {
            var veil = Fullscreen(screen, "Titelbild", new Color32(20, 16, 52, 120));
            var card = UiKit.Panel(veil, "Titelkarte", new Vector2(500, 456), UiKit.Navy);
            UiKit.Round(card.GetComponent<Image>(), 32);
            card.gameObject.AddComponent<FitToScreen>();
            var logo = UiKit.Label(card, font, 0, 26, 500, 60, 46, UiKit.Paper, TextRole.Title, true, TextAlignmentOptions.Center);
            logo.text = Localization.Text("hud.brand");
            tagline = UiKit.Label(card, font, 20, 86, 460, 26, 15, UiKit.Mint, TextRole.Body, false, TextAlignmentOptions.Center);
            titleFirst = MenuButton(card, 128, "title.start", () => mining.CloseMenu(), 380);
            MenuButton(card, 180, "title.load", () => { mining.Crew.Load(); mining.CloseMenu(); }, 380);
            MenuButton(card, 232, "title.settings", () => mining.OpenMenu(FieldMenu.Settings), 380);
            MenuButton(card, 284, "title.quit", Application.Quit, 380);
            titleStatus = UiKit.Label(card, font, 24, 340, 452, 96, 13, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.Center);
            veil.gameObject.SetActive(false);
            return veil;
        }

        private RectTransform BuildPause(RectTransform screen)
        {
            var veil = Fullscreen(screen, "Pause", new Color32(20, 16, 52, 150));
            var card = UiKit.Panel(veil, "Pausekarte", new Vector2(420, 456), UiKit.Navy);
            UiKit.Round(card.GetComponent<Image>(), 32);
            card.gameObject.AddComponent<FitToScreen>();
            pauseTitle = UiKit.Label(card, font, 0, 20, 420, 44, 32, UiKit.Paper, TextRole.Title, true, TextAlignmentOptions.Center);
            pauseFirst = MenuButton(card, 76, "pause.resume", () => mining.CloseMenu(), 360);
            MenuButton(card, 126, "pause.save", () => { mining.Crew.Save(); pauseStatus.text = Localization.Text("msg.saved"); }, 360);
            MenuButton(card, 176, "pause.load", () => { mining.Crew.Load(); mining.CloseMenu(); }, 360);
            MenuButton(card, 226, "pause.settings", () => mining.OpenMenu(FieldMenu.Settings), 360);
            MenuButton(card, 276, "pause.title2", () => mining.OpenMenu(FieldMenu.Title), 360);
            MenuButton(card, 326, "pause.quit", Application.Quit, 360);
            pauseStatus = UiKit.Label(card, font, 30, 384, 360, 56, 13, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.Center);
            veil.gameObject.SetActive(false);
            return veil;
        }

        /// <summary>Menu button whose caption is a localization key (re-translated when the language changes).</summary>
        private Button MenuButton(RectTransform card, float y, string key, UnityEngine.Events.UnityAction action, float width = 360)
        {
            float x = (card.sizeDelta.x - width) / 2;
            var (button, label) = UiKit.Button(card, font, x, y, width, 42, action);
            UiKit.Round((Image)button.targetGraphic, 21);
            // Tint colours replace (not multiply) a white image: navy at rest, lighter blue on focus.
            ((Image)button.targetGraphic).color = Color.white;
            var colors = button.colors;
            colors.normalColor = UiKit.NavyLight;
            colors.highlightedColor = new Color32(88, 104, 180, 255);
            colors.selectedColor = new Color32(88, 104, 180, 255);
            colors.pressedColor = UiKit.Selection;
            colors.colorMultiplier = 1;
            button.colors = colors;
            UiText.Apply(label, TextRole.Value, 19);
            captions.Add((label, key));
            label.text = Localization.Text(key);
            return button;
        }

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
            tagline.text = Localization.Text("title.tagline");
            titleStatus.text = UiText.Keys(Localization.Text("title.controls"));
            pauseTitle.text = Localization.Text("pause.title");
        }

        private void LateUpdate()
        {
            Translate();
            if (!mining || mining.Menu == shown) return;
            shown = mining.Menu;
            pause.gameObject.SetActive(shown == FieldMenu.Pause);
            title.gameObject.SetActive(shown == FieldMenu.Title);
            if (shown == FieldMenu.Pause)
            {
                pauseStatus.text = Localization.Text(mining.Crew != null && mining.Crew.Paired ? "pause.crew" : "pause.solo");
                EventSystem.current?.SetSelectedGameObject(pauseFirst.gameObject);
            }
            if (shown == FieldMenu.Title) EventSystem.current?.SetSelectedGameObject(titleFirst.gameObject);
        }
    }
}
