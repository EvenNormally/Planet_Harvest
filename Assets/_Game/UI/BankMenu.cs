using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Upgrade room of the space station (FieldMenu.Workshop) in the "Gehäuse" look: the stages of tools, backpack and
    /// owned vehicles and the licences of machines and beams. One key per desk (<see cref="StationDesk"/>) within reach
    /// (<see cref="EarthMining.OpenDesk"/>); below it every offer of the desk in one list that scrolls, beside it the
    /// chosen offer with what it is now, what the next stage brings, its price and the yellow key. The tool wall has no key
    /// (#524): its tools are bought at their mounts. No vehicle and no machine is sold here. Purchases go through
    /// EarthMining, which checks the place and asks the host when the player is a guest.
    /// Names: desks "Pult:&lt;desk&gt;", rows "Angebot:&lt;number&gt;", the key <see cref="BuyName"/>.
    /// </summary>
    public sealed class BankMenu : MonoBehaviour
    {
        public const string BuyName = "Bank:Kaufen", RowPrefix = "Angebot:";
        private const float Width = 980, Height = 600, ListWidth = 380, DetailWidth = 560, Top = CasingKit.Row + CasingKit.Gap;
        private const float RowHeight = 64, RowStep = 70, FooterHeight = 34, DeskWidth = 220, Inner = DetailWidth - 32, Half = (Inner - CasingKit.Gap) * .5f;

        /// <summary>What one row of the list offers; filled anew whenever something changed.</summary>
        private sealed class Offer
        {
            /// <summary>Stays the same while the list changes, so the choice stays on its offer.</summary>
            public string Id, Name;
            public Sprite Picture;
            /// <summary>Not open yet: grey with a lock.</summary>
            public bool Locked;
            public bool InHand;
            /// <summary>Stages for the pips; Max 0 = an offer without stages, which shows <see cref="Status"/> instead.</summary>
            public int Level, Max;
            public string Status = string.Empty;
            /// <summary>What it does now and after the purchase. Without <see cref="Next"/> one wide field shows <see cref="Now"/>.</summary>
            public string Now = string.Empty, Next, NowCaption = "upgrade.effect";
            public string Note = string.Empty;
            /// <summary>The word on the key and the sentence beside the price, with its lamp.</summary>
            public string Action = string.Empty, State = string.Empty;
            public Color32 Lamp = CasingKit.Track;
            public bool Enabled;
            public string Key;
            /// <summary>Below 0 = nothing to pay.</summary>
            public long Price = -1;
            public System.Action Buy;
            /// <summary>What the key "Anheften" pins as the savings goal; null = nothing (all bought, or no goal of its own).</summary>
            public StageUnlock? Goal;
            /// <summary>What it is called in <see cref="UnlockMemory"/> (its further stages count), and whether one of them is new.</summary>
            public string News;
            public bool Fresh;
        }

        private sealed class Row
        {
            public StationTile Plate;
            public Image Picture, Lamp;
            public TextMeshProUGUI Name, Level, Status;
            public CasingShape Pips;
            public CasingBadge New;
        }

        private static readonly string[] TabKeys =
            { "bank.tools", "bank.toolStages", "bank.pack", "bank.vehicles", "bank.machines", "bank.beam" };
        private EarthMining mining;
        private CasingWindow window;
        private CasingReadout wallet;
        private long shownCredits = long.MinValue;
        private readonly CasingKey[] tabs = new CasingKey[StationDesks.Count];
        private readonly Image[] tabLights = new Image[StationDesks.Count];
        private readonly CasingBadge[] counters = new CasingBadge[StationDesks.Count];
        /// <summary>Offers of the open desk whose opening was played; leaving the desk takes their marks off.</summary>
        private readonly HashSet<string> opened = new HashSet<string>();
        private readonly List<string> looked = new List<string>();
        private bool openings;
        private ScrollRect list;
        private TextMeshProUGUI footer;
        private readonly List<Offer> offers = new List<Offer>();
        private readonly List<Row> rows = new List<Row>();
        /// <summary>Id of the chosen offer of each desk (null = none chosen yet).</summary>
        private readonly string[] chosen = new string[StationDesks.Count];
        // The chosen offer.
        private Image picture, stateLamp;
        private Punch punch;
        private TextMeshProUGUI offerName, offerLevel, nowCaption, nowText, nextCaption, nextText, note, state;
        private RectTransform nowField, nextField;
        private CasingShape pips;
        private CasingReadout price;
        private CasingKey buy;
        private Button purchase;
        private TextMeshProUGUI command;
        private RectTransform cap;
        private Image complete;
        private SavingsGoalPin pin;
        private StationDesk tab, listed = (StationDesk)(-1);
        /// <summary>Bit per desk that has a key now.</summary>
        private int desks;
        private bool open;
        private float nextRefresh;
        private int lastSignature = int.MinValue;
        private CardContext context;
        private readonly UpgradeFact[] facts = new UpgradeFact[BuildCardFacts.MaxUpgradeFacts];

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            window = CasingFrame.Window(screen, "Upgrade-Bank", new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu());
            window.Card.name = "Bankkarte";
            wallet = StationPurse.Add(window, 170);
            for (int i = 0; i < tabs.Length; i++)
            {
                var desk = (StationDesk)i;
                string key = "Pult:" + desk;
                tabs[i] = CasingControls.Key(window.Main, key, 0, 0, DeskWidth, CasingKit.Row, () => Show(desk), KeyLook.Plain, ButtonVoice.Tab, 15);
                tabLights[i] = CasingKit.Box(tabs[i].Rect, 10, CasingKit.Row - 8.5f, DeskWidth - 20, 3, CasingKit.Readout);
                tabLights[i].name = "Leuchte";
                counters[i] = CasingReveal.Counter(tabs[i].Rect, "Neu", DeskWidth - 26, 5);
            }
            float height = window.BodySize.y - Top;
            var glass = CasingKit.Pane(window.Main, "Angebote", 0, Top, ListWidth, height, false).rectTransform;
            list = CasingControls.Scroll(glass, "Liste", 8, 8, ListWidth - 16, height - 16 - FooterHeight);
            footer = CasingKit.Text(glass, "Tasten", 16, height - FooterHeight - 4, ListWidth - 32, FooterHeight, 13, CasingKit.Dim, TextRole.Hint);
            var arms = DeviceArtLibrary.Get("Bank/UpgradeBay");
            var port = DeviceArtLibrary.Get("Bank/CreditPort");
            if (arms && port) BuildBench(ListWidth + CasingKit.Gap, height, arms, port);
            else BuildDetail(ListWidth + CasingKit.Gap, height);
        }

        // The purchase and its price share the lower part of the glass. Only the bench is a key.
        private const float Edge = CasingKit.Pad, BenchTop = 266, BenchWidth = 248, BenchHeight = 184;
        private const float ArmWidth = 224, ArmHeight = 112, BenchLabel = 138, Model = 98;
        private const float CreditSize = 72, CoinSize = 40, CapSize = 22;
        private const float PriceWidth = Inner - BenchWidth - CasingKit.Gap;

        private void BuildBench(float x, float height, Sprite arms, Sprite port)
        {
            const float header = 76, pipsWidth = 220, pinY = 126, levelWidth = Inner - pipsWidth - CasingKit.Gap;
            const float portX = 12, portY = 8, valueX = portX + CreditSize + 12, inset = (CreditSize - CoinSize) * .5f;
            var glass = CasingKit.Pane(window.Main, "Auswahl", x, Top, DetailWidth, height, false).rectTransform;
            offerName = CasingKit.Text(glass, "Name", Edge, 10, Inner, 34, 24, CasingKit.Cream, TextRole.Heading, true);
            offerLevel = CasingKit.Text(glass, "Stufe", Edge, 44, levelWidth, 24, 15, CasingKit.Cream, TextRole.Value, true);
            pips = CasingGauges.Pips(glass, "Stufen", DetailWidth - Edge - pipsWidth, 50, pipsWidth, 12, 1);
            pips.Track = CasingKit.Track;
            pips.color = CasingKit.Primary;
            nowField = Field(glass, "Jetzt", Edge, out nowCaption, out nowText, header);
            nextField = Field(glass, "Danach", Edge + Half + CasingKit.Gap, out nextCaption, out nextText, header);
            note = CasingKit.Text(glass, "Hinweis", Edge + 2, 218, Inner - 4, 40, 14, CasingKit.Dim, TextRole.Body);

            var hit = CasingKit.Tile(glass, BuyName, Edge, BenchTop, BenchWidth, BenchHeight);
            var bench = hit.rectTransform;
            var frame = CasingKit.Box(bench, (BenchWidth - ArmWidth) * .5f, 16, ArmWidth, ArmHeight, Color.clear);
            frame.name = "Bildfeld";
            punch = frame.gameObject.AddComponent<Punch>();
            var table = CasingKit.Picture(frame.rectTransform, "Drehtisch", arms, 0, 0, ArmWidth, ArmHeight, Color.white);
            picture = CasingKit.Picture(frame.rectTransform, "Bild", null, (ArmWidth - Model) * .5f, -5, Model, Model, Color.white);
            command = CasingKit.Text(bench, "Befehl", 8, BenchLabel, BenchWidth - 16, 30, 17, CasingKit.Primary, TextRole.Value, true,
                TextAlignmentOptions.Center);
            cap = UiGauges.KeyCap(bench, "Taste", BenchWidth - CapSize - 12, BenchLabel + 4, CapSize);
            complete = CasingKit.Picture(bench, "Erledigt", IconKit.Get(Icon.StateTick, CasingKit.LampOk),
                (BenchWidth - 26) * .5f, BenchLabel + 2, 26, 26, Color.white);
            purchase = CasingControls.DiagramKey(table, Purchase, voice: ButtonVoice.Punch, hit: hit);

            var slot = CasingKit.Sunk(glass, "Preisfeld", Edge + BenchWidth + CasingKit.Gap, BenchTop, PriceWidth, BenchHeight).rectTransform;
            CasingKit.Picture(slot, "Fassung", port, portX, portY, CreditSize, CreditSize, Color.white);
            CasingKit.Picture(slot, "Credits-Symbol", IconKit.Get(Icon.Credits), portX + inset, portY + inset, CoinSize, CoinSize, Color.white);
            price = CasingGauges.Readout(slot, "Preis", valueX, 18, PriceWidth - valueX - Edge, 30);
            CasingKit.Hair(slot, Edge, 84, PriceWidth - Edge * 2, 1.5f);
            stateLamp = CasingKit.Lamp(slot, "Lampe", Edge, 96, 16);
            state = CasingKit.Text(slot, "Zustand", Edge + 28, 85, PriceWidth - Edge * 2 - 28, 38, 15, CasingKit.Cream, TextRole.Body);
            // Right from the bench reaches the pin even while the scrollbar occupies the edge of the offer list.
            pin = SavingsGoalPin.Button(slot, mining, (PriceWidth - SavingsGoalPin.Width) * .5f, pinY, SavingsGoalPin.Width, 38);
        }

        private void WriteBench(Offer offer)
        {
            bool shortcut = !string.IsNullOrEmpty(offer.Key);
            cap.gameObject.SetActive(shortcut);
            float width = BenchWidth - 16;
            if (shortcut)
            {
                float size = UiGauges.SetKeyCap(cap, offer.Key);
                cap.anchoredPosition = new Vector2(BenchWidth - 12 - size, -(BenchLabel + 4));
                width -= size + 8;
            }
            // The sentence in the price field already names the final state.
            bool done = !offer.Enabled && offer.Action == offer.State;
            complete.enabled = done;
            command.rectTransform.sizeDelta = new Vector2(width, 30);
            command.text = done ? string.Empty : offer.Action;
            command.color = offer.Enabled ? CasingKit.Primary : CasingKit.Dim;
        }

        private void BuildDetail(float x, float height)
        {
            var glass = CasingKit.Pane(window.Main, "Auswahl", x, Top, DetailWidth, height - CasingKit.KeyHeight - CasingKit.Gap, false).rectTransform;
            var frame = CasingKit.Tile(glass, "Bildfeld", 16, 14, 104, 104);
            punch = frame.gameObject.AddComponent<Punch>();
            picture = CasingKit.Picture(frame.rectTransform, "Bild", null, 8, 8, 88, 88, Color.white);
            offerName = CasingKit.Text(glass, "Name", 136, 14, DetailWidth - 152, 34, 24, CasingKit.Cream, TextRole.Heading, true);
            offerLevel = CasingKit.Text(glass, "Stufe", 136, 50, DetailWidth - 152, 24, 15, CasingKit.Cream, TextRole.Value, true);
            pips = CasingGauges.Pips(glass, "Stufen", 136, 88, 220, 12, 1);
            pips.Track = CasingKit.Track;
            pips.color = CasingKit.Primary;
            // Ends with the picture. A row of the list always stands beside it: right from there leads to it.
            pin = SavingsGoalPin.Button(glass, mining, DetailWidth - 16 - SavingsGoalPin.Width, 82, SavingsGoalPin.Width, 36);
            nowField = Field(glass, "Jetzt", 16, out nowCaption, out nowText);
            nextField = Field(glass, "Danach", 16 + Half + CasingKit.Gap, out nextCaption, out nextText);
            note = CasingKit.Text(glass, "Hinweis", 18, 274, Inner - 4, 40, 14, CasingKit.Dim, TextRole.Body);
            var slot = CasingKit.Sunk(glass, "Preisfeld", 16, 322, Inner, 74).rectTransform;
            CasingKit.Picture(slot, "Credits-Symbol", IconKit.Get(Icon.Credits), 14, 20, 34, 34, Color.white);
            price = CasingGauges.Readout(slot, "Preis", 60, 9, 180, 30);
            CasingKit.Hair(slot, 252, 14, 1.5f, 46);
            stateLamp = CasingKit.Lamp(slot, "Lampe", 268, 29, 16);
            state = CasingKit.Text(slot, "Zustand", 296, 10, Inner - 310, 54, 15, CasingKit.Cream, TextRole.Body);
            buy = CasingControls.Key(window.Main, BuyName, x, Top + height - CasingKit.KeyHeight, DetailWidth, CasingKit.KeyHeight, Purchase, KeyLook.Primary,
                ButtonVoice.Punch, 18);
            purchase = buy.Button;
        }

        /// <summary>A tile with a caption and room for a few lines.</summary>
        private static RectTransform Field(RectTransform glass, string name, float x, out TextMeshProUGUI caption, out TextMeshProUGUI text, float top = 130)
        {
            const float height = 136;
            var rect = CasingKit.Tile(glass, name, x, top, Half, height).rectTransform;
            caption = CasingKit.Text(rect, "Titel", 14, 8, Half - 28, 20, 13, CasingKit.Dim, TextRole.Caption);
            text = CasingKit.Text(rect, "Text", 14, 32, Half - 28, height - 40, 15, CasingKit.Cream, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            // A late tool stage brings several abilities at once.
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = 15;
            return rect;
        }

        private Row BuildRow(int index)
        {
            float width = ListWidth - 16 - CasingControls.ScrollInset;
            var row = new Row { Plate = new StationTile(list.content, RowPrefix + index, 0, index * RowStep, width, RowHeight, () => Choose(index), list) };
            var box = row.Plate.Rect;
            row.Picture = CasingKit.Picture(box, "Bild", null, 10, 8, 48, 48, Color.white);
            row.Name = CasingKit.Text(box, "Name", 70, 6, width - 110, 26, 16, CasingKit.Cream, TextRole.Value, true);
            row.Lamp = CasingKit.Lamp(box, "Lampe", width - 28, 12, 14);
            row.Pips = CasingGauges.Pips(box, "Stufen", 70, 41, 96, 8, 1);
            row.Pips.Track = CasingKit.Track;
            row.Pips.color = CasingKit.Primary;
            row.Level = CasingKit.Text(box, "Stufe", 176, 33, width - 186, 24, 13, CasingKit.Dim, TextRole.Caption);
            row.Status = CasingKit.Text(box, "Zustand", 70, 33, width - 80, 24, 13, CasingKit.Dim, TextRole.Caption);
            row.New = CasingReveal.Badge(box, "Neu", 14, RowHeight - CasingReveal.BadgeHeight - 4);
            return row;
        }

        /// <summary>Number key of an offer; none while a gamepad is in hand.</summary>
        private static string Digit(int key) => InputHints.Scheme == InputScheme.Gamepad ? null : key.ToString();

        // ------------------------------------------------------------------ choice

        /// <summary>A row was clicked: its offer moves to the right side. With a gamepad the focus follows to the key.</summary>
        private void Choose(int index)
        {
            if (index >= offers.Count) return;
            chosen[(int)tab] = offers[index].Id;
            Paint();
            var events = EventSystem.current;
            if (events && InputHints.Scheme == InputScheme.Gamepad && purchase.interactable) events.SetSelectedGameObject(purchase.gameObject);
        }

        /// <summary>One purchase from the turntable or the original yellow key.</summary>
        private void Purchase()
        {
            if (offers.Count == 0) return;
            offers[Chosen()].Buy?.Invoke();
            punch.Play();
            lastSignature = int.MinValue;
        }

        /// <summary>Row of the chosen offer; until the player chose one, the first that can be bought.</summary>
        private int Chosen()
        {
            string id = chosen[(int)tab];
            for (int i = 0; i < offers.Count; i++) if (id != null && offers[i].Id == id) return i;
            for (int i = 0; i < offers.Count; i++) if (offers[i].Enabled) return i;
            return 0;
        }

        /// <summary>Opens the tab of a desk; used by tests and screenshots.</summary>
        public void ShowDesk(StationDesk desk) => Show(desk);

        private void Show(StationDesk next)
        {
            if (next != tab) LeaveDesk();
            tab = next;
            lastSignature = int.MinValue;
            Refresh(true);
        }

        /// <summary>The menu opens at the desk the player used.</summary>
        private void Open()
        {
            if (mining.Desk.HasValue) tab = mining.Desk.Value;
            lastSignature = int.MinValue;
            listed = (StationDesk)(-1);
            Refresh(true);
            // Keys measure their words only while they are shown.
            foreach (var key in tabs) key.Refit();
            buy?.Refit();
            pin.Key.Refit();
        }

        /// <summary>
        /// Desks with a tab: the open one and every other within reach. A menu opened without a desk shows all of them
        /// (the purchase itself still asks for the place).
        /// </summary>
        private int DesksShown()
        {
            // The tool wall has no tab (#524): its tools are bought at their mounts.
            const int wall = 1 << (int)StationDesk.Tools;
            if (!mining.Desk.HasValue) return (1 << StationDesks.Count) - 1 & ~wall;
            int mask = 1 << (int)mining.Desk.Value;
            for (int i = 0; i < StationDesks.Count; i++)
                if (mining.NearDesk((StationDesk)i)) mask |= 1 << i;
            return mask & ~wall;
        }

        /// <summary>
        /// The keys that work from where the player stands: every purchase needs its own desk in reach, so the footer names
        /// only the keys of the desks whose tabs are shown (<paramref name="desks"/> = one bit per <see cref="StationDesk"/>).
        /// </summary>
        public static string Footer(int desks)
        {
            string back = Localization.Format("bank.keyBack", MenuKeys.Of(GuideKey.Pause));
            // A gamepad has no number keys: the marked key buys.
            if (InputHints.Scheme == InputScheme.Gamepad) return MenuKeys.Click + " " + Localization.Text("bank.buy") + "   " + back;
            var text = new System.Text.StringBuilder();
            void Add(StationDesk desk, string key)
            {
                if ((desks & 1 << (int)desk) != 0) text.Append(Localization.Text(key)).Append("   ");
            }
            Add(StationDesk.ToolStages, "bank.keyStage");
            Add(StationDesk.Pack, "bank.keyPack");
            return text.Append(back).ToString();
        }

        /// <summary>The desks within reach share the width; the open one is lit.</summary>
        private void LayTabs()
        {
            int count = 0, at = 0;
            for (int i = 0; i < tabs.Length; i++) if ((desks & 1 << i) != 0) count++;
            float width = Mathf.Min(DeskWidth, (window.BodySize.x - (count - 1) * CasingKit.Gap) / Mathf.Max(1, count));
            for (int i = 0; i < tabs.Length; i++)
            {
                bool shown = (desks & 1 << i) != 0, on = i == (int)tab;
                tabs[i].Show(shown);
                if (!shown) continue;
                tabs[i].Place(at++ * (width + CasingKit.Gap), 0, width);
                tabs[i].SetText(Localization.Text(TabKeys[i]));
                tabs[i].Label.color = on ? CasingKit.Cream : CasingKit.Dim;
                tabLights[i].rectTransform.sizeDelta = new Vector2(width - 20, 3);
                tabLights[i].gameObject.SetActive(on);
                counters[i].Count(NewAt((StationDesk)i));
                ((RectTransform)counters[i].transform).anchoredPosition = new Vector2(width - 17, -14);
            }
        }

        private void LateUpdate()
        {
            bool shouldOpen = mining && mining.Menu == FieldMenu.Workshop;
            if (shouldOpen != open)
            {
                open = shouldOpen;
                if (!open)
                {
                    window.Reset();
                    LeaveDesk();
                }
                window.Root.gameObject.SetActive(open);
                if (open) Open();
            }
            if (!open || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .12f;
            Refresh(false);
            if (openings) PlayOpenings();
        }

        // ------------------------------------------------------------------ what is new

        /// <summary>
        /// New offers of a desk. A stage of something the crew does not own is no offer yet: its mark waits until it is.
        /// </summary>
        private int NewAt(StationDesk desk)
        {
            var memory = UnlockMemory.Current;
            int count = 0;
            switch (desk)
            {
                case StationDesk.ToolStages:
                    for (int i = 0; i < MiningTools.Count; i++)
                        if (mining.Equipment.Tools.Owns((MiningTool)i) && memory.HasNewStage(UnlockFeed.ToolKey((MiningTool)i))) count++;
                    break;
                case StationDesk.Pack:
                    if (memory.HasNewStage(UnlockFeed.PackKey)) count++;
                    break;
                case StationDesk.Vehicles:
                    for (int i = 0; i < VehicleBay.Count; i++)
                        if (mining.Vehicles.Owned((VehicleKind)i) && memory.HasNewStage(UnlockFeed.VehicleKey((VehicleKind)i))) count++;
                    break;
                case StationDesk.Machines:
                    var lines = BuildingCatalog.UpgradeLines;
                    for (int i = 0; i < lines.Count; i++)
                        if (lines[i] != UpgradeLicenses.BeamLine && memory.HasNewStage(UnlockFeed.BuildKey(lines[i]))) count++;
                    break;
                case StationDesk.Beam:
                    if (memory.HasNewStage(UnlockFeed.BeamKey)) count++;
                    break;
            }
            return count;
        }

        /// <summary>The new offers light up as they come into view, one after the other.</summary>
        private void PlayOpenings()
        {
            openings = false;
            int played = 0;
            float from = list.content.anchoredPosition.y, view = list.viewport.rect.height;
            for (int i = 0; i < offers.Count && i < rows.Count; i++)
            {
                if (!offers[i].Fresh || opened.Contains(offers[i].Id)) continue;
                float middle = i * RowStep + RowHeight / 2 - from;
                if (middle < 0 || middle > view)
                {
                    openings = true;
                    continue;
                }
                opened.Add(offers[i].Id);
                CasingReveal.Play(rows[i].Plate.Rect, rows[i].Lamp, .15f + played * .12f, played == 0);
                played++;
            }
        }

        /// <summary>Another desk or the end of the visit: what lit up here has been seen.</summary>
        private void LeaveDesk()
        {
            if (opened.Count == 0) return;
            looked.Clear();
            for (int i = 0; i < offers.Count; i++) if (opened.Contains(offers[i].Id)) looked.Add(offers[i].News);
            opened.Clear();
            UnlockMemory.Current.MarkStagesSeen(looked);
        }

        private void Refresh(bool select)
        {
            var freight = mining.Elevator.Freight;
            desks = DesksShown();
            if ((desks & 1 << (int)tab) == 0) tab = mining.Desk ?? StationDesk.ToolStages;
            int signature = (int)tab * 7919 ^ freight.Revision * 31 ^ mining.Equipment.Upgrades.Revision * 131 ^
                mining.Equipment.Tools.Ownership * 17 ^ (int)mining.Equipment.Tools.Active * 3 ^ mining.Vehicles.Revision * 701 ^
                mining.Equipment.Consumables.Revision * 1009 ^ (int)Localization.Language ^
                LevelSignature(mining.Equipment.Tools) * 7 ^ mining.Equipment.Tools.Revision * 389 ^
                mining.Equipment.Tools.ScannerLevel * 50021 ^ desks * 92821 ^ InputHints.Revision * 15485863 ^
                (mining.Licenses.Revision * 31 + mining.Licenses.Level(UpgradeLicenses.BeamLine)) * 6151 ^ UnlockMemory.Revision * 24593;
            // The displayed balance and the purchase decision must refer to the same amount.
            if (shownCredits != freight.Credits)
            {
                shownCredits = freight.Credits;
                wallet.Set(Localization.Number(shownCredits));
            }
            if (signature == lastSignature) return;
            lastSignature = signature;
            window.SetTitle(Localization.Text("bank.upgradeRoom"));
            LayTabs();
            Fill(freight);
            openings = false;
            foreach (var offer in offers) openings |= offer.Fresh && !opened.Contains(offer.Id);
            // From here on the choice stays where it is: buying one offer must not move the key to another.
            if (offers.Count > 0) chosen[(int)tab] = offers[Chosen()].Id;
            while (rows.Count < offers.Count) rows.Add(BuildRow(rows.Count));
            CasingControls.SetScrollHeight(list, Mathf.Max(0, offers.Count * RowStep - (RowStep - RowHeight)), listed != tab);
            listed = tab;
            footer.text = UiText.Keys(Footer(desks));
            Paint();
            if (select && EventSystem.current && offers.Count > 0) EventSystem.current.SetSelectedGameObject(rows[Chosen()].Plate.Button.gameObject);
        }

        /// <summary>Writes the rows and the chosen offer.</summary>
        private void Paint()
        {
            int at = Chosen();
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                bool used = i < offers.Count;
                row.Plate.Button.gameObject.SetActive(used);
                if (!used) continue;
                var offer = offers[i];
                bool stages = offer.Max > 0;
                row.Plate.Mark(i == at, CasingKit.Readout);
                row.Picture.sprite = offer.Locked ? IconKit.Get(Icon.Lock, CasingKit.Dim) : offer.Picture;
                row.Name.text = offer.Name;
                row.Name.color = offer.Locked ? CasingKit.Dim : CasingKit.Cream;
                row.New.Show(offer.Fresh);
                CasingKit.SetLamp(row.Lamp, offer.Enabled ? CasingKit.LampOk : CasingKit.Track, false);
                row.Pips.gameObject.SetActive(stages);
                row.Level.gameObject.SetActive(stages);
                row.Status.gameObject.SetActive(!stages);
                if (stages)
                {
                    CasingGauges.SetPips(row.Pips, offer.Level, offer.Max);
                    row.Level.text = Localization.Format("bank.level", offer.Level, offer.Max);
                }
                else row.Status.text = offer.Status;
            }
            if (offers.Count > 0) PaintDetail(offers[at]);
        }

        private void PaintDetail(Offer offer)
        {
            bool stages = offer.Max > 0, two = offer.Next != null;
            picture.sprite = offer.Picture;
            picture.color = offer.Locked ? new Color(1, 1, 1, .45f) : Color.white;
            offerName.text = offer.Name;
            string level = stages ? Localization.Format("bank.level", offer.Level, offer.Max)
                : command && offer.Status == offer.State ? Localization.Text(TabKeys[(int)tab]) : offer.Status;
            offerLevel.text = offer.InHand ? level + " · " + Localization.Text("bank.equipped") : level;
            pips.gameObject.SetActive(stages);
            if (stages) CasingGauges.SetPips(pips, offer.Level, offer.Max);
            nextField.gameObject.SetActive(two);
            float width = two ? Half : Inner;
            if (!Mathf.Approximately(nowField.sizeDelta.x, width))
            {
                nowField.sizeDelta = new Vector2(width, nowField.sizeDelta.y);
                nowCaption.rectTransform.sizeDelta = new Vector2(width - 28, nowCaption.rectTransform.sizeDelta.y);
                nowText.rectTransform.sizeDelta = new Vector2(width - 28, nowText.rectTransform.sizeDelta.y);
            }
            nowCaption.text = Localization.Text(two ? "upgrade.now" : offer.NowCaption);
            nowText.text = offer.Now;
            if (two)
            {
                nextCaption.text = Localization.Text("upgrade.next");
                nextText.text = offer.Next;
            }
            note.text = offer.Note;
            price.Set(offer.Price >= 0 ? Localization.Number(offer.Price) : "–", null, Localization.Text("upgrade.price"));
            price.Colour = offer.Price < 0 ? CasingKit.Dim : offer.Enabled ? CasingKit.Readout : CasingKit.LampFault;
            CasingKit.SetLamp(stateLamp, offer.Lamp, false);
            state.text = offer.State;
            if (command) WriteBench(offer);
            else
            {
                buy.SetText(offer.Action);
                buy.SetKeyCap(offer.Key);
            }
            var events = EventSystem.current;
            var focus = events ? events.currentSelectedGameObject : null;
            purchase.interactable = offer.Enabled;
            if (offer.Goal.HasValue) pin.Bind(offer.Goal.Value);
            else pin.Hide();
            // Buying the last stage can take away both controls. Keep the corresponding list row in reach.
            if (events && ((!offer.Enabled && focus == purchase.gameObject) || (!pin.Shown && focus == pin.Key.Object)))
                events.SetSelectedGameObject(rows[Chosen()].Plate.Button.gameObject);
        }

        // ------------------------------------------------------------------ offers

        private void Fill(EarthFreight freight)
        {
            offers.Clear();
            switch (tab)
            {
                case StationDesk.ToolStages: FillToolStages(freight); break;
                case StationDesk.Pack: FillCapacity(freight); break;
                case StationDesk.Vehicles: FillVehicles(freight); break;
                case StationDesk.Machines: FillMachines(freight); break;
                default: FillBeam(freight); break;
            }
        }

        private Offer Add(string id, Sprite image, string name, bool open, string news = null)
        {
            var offer = new Offer { Id = id, Picture = image, Name = name, Locked = !open, News = news };
            offer.Fresh = open && UnlockMemory.Current.HasNewStage(news);
            offers.Add(offer);
            return offer;
        }

        /// <summary>For sale: the credits decide whether the key works.</summary>
        private static void Sell(Offer offer, string action, long cost, long credits)
        {
            offer.Action = action;
            offer.Price = cost;
            offer.Enabled = credits >= cost;
            offer.Lamp = offer.Enabled ? CasingKit.LampOk : CasingKit.LampFault;
            offer.State = offer.Enabled ? Localization.Text("bank.available") : cost - credits == 1
                ? Localization.Text("bank.oneMissing") : Localization.Format("bank.missing", Localization.Number(cost - credits));
        }

        /// <summary>Nothing left to buy: the key says so, the lamp is lit.</summary>
        private static void Done(Offer offer, string text)
        {
            offer.Action = offer.State = text;
            offer.Lamp = CasingKit.LampOk;
        }

        /// <summary>Waits for something: the key is locked, the sentence beside the price says for what.</summary>
        private static void Wait(Offer offer, string reason)
        {
            offer.Action = Localization.Text("bank.locked");
            offer.State = reason;
            offer.Lamp = CasingKit.LampWarn;
        }

        private static int LevelSignature(MiningTools tools)
        {
            int hash = 0;
            for (int i = 0; i < MiningTools.Count; i++) hash = hash * 5 + tools.Level((MiningTool)i);
            return hash;
        }

        /// <summary>One offer per owned tool (Plan 3.3), the tool in hand first.</summary>
        private void FillToolStages(EarthFreight freight)
        {
            var tools = mining.Equipment.Tools;
            FillToolStage(freight, tools, tools.Active);
            for (int i = 0; i < MiningTools.Count; i++)
                if ((MiningTool)i != tools.Active && tools.Owns((MiningTool)i)) FillToolStage(freight, tools, (MiningTool)i);
            // The blast charge is a stage of the dynamite: sold here, the dynamite itself at its mount on the tool wall.
            FillBlast(freight, mining.Equipment.Consumables);
        }

        private void FillToolStage(EarthFreight freight, MiningTools tools, MiningTool tool)
        {
            int level = tools.Level(tool);
            var offer = Add("tool." + tool, GameIcons.Tool(tool), MiningTools.Spec(tool).Name, true, UnlockFeed.ToolKey(tool));
            offer.InHand = tool == tools.Active;
            offer.Level = level;
            offer.Max = MiningTools.MaxStage;
            offer.Now = BankToolCards.Summary(tool, level);
            if (level < HandToolCatalog.MaxStage)
            {
                offer.Next = BankToolCards.Next(tool, level);
                offer.Goal = new StageUnlock(UnlockKind.ToolStage, (int)tool, level + 1);
            }
            string action = BankToolCards.Action(tools, tool, freight);
            if (!tools.CanUpgrade(tool)) Done(offer, action);
            else if (!tools.NextUnlocked(tool, freight)) Wait(offer, action);
            else
            {
                Sell(offer, action, tools.UpgradePrice(tool), freight.Credits);
                if (offer.InHand) offer.Key = Digit(4);
            }
            offer.Buy = () => mining.ChooseToolLevel(tool);
        }

        private void FillCapacity(EarthFreight freight)
        {
            var upgrades = mining.Equipment.Upgrades;
            const UpgradeAxis axis = UpgradeAxis.Capacity;
            int level = upgrades.Level(axis);
            var offer = Add("pack", IconKit.Get(Icon.Backpack), upgrades.Catalog.Name(axis), true, UnlockFeed.PackKey);
            offer.Level = level;
            offer.Max = upgrades.Catalog.MaxLevel(axis);
            offer.Now = Describe(axis, upgrades.Catalog.Step(axis, level).Value);
            if (upgrades.IsMaxed(axis)) Done(offer, Localization.Text("bank.maxed"));
            else
            {
                float room = upgrades.Catalog.Step(axis, level + 1).Value;
                offer.Next = $"<b>{Describe(axis, room)}</b>";
                offer.Goal = new StageUnlock(UnlockKind.Backpack, (int)room, level + 1);
                if (!upgrades.NextUnlocked(axis, freight)) Wait(offer, Localization.Format("bank.lockedAfter", upgrades.NextRequiredContracts(axis)));
                else
                {
                    Sell(offer, Localization.Text("bank.buy"), upgrades.NextPrice(axis), freight.Credits);
                    offer.Key = Digit(6);
                }
            }
            offer.Buy = () => mining.ChooseUpgrade(axis);
        }

        private void FillBlast(EarthFreight freight, Consumables stock)
        {
            int level = stock.BlastLevel;
            bool open = Consumables.Unlocked(ConsumableKind.Dynamite, freight);
            var offer = Add("blast", IconKit.Get(Icon.Radius, CasingKit.LampFault), Localization.Text("bank.blast"), open);
            offer.Now = $"{stock.BlastRadius:0.#} m";
            if (!stock.BlastMaxed) offer.Next = $"<b>{Consumables.BlastRadiusAt(level + 1):0.#} m</b>";
            if (open)
            {
                offer.Level = level;
                offer.Max = Consumables.MaxBlastLevel;
            }
            else offer.Status = Localization.Format("bank.lockedAfter", Consumables.RequiredContracts(ConsumableKind.Dynamite));
            if (!open) Wait(offer, offer.Status);
            else if (stock.BlastMaxed) Done(offer, Localization.Text("bank.maxed"));
            else Sell(offer, Localization.Text("bank.buy"), stock.NextBlastPrice, freight.Credits);
            offer.Buy = () => mining.ChooseBlastUpgrade();
        }

        /// <summary>
        /// Stages of the owned vehicles (Plan 3.4: price, contract gate, effect; only this one type changes). A vehicle that
        /// is not owned is shown locked with the cannon stage that unlocks it: the workshop on the planet builds it.
        /// </summary>
        private void FillVehicles(EarthFreight freight)
        {
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var kind = (VehicleKind)i;
                var spec = VehicleBay.Spec(kind);
                bool owned = mining.Vehicles.Owned(kind);
                var offer = Add("vehicle." + kind, GameIcons.VehiclePicture(kind), spec.Name, owned, UnlockFeed.VehicleKey(kind));
                if (!owned)
                {
                    offer.Status = mining.Vehicles.OrderOpen(kind) ? Localization.Text("bank.ordered")
                        : VehicleBay.Unlocked(kind, freight) ? Localization.Text("bank.available")
                        : freight.CompletedContracts < spec.RequiredContracts ? Localization.Format("bank.lockedAfter", spec.RequiredContracts)
                        : Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name());
                    offer.NowCaption = "upgrade.about";
                    offer.Now = spec.Description;
                    offer.Note = $"{UiKit.WarnTag}{Localization.Text("vehicle.buyAtWorkshop")}{UiKit.EndTag}";
                    Wait(offer, offer.Status);
                    offer.Action = Localization.Text("bank.notOwned");
                    // An open order is paid already.
                    if (!mining.Vehicles.OrderOpen(kind)) offer.Goal = new StageUnlock(UnlockKind.Vehicle, i, 0);
                    continue;
                }
                if (!spec.Upgradable)
                {
                    offer.Status = Localization.Text("bank.owned");
                    offer.NowCaption = "upgrade.about";
                    offer.Now = spec.Description;
                    Done(offer, offer.Status);
                    continue;
                }
                int level = mining.Vehicles.Level(kind);
                var block = mining.Vehicles.UpgradeState(kind, freight, true);
                offer.Level = level;
                offer.Max = spec.MaxLevel;
                offer.Now = StageText(kind, level);
                if (block == UpgradeBlock.MaxLevel || level >= spec.MaxLevel) Done(offer, Localization.Text("vehicle.upgradeMax"));
                else
                {
                    offer.Next = $"<b>{StageText(kind, level + 1)}</b>";
                    offer.Goal = new StageUnlock(UnlockKind.VehicleStage, i, level + 1);
                    offer.Note = Localization.Format("bank.onlyYours", spec.Name);
                    if (block == UpgradeBlock.Contracts) Wait(offer, Localization.Format("vehicle.upgradeLocked", level + 1, spec.UpgradeContracts(level)));
                    else
                    {
                        Sell(offer, Localization.Text("bank.buy"), spec.UpgradePrice(level), freight.Credits);
                        offer.Enabled = block == UpgradeBlock.Ok;
                    }
                }
                offer.Buy = () => mining.UpgradeVehicle(kind);
            }
        }

        // ------------------------------------------------------------------ licences

        private void ReadContext(EarthFreight freight)
        {
            context.BeamTier = mining.Beams.License;
            context.CompletedContracts = freight.CompletedContracts;
            context.Beam = mining.Beams.Settings;
            context.Water = mining.Elevator.WaterSettings;
            context.Precision = mining.Precision ? mining.Precision.Spec : null;
        }

        /// <summary>
        /// One offer per upgrade line of buildings and machines: the next stage's licence, what the stage changes and what it
        /// costs at each device on the planet afterwards.
        /// </summary>
        private void FillMachines(EarthFreight freight)
        {
            ReadContext(freight);
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (line == UpgradeLicenses.BeamLine || !BuildingCatalog.TryGet(line, out var entry)) continue;
                int level = mining.Licenses.Level(line), highest = UpgradeLicenses.Highest(line), next = level + 1;
                var offer = Add("line." + line, GameIcons.Build(line), Localization.Text(entry.NameKey), true, UnlockFeed.BuildKey(line));
                // Stage 1 is the device itself.
                offer.Level = level + 1;
                offer.Max = highest + 1;
                if (next > highest)
                {
                    offer.Now = $"{UiKit.GoodTag}{Localization.Text("license.all")}{UiKit.EndTag}";
                    Done(offer, Localization.Text("bank.maxed"));
                    continue;
                }
                offer.NowCaption = "upgrade.next";
                offer.Now = FactText.Upgrades(facts, BuildCardFacts.Upgrade(line, level, context, facts), "\n");
                offer.Note = Localization.Format("license.perDevice", Localization.Number(entry.Price(next)));
                SellLicense(offer, line, next, Localization.Format("license.buy", next + 1), freight);
                offer.Goal = SavingsGoalPin.Building(line, next);
                offer.Buy = () => mining.ChooseLicense(line);
            }
        }

        private static readonly string[] beamMarks = MarksOfBeams();

        private static string[] MarksOfBeams()
        {
            var marks = new string[BeamTiers.Count];
            for (int i = 0; i < marks.Length; i++) marks[i] = UnlockFeed.Key(new StageUnlock(UnlockKind.BeamLicence, 0, i));
            return marks;
        }

        /// <summary>One offer per beam tier beyond Mk I; they are bought in order.</summary>
        private void FillBeam(EarthFreight freight)
        {
            ReadContext(freight);
            const string line = UpgradeLicenses.BeamLine;
            int owned = mining.Licenses.Level(line);
            for (int tier = 1; tier <= UpgradeLicenses.Highest(line); tier++)
            {
                int contracts = UpgradeLicenses.LicenseContracts(line, tier);
                bool open = tier <= owned || freight.CompletedContracts >= contracts;
                var offer = Add("beam." + tier, GameIcons.Build(line), Localization.Format("unlock.beam", BeamTiers.Numeral(tier)), open, UnlockFeed.BeamKey);
                // One mark per licence, not one for all of them.
                offer.Fresh = open && UnlockMemory.Current.IsNew(beamMarks[tier]);
                offer.Now = FactText.Upgrades(facts, BuildCardFacts.Upgrade(line, tier - 1, context, facts), "\n");
                // A later licence counts the ones before it.
                if (tier > owned) offer.Goal = new StageUnlock(UnlockKind.BeamLicence, 0, tier);
                if (tier <= owned) Done(offer, Localization.Text("bank.owned"));
                else if (tier == owned + 1)
                {
                    SellLicense(offer, line, tier, Localization.Text("bank.buy"), freight);
                    offer.Buy = () => mining.ChooseLicense(line);
                }
                else Wait(offer, open ? Localization.Format("license.first", BeamTiers.Numeral(tier - 1)) : Localization.Format("bank.lockedAfter", contracts));
                offer.Status = offer.State;
            }
        }

        /// <summary>The next licence of a line: its price, or the cannon stage it waits for.</summary>
        private static void SellLicense(Offer offer, string line, int level, string text, EarthFreight freight)
        {
            int contracts = UpgradeLicenses.LicenseContracts(line, level);
            if (freight.CompletedContracts < contracts) Wait(offer, Localization.Format("bank.lockedAfter", contracts));
            else Sell(offer, text, UpgradeLicenses.LicensePrice(line, level), freight.Credits);
        }

        /// <summary>Bank text of a vehicle stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"); empty for unknown stages.</summary>
        private static string StageText(VehicleKind kind, int level)
        {
            string key = VehicleUpgrades.StageKey(kind, level);
            return key != null ? Localization.Text(key) : string.Empty;
        }

        private static string Describe(UpgradeAxis axis, float value) =>
            axis == UpgradeAxis.Capacity ? Localization.Number(Mathf.RoundToInt(value)) + " m³" : $"×{value:0.##}";
    }

    /// <summary>
    /// A tile on glass that can be chosen (a skill, an offer, a figure, a template): the tile of the kit as a button, with
    /// a frame around it while it is marked. Put picture and texts onto <see cref="Rect"/>.
    /// </summary>
    internal sealed class StationTile
    {
        public readonly Button Button;
        public readonly RectTransform Rect;
        private readonly Image ring;

        public StationTile(RectTransform parent, string name, float x, float y, float w, float h, UnityAction action, ScrollRect scroll = null,
            ButtonVoice voice = ButtonVoice.Pick)
        {
            Button = CasingControls.ListRow(parent, name, x, y, w, h, action, voice, scroll);
            Rect = (RectTransform)Button.transform;
            CasingKit.Slice((Image)Button.targetGraphic, CasingArt.Tile);
            var colors = Button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1.7f, 1.7f, 1.75f);
            colors.pressedColor = CasingKit.KeyDown;
            colors.disabledColor = new Color(.7f, .7f, .72f, .8f);
            Button.colors = colors;
            ring = CasingKit.Box(Rect, 0, 0, 0, 0, CasingKit.Readout);
            ring.name = "Rahmen";
            CasingKit.Stretch(ring.rectTransform, 0, 0, 0, 0);
            ring.sprite = CasingArt.Ring;
            ring.type = Image.Type.Sliced;
            ring.pixelsPerUnitMultiplier = 1.6f;
            ring.enabled = false;
        }

        /// <summary>Shows or hides the frame.</summary>
        public void Mark(bool on, Color32 colour)
        {
            if (ring.enabled != on) ring.enabled = on;
            if (on && !((Color32)ring.color).Equals(colour)) ring.color = colour;
        }
    }

    /// <summary>The credits as a digital value in the head of a window, left of its cross; the title keeps clear of it.</summary>
    internal static class StationPurse
    {
        public static CasingReadout Add(CasingWindow window, float width)
        {
            // The cross is 34 wide and stands one edge in.
            const float right = CasingKit.Pad + 34 + CasingKit.Gap;
            var slot = CasingKit.Sunk(window.Head, "Guthabenfeld", 0, 0, width, 34).rectTransform;
            CasingFrame.Corner(slot, right, 12);
            CasingKit.Picture(slot, "Credits-Symbol", IconKit.Get(Icon.Credits), 8, 6, 22, 22, Color.white);
            CasingFrame.Span(window.Title.rectTransform, CasingKit.Pad + 6, 11, right + width + CasingKit.Gap, 36);
            return CasingGauges.Readout(slot, "Guthaben", 36, 4.5f, width - 48, 20, TextAlignmentOptions.MidlineRight, false);
        }
    }
}
