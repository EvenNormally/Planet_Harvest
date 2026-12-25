using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using PlanetHarvest.Station;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Screen of the two station minigames (FieldMenu.Minigame): score, a ring that runs down with the time, the current
    /// prompt, a small playfield (arm and hoop, or the three chutes with their keys) and the result. A/D/W and Space
    /// (pad: d-pad and A) play, E restarts after the round, Esc leaves. Local to each player; the expedition keeps
    /// running. Names follow Docs/QA/Testvertrag.md. Texts are only written when they would read differently.
    /// </summary>
    public sealed class MinigameView : MonoBehaviour
    {
        private const float Width = 640, Height = 372, Field = 600, Reach = Field / 2 - 60;
        private EarthMining mining;
        private RectTransform veil, card, chuteGroup;
        private TextMeshProUGUI title, score, time, order, result, footer;
        private Image aimMark, goalMark, track;
        private Glide clock, steps;
        private readonly Image[] chutes = new Image[3];
        private readonly RectTransform[] chuteKeys = new RectTransform[3];
        private RectTransform field;
        private MinigameRound round;
        private bool open;
        private int seed = 7, signature;

        /// <summary>The chutes from left to right as they lie under the hand.</summary>
        private static readonly MinigameKey[] ChuteOrder = { MinigameKey.Left, MinigameKey.Up, MinigameKey.Right };

        /// <summary>Which machine was used last.</summary>
        public bool Scrapball { get; set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Minispiel.Panel", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            UiKit.Round(background, 24);
            title = Text("Titel", 20, 10, Width - 40, 28, 20, UiKit.Paper);
            score = Text("Punkte", 20, 44, 260, 26, 18, UiKit.Selection);
            time = Text("Zeit", Width - 320, 44, 264, 26, 16, UiKit.Paper);
            time.alignment = TextAlignmentOptions.MidlineRight;
            clock = UiGauges.Ring(card, "Zeitring", Width - 48, 43, 28, UiKit.Orange, 5);
            order = Text("Auftrag", 20, 78, Width - 40, 88, 17, UiKit.Paper);
            order.alignment = TextAlignmentOptions.Center;
            field = ScreenKit.Panel(card, "Spielfeld", 20, 172, Field, 108).rectTransform;
            steps = UiGauges.Segments(field, "Vorrat", 20, 88, Field - 40, 9, ScrapballGame.Balls, UiKit.Orange);
            track = UiKit.Box(field, 20, 43, Field - 40, 2, UiKit.NavyLight);
            track.name = "Bahn";
            goalMark = Mark("Tor", UiKit.Mint, 90, 48);
            aimMark = Mark("Zielarm", UiKit.Orange, 12, 64);
            BuildChutes();
            result = Text("Ergebnis", 20, 288, Width - 40, 34, 18, UiKit.Selection);
            result.alignment = TextAlignmentOptions.Center;
            footer = ScreenKit.KeyHint(card, 20, Height - 40, Width - 40, TextAlignmentOptions.Midline);
        }

        private void BuildChutes()
        {
            chuteGroup = (RectTransform)new GameObject("Fächer", typeof(RectTransform)).transform;
            chuteGroup.SetParent(field, false);
            chuteGroup.anchorMin = chuteGroup.anchorMax = chuteGroup.pivot = Vector2.up;
            chuteGroup.anchoredPosition = Vector2.zero;
            chuteGroup.sizeDelta = new Vector2(Field, 84);
            for (int i = 0; i < chutes.Length; i++)
            {
                chutes[i] = UiKit.Box(chuteGroup, 60 + i * 170, 12, 140, 64, UiKit.DeepTile);
                chutes[i].name = "Fach";
                UiKit.Round(chutes[i], 18);
                UiKit.Picture(chutes[i].rectTransform, "Symbol", IconKit.Get(Icon.ActUnload), 40, 20, 24, 24);
                chuteKeys[i] = UiGauges.KeyCap(chutes[i].rectTransform, "Taste", 74, 20, 24);
            }
        }

        private TextMeshProUGUI Text(string name, float x, float y, float w, float h, int size, Color color)
        {
            var label = UiKit.Label(card, UiKit.Font, x, y, w, h, size, color, TextRole.Value, true);
            label.name = name;
            return label;
        }

        private Image Mark(string name, Color color, float width, float height)
        {
            var image = UiKit.Box(field, 0, 44 - height * .5f, width, height, color);
            image.name = name;
            UiKit.Round(image, 8);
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
                if (keys?.eKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                {
                    UiSound.Press(ButtonVoice.Click);
                    Restart();
                }
            }
            else
            {
                if (keys?.aKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) Press(MinigameKey.Left);
                if (keys?.dKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true) Press(MinigameKey.Right);
                if (keys?.wKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) Press(MinigameKey.Up);
                if (keys?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true) Press(MinigameKey.Fire);
                round.Advance(Time.unscaledDeltaTime);
            }
            Show();
        }

        private void Press(MinigameKey key)
        {
            UiSound.Blip();
            round.Press(key);
        }

        private void Restart()
        {
            round = Scrapball ? (MinigameRound)new ScrapballGame(seed++) : new CargoSorterGame(seed++);
            title.text = Localization.Text(Scrapball ? "mini.scrap.title" : "mini.sort.title");
            footer.text = Localization.Text(Scrapball ? "mini.scrap.keys" : "mini.sort.keys");
            field.gameObject.SetActive(true);
            goalMark.gameObject.SetActive(Scrapball);
            aimMark.gameObject.SetActive(Scrapball);
            track.gameObject.SetActive(Scrapball);
            chuteGroup.gameObject.SetActive(!Scrapball);
            steps.Shape.Count = Scrapball ? ScrapballGame.Balls : CargoSorterGame.Forms;
            clock.Snap(1);
            steps.Snap(1);
            signature = 0;
            Show();
        }

        private static string KeyName(MinigameKey key) => key == MinigameKey.Left ? "[A]" : key == MinigameKey.Right ? "[D]"
            : key == MinigameKey.Up ? "[W]" : "[Space]";

        /// <summary>Name on the key cap of a chute for the device in hand.</summary>
        private static string CapName(MinigameKey key)
        {
            bool pad = InputHints.Scheme == InputScheme.Gamepad;
            return key == MinigameKey.Left ? pad ? InputHints.Short("<Gamepad>/dpad/left") : "A"
                : key == MinigameKey.Right ? pad ? InputHints.Short("<Gamepad>/dpad/right") : "D"
                : pad ? InputHints.Short("<Gamepad>/dpad/up") : "W";
        }

        private void Show()
        {
            var ball = round as ScrapballGame;
            var sorter = round as CargoSorterGame;
            int seconds = Mathf.CeilToInt(round.TimeLeft);
            clock.Set(round.TimeLeft / (ball != null ? ScrapballGame.Seconds : CargoSorterGame.Seconds));
            if (ball != null)
            {
                goalMark.rectTransform.anchoredPosition = new Vector2(Field / 2 + ball.Goal * Reach - 45, goalMark.rectTransform.anchoredPosition.y);
                aimMark.rectTransform.anchoredPosition = new Vector2(Field / 2 + ball.Aim * Reach - 6, aimMark.rectTransform.anchoredPosition.y);
            }
            int now = System.HashCode.Combine(round.Score, seconds, round.Over, Localization.Revision, InputHints.Revision,
                ball != null ? System.HashCode.Combine(ball.BallsLeft, ball.Lined, ball.LastThrow)
                    : System.HashCode.Combine(sorter.FormNumber, sorter.Pending, sorter.Rejections, (int)sorter.Chute)) | 1;
            if (now == signature) return;
            signature = now;
            score.text = Localization.Format("mini.score", round.Score);
            time.text = Localization.Format("mini.time", seconds);
            clock.Shape.color = seconds <= 10 ? UiKit.Pink : UiKit.Orange;
            string again = InputHints.Scheme == InputScheme.Gamepad ? "[Y]" : "[E]";
            result.text = round.Over ? UiText.Keys(Localization.Format("mini.again", round.Score, again)) : string.Empty;
            if (ball != null)
            {
                goalMark.color = ball.Lined && !round.Over ? UiKit.Mint : UiKit.Steel;
                steps.Set(ball.BallsLeft / (float)ScrapballGame.Balls);
                order.text = round.Over ? Localization.Text("mini.over")
                    : ball.Lined ? Localization.Format("mini.scrap.now", KeyName(MinigameKey.Fire))
                    : ball.LastThrow > 0 ? Localization.Text("mini.scrap.hit")
                    : ball.LastThrow < 0 ? Localization.Text("mini.scrap.miss")
                    : Localization.Format("mini.scrap.wait", ball.BallsLeft);
                return;
            }
            steps.Set(1 - sorter.FormNumber / (float)CargoSorterGame.Forms);
            for (int i = 0; i < chutes.Length; i++)
            {
                // The stamped chute lights up; while a form is being processed all of them stay dark.
                chutes[i].color = !round.Over && !sorter.Pending && ChuteOrder[i] == sorter.Chute ? UiKit.TileActive : UiKit.DeepTile;
                UiGauges.SetKeyCap(chuteKeys[i], CapName(ChuteOrder[i]));
            }
            order.text = round.Over ? Localization.Format("mini.sort.over", sorter.Rejections)
                : sorter.Pending ? Localization.Format("mini.sort.pending", sorter.FormNumber)
                : Localization.Format("mini.sort.form", sorter.FormNumber, Localization.Text("mini.sort.cargo" + sorter.Cargo),
                    Localization.Text("mini.sort.remark" + sorter.Remark), KeyName(sorter.Chute));
        }
    }
}
