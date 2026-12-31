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
    /// Screen of the two station minigames (FieldMenu.Minigame): on the glass the score, the current prompt, a pointer
    /// instrument that runs down with the time, a small playfield (arm and hoop, or the three chutes with their keys) and
    /// the result. A/D/W and Space (pad: d-pad and A) play, E or the yellow key restarts after the round, Esc leaves.
    /// Local to each player; the expedition keeps running. Names follow Docs/QA/Testvertrag.md. Texts are only written
    /// when they would read differently.
    /// </summary>
    public sealed class MinigameView : MonoBehaviour
    {
        private const float Width = 760, Height = 440;
        /// <summary>Inside the window: the glass, on it the playfield, below it the row with the keys.</summary>
        private const float BodyW = Width - CasingKit.Pad * 2, KeyY = Height - CasingFrame.PlainHead - CasingKit.Gap - CasingKit.Pad - CasingKit.KeyHeight,
            PaneH = KeyY - CasingKit.Gap, Field = BodyW - 24, FieldY = 118, FieldH = 128, Reach = Field / 2 - 60;
        /// <summary>Middle line of the playfield, and the chutes on it.</summary>
        private const float Lane = 52, ChuteW = 190, ChutePitch = ChuteW + 22, ChuteX = (Field - ChutePitch * 2 - ChuteW) / 2;
        private EarthMining mining;
        private CasingWindow window;
        private RectTransform chuteGroup;
        private TextMeshProUGUI order, result, footer;
        private CasingReadout score;
        private CasingDial clock;
        private CasingKey again;
        private Image aimMark, goalMark, track;
        private CasingGlide steps;
        private readonly Image[] chutes = new Image[3], chuteRings = new Image[3];
        private readonly RectTransform[] chuteKeys = new RectTransform[3];
        private RectTransform field;
        private MinigameRound round;
        /// <summary>Own best scores beaten since the game was started (Progression/Achievements). They never pay.</summary>
        public int BestScores { get; private set; }
        private bool open;
        private int seed = 7, signature;

        /// <summary>The chutes from left to right as they lie under the hand.</summary>
        private static readonly MinigameKey[] ChuteOrder = { MinigameKey.Left, MinigameKey.Up, MinigameKey.Right };

        /// <summary>Which machine was used last.</summary>
        public bool Scrapball { get; set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            window = CasingFrame.Window(screen, "Minispiel.Panel", new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu());
            var pane = CasingKit.Pane(window.Main, "Glas", 0, 0, BodyW, PaneH, false).rectTransform;
            score = CasingGauges.Readout(pane, "Punktestand", 18, 20, 130, 40);
            clock = CasingGauges.Dial(pane, "Zeitzeiger", BodyW - 18 - 130, 6, 130, 108, 9, 240, 22);
            // The names of the two values are test contract (Docs/QA/Testvertrag.md).
            score.Value.name = "Punkte";
            clock.Readout.Value.name = "Zeit";
            order = CasingKit.Text(pane, "Auftrag", 156, 10, BodyW - 2 * 156, 100, 17, CasingKit.Cream, TextRole.Body, true, TextAlignmentOptions.Center);
            field = CasingKit.Tile(pane, "Spielfeld", 12, FieldY, Field, FieldH).rectTransform;
            steps = CasingGauges.Bar(field, "Vorrat", 20, FieldH - 20, Field - 40, 9, ScrapballGame.Balls, CasingKit.Primary);
            track = CasingKit.Box(field, 20, Lane - 1, Field - 40, 2, CasingKit.Track);
            track.name = "Bahn";
            goalMark = Mark("Tor", CasingArt.Ring, 1.2f, CasingKit.LampOk, 90, 60);
            aimMark = Mark("Zielarm", UiKit.Chip, 5, CasingKit.Needle, 12, 72);
            BuildChutes();
            result = CasingKit.Text(pane, "Ergebnis", 20, FieldY + FieldH + 8, BodyW - 40, 34, 18, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center);
            footer = CasingKit.Text(window.Main, "Tasten", 6, KeyY, BodyW - 6 - 236, CasingKit.KeyHeight, 13, CasingKit.Cream, TextRole.Hint);
            again = CasingControls.Key(window.Main, "Neue Runde", BodyW - 220, KeyY, 220, CasingKit.KeyHeight, Restart, KeyLook.Primary);
            // The round is played with the d-pad and A: they must not walk over the keys of the window.
            var still = new Navigation { mode = Navigation.Mode.None };
            again.Button.navigation = still;
            window.Close.Button.navigation = still;
        }

        private void BuildChutes()
        {
            chuteGroup = (RectTransform)new GameObject("Fächer", typeof(RectTransform)).transform;
            chuteGroup.SetParent(field, false);
            chuteGroup.anchorMin = chuteGroup.anchorMax = chuteGroup.pivot = Vector2.up;
            chuteGroup.anchoredPosition = Vector2.zero;
            chuteGroup.sizeDelta = new Vector2(Field, FieldH - 24);
            for (int i = 0; i < chutes.Length; i++)
            {
                chutes[i] = CasingKit.Box(chuteGroup, ChuteX + i * ChutePitch, 14, ChuteW, 76, Color.white);
                chutes[i].name = "Fach";
                CasingKit.Slice(chutes[i], CasingArt.Key);
                var area = chutes[i].rectTransform;
                CasingKit.Picture(area, "Symbol", IconKit.Get(Icon.ActUnload), ChuteW * .5f - 40, 20, 32, 32, Color.white);
                chuteKeys[i] = UiGauges.KeyCap(area, "Taste", ChuteW * .5f + 8, 22, 28);
                chuteRings[i] = Mark(area, "Gestempelt", CasingArt.Ring, 1.2f, CasingKit.Readout, ChuteW, 76, 0);
                chuteRings[i].enabled = false;
            }
        }

        private Image Mark(string name, Sprite sprite, float corners, Color32 color, float width, float height) =>
            Mark(field, name, sprite, corners, color, width, height, Lane - height * .5f);

        private static Image Mark(RectTransform parent, string name, Sprite sprite, float corners, Color32 color, float width, float height, float y)
        {
            var image = CasingKit.Box(parent, 0, y, width, height, color);
            image.name = name;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = corners;
            return image;
        }

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Minigame;
            if (wanted != open)
            {
                open = wanted;
                window.Root.gameObject.SetActive(open);
                if (open) { window.Root.SetAsLastSibling(); Restart(); }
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
                if (round.Over && Progression.AchievementMemory.Current.Score(Scrapball, round.Score)) BestScores++;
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
            window.SetTitle(Localization.Text(Scrapball ? "mini.scrap.title" : "mini.sort.title"));
            footer.text = Localization.Text(Scrapball ? "mini.scrap.keys" : "mini.sort.keys");
            goalMark.gameObject.SetActive(Scrapball);
            aimMark.gameObject.SetActive(Scrapball);
            track.gameObject.SetActive(Scrapball);
            chuteGroup.gameObject.SetActive(!Scrapball);
            steps.Shape.Count = Scrapball ? ScrapballGame.Balls : CargoSorterGame.Forms;
            clock.Glide.Snap(1);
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
            clock.Glide.Set(round.TimeLeft / (ball != null ? ScrapballGame.Seconds : CargoSorterGame.Seconds));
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
            score.Set(Localization.Number(round.Score), null, Localization.Text("mini.scoreName"));
            clock.Readout.Set(Localization.Number(seconds), "s", Localization.Text("mini.timeName"));
            clock.Fill = seconds <= 10 ? CasingKit.LampFault : CasingKit.Readout;
            bool pad = InputHints.Scheme == InputScheme.Gamepad;
            result.text = round.Over ? UiText.Keys(Localization.Format("mini.again", round.Score, pad ? "[Y]" : "[E]")) : string.Empty;
            again.SetText(Localization.Text("mini.newRound"));
            again.SetKeyCap(pad ? "Y" : "E");
            again.Button.interactable = round.Over;
            if (ball != null)
            {
                goalMark.color = ball.Lined && !round.Over ? CasingKit.LampOk : CasingKit.Dim;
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
                bool stamped = !round.Over && !sorter.Pending && ChuteOrder[i] == sorter.Chute;
                chutes[i].color = stamped ? Color.white : CasingKit.KeyDown;
                chuteRings[i].enabled = stamped;
                UiGauges.SetKeyCap(chuteKeys[i], CapName(ChuteOrder[i]));
            }
            order.text = round.Over ? Localization.Format("mini.sort.over", sorter.Rejections)
                : sorter.Pending ? Localization.Format("mini.sort.pending", sorter.FormNumber)
                : Localization.Format("mini.sort.form", sorter.FormNumber, Localization.Text("mini.sort.cargo" + sorter.Cargo),
                    Localization.Text("mini.sort.remark" + sorter.Remark), KeyName(sorter.Chute));
        }
    }
}
