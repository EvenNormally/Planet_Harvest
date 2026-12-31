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
    /// right on the glass the steps of the chosen chapter in the wording of the next-step card, each ticked once it is
    /// done. Below, the switch that takes the hints off the HUD. Everything is read from the HUD's
    /// <see cref="TutorialGuide"/>, so page and card show the same state; nothing can be done here but read.
    /// </summary>
    public sealed class TutorialScreen : MonoBehaviour
    {
        /// <summary>Scene object names (test contract).</summary>
        public const string ObjectName = "Anleitung", ChapterPrefix = "Kapitel:", StepPrefix = "Schritt:", TipsName = "Hinweise", CloseName = "Schliessen";
        private const float Width = 920, Height = 640;
        /// <summary>Inside the window: the chapters, the steps beside them, the row with switch and key below.</summary>
        private const float BodyW = Width - CasingKit.Pad * 2, KeyY = Height - CasingFrame.FullHead - CasingKit.Gap - CasingKit.Pad - CasingKit.KeyHeight,
            PaneH = KeyY - CasingKit.Gap, ListW = 270, StepsX = ListW + CasingKit.Gap, StepsW = BodyW - StepsX;
        private const float ChapterW = ListW - 12 - CasingControls.ScrollInset, ChapterH = 68, ChapterStep = 74;
        private const float StepsY = 62, RowW = StepsW - 16 - CasingControls.ScrollInset, RowText = RowW - 44 - 10, RowGap = 8;
        private const int MaxRows = 8;

        private EarthMining mining;
        private EarthHud hud;
        private CasingWindow window;
        private TextMeshProUGUI tipsLabel, heading, headingCount;
        private CasingToggle tips;
        private CasingKey close;
        private CasingGlide headingBar;
        private ScrollRect steps;
        private readonly Button[] chapters = new Button[Tutorial.ChapterCount];
        private readonly Image[] chapterStrips = new Image[Tutorial.ChapterCount];
        private readonly TextMeshProUGUI[] chapterNames = new TextMeshProUGUI[Tutorial.ChapterCount];
        private readonly TextMeshProUGUI[] chapterCounts = new TextMeshProUGUI[Tutorial.ChapterCount];
        private readonly CasingGlide[] chapterBars = new CasingGlide[Tutorial.ChapterCount];
        private readonly RectTransform[] rows = new RectTransform[MaxRows];
        private readonly TextMeshProUGUI[] rowTexts = new TextMeshProUGUI[MaxRows];
        private readonly Image[] rowTicks = new Image[MaxRows], rowRings = new Image[MaxRows];
        private TutorialChapter chosen, listed = (TutorialChapter)(-1);
        private int stamp = -1, doneStamp = -1;

        /// <summary>The chapter whose steps are listed.</summary>
        public TutorialChapter Chosen => chosen;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            hud = GetComponent<EarthHud>();
            window = CasingFrame.Window(screen, ObjectName, new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu(), true);
            BuildChapters();
            BuildSteps();

            float middle = KeyY + (CasingKit.KeyHeight - 24) * .5f;
            tips = CasingControls.Toggle(window.Main, TipsName, 6, middle, ToggleTips);
            ButtonSound.Give(tips.Button, ButtonVoice.Step);
            tipsLabel = CasingKit.Text(window.Main, "Hinweistext", 64, KeyY, 360, CasingKit.KeyHeight, 15, CasingKit.Cream, TextRole.Value, true);
            close = CasingControls.Key(window.Main, CloseName, BodyW - 250, KeyY, 250, CasingKit.KeyHeight, () => mining.CloseMenu(), KeyLook.Primary, ButtonVoice.Back);
        }

        private void BuildChapters()
        {
            var pane = CasingKit.Pane(window.Main, "Kapitel", 0, 0, ListW, PaneH, false).rectTransform;
            var list = CasingControls.Scroll(pane, "Liste", 6, 6, ListW - 12, PaneH - 12);
            for (int i = 0; i < chapters.Length; i++)
            {
                var chapter = (TutorialChapter)i;
                chapters[i] = CasingControls.ListRow(list.content, ChapterPrefix + i, 0, 4 + i * ChapterStep, ChapterW, ChapterH, () => Choose(chapter),
                    ButtonVoice.Tab, list);
                var tile = (RectTransform)chapters[i].transform;
                chapterStrips[i] = CasingKit.Box(tile, 2, 10, 4, ChapterH - 20, CasingKit.Readout);
                chapterStrips[i].name = "Leuchte";
                chapterNames[i] = CasingKit.Text(tile, "Name", 16, 8, ChapterW - 16 - 62, 26, 17, CasingKit.Cream, TextRole.Value, true);
                chapterCounts[i] = CasingKit.Text(tile, "Zahl", ChapterW - 60, 8, 48, 26, 13, CasingKit.Dim, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
                chapterBars[i] = CasingGauges.Bar(tile, "Fortschritt", 16, 44, ChapterW - 28, 8, Tutorial.Last(chapter) - Tutorial.First(chapter) + 1,
                    CasingKit.Readout);
                if (i > 0) CasingKit.Hair(list.content, 10, 4 + i * ChapterStep - 3.5f, ChapterW - 20, 1);
            }
            CasingControls.SetScrollHeight(list, 8 + chapters.Length * ChapterStep, true);
        }

        private void BuildSteps()
        {
            var pane = CasingKit.Pane(window.Main, "Glas", StepsX, 0, StepsW, PaneH, false).rectTransform;
            heading = CasingKit.Text(pane, "Überschrift", 18, 8, StepsW - 36 - 90, 30, 20, CasingKit.Cream, TextRole.Heading, true);
            headingCount = CasingKit.Text(pane, "Zahl", StepsW - 18 - 80, 8, 80, 30, 18, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            headingBar = CasingGauges.Bar(pane, "Fortschritt", 18, 44, StepsW - 36, 9, MaxRows, CasingKit.Readout);
            steps = CasingControls.Scroll(pane, "Schritte", 8, StepsY, StepsW - 16, PaneH - StepsY - 8);
            for (int i = 0; i < MaxRows; i++)
            {
                var row = (RectTransform)new GameObject(StepPrefix + i, typeof(RectTransform)).transform;
                row.SetParent(steps.content, false);
                row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                row.sizeDelta = new Vector2(RowW, 40);
                rows[i] = row;
                rowRings[i] = CasingKit.Picture(row, "Offen", IconKit.Get(Icon.StateRing, CasingKit.Dim), 14, 1, 18, 18, Color.white);
                rowTicks[i] = CasingKit.Picture(row, "Erledigt", IconKit.Get(Icon.StateTick, CasingKit.LampOk), 14, 1, 18, 18, Color.white);
                rowTexts[i] = CasingKit.Text(row, "Text", 44, 0, RowText, 40, 14, CasingKit.Cream, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            }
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
            if (window.Root.gameObject.activeSelf != open)
            {
                window.Root.gameObject.SetActive(open);
                if (!open) { window.Reset(); return; }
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
                window.SetTitle(Localization.Text("tutorial.title"));
                window.SetStatus(Localization.Text("tutorial.subtitle"), CasingKit.LampOk, false);
                tipsLabel.text = Localization.Text(guide.Tips ? "tutorial.tipsOn" : "tutorial.tipsOff");
                tips.Set(guide.Tips);
                close.SetText(Localization.Text("tutorial.close"));
                heading.text = TutorialText.ChapterName(chosen);
                for (int i = 0; i < chapters.Length; i++)
                {
                    chapterNames[i].text = TutorialText.ChapterName((TutorialChapter)i);
                    chapterNames[i].color = i == (int)chosen ? CasingKit.Readout : CasingKit.Cream;
                    chapterStrips[i].enabled = i == (int)chosen;
                }
                var facts = guide.Facts;
                float y = 10;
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
                    rows[i].sizeDelta = new Vector2(RowW, height);
                    y += height + RowGap;
                }
                CasingControls.SetScrollHeight(steps, y, listed != chosen);
                listed = chosen;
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
                float share = total > 0 ? (float)reached / total : 0;
                chapterBars[i].Snap(share);
                if (i != (int)chosen) continue;
                headingCount.text = chapterCounts[i].text;
                headingBar.Shape.Count = total;
                headingBar.Snap(share);
            }
            for (int i = 0; i < count; i++)
            {
                bool ticked = (done & 1 << (first + i)) != 0;
                rowTicks[i].enabled = ticked;
                rowRings[i].enabled = !ticked;
                // The open step stands out; what is done steps back.
                rowTexts[i].color = ticked ? CasingKit.Dim : first + i == open ? CasingKit.LampWarn : CasingKit.Cream;
            }
        }
    }
}
