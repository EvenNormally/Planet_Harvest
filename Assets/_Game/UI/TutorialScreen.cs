using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The guide page (pause menu, "Anleitung"): the tutorial to read again. Left its five chapters with their progress,
    /// right the steps of the chosen chapter in the wording of the next-step card, each ticked once it is done. Below,
    /// the switch that takes the hints off the HUD. Everything is read from the HUD's <see cref="TutorialGuide"/>, so page
    /// and card show the same state; nothing can be done here but read.
    /// </summary>
    public sealed class TutorialScreen : MonoBehaviour
    {
        /// <summary>Scene object names (test contract).</summary>
        public const string ObjectName = "Anleitung", ChapterPrefix = "Kapitel:", StepPrefix = "Schritt:", TipsName = "Hinweise", CloseName = "Schliessen";
        private const float Width = 900, Height = 620, Side = 30, ListX = 300, ListY = 78, ListWidth = Width - ListX - Side, ListHeight = 456;
        private const float RowText = ListWidth - 58, RowGap = 8;
        private const int MaxRows = 8;

        private EarthMining mining;
        private EarthHud hud;
        private RectTransform veil;
        private TextMeshProUGUI title, subtitle, tipsLabel, closeLabel;
        private Button tipsButton;
        private readonly Button[] chapters = new Button[Tutorial.ChapterCount];
        private readonly TextMeshProUGUI[] chapterNames = new TextMeshProUGUI[Tutorial.ChapterCount];
        private readonly TextMeshProUGUI[] chapterCounts = new TextMeshProUGUI[Tutorial.ChapterCount];
        private readonly Glide[] chapterBars = new Glide[Tutorial.ChapterCount];
        private readonly RectTransform[] rows = new RectTransform[MaxRows];
        private readonly TextMeshProUGUI[] rowTexts = new TextMeshProUGUI[MaxRows];
        private readonly Image[] rowTicks = new Image[MaxRows], rowRings = new Image[MaxRows];
        private TutorialChapter chosen;
        private int stamp = -1, doneStamp = -1;

        /// <summary>The chapter whose steps are listed.</summary>
        public TutorialChapter Chosen => chosen;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            hud = GetComponent<EarthHud>();
            veil = ScreenKit.Veil(screen, ObjectName, out var card, new Vector2(Width, Height));
            var plate = card.gameObject.AddComponent<Image>();
            plate.color = UiKit.Deep;
            UiKit.Round(plate, 24);
            title = UiKit.Label(card, UiKit.Font, Side, 14, 400, 36, 26, UiKit.Paper, TextRole.Title, true);
            subtitle = UiKit.Label(card, UiKit.Font, Side, 52, Width - 2 * Side, 20, 13, UiKit.Muted, TextRole.Hint, true);

            for (int i = 0; i < chapters.Length; i++)
            {
                var chapter = (TutorialChapter)i;
                var (button, label) = ScreenKit.Pill(card, Side, ListY + i * 64, ListX - Side - 14, 56, 16, () => Choose(chapter), ButtonVoice.Tab);
                button.name = ChapterPrefix + i;
                var tile = (RectTransform)button.transform;
                label.rectTransform.anchoredPosition = new Vector2(16, -5);
                label.rectTransform.sizeDelta = new Vector2(170, 26);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                chapters[i] = button;
                chapterNames[i] = label;
                chapterCounts[i] = UiKit.Label(tile, UiKit.Font, 190, 5, 50, 26, 13, UiKit.Muted, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
                chapterBars[i] = UiGauges.Segments(tile, "Fortschritt", 16, 36, 224, 5,
                    Tutorial.Last(chapter) - Tutorial.First(chapter) + 1, UiKit.Selection);
            }

            var well = ScreenKit.Panel(card, "Schritte", ListX, ListY, ListWidth, ListHeight).rectTransform;
            for (int i = 0; i < MaxRows; i++)
            {
                var row = (RectTransform)new GameObject(StepPrefix + i, typeof(RectTransform)).transform;
                row.SetParent(well, false);
                row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                row.sizeDelta = new Vector2(ListWidth, 40);
                rows[i] = row;
                rowRings[i] = UiKit.Picture(row, "Offen", IconKit.Get(Icon.StateRing, UiKit.Muted), 16, 2, 18, 18);
                rowTicks[i] = UiKit.Picture(row, "Erledigt", IconKit.Get(Icon.StateTick, UiKit.Mint), 16, 2, 18, 18);
                rowTexts[i] = UiKit.Label(row, UiKit.Font, 44, 0, RowText, 40, 14, UiKit.Paper, TextRole.Body);
                rowTexts[i].alignment = TextAlignmentOptions.TopLeft;
            }

            (tipsButton, tipsLabel) = FrameKit.Tile(card, Side, Height - 62, 330, 40, 15, Icon.ActList, ToggleTips, ButtonVoice.Step);
            tipsButton.name = TipsName;
            Button close;
            (close, closeLabel) = FrameKit.Tile(card, Width - Side - 250, Height - 62, 250, 40, 15, Icon.StateCross, () => mining.CloseMenu(), ButtonVoice.Back);
            close.name = CloseName;
        }

        private void ToggleTips()
        {
            hud.TutorialGuide.SetTips(!hud.TutorialGuide.Tips);
            stamp = -1;
        }

        public void Choose(TutorialChapter chapter)
        {
            chosen = chapter;
            stamp = -1;
        }

        private void LateUpdate()
        {
            bool open = mining && mining.Menu == FieldMenu.Tutorial;
            if (veil.gameObject.activeSelf != open)
            {
                veil.gameObject.SetActive(open);
                if (!open) return;
                var guide = hud.TutorialGuide;
                // Opens at the chapter the player is in.
                chosen = guide.HasStep ? guide.Chapter : TutorialChapter.Landing;
                stamp = -1;
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(chapters[(int)chosen].gameObject);
            }
            if (open) Refresh();
        }

        /// <summary>Texts are rebuilt when chapter, language or keys change; ticks and bars whenever a step was done.</summary>
        private void Refresh()
        {
            var guide = hud.TutorialGuide;
            ref readonly var state = ref guide.State;
            int texts = (Localization.Revision * 397 ^ InputHints.Revision) * 7 + (int)chosen + (guide.Tips ? 64 : 0);
            int first = (int)Tutorial.First(chosen), count = (int)Tutorial.Last(chosen) - first + 1;
            if (texts != stamp)
            {
                stamp = texts;
                doneStamp = -1;
                title.text = Localization.Text("tutorial.title");
                subtitle.text = Localization.Text("tutorial.subtitle");
                tipsLabel.text = Localization.Text(guide.Tips ? "tutorial.tipsOn" : "tutorial.tipsOff");
                closeLabel.text = Localization.Text("tutorial.close");
                ScreenKit.SetActive(tipsButton, tipsLabel, guide.Tips);
                for (int i = 0; i < chapters.Length; i++)
                {
                    chapterNames[i].text = TutorialText.ChapterName((TutorialChapter)i);
                    ScreenKit.SetActive(chapters[i], chapterNames[i], i == (int)chosen);
                }
                var facts = guide.Facts;
                float y = 14;
                for (int i = 0; i < MaxRows; i++)
                {
                    bool used = i < count;
                    if (rows[i].gameObject.activeSelf != used) rows[i].gameObject.SetActive(used);
                    if (!used) continue;
                    var label = rowTexts[i];
                    string text = UiText.Keys(TutorialText.Step((TutorialStep)(first + i), state, facts));
                    label.text = text;
                    label.fontSize = label.fontSizeMax;
                    float height = Mathf.Max(20, label.GetPreferredValues(text, RowText, 0).y + 2);
                    label.rectTransform.sizeDelta = new Vector2(RowText, height);
                    rows[i].anchoredPosition = new Vector2(0, -y);
                    rows[i].sizeDelta = new Vector2(ListWidth, height);
                    y += height + RowGap;
                }
            }

            int done = 0;
            for (int i = 0; i < Tutorial.StepCount; i++)
                if (Tutorial.Done((TutorialStep)i, state)) done |= 1 << i;
            int open = guide.HasStep ? (int)guide.Step : -1;
            if (done * 31 + open == doneStamp) return;
            doneStamp = done * 31 + open;
            for (int i = 0; i < chapters.Length; i++)
            {
                int reached = Tutorial.Progress((TutorialChapter)i, state, out int total);
                chapterCounts[i].text = Localization.Format("tutorial.progress", reached, total);
                chapterBars[i].Snap(total > 0 ? (float)reached / total : 0);
            }
            for (int i = 0; i < count; i++)
            {
                bool ticked = (done & 1 << (first + i)) != 0;
                rowTicks[i].enabled = ticked;
                rowRings[i].enabled = !ticked;
                // The open step stands out; what is done steps back.
                rowTexts[i].color = ticked ? UiKit.Muted : first + i == open ? UiKit.Selection : UiKit.Paper;
            }
        }
    }
}
