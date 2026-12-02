using PlanetHarvest.Mining;
using PlanetHarvest.Station;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Screen of the two station minigames (FieldMenu.Minigame): score, time, the current prompt, a small playfield
    /// and the result. A/D/W and Space (pad: d-pad and A) play, E restarts after the round, Esc leaves. Local to each
    /// player; the expedition keeps running. Names follow Docs/QA/Testvertrag.md.
    /// </summary>
    public sealed class MinigameView : MonoBehaviour
    {
        private const float Width = 760, Height = 460, Field = 680;
        private EarthMining mining;
        private RectTransform veil, card;
        private TextMeshProUGUI title, score, time, order, result, footer;
        private Image aimMark, goalMark, bar;
        private RectTransform field;
        private MinigameRound round;
        private bool open;
        private int seed = 7;

        /// <summary>Which machine was used last.</summary>
        public bool Scrapball { get; set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Minispiel.Panel", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(255, 150, 40, 140), 3);
            title = Text("Titel", 30, 14, Width - 60, 36, 28, UiKit.Paper);
            score = Text("Punkte", 40, 62, 300, 30, 22, UiKit.Selection);
            time = Text("Zeit", Width - 340, 62, 300, 30, 22, UiKit.Mint);
            time.alignment = TextAlignmentOptions.MidlineRight;
            order = Text("Auftrag", 40, 104, Width - 80, 100, 20, UiKit.Paper);
            order.alignment = TextAlignmentOptions.Center;
            var board = ScreenKit.Panel(card, "Spielfeld", 40, 214, Field, 120);
            field = board.rectTransform;
            bar = ScreenKit.Bar(field, 20, 92, Field - 40, 14);
            goalMark = Mark("Tor", UiKit.Mint, 90, 56);
            aimMark = Mark("Zielarm", UiKit.Orange, 12, 72);
            result = Text("Ergebnis", 40, 344, Width - 80, 60, 24, UiKit.Selection);
            result.alignment = TextAlignmentOptions.Center;
            footer = ScreenKit.KeyHint(card, 30, Height - 40, Width - 60, TextAlignmentOptions.Midline);
        }

        private TextMeshProUGUI Text(string name, float x, float y, float w, float h, int size, Color color)
        {
            var label = UiKit.Label(card, UiKit.Font, x, y, w, h, size, color, TextRole.Value, true);
            label.name = name;
            return label;
        }

        private Image Mark(string name, Color color, float width, float height)
        {
            var image = UiKit.Box(field, 0, 18, width, height, color);
            image.name = name;
            UiKit.Round(image, 6);
            return image;
        }

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Minigame;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                if (open) { veil.SetAsLastSibling(); Restart(); }
                else round = null;
                // The key that opened the screen is not part of the round.
                return;
            }
            if (!open || round == null) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (round.Over)
            {
                if (keys?.eKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true) Restart();
            }
            else
            {
                if (keys?.aKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) round.Press(MinigameKey.Left);
                if (keys?.dKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true) round.Press(MinigameKey.Right);
                if (keys?.wKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) round.Press(MinigameKey.Up);
                if (keys?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true) round.Press(MinigameKey.Fire);
                round.Advance(Time.unscaledDeltaTime);
            }
            Show();
        }

        private void Restart()
        {
            round = Scrapball ? (MinigameRound)new ScrapballGame(seed++) : new CargoSorterGame(seed++);
            title.text = Localization.Text(Scrapball ? "mini.scrap.title" : "mini.sort.title");
            footer.text = Localization.Text(Scrapball ? "mini.scrap.keys" : "mini.sort.keys");
            field.gameObject.SetActive(true);
            Show();
        }

        private static string KeyName(MinigameKey key) => key == MinigameKey.Left ? "[A]" : key == MinigameKey.Right ? "[D]"
            : key == MinigameKey.Up ? "[W]" : "[Space]";

        private void Show()
        {
            score.text = Localization.Format("mini.score", round.Score);
            time.text = Localization.Format("mini.time", Mathf.CeilToInt(round.TimeLeft));
            result.text = round.Over ? Localization.Format("mini.result", round.Score) : string.Empty;
            if (round is ScrapballGame ball)
            {
                goalMark.gameObject.SetActive(true);
                aimMark.gameObject.SetActive(true);
                goalMark.rectTransform.anchoredPosition = new Vector2(Field / 2 + ball.Goal * (Field / 2 - 60) - 45, -18);
                aimMark.rectTransform.anchoredPosition = new Vector2(Field / 2 + ball.Aim * (Field / 2 - 60) - 6, -10);
                ScreenKit.SetBar(bar, ball.BallsLeft / (float)ScrapballGame.Balls, Field - 40);
                order.text = round.Over ? Localization.Text("mini.over")
                    : ball.Lined ? Localization.Format("mini.scrap.now", KeyName(MinigameKey.Fire))
                    : ball.LastThrow > 0 ? Localization.Text("mini.scrap.hit")
                    : ball.LastThrow < 0 ? Localization.Text("mini.scrap.miss")
                    : Localization.Format("mini.scrap.wait", ball.BallsLeft);
                return;
            }
            var sorter = (CargoSorterGame)round;
            goalMark.gameObject.SetActive(false);
            aimMark.gameObject.SetActive(false);
            ScreenKit.SetBar(bar, 1 - sorter.FormNumber / (float)CargoSorterGame.Forms, Field - 40);
            order.text = round.Over ? Localization.Format("mini.sort.over", sorter.Rejections)
                : sorter.Pending ? Localization.Format("mini.sort.pending", sorter.FormNumber)
                : Localization.Format("mini.sort.form", sorter.FormNumber, Localization.Text("mini.sort.cargo" + sorter.Cargo),
                    Localization.Text("mini.sort.remark" + sorter.Remark), KeyName(sorter.Chute));
        }
    }
}
