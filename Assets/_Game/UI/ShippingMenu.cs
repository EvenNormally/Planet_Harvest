using System.Collections.Generic;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Shipping terminal at the tower foot (FieldMenu.Shipping), drawn as gauges: one plot per container with a tank
    /// column (ochre mark = what the contract still needs), its load and value, "Send" and the auto-shipping switch; on
    /// the right the cabin on its way between platform and orbit, the waiting trips as tiles and the contract as segment
    /// bars; below a section through the ground with the platform's depth. Every action goes through EarthMining, which
    /// asks the host when the player is a guest. A text is only written when it would read differently.
    /// </summary>
    public sealed class ShippingMenu : MonoBehaviour
    {
        private const float Width = 860, Height = 516, Pad = 14, BodyY = 54, BodyHeight = 366;
        private const int Columns = 6, MaxNeeds = 4, NeedSegments = 8;
        private const float CellW = 94, CellH = 160, CellGap = 6, ListWidth = Columns * CellW + (Columns - 1) * CellGap + 20;
        private const float SideX = Pad + ListWidth + 10, SideWidth = Width - Pad - SideX;
        /// <summary>Cabin track: top (orbit) and bottom (platform) of the cabin inside the side panel.</summary>
        private const float TrackTop = 56, TrackBottom = 140;
        /// <summary>Section through the ground: surface and planet heart inside the picture.</summary>
        private const float CutTop = 5, CutBottom = 29;

        private sealed class Row
        {
            public MaterialId Material;
            public RectTransform Rect;
            public Glide Fill;
            public Image ContractFrame, ContractIcon;
            public TextMeshProUGUI Name, Amount, Value, Need, SendLabel, AutoLabel;
            public Button Send, Auto;
            public int Signature;
        }

        private sealed class Need
        {
            public Image Icon;
            public Glide Bar;
            public TextMeshProUGUI Amount;
        }

        private EarthMining mining;
        private RectTransform veil, card, list, cabinDot, platformBar, shaft;
        private readonly List<Row> rows = new List<Row>();
        private readonly List<Row> shown = new List<Row>();
        private readonly Need[] needs = new Need[MaxNeeds];
        private Image[] plots, slots, slotIcons;
        private TextMeshProUGUI title, subtitle, listHeading, cabinHeading, cabin, load, remaining, queueHeading, contractHeading, contract,
            contractLabel, footer, platformHeading, platformDepth, platformStatus, lowerLabel, routesLabel, logisticsLabel;
        private CountUp wallet;
        private Image cabinImage, loadIcon, platformLamp, platformGoal;
        private Button contractButton, routesButton, lowerButton, logisticsButton;
        private float nextRefresh;
        private int language = -1, mask = -1, cabinSignature, contractSignature, platformSignature;
        private bool open, fresh;
        private bool? lowerShown;

        /// <summary>Visible container plots (tests).</summary>
        public int RowCount => shown.Count;
        public RectTransform Root => veil;

        // ------------------------------------------------------------------ building the screen

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Versandterminal", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 24);
            BuildHeader();
            BuildContainers();
            BuildCabin();
            BuildPlatform();
            footer = ScreenKit.KeyHint(card, Pad + 2, Height - 31, Width - Pad * 2 - 4, TextAlignmentOptions.MidlineRight);
            footer.fontSizeMax = 12;
            footer.color = UiKit.Muted;
        }

        private void BuildHeader()
        {
            UiKit.Picture(card, "Logo", IconKit.Get(Icon.Teleport, UiKit.Orange), 16, 11, 32, 32);
            title = Text(card, "Titel", 56, 7, 260, 26, 20, UiKit.Paper, TextRole.Title, true);
            title.characterSpacing = 2;
            subtitle = Text(card, "Untertitel", 57, 32, 260, 15, 11, UiKit.Muted, TextRole.Caption, true);
            // Drone routes of every sender (#240) and the logistics overview (#301).
            (routesButton, routesLabel) = ScreenKit.Pill(card, 330, 13, 150, 28, 12, () => { if (mining.Buildings) mining.Buildings.OpenCourierRoutes(); });
            routesButton.name = "Drohnenrouten";
            (logisticsButton, logisticsLabel) = ScreenKit.Pill(card, 488, 13, 176, 28, 12, () => mining.OpenMenu(FieldMenu.Logistics));
            logisticsButton.name = "Logistikübersicht";
            UiKit.Picture(card, "Credits-Symbol", IconKit.Get(Icon.Credits), 700, 15, 24, 24);
            wallet = Text(card, "Credits", 730, 11, Width - 730 - Pad, 32, 20, UiKit.Selection, TextRole.Value, true).gameObject.AddComponent<CountUp>();
        }

        private void BuildContainers()
        {
            list = ScreenKit.Panel(card, "Containerliste", Pad, BodyY, ListWidth, BodyHeight).rectTransform;
            listHeading = Heading(list, 12, 8, ListWidth - 24);
            var materials = mining.Elevator.Freight.Program.Materials;
            // Dark plots behind the containers: a lock where a material is still to come.
            plots = new Image[materials.Count];
            for (int i = 0; i < plots.Length; i++)
            {
                Vector2 at = PlotAt(i);
                plots[i] = UiKit.Box(list, at.x, at.y, CellW, CellH, UiKit.Ink);
                plots[i].name = "Freier Platz";
                UiKit.Round(plots[i], 14);
                UiKit.Picture(plots[i].rectTransform, "Schloss", IconKit.Get(Icon.Lock, UiKit.Steel), CellW * .5f - 10, CellH * .5f - 10, 20, 20);
            }
            foreach (var spec in materials) rows.Add(MakeRow(spec.Id));
        }

        private static Vector2 PlotAt(int index) =>
            new Vector2(10 + index % Columns * (CellW + CellGap), 30 + index / Columns * (CellH + CellGap));

        private Row MakeRow(MaterialId material)
        {
            var row = new Row { Material = material };
            var frame = UiKit.Box(list, 0, 0, CellW, CellH, UiKit.DeepTile);
            frame.name = "Container " + material;
            UiKit.Round(frame, 14);
            row.Rect = frame.rectTransform;
            row.ContractFrame = UiKit.Box(row.Rect, 0, 0, CellW, CellH, UiKit.Selection);
            row.ContractFrame.name = "Auftragsrahmen";
            UiKit.Outline(row.ContractFrame, 14);
            row.Name = Text(row.Rect, "Name", 1, 5, CellW - 2, 17, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
            UiKit.Picture(row.Rect, "Symbol", GameIcons.Material(material), 9, 24, 34, 34);
            row.Fill = UiGauges.Column(row.Rect, "Füllstand", 62, 27, 20, 58, IconKit.MaterialColor(material));
            UiKit.Picture(row.Rect, "Wert-Symbol", IconKit.Get(Icon.Credits), 7, 60, 13, 13);
            row.Value = Text(row.Rect, "Wert", 22, 58, 34, 16, 11, UiKit.Selection, TextRole.Caption, true);
            row.ContractIcon = UiKit.Picture(row.Rect, "Auftragssymbol", IconKit.Get(Icon.ActList, UiKit.Selection), 7, 75, 12, 12);
            row.Need = Text(row.Rect, "Auftragsbedarf", 22, 73, 34, 16, 11, UiKit.Selection, TextRole.Caption, true);
            row.Amount = Text(row.Rect, "Menge", 5, 90, CellW - 10, 16, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
            (row.Send, row.SendLabel) = ScreenKit.Pill(row.Rect, 5, 105, CellW - 10, 24, 12, () => mining.RequestShip(material));
            (row.Auto, row.AutoLabel) = ScreenKit.Pill(row.Rect, 5, 131, CellW - 10, 24, 12,
                () => mining.RequestAutoShip(material, !mining.Elevator.Freight.AutoShip(material)));
            // Clear of the light strip on the lower edge.
            row.AutoLabel.rectTransform.sizeDelta = new Vector2(CellW - 30, 18);
            row.Rect.gameObject.SetActive(false);
            return row;
        }

        private void BuildCabin()
        {
            var p = ScreenKit.Panel(card, "Kabine", SideX, BodyY, SideWidth, BodyHeight).rectTransform;
            cabinHeading = Heading(p, 10, 8, SideWidth - 20);
            // The way of the cabin: orbit on top, the platform at the bottom, the cabin as a point between them.
            UiKit.Picture(p, "Orbit", IconKit.Get(Icon.Teleport, UiKit.Cyan), 11, 30, 22, 22);
            UiKit.Box(p, 20.5f, 54, 3, 98, UiKit.NavyLight).name = "Kabinenweg";
            UiKit.Box(p, 10, 152, 24, 4, UiKit.Steel).name = "Turmfuß";
            cabinImage = UiKit.Box(p, 14, TrackBottom, 16, 12, UiKit.Orange);
            cabinImage.name = "Kabinenpunkt";
            UiKit.Round(cabinImage, 6);
            cabinDot = cabinImage.rectTransform;
            cabin = Text(p, "Kabinenstand", 44, 28, SideWidth - 54, 34, 13, UiKit.Paper, TextRole.Body, true);
            loadIcon = UiKit.Picture(p, "Ladung", null, 44, 64, 22, 22);
            load = Text(p, "Lademenge", 70, 65, SideWidth - 80, 20, 12, UiKit.Paper, TextRole.Caption, true);
            remaining = Text(p, "Restzeit", 44, 88, SideWidth - 54, 16, 12, UiKit.Mint, TextRole.Caption, true);

            queueHeading = Heading(p, 44, 110, SideWidth - 54);
            slots = new Image[rows.Count];
            slotIcons = new Image[rows.Count];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = UiKit.Box(p, 44 + i % 6 * 26, 128 + i / 6 * 26, 23, 23, UiKit.DeepTile);
                slots[i].name = "Warteplatz";
                UiKit.Round(slots[i], 8);
                slotIcons[i] = UiKit.Picture(slots[i].rectTransform, "Material", null, 2, 2, 19, 19);
                slotIcons[i].gameObject.SetActive(false);
            }

            contractHeading = Heading(p, 10, 186, SideWidth - 20);
            contract = Text(p, "Auftragstitel", 10, 203, SideWidth - 20, 18, 13, UiKit.Paper, TextRole.Value, true);
            for (int i = 0; i < needs.Length; i++)
            {
                float y = 225 + i * 21;
                needs[i] = new Need
                {
                    Icon = UiKit.Picture(p, "Bedarf", null, 10, y, 18, 18),
                    Bar = UiGauges.Segments(p, "Auftragsstand", 33, y + 5, 66, 8, NeedSegments, UiKit.Orange),
                    Amount = Text(p, "Bedarfsmenge", 104, y + 1, SideWidth - 114, 16, 11, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight)
                };
            }
            // The main action of the screen: ochre with dark text.
            (contractButton, contractLabel) = ScreenKit.Pill(p, 10, 316, SideWidth - 20, 40, 15, () => mining.RequestShipContract());
            contractButton.name = "Auftrag senden";
            var colors = contractButton.colors;
            colors.normalColor = UiKit.Selection;
            colors.highlightedColor = colors.selectedColor = Color.Lerp(UiKit.Selection, UiKit.Paper, .4f);
            colors.pressedColor = UiKit.Orange;
            contractButton.colors = colors;
        }

        private void BuildPlatform()
        {
            // #255: the platform sinks only on this button, once everything under it and its ramps is mined.
            var q = ScreenKit.Panel(card, "Plattform", Pad, BodyY + BodyHeight + 8, Width - Pad * 2, 54).rectTransform;
            var rock = UiKit.Box(q, 10, 7, 74, 40, UiKit.NavyLight);
            rock.name = "Schnittbild";
            UiKit.Round(rock, 8);
            var picture = rock.rectTransform;
            var shaftImage = UiKit.Box(picture, 19, 0, 36, CutTop, UiKit.Ink);
            shaftImage.name = "Schacht";
            shaft = shaftImage.rectTransform;
            var heart = UiKit.Box(picture, 32, 33, 10, 6, UiKit.Pink);
            heart.name = "Planetenherz";
            UiKit.Round(heart, 5);
            platformGoal = UiKit.Box(picture, 19, CutTop, 36, 2, UiKit.Selection);
            platformGoal.name = "Zieltiefe";
            var bar = UiKit.Box(picture, 17, CutTop, 40, 4, UiKit.Cyan);
            bar.name = "Plattformhöhe";
            platformBar = bar.rectTransform;
            platformHeading = Heading(q, 96, 5, 130);
            platformDepth = Text(q, "Tiefe", 230, 5, 200, 16, 12, UiKit.Paper, TextRole.Caption, true);
            platformLamp = UiGauges.Lamp(q, "Plattformlampe", 96, 30);
            platformStatus = Text(q, "Plattformzustand", 114, 21, 490, 31, 12, UiKit.Paper, TextRole.Body);
            (lowerButton, lowerLabel) = ScreenKit.Pill(q, Width - Pad * 2 - 212, 8, 200, 38, 13, () => mining.RequestLowerPlatform());
            lowerButton.name = "Plattform absenken";
            ScreenKit.SetActive(lowerButton, lowerLabel, false);
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size, Color color,
            TextRole role, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold, alignment);
            label.name = name;
            return label;
        }

        private static TextMeshProUGUI Heading(RectTransform parent, float x, float y, float w)
        {
            var label = Text(parent, "Überschrift", x, y, w, 16, 12, UiKit.Cyan, TextRole.Caption, true);
            label.characterSpacing = 2;
            return label;
        }

        // ------------------------------------------------------------------ content

        private void Translate()
        {
            if (language == Localization.Revision) return;
            language = Localization.Revision;
            title.text = Localization.Text("ship.title");
            subtitle.text = Localization.Text("ship.subtitle");
            listHeading.text = Localization.Text("ship.containers");
            cabinHeading.text = Localization.Text("ship.cabin");
            queueHeading.text = Localization.Text("ship.queue");
            contractHeading.text = Localization.Text("ship.contract");
            contractLabel.text = Localization.Text("ship.sendContract");
            routesLabel.text = Localization.Text("courier.open");
            logisticsLabel.text = Localization.Text("logistics.open");
            platformHeading.text = Localization.Text("platform.heading").ToUpperInvariant();
            lowerLabel.text = Localization.Text("platform.lowerButton");
            footer.text = UiText.Keys(Localization.Text("ship.keys"));
            foreach (var row in rows) row.Name.text = row.Material.Name();
            Forget();
        }

        /// <summary>Everything is written again with the next refresh.</summary>
        private void Forget()
        {
            mask = -1;
            cabinSignature = contractSignature = platformSignature = 0;
            foreach (var row in rows) row.Signature = 0;
        }

        private void LayoutRows(EarthFreight freight)
        {
            if (mask == freight.Unlocks.Mask) return;
            mask = freight.Unlocks.Mask;
            shown.Clear();
            foreach (var row in rows)
            {
                bool unlocked = freight.Unlocks.IsUnlocked(row.Material);
                row.Rect.gameObject.SetActive(unlocked);
                if (!unlocked) continue;
                Vector2 at = PlotAt(shown.Count);
                row.Rect.anchoredPosition = new Vector2(at.x, -at.y);
                shown.Add(row);
            }
            for (int i = 0; i < plots.Length; i++) plots[i].gameObject.SetActive(i >= shown.Count);
            // Gamepad: left/right walks the plots, up/down goes from "send" to "auto" and on to the next line.
            for (int i = 0; i < shown.Count; i++)
            {
                int column = i % Columns;
                var left = column > 0 ? shown[i - 1] : null;
                var right = column + 1 < Columns && i + 1 < shown.Count ? shown[i + 1] : null;
                var above = i >= Columns ? shown[i - Columns] : null;
                var below = i + Columns < shown.Count ? shown[i + Columns] : null;
                shown[i].Send.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = above != null ? above.Auto : routesButton, selectOnDown = shown[i].Auto,
                    selectOnLeft = left?.Send, selectOnRight = right != null ? right.Send : contractButton
                };
                shown[i].Auto.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = shown[i].Send, selectOnDown = below != null ? below.Send : lowerButton,
                    selectOnLeft = left?.Auto, selectOnRight = right != null ? right.Auto : contractButton
                };
            }
            var first = shown.Count > 0 ? shown[0].Send : null;
            contractButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = logisticsButton, selectOnDown = lowerButton,
                selectOnLeft = shown.Count > 0 ? shown[Mathf.Min(shown.Count, Columns) - 1].Send : null
            };
            lowerButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = contractButton, selectOnLeft = first };
            routesButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = logisticsButton, selectOnDown = first };
            logisticsButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = routesButton, selectOnDown = contractButton };
        }

        /// <summary>Whole numbers up to 9999, thousands beyond ("125k"), so a late-game load still fits its plot.</summary>
        private static string Short(long value) => value < 10000 ? value.ToString() : value / 1000 + "k";

        private static void Show(Glide gauge, float share, bool now)
        {
            if (now) gauge.Snap(share);
            else gauge.Set(share);
        }

        private void Refresh()
        {
            var freight = mining.Elevator.Freight;
            LayoutRows(freight);
            wallet.Set(freight.Credits, "{0}");
            ScreenKit.SetActive(routesButton, routesLabel, mining.Buildings && mining.Buildings.Ledger.CountOf(Buildings.BuildingKind.DroneSender) > 0);
            foreach (var row in shown) RefreshRow(freight, row);
            RefreshCabin(freight);
            RefreshContract(freight);
            RefreshPlatform();
            fresh = false;
        }

        private void RefreshRow(EarthFreight freight, Row row)
        {
            const long unit = HarvestInventory.CubicMetre;
            var bin = freight.Container(row.Material);
            long need = freight.NeededForContract(row.Material), value = freight.ValueOf(row.Material);
            bool auto = freight.AutoShip(row.Material), queued = freight.IsQueued(row.Material);
            bool ready = !queued && bin.Amount >= System.Math.Min(EarthFreight.MinimumShipment, bin.Capacity);
            Show(row.Fill, (float)bin.Amount / bin.Capacity, fresh);
            row.Fill.Shape.SetMark(0, need > 0 ? Mathf.Clamp01((float)need / bin.Capacity) : -1);
            int signature = System.HashCode.Combine(bin.Amount / unit, bin.Capacity, need, value, auto, queued, ready) | 1;
            if (signature == row.Signature) return;
            row.Signature = signature;
            row.Amount.text = Localization.Format("ship.amount", Short(bin.Amount / unit), Short(bin.Capacity / unit));
            row.Value.text = Short(value);
            row.Need.text = need > 0 ? Short((need + unit - 1) / unit) : string.Empty;
            row.ContractIcon.gameObject.SetActive(need > 0);
            row.ContractFrame.gameObject.SetActive(need > 0);
            row.AutoLabel.text = Localization.Text(auto ? "ship.autoOnShort" : "ship.autoOffShort");
            ScreenKit.SetActive(row.Auto, row.AutoLabel, auto);
            row.Send.interactable = ready;
            row.SendLabel.text = Localization.Text(queued ? "ship.waits" : "ship.sendShort");
            row.SendLabel.color = ready ? UiKit.Paper : UiKit.Muted;
        }

        /// <summary>Cabin state, its load, the time left and the waiting trips as filled tiles.</summary>
        private void RefreshCabin(EarthFreight freight)
        {
            const long unit = HarvestInventory.CubicMetre;
            bool flying = freight.Flying != MaterialId.None, loaded = flying && !freight.Returning;
            int tenths = flying ? Mathf.CeilToInt(freight.TripRemaining * 10) : 0;
            var queue = freight.Queue;
            int signature = System.HashCode.Combine((int)freight.Flying, freight.Returning, tenths, freight.CabinLoad, queue.Count, freight.Revision) | 1;
            if (signature == cabinSignature) return;
            cabinSignature = signature;
            cabin.text = !flying ? Localization.Text("ship.cabinIdle")
                : freight.Returning ? Localization.Text("hud.cabinDown") : Localization.Format("hud.cabinUp", freight.Flying.Name());
            remaining.text = flying ? Localization.Format("ship.timeLeft", tenths * .1f) : string.Empty;
            loadIcon.gameObject.SetActive(loaded);
            if (loaded) loadIcon.sprite = GameIcons.Material(freight.Flying);
            load.text = loaded ? Localization.Format("ship.cabinLoad", freight.CabinLoad / unit) : string.Empty;
            cabinImage.color = loaded ? UiKit.Orange : flying ? UiKit.Steel : UiKit.Mint;
            for (int i = 0; i < slots.Length; i++)
            {
                bool used = i < queue.Count;
                slots[i].color = used ? UiKit.TileActive : UiKit.DeepTile;
                slotIcons[i].gameObject.SetActive(used);
                if (used) slotIcons[i].sprite = GameIcons.Material(queue[i]);
            }
        }

        private void RefreshContract(EarthFreight freight)
        {
            const long unit = HarvestInventory.CubicMetre;
            var current = freight.Contracts.Current;
            var wanted = current?.Requirements;
            int count = wanted != null ? Mathf.Min(wanted.Count, MaxNeeds) : 0;
            for (int i = 0; i < count; i++)
                Show(needs[i].Bar, (float)freight.Contracts.Progress(wanted[i].Material) / wanted[i].Volume, fresh);
            int signature = System.HashCode.Combine(freight.Revision, count, freight.CompletedContracts) | 1;
            if (signature == contractSignature) return;
            contractSignature = signature;
            contract.text = current != null ? current.Title : Localization.Text("hud.contractsDone");
            for (int i = 0; i < needs.Length; i++)
            {
                bool used = i < count;
                needs[i].Icon.gameObject.SetActive(used);
                needs[i].Bar.gameObject.SetActive(used);
                needs[i].Amount.gameObject.SetActive(used);
                if (!used) continue;
                long done = freight.Contracts.Progress(wanted[i].Material);
                bool enough = done >= wanted[i].Volume;
                needs[i].Icon.sprite = GameIcons.Material(wanted[i].Material);
                needs[i].Bar.Shape.color = enough ? UiKit.Mint : UiKit.Orange;
                needs[i].Amount.text = Localization.Format("ship.amount", Short(done / unit), Short(wanted[i].CubicMetres));
                needs[i].Amount.color = enough ? UiKit.Mint : UiKit.Paper;
            }
            contractButton.interactable = current != null;
            contractLabel.color = current != null ? UiKit.OnBright : UiKit.Muted;
        }

        /// <summary>Platform strip: section with its depth, why it cannot sink yet, or the button (measured at most once a second).</summary>
        private void RefreshPlatform()
        {
            var elevator = mining.Elevator;
            var check = elevator.LowerStatus(out float drop);
            bool ready = check == LowerCheck.Ready, waiting = check == LowerCheck.Busy && elevator.LowerRequested;
            float depth = elevator.PlatformDrop, deepest = Mathf.Max(1, depth + elevator.DropToHeart);
            int signature = System.HashCode.Combine((int)check, waiting, Mathf.RoundToInt(depth * 10), Mathf.RoundToInt(drop * 10), Mathf.RoundToInt(deepest)) | 1;
            if (signature != platformSignature)
            {
                platformSignature = signature;
                float at = Mathf.Lerp(CutTop, CutBottom, depth / deepest);
                platformBar.anchoredPosition = new Vector2(platformBar.anchoredPosition.x, -at);
                shaft.sizeDelta = new Vector2(shaft.sizeDelta.x, at);
                bool goal = (ready || check == LowerCheck.Busy) && drop > .05f;
                platformGoal.gameObject.SetActive(goal);
                platformGoal.rectTransform.anchoredPosition = new Vector2(platformGoal.rectTransform.anchoredPosition.x,
                    -Mathf.Lerp(CutTop, CutBottom, (depth + drop) / deepest) - 2);
                platformDepth.text = Localization.Format("platform.depth", depth);
                platformStatus.text = Localization.Format(waiting ? "platform.requested" : EarthElevator.LowerKey(check), drop);
                UiGauges.SetLamp(platformLamp, ready || check == LowerCheck.OnHeart ? UiKit.Mint : check == LowerCheck.Busy ? UiKit.Cyan : UiKit.Selection, false);
            }
            if (ready == lowerShown) return;
            lowerShown = ready;
            ScreenKit.SetActive(lowerButton, lowerLabel, ready);
            lowerButton.interactable = ready;
            lowerLabel.color = ready ? UiKit.Paper : UiKit.Muted;
        }

        private void LateUpdate()
        {
            if (!mining || mining.Elevator == null) return;
            Translate();
            bool wanted = mining.Menu == FieldMenu.Shipping;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                if (open)
                {
                    Forget();
                    lowerShown = null;
                    fresh = true;
                    Refresh();
                    EventSystem.current?.SetSelectedGameObject(contractButton.gameObject);
                }
            }
            if (!open) return;
            MoveCabin(mining.Elevator.Freight);
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            Refresh();
        }

        /// <summary>The cabin point follows the running leg every frame: up while loaded, down on the way back.</summary>
        private void MoveCabin(EarthFreight freight)
        {
            float height = freight.Flying == MaterialId.None ? 0 : freight.Returning ? 1 - freight.LegProgress : freight.LegProgress;
            var at = new Vector2(cabinDot.anchoredPosition.x, -Mathf.Lerp(TrackBottom, TrackTop, height));
            if (cabinDot.anchoredPosition != at) cabinDot.anchoredPosition = at;
        }
    }
}
