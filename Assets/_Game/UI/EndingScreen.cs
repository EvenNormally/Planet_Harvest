using System.Globalization;
using System.Text;
using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Final screen after the finale cutscene: on the glass the share of the planet that was mined and shot into orbit as
    /// two instruments, the key figures of the expedition, the delivered volume of every material and slowly rising
    /// credits. The keys (and Esc) continue free mining or go back to the title screen.
    /// </summary>
    public sealed class EndingScreen : MonoBehaviour
    {
        private const float Width = 860, Height = 640;
        /// <summary>Inside the window: the glass and below it the row with the keys.</summary>
        private const float BodyW = Width - CasingKit.Pad * 2, KeyY = Height - CasingFrame.FullHead - CasingKit.Gap - CasingKit.Pad - CasingKit.KeyHeight,
            PaneH = KeyY - CasingKit.Gap, Edge = 12, KeyW = 268;
        /// <summary>Left the two instruments over the key figures, right the materials, below both the credits.</summary>
        private const float DialW = 158, DialH = 156, LeftW = DialW * 2 + 10, StatY = Edge + DialH + 8, StatH = 48, StatStep = 54, ListX = Edge + LeftW + 10,
            ListW = BodyW - ListX - Edge, UpperH = StatY - Edge + StatStep * 3 - (StatStep - StatH), CrawlY = Edge + UpperH + 10, CrawlH = PaneH - CrawlY - Edge;
        private const float MaterialH = 50;
        /// <summary>Height of the credits text: it starts below its window and leaves it at the top.</summary>
        private const float CreditsH = 240;

        private sealed class MaterialRow
        {
            public MaterialId Material;
            public TextMeshProUGUI Name, Amount;
        }

        private EarthMining mining;
        private CasingWindow window;
        private TextMeshProUGUI credits;
        private CasingKey keepMining, toTitle, toBoard;
        private CasingDial mined, orbit;
        private CasingStat balance, contracts, time;
        private ScrollRect materials;
        private MaterialRow[] rows = System.Array.Empty<MaterialRow>();
        private float crawlOffset;

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            window = CasingFrame.Window(screen, "Endsequenz", new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu(), true);
            var pane = CasingKit.Pane(window.Main, "Glas", 0, 0, BodyW, PaneH, false).rectTransform;
            mined = CasingGauges.Dial(pane, "Abgebaut", Edge, Edge, DialW, DialH, 11, 240, 28);
            orbit = CasingGauges.Dial(pane, "Im Orbit", Edge + DialW + 10, Edge, DialW, DialH, 11, 240, 28);
            orbit.Fill = CasingKit.Primary;
            balance = CasingGauges.Stat(pane, "Guthaben", Edge, StatY, LeftW, StatH, IconKit.Get(Icon.Credits));
            contracts = CasingGauges.Stat(pane, "Aufträge", Edge, StatY + StatStep, LeftW, StatH, IconKit.Get(Icon.ActList));
            time = CasingGauges.Stat(pane, "Spielzeit", Edge, StatY + StatStep * 2, LeftW, StatH, IconKit.Get(Icon.StateHourglass));
            materials = CasingControls.Scroll(pane, "Rohstoffe", ListX, Edge, ListW, UpperH);

            var crawl = CasingKit.Tile(pane, "Abspann", Edge, CrawlY, BodyW - Edge * 2, CrawlH).rectTransform;
            crawl.gameObject.AddComponent<RectMask2D>().padding = new Vector4(4, 4, 4, 4);
            credits = CasingKit.Text(crawl, "Text", 10, CrawlH, BodyW - Edge * 2 - 20, CreditsH, 16, CasingKit.Dim, TextRole.Body, false, TextAlignmentOptions.Top);

            toTitle = CasingControls.Key(window.Main, "Zum Titel", 0, KeyY, KeyW, CasingKit.KeyHeight, () => mining.Crew.LeaveToTitle(true));
            toBoard = CasingControls.Key(window.Main, "Bilanz", KeyW + 8, KeyY, BodyW - KeyW * 2 - 16, CasingKit.KeyHeight, OpenBoard, KeyLook.Plain, ButtonVoice.Tab);
            keepMining = CasingControls.Key(window.Main, "Weiter abbauen", BodyW - KeyW, KeyY, KeyW, CasingKit.KeyHeight, () => mining.CloseMenu(), KeyLook.Primary);
            BuildBoard();
        }

        // ------------------------------------------------------------------ page "Bilanz"

        private const int BoardStats = 6;
        private const float BoardTop = MenuParts.HeadHeight + 8, BoardStatH = 56, BoardStep = 62, BoardW = (BodyW - Edge * 2 - 10) / 2,
            StagesY = BoardTop + BoardStep * 3 + 30, StageH = 24;
        private static readonly Icon[] BoardIcons = { Icon.Building, Icon.StateDrop, Icon.Star, Icon.HighFive, Icon.StateHourglass, Icon.Speed };
        private static readonly string[] BoardKeys = { "board.sites", "board.finds", "board.deeds", "board.highFives", "board.finale", "board.best" };
        private RectTransform board;
        private TextMeshProUGUI boardTitle, stagesHeading;
        private readonly CasingStat[] boardStats = new CasingStat[BoardStats];
        private readonly TextMeshProUGUI[] stageNames = new TextMeshProUGUI[RecordMemory.Stages], stageTimes = new TextMeshProUGUI[RecordMemory.Stages];

        /// <summary>What the crew achieved besides the planet: finds, achievements and times, on a page of its own.</summary>
        private void BuildBoard()
        {
            board = window.AddPage("Bilanzseite");
            var glass = CasingKit.Pane(board, "Glas", 0, 0, BodyW, KeyY + CasingKit.KeyHeight, false).rectTransform;
            boardTitle = MenuParts.PageHead(glass, "Bilanz:Zurück", BodyW, CloseBoard);
            for (int i = 0; i < BoardStats; i++)
                boardStats[i] = CasingGauges.Stat(glass, BoardKeys[i], Edge + i % 2 * (BoardW + 10), BoardTop + i / 2 * BoardStep, BoardW, BoardStatH, IconKit.Get(BoardIcons[i]));
            stagesHeading = CasingKit.Text(glass, "Stufenzeiten", Edge + 6, StagesY - 28, BodyW - Edge * 2 - 12, 24, 15, CasingKit.Dim, TextRole.Heading, true);
            const int lines = RecordMemory.Stages / 2;
            var tile = CasingKit.Tile(glass, "Zeiten", Edge, StagesY, BodyW - Edge * 2, lines * StageH + 12).rectTransform;
            for (int i = 0; i < stageNames.Length; i++)
            {
                float x = 12 + i / lines * (BoardW + 5), y = 6 + i % lines * StageH;
                stageNames[i] = CasingKit.Text(tile, "Stufe", x, y, BoardW - 110, StageH, 13, CasingKit.Cream, TextRole.Caption);
                stageTimes[i] = CasingKit.Text(tile, "Dauer", x + BoardW - 104, y, 84, StageH, 14, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            }
        }

        private void CloseBoard() => window.Show(null);

        private void OpenBoard()
        {
            FillBoard();
            window.Show(board);
        }

        private void FillBoard()
        {
            var records = RecordMemory.Current;
            var digs = mining.Digs;
            var finds = mining.Finds;
            int found = 0, all = finds != null ? finds.Count : 0;
            for (int i = 0; i < all; i++) if (finds.IsDiscovered(i)) found++;
            boardTitle.text = Localization.Text("board.title");
            stagesHeading.text = Localization.Text("board.stages");
            for (int i = 0; i < BoardStats; i++) boardStats[i].SetCaption(Localization.Text(BoardKeys[i]));
            boardStats[0].Set(Localization.Format("log.count", digs != null ? digs.DoneCount : 0, digs != null ? digs.Count : 0));
            boardStats[1].Set(Localization.Format("log.count", found, all));
            boardStats[2].Set(Localization.Format("log.count", AchievementMemory.Current.EarnedCount, Achievements.Count));
            boardStats[3].Set(Localization.Number(records.Page.highFives));
            boardStats[4].Set(records.Page.finale > 0 ? LogbookScreen.Clock(records.Page.finale) : NoTime);
            boardStats[5].Set(records.BestFinale > 0 ? LogbookScreen.Clock(records.BestFinale) : NoTime);
            var contracts = mining.Elevator.Freight.Program.Contracts;
            for (int i = 0; i < stageNames.Length; i++)
            {
                bool there = i < contracts.Count;
                stageNames[i].text = there ? Localization.Format("log.stage", i + 1, contracts[i].Title) : string.Empty;
                float took = there ? records.Page.Took(i) : -1;
                stageTimes[i].text = !there ? string.Empty : took < 0 ? NoTime : LogbookScreen.Clock(took);
            }
        }

        private const string NoTime = "–";

        /// <summary>One row per material of the program, in two columns: picture, name and what was delivered of it.</summary>
        private void BuildMaterials(FreightProgram program)
        {
            if (rows.Length == program.Materials.Count) return;
            for (int i = materials.content.childCount - 1; i >= 0; i--) Destroy(materials.content.GetChild(i).gameObject);
            rows = new MaterialRow[program.Materials.Count];
            int lines = (rows.Length + 1) / 2;
            const float column = (ListW - CasingControls.ScrollInset) / 2;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i] = new MaterialRow { Material = program.Materials[i].Id };
                float x = i / lines * column, y = 4 + i % lines * MaterialH;
                CasingKit.Picture(materials.content, "Bild", GameIcons.Material(row.Material), x + 10, y + 7, 34, 34, Color.white);
                row.Name = CasingKit.Text(materials.content, "Name", x + 54, y + 4, column - 54 - 6, 18, 13, CasingKit.Dim, TextRole.Caption);
                row.Amount = CasingKit.Text(materials.content, "Menge", x + 54, y + 22, column - 54 - 6, 22, 17, CasingKit.Cream, TextRole.Value, true);
            }
            CasingControls.SetScrollHeight(materials, 8 + lines * MaterialH, true);
        }

        /// <summary>The key figures of the expedition as one text (reports, tests).</summary>
        public string Describe(EarthFreight freight, PlanetProgress progress, float playSeconds)
        {
            var text = new StringBuilder();
            text.AppendLine($"{Localization.Text("finale.mined")}:   {progress.MinedFraction * 100:F2} %   ({Localization.Number(progress.RemovedCells)} m³)");
            text.AppendLine($"{Localization.Text("ending.orbit")}:   {progress.OrbitFraction * 100:F2} %   ({Localization.Number(progress.InOrbit / HarvestInventory.CubicMetre)} m³)");
            text.AppendLine($"{Localization.Text("ending.credits")}:   {Localization.Number(freight.Credits)}");
            text.AppendLine($"{Localization.Text("ending.contracts")}:   {freight.Contracts.Completed} / {freight.Contracts.Count}");
            text.AppendLine($"{Localization.Text("ending.time")}:   {PlayTime(playSeconds)}");
            return text.ToString();
        }

        private static string PlayTime(float seconds) => $"{(int)(seconds / 3600)} h {(int)(seconds / 60 % 60)} min";

        /// <summary>Needle at the share, below it the percentage and what it is with its volume.</summary>
        private static void Fill(CasingDial dial, double share, long volume, string caption)
        {
            dial.Glide.Snap((float)share);
            dial.Readout.Set((share * 100).ToString("F2", CultureInfo.CurrentCulture), "%", $"{caption} · {Localization.Number(volume)} m³");
        }

        private void Fill()
        {
            var freight = mining.Elevator.Freight;
            var progress = mining.MeasureProgress(0);
            window.SetTitle(Localization.Text("ending.title"));
            window.SetStatus(Localization.Text(mining.FinaleDone ? "finale.subtitle" : "ending.subtitle"), CasingKit.LampOk, false);
            Fill(mined, progress.MinedFraction, progress.RemovedCells, Localization.Text("finale.mined"));
            Fill(orbit, progress.OrbitFraction, progress.InOrbit / HarvestInventory.CubicMetre, Localization.Text("ending.orbit"));
            balance.SetCaption(Localization.Text("ending.credits"));
            balance.Set(Localization.Number(freight.Credits));
            contracts.SetCaption(Localization.Text("ending.contracts"));
            contracts.Set($"{freight.Contracts.Completed} / {freight.Contracts.Count}");
            time.SetCaption(Localization.Text("ending.time"));
            time.Set(PlayTime((float)mining.PlaySeconds));
            BuildMaterials(freight.Program);
            foreach (var row in rows)
            {
                row.Name.text = row.Material.Name();
                row.Amount.text = $"{Localization.Number(freight.Delivered(row.Material) / HarvestInventory.CubicMetre)} m³";
            }
            credits.text = Localization.Text("ending.crew") + "\n\n" + Localization.Text("ending.title");
            keepMining.SetText(Localization.Text("finale.keepMining"));
            string pause = InputHints.Raw(GuideKey.Pause);
            keepMining.SetKeyCap(pause == InputHints.Unbound ? null : pause);
            toTitle.SetText(Localization.Text("finale.toTitle"));
            toBoard.SetText(Localization.Text("board.open"));
        }

        private void LateUpdate()
        {
            bool open = mining && mining.Menu == FieldMenu.Ending;
            if (window.Root.gameObject.activeSelf != open)
            {
                window.Root.gameObject.SetActive(open);
                if (!open) window.Reset();
                crawlOffset = 0;
                if (open)
                {
                    Fill();
                    EventSystem.current?.SetSelectedGameObject(keepMining.Object);
                }
            }
            if (!open) return;
            crawlOffset = Mathf.Repeat(crawlOffset + Time.unscaledDeltaTime * 18, CrawlH + CreditsH);
            credits.rectTransform.anchoredPosition = new Vector2(10, -CrawlH + crawlOffset);
        }
    }
}
