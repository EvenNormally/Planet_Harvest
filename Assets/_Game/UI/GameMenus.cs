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
        private TextMeshProUGUI pauseStatus, titleStatus;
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
            var card = UiKit.Panel(veil, "Titelkarte", new Vector2(460, 430), UiKit.Navy);
            UiKit.Round(card.GetComponent<Image>(), 32);
            var logo = UiKit.Label(card, font, 0, 28, 460, 60, 46, UiKit.Paper, true, TextAlignmentOptions.Center);
            logo.text = "PLANET HARVEST";
            UiKit.Label(card, font, 0, 86, 460, 26, 16, UiKit.Mint, false, TextAlignmentOptions.Center).text =
                "Baue den ganzen Planeten ab. Wirklich den ganzen.";
            titleFirst = MenuButton(card, 132, "Expedition starten", () => mining.CloseMenu());
            MenuButton(card, 186, "Letzten Spielstand laden", () => { mining.Crew.Load(); mining.CloseMenu(); });
            MenuButton(card, 240, "Einstellungen", () => mining.OpenMenu(FieldMenu.Settings));
            MenuButton(card, 294, "Beenden", Application.Quit);
            titleStatus = UiKit.Label(card, font, 30, 356, 400, 52, 13, UiKit.Muted, false, TextAlignmentOptions.Center);
            titleStatus.text = "WASD · Maus · LMB bohren · E interagieren · Esc Pause\nGamepad: X bohren · Y interagieren · Start Pause";
            veil.gameObject.SetActive(false);
            return veil;
        }

        private RectTransform BuildPause(RectTransform screen)
        {
            var veil = Fullscreen(screen, "Pause", new Color32(20, 16, 52, 150));
            var card = UiKit.Panel(veil, "Pausekarte", new Vector2(380, 446), UiKit.Navy);
            UiKit.Round(card.GetComponent<Image>(), 32);
            UiKit.Label(card, font, 0, 20, 380, 44, 32, UiKit.Paper, true, TextAlignmentOptions.Center).text = "Pause";
            pauseFirst = MenuButton(card, 78, "Weiter", () => mining.CloseMenu(), 320);
            MenuButton(card, 128, "Speichern (F5)", () => { mining.Crew.Save(); pauseStatus.text = "Gespeichert."; }, 320);
            MenuButton(card, 178, "Letzten Stand laden (F9)", () => { mining.Crew.Load(); mining.CloseMenu(); }, 320);
            MenuButton(card, 228, "Einstellungen (F10)", () => mining.OpenMenu(FieldMenu.Settings), 320);
            MenuButton(card, 278, "Titelbildschirm", () => mining.OpenMenu(FieldMenu.Title), 320);
            MenuButton(card, 328, "Spiel beenden", Application.Quit, 320);
            pauseStatus = UiKit.Label(card, font, 30, 384, 320, 44, 13, UiKit.Muted, false, TextAlignmentOptions.Center);
            veil.gameObject.SetActive(false);
            return veil;
        }

        private Button MenuButton(RectTransform card, float y, string text, UnityEngine.Events.UnityAction action, float width = 360)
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
            label.text = text;
            label.fontSize = 20;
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

        private void LateUpdate()
        {
            if (!mining || mining.Menu == shown) return;
            shown = mining.Menu;
            pause.gameObject.SetActive(shown == FieldMenu.Pause);
            title.gameObject.SetActive(shown == FieldMenu.Title);
            if (shown == FieldMenu.Pause)
            {
                pauseStatus.text = mining.Crew != null && mining.Crew.Paired
                    ? "Crew verbunden: Das Spiel läuft weiter." : "Solo: Die Zeit steht still.";
                EventSystem.current?.SetSelectedGameObject(pauseFirst.gameObject);
            }
            if (shown == FieldMenu.Title) EventSystem.current?.SetSelectedGameObject(titleFirst.gameObject);
        }
    }
}
