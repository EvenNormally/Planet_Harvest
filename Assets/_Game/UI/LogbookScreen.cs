using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The logbook (pause menu, "Logbuch"): left its five pages with their progress, right on the glass the entries of the
    /// chosen page, found ones ticked and with their story. Nothing can be done here but read; what is listed comes from
    /// the state of the game and from the local files of <see cref="LogbookMemory"/>, <see cref="RecordMemory"/> and
    /// <see cref="AchievementMemory"/>, so host and guest open the same book.
    /// </summary>
    public sealed class LogbookScreen : MonoBehaviour
    {
        /// <summary>Scene object names (test contract).</summary>
        public const string ObjectName = "Logbuch", PagePrefix = "Seite:", RowPrefix = "Eintrag:", CloseName = "Schliessen";
        private const float Width = 920, Height = 640;
        private const float BodyW = Width - CasingKit.Pad * 2, KeyY = Height - CasingFrame.FullHead - CasingKit.Gap - CasingKit.Pad - CasingKit.KeyHeight,
            PaneH = KeyY - CasingKit.Gap, ListW = 270, EntriesX = ListW + CasingKit.Gap, EntriesW = BodyW - EntriesX;
        private const float PageW = ListW - 12 - CasingControls.ScrollInset, PageH = 68, PageStep = 74;
        private const float EntriesY = 62, RowW = EntriesW - 16 - CasingControls.ScrollInset, TextX = 44, ValueW = 96, RowGap = 4;
        /// <summary>Seconds between two looks at the game while the book is open (a crew keeps digging).</summary>
        private const float RefreshSeconds = 1;

        private sealed class Row
        {
            public Button Button;
            public RectTransform Rect;
            public Image Tick, Ring;
            public TextMeshProUGUI Title, Detail, Value;
        }

        private EarthMining mining;
        private CasingWindow window;
        private CasingKey close;
        private TextMeshProUGUI heading, headingCount, note;
        private CasingGlide headingBar;
        private ScrollRect entries;
        private readonly Button[] pages = new Button[Logbook.PageCount];
        private readonly Image[] pageStrips = new Image[Logbook.PageCount];
        private readonly TextMeshProUGUI[] pageNames = new TextMeshProUGUI[Logbook.PageCount], pageCounts = new TextMeshProUGUI[Logbook.PageCount];
        private readonly CasingGlide[] pageBars = new CasingGlide[Logbook.PageCount];
        private readonly List<Row> rows = new List<Row>();
        private readonly List<RuinRow> ruins = new List<RuinRow>();
        private readonly MaterialId[] rich = new MaterialId[3];
        private LogbookFacts facts;
        private int used, stamp = int.MinValue, language = -1;
        private float at, nextLook;

        public LogPage Chosen { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            window = CasingFrame.Window(screen, ObjectName, new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu(), true);
            var pane = CasingKit.Pane(window.Main, "Seiten", 0, 0, ListW, PaneH, false).rectTransform;
            var list = CasingControls.Scroll(pane, "Liste", 6, 6, ListW - 12, PaneH - 12);
            for (int i = 0; i < pages.Length; i++)
            {
                var page = (LogPage)i;
                pages[i] = CasingControls.ListRow(list.content, PagePrefix + page, 0, 4 + i * PageStep, PageW, PageH, () => Choose(page), ButtonVoice.Tab, list);
                var tile = (RectTransform)pages[i].transform;
                pageStrips[i] = CasingKit.Box(tile, 2, 10, 4, PageH - 20, CasingKit.Readout);
                pageStrips[i].name = "Leuchte";
                pageNames[i] = CasingKit.Text(tile, "Name", 16, 8, PageW - 16 - 92, 26, 17, CasingKit.Cream, TextRole.Value, true);
                pageCounts[i] = CasingKit.Text(tile, "Zahl", PageW - 90, 8, 78, 26, 13, CasingKit.Dim, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
                pageBars[i] = CasingGauges.Bar(tile, "Fortschritt", 16, 44, PageW - 28, 8, 1, CasingKit.Readout);
                if (i > 0) CasingKit.Hair(list.content, 10, 4 + i * PageStep - 3.5f, PageW - 20, 1);
            }
            CasingControls.SetScrollHeight(list, 8 + pages.Length * PageStep, true);

            var glass = CasingKit.Pane(window.Main, "Glas", EntriesX, 0, EntriesW, PaneH, false).rectTransform;
            heading = CasingKit.Text(glass, "Überschrift", 18, 8, EntriesW - 36 - 130, 30, 20, CasingKit.Cream, TextRole.Heading, true);
            headingCount = CasingKit.Text(glass, "Zahl", EntriesW - 18 - 120, 8, 120, 30, 18, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            headingBar = CasingGauges.Bar(glass, "Fortschritt", 18, 44, EntriesW - 36, 9, 1, CasingKit.Readout);
            entries = CasingControls.Scroll(glass, "Einträge", 8, EntriesY, EntriesW - 16, PaneH - EntriesY - 8);

            note = CasingKit.Text(window.Main, "Hinweis", 6, KeyY, BodyW - 270, CasingKit.KeyHeight, 15, CasingKit.Cream, TextRole.Value, true);
            close = CasingControls.Key(window.Main, CloseName, BodyW - 250, KeyY, 250, CasingKit.KeyHeight, () => mining.CloseMenu(), KeyLook.Primary, ButtonVoice.Back);
        }

        public void Choose(LogPage page)
        {
            Chosen = page;
            Fill(true);
        }

        private void LateUpdate()
        {
            bool open = mining && mining.Menu == FieldMenu.Logbook;
            if (window.Root.gameObject.activeSelf != open)
            {
                window.Root.gameObject.SetActive(open);
                if (!open) { window.Reset(); return; }
                Fill(true);
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(pages[(int)Chosen].gameObject);
                return;
            }
            if (!open || (Time.unscaledTime < nextLook && language == Localization.Revision)) return;
            nextLook = Time.unscaledTime + RefreshSeconds;
            Read();
            int now = Stamp();
            if (now != stamp) Fill(false);
        }

        // ------------------------------------------------------------------ what is there

        private void Read()
        {
            var freight = mining.Elevator.Freight;
            var page = LogbookMemory.Current.Page;
            facts = new LogbookFacts
            {
                BiomeMask = page.biomes, BuiltMask = page.built, Layer = page.layer,
                OreCount = freight.Program.Materials.Count, ToolCount = MiningTools.Count, VehicleCount = VehicleBay.Count,
                Stages = freight.CompletedContracts, StageCount = freight.Contracts.Count, Deeds = AchievementMemory.Current.EarnedCount
            };
            for (int i = 0; i < facts.OreCount; i++) if (freight.Delivered(freight.Program.Materials[i].Id) > 0) facts.Ores++;
            for (int i = 0; i < facts.ToolCount; i++) if (mining.Equipment.Tools.Owns((MiningTool)i)) facts.Tools++;
            for (int i = 0; i < facts.VehicleCount; i++) if (mining.Vehicles != null && mining.Vehicles.Owned((VehicleKind)i)) facts.Vehicles++;
            if (mining.Digs != null)
            {
                facts.Sites = mining.Digs.DoneCount;
                facts.SiteCount = mining.Digs.Count;
            }
            if (mining.Finds == null) return;
            facts.FindCount = mining.Finds.Count;
            for (int i = 0; i < facts.FindCount; i++) if (mining.Finds.IsDiscovered(i)) facts.Finds++;
        }

        /// <summary>Changes with everything the open page writes; volumes only in whole cubic metres of the world page.</summary>
        private int Stamp()
        {
            unchecked
            {
                int hash = (int)Chosen * 31 + Localization.Revision;
                hash = hash * 31 + facts.BiomeMask;
                hash = hash * 31 + facts.BuiltMask;
                hash = hash * 31 + facts.Layer * 64 + facts.Ores;
                hash = hash * 31 + facts.Sites * 128 + facts.Finds;
                hash = hash * 31 + facts.Tools * 64 + facts.Vehicles;
                hash = hash * 31 + facts.Stages * 64 + facts.Deeds;
                hash = hash * 31 + mining.Equipment.Tools.Revision;
                if (Chosen == LogPage.World) hash = hash * 31 + (int)(mining.Elevator.Freight.TotalDelivered / HarvestInventory.CubicMetre) + mining.Planet.Data.RemovedCount;
                return hash;
            }
        }

        // ------------------------------------------------------------------ writing

        private void Fill(bool toTop)
        {
            nextLook = Time.unscaledTime + RefreshSeconds;
            language = Localization.Revision;
            Read();
            stamp = Stamp();
            window.SetTitle(Localization.Text("log.title"));
            window.SetStatus(Localization.Text("log.subtitle"), CasingKit.LampOk, false);
            close.SetText(Localization.Text("log.close"));
            for (int i = 0; i < pages.Length; i++)
            {
                int done = Logbook.Count((LogPage)i, facts, out int total);
                float share = total > 0 ? (float)done / total : 0;
                pageNames[i].text = Localization.Text(PageKeys[i]);
                pageNames[i].color = i == (int)Chosen ? CasingKit.Readout : CasingKit.Cream;
                pageStrips[i].enabled = i == (int)Chosen;
                pageCounts[i].text = Localization.Format("log.count", done, total);
                pageBars[i].Snap(share);
                if (i != (int)Chosen) continue;
                heading.text = pageNames[i].text;
                headingCount.text = pageCounts[i].text;
                headingBar.Snap(share);
            }
            note.text = NextMark();
            used = 0;
            at = 6;
            switch (Chosen)
            {
                case LogPage.World: World(); break;
                case LogPage.Finds: Finds(); break;
                case LogPage.Gear: Gear(); break;
                case LogPage.Chronicle: Chronicle(); break;
                default: Deeds(); break;
            }
            for (int i = used; i < rows.Count; i++) rows[i].Rect.gameObject.SetActive(false);
            CasingControls.SetScrollHeight(entries, at + 6, toTop);
        }

        private static readonly string[] PageKeys = { "log.page.World", "log.page.Finds", "log.page.Gear", "log.page.Chronicle", "log.page.Deeds" };

        /// <summary>The next mark of the planet stands below every page: there is always something ahead.</summary>
        private string NextMark()
        {
            var marks = mining.Marks;
            if (marks == null || mining.FinaleDone) return string.Empty;
            int level = marks.Level(mining.Planet.Data.RemovedCount);
            if (level >= marks.Count) return Localization.Text("log.lastMark");
            var mark = marks.At(level);
            return Localization.Format("log.nextMark", mark.Percent > 0 ? mark.Percent + " %" : Localization.Number(mark.Cells) + " m³");
        }

        private void World()
        {
            Heading("log.head.Biomes", LogSection.Biomes);
            for (int i = 0; i < Planets.SurfaceBiomes.Count; i++)
            {
                bool seen = (facts.BiomeMask & 1 << i) != 0;
                var biome = (Planets.SurfaceBiome)i;
                Entry(seen, Localization.Text(seen ? "biome." + biome : "log.unknownBiome"), seen ? Riches(biome) : Localization.Text("log.unknown"));
            }
            Heading("log.head.Layers", LogSection.Layers);
            for (int layer = Logbook.FirstLayer; layer <= Logbook.LastLayer; layer++)
            {
                bool seen = facts.Layer >= layer;
                Entry(seen, Localization.Text(seen ? "stratum." + layer : "log.unknownLayer"),
                    seen ? OreGuide.LayerLine((Planets.Stratum)layer) : Localization.Text("log.unknown"));
            }
            Heading("log.head.Ores", LogSection.Ores);
            var freight = mining.Elevator.Freight;
            for (int i = 0; i < freight.Program.Materials.Count; i++)
            {
                var material = freight.Program.Materials[i].Id;
                long volume = freight.Delivered(material);
                bool known = volume > 0 || freight.Unlocks.IsUnlocked(material);
                Entry(volume > 0, known ? material.Name() : Localization.Text("log.unknownOre"), volume > 0
                    ? Localization.Format("log.delivered", Localization.Number(volume / HarvestInventory.CubicMetre)) : Localization.Text("log.stageOpen"));
            }
        }

        private string Riches(Planets.SurfaceBiome biome)
        {
            int count = OreGuide.RichOres(biome, rich);
            if (count == 0) return Localization.Text("log.balanced");
            string ores = rich[0].Name();
            for (int i = 1; i < count; i++) ores += (i == count - 1 ? Localization.Text("prospect.and") : ", ") + rich[i].Name();
            return Localization.Format("log.rich", ores);
        }

        private void Finds()
        {
            Logbook.Ruins(mining.Digs, ruins);
            int group = -1;
            for (int i = 0; i < ruins.Count; i++)
            {
                var ruin = ruins[i];
                if (ruin.Group != group)
                {
                    group = ruin.Group;
                    string name = mining.Digs.GroupName(group);
                    mining.Digs.GroupState(name, out int done, out int all);
                    Heading(SiteText.City(name), done, all);
                }
                Entry(ruin.Done >= ruin.All, SiteText.Model(ruin.Model), Localization.Text(ruin.Done > 0 ? "site.story." + ruin.Model : "site.open"),
                    ruin.All > 1 ? Localization.Format("log.count", ruin.Done, ruin.All) : null, ruin.Done > 0);
            }
            if (facts.FindCount == 0) return;
            Heading("log.head.SeaFinds", LogSection.SeaFinds);
            for (int i = 0; i < facts.FindCount; i++)
            {
                string model = mining.Finds.PlaceOf(i).Model;
                bool seen = mining.Finds.IsDiscovered(i);
                Entry(seen, seen ? FindText.Name(model) : Localization.Text("find.unknown"), Localization.Text(seen ? "find.story." + model : "find.unknownHint"));
            }
        }

        private void Gear()
        {
            int stages = mining.Elevator.Freight.CompletedContracts;
            Heading("log.head.Tools", LogSection.Tools);
            for (int i = 0; i < facts.ToolCount; i++)
            {
                var tool = (MiningTool)i;
                var spec = MiningTools.Spec(tool);
                bool owned = mining.Equipment.Tools.Owns(tool);
                int level = mining.Equipment.Tools.Level(tool);
                Entry(owned, spec.Name, owned ? level > 0 ? Localization.Format("log.toolStage", level) : Localization.Text("log.owned")
                    : Offer(spec.RequiredContracts, spec.Price, stages));
            }
            Heading("log.head.Vehicles", LogSection.Vehicles);
            for (int i = 0; i < facts.VehicleCount; i++)
            {
                var spec = VehicleBay.Spec((VehicleKind)i);
                bool owned = mining.Vehicles != null && mining.Vehicles.Owned((VehicleKind)i);
                Entry(owned, spec.Name, owned ? Localization.Text("log.owned") : Offer(spec.RequiredContracts, spec.Price, stages));
            }
            Heading("log.head.Buildings", LogSection.Buildings);
            var catalog = BuildingCatalog.Entries;
            for (int i = 0; i < catalog.Count; i++)
            {
                var entry = catalog[i];
                if (entry.Kind == BuildingKind.None || (Logbook.BuildingMask & 1 << (int)entry.Kind) == 0) continue;
                bool built = (facts.BuiltMask & 1 << (int)entry.Kind) != 0;
                Entry(built, Localization.Text(entry.NameKey), built ? Localization.Text("log.built") : Offer(entry.UnlockContracts(0), entry.Price(0), stages));
            }
        }

        private static string Offer(int contracts, int price, int stages) => stages < contracts ? Localization.Format("log.notOwned", contracts)
            : Localization.Format("log.onSale", Localization.Number(price));

        private void Chronicle()
        {
            var records = RecordMemory.Current;
            var program = mining.Elevator.Freight.Program;
            Heading("log.head.Stages", LogSection.Stages);
            for (int i = 0; i < program.Contracts.Count; i++)
            {
                bool done = i < facts.Stages;
                float took = done ? records.Page.Took(i) : -1, best = records.Best(i);
                Entry(done, Localization.Format("log.stage", i + 1, program.Contracts[i].Title), !done ? Localization.Text("log.stageOpen")
                    : took < 0 ? Localization.Text("log.noTime")
                    : best > 0 ? Localization.Format("log.tookBest", Clock(took), Clock(best)) : Localization.Format("log.took", Clock(took)));
            }
            Heading(Localization.Text("log.head.Fun"), -1, 0);
            var profile = AchievementMemory.Current;
            Entry(records.Page.highFives > 0, Localization.Text("log.highFives"), Localization.Text("log.expeditions"), Localization.Number(records.Page.highFives));
            Entry(records.Page.tableWins > 0, Localization.Text("log.tableWins"), Localization.Text("log.expeditions"), Localization.Number(records.Page.tableWins));
            Entry(profile.BestScrapball > 0, Localization.Text("log.bestBall"), Localization.Text("log.yourBest"), Localization.Number(profile.BestScrapball));
            Entry(profile.BestSorter > 0, Localization.Text("log.bestSort"), Localization.Text("log.yourBest"), Localization.Number(profile.BestSorter));
        }

        private void Deeds()
        {
            Heading("log.head.Deeds", LogSection.Deeds);
            var memory = AchievementMemory.Current;
            for (int i = 0; i < Achievements.Count; i++)
            {
                var id = (AchievementId)i;
                string about = Localization.Text(Achievements.AboutKey(id));
                string reward = ProgressWatch.RewardLine(id);
                if (reward != null) about = Localization.Format("deed.reward", about, reward);
                Entry(memory.Has(id), Localization.Text(Achievements.TitleKey(id)), about);
            }
        }

        /// <summary>"1:04 h" or "12 min"; a stage of seconds counts as one minute.</summary>
        public static string Clock(float seconds)
        {
            int minutes = Mathf.Max(1, Mathf.RoundToInt(seconds / 60));
            return minutes < 60 ? minutes + " min" : $"{minutes / 60}:{minutes % 60:00} h";
        }

        // ------------------------------------------------------------------ rows

        private void Heading(string key, LogSection section)
        {
            int done = Logbook.Count(section, facts, out int total);
            Heading(Localization.Text(key), done, total);
        }

        private void Heading(string text, int done, int total)
        {
            if (used > 0) at += 10;
            var row = Next();
            row.Tick.enabled = row.Ring.enabled = false;
            Write(row.Title, text, 12, 3, RowW - 24 - ValueW, 24, CasingKit.Readout);
            row.Title.fontSize = row.Title.fontSizeMax;
            row.Detail.gameObject.SetActive(false);
            Value(row, done < 0 ? null : Localization.Format("log.count", done, total), CasingKit.Readout);
            Close(row, 30);
        }

        /// <param name="told">The detail is a story that is known already although not all of it is done.</param>
        private void Entry(bool done, string title, string detail, string value = null, bool told = false)
        {
            var row = Next();
            row.Tick.enabled = done;
            row.Ring.enabled = !done;
            bool known = done || told;
            Write(row.Title, title, TextX, 3, RowW - TextX - 12 - (value != null ? ValueW : 0), 22, known ? CasingKit.Cream : CasingKit.Dim);
            row.Detail.gameObject.SetActive(true);
            const float room = RowW - TextX - 12;
            row.Detail.text = detail;
            row.Detail.fontSize = row.Detail.fontSizeMax;
            float height = Mathf.Max(18, row.Detail.GetPreferredValues(detail, room, 0).y + 2);
            row.Detail.rectTransform.sizeDelta = new Vector2(room, height);
            Value(row, value, done ? CasingKit.LampOk : CasingKit.Dim);
            Close(row, 25 + height + 5);
        }

        private static void Write(TextMeshProUGUI label, string text, float x, float y, float w, float h, Color32 colour)
        {
            label.text = text;
            label.color = colour;
            label.rectTransform.anchoredPosition = new Vector2(x, -y);
            label.rectTransform.sizeDelta = new Vector2(w, h);
        }

        private static void Value(Row row, string text, Color32 colour)
        {
            bool shown = !string.IsNullOrEmpty(text);
            row.Value.gameObject.SetActive(shown);
            if (!shown) return;
            row.Value.text = text;
            row.Value.color = colour;
        }

        private void Close(Row row, float height)
        {
            row.Rect.anchoredPosition = new Vector2(0, -at);
            row.Rect.sizeDelta = new Vector2(RowW, height);
            at += height + RowGap;
        }

        /// <summary>The next row of the pool. Rows can be selected, so keyboard and gamepad scroll through the page; a press does nothing.</summary>
        private Row Next()
        {
            if (used == rows.Count)
            {
                var button = CasingControls.ListRow(entries.content, RowPrefix + used, 0, 0, RowW, 40, null, ButtonVoice.None, entries);
                var rect = (RectTransform)button.transform;
                rows.Add(new Row
                {
                    Button = button, Rect = rect,
                    Ring = CasingKit.Picture(rect, "Offen", IconKit.Get(Icon.StateRing, CasingKit.Dim), 14, 6, 18, 18, Color.white),
                    Tick = CasingKit.Picture(rect, "Erledigt", IconKit.Get(Icon.StateTick, CasingKit.LampOk), 14, 6, 18, 18, Color.white),
                    Title = CasingKit.Text(rect, "Titel", TextX, 3, RowW - TextX - 12, 22, 15, CasingKit.Cream, TextRole.Value, true),
                    Detail = CasingKit.Text(rect, "Text", TextX, 25, RowW - TextX - 12, 20, 13, CasingKit.Dim, TextRole.Body, false, TextAlignmentOptions.TopLeft),
                    Value = CasingKit.Text(rect, "Zahl", RowW - 12 - ValueW, 3, ValueW, 22, 14, CasingKit.Dim, TextRole.Value, true, TextAlignmentOptions.MidlineRight)
                });
            }
            var row = rows[used++];
            if (!row.Rect.gameObject.activeSelf) row.Rect.gameObject.SetActive(true);
            return row;
        }
    }
}
