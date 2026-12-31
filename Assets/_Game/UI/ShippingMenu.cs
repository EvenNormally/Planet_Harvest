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
    /// Loading station of the orbital cannon at the breech (FieldMenu.Shipping; the class keeps its name from the
    /// shipping terminal it replaced), a window of the "Gehäuse" look. The large glass shows the machine: the platform's
    /// depth on a ruler, the barrel with one chamber place per container and the carriage on its rail, the containers of
    /// the running stage as tank columns (load, value, where they are) and below them the closed containers of the ring.
    /// The small glass shows the stage: how far it is as a dial, why the cannon does not fire yet, and what it pays. The
    /// keys below lower the platform, open drone routes and world map, and fire. Every action goes through EarthMining,
    /// which asks the host when the player is a guest. A text is only written when it would read differently.
    /// </summary>
    public sealed class ShippingMenu : MonoBehaviour
    {
        private const float Width = 1020, Height = 560;
        private const int Cards = ContractSpec.MaxRequirements;
        /// <summary>Containers in the ring round the cannon, one per material.</summary>
        private const int Ring = 12;
        /// <summary>The two glasses and the row of keys inside the body of the window.</summary>
        private const float PaneWidth = 680, PaneHeight = 402, SideX = PaneWidth + CasingKit.Gap, SideWidth = 300, KeyY = PaneHeight + 10;
        /// <summary>Containers of the stage on the large glass.</summary>
        private const float CardX = 190, CardY = 32, CardW = 114, CardH = 232, CardGap = 8, RowWidth = Cards * CardW + (Cards - 1) * CardGap;
        private const float LockW = 36, LockH = 44, LockStep = 40;
        private const float ScaleX = 36, ScaleY = 36, ScaleW = 26, ScaleHeight = 232;
        /// <summary>Rail beside the barrel: top (muzzle) and bottom (deck) of the carriage.</summary>
        private const float TrackTop = 42, TrackBottom = 246;

        private sealed class Card
        {
            public RectTransform Rect;
            public Vessel Tank;
            public Image Icon, Lamp;
            public TextMeshProUGUI Name, Amount, Value, State;
            public Color32 Colour;
            /// <summary>Load as a share of the requirement: what the tank shows now and where it glides to.</summary>
            public float Shown, Target;
            public int Signature;
        }

        private EarthMining mining;
        private CasingWindow window;
        private RectTransform carriage, doneSign;
        private readonly Card[] cards = new Card[Cards];
        private readonly Image[] chambers = new Image[Cards], chamberIcons = new Image[Cards];
        private readonly Image[] locks = new Image[Ring], lockIcons = new Image[Ring];
        /// <summary>Requirements of the stage in the order their containers stand round the cannon, from the main ramp on.</summary>
        private readonly int[] ring = new int[Cards];
        /// <summary>Program indices of the closed containers in the same order.</summary>
        private readonly int[] closed = new int[Ring];
        private TextMeshProUGUI platformHeading, barrelHeading, listHeading, lockHeading, doneHint, platformDepth, platformStatus, loader, stageNumber,
            stageTitle, status, opensHeading;
        /// <summary>What finishing the stage opens: its first cards as pictures, main prize first.</summary>
        private const int Prizes = 5;
        private readonly Image[] prizes = new Image[Prizes];
        private readonly List<UnlockCard> opens = new List<UnlockCard>();
        private RectTransform opensTile;
        private CountUp wallet;
        private CasingDial dial;
        private CasingGlide platformScale;
        private CasingStat freightPay, reward, sale;
        private Image carriageImage, platformLamp, platformGoal, statusLamp;
        private CasingKey fireKey, routesKey, lowerKey, logisticsKey;
        private string place = string.Empty;
        private float nextRefresh;
        private int language = -1, hints = -1, stageSignature, dialSignature, cannonSignature, platformSignature, saleSignature;
        private bool open, fresh;

        /// <summary>Containers of the running stage shown as cards (tests).</summary>
        public int RowCount { get; private set; }
        public RectTransform Root => window.Root;
        /// <summary>The firing button (tests, gamepad focus).</summary>
        public Button Fire => fireKey.Button;

        // ------------------------------------------------------------------ building the screen

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            window = CasingFrame.Window(screen, "Ladestand", new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu(), true);
            BuildWallet();
            var machine = CasingKit.Pane(window.Main, "Kapseln der Stufe", 0, 0, PaneWidth, PaneHeight, false).rectTransform;
            BuildPlatform(machine);
            BuildBarrel(machine);
            BuildCapsules(machine);
            BuildStage(CasingKit.Pane(window.Main, "Kanone", SideX, 0, SideWidth, PaneHeight).rectTransform);
            BuildKeys();
        }

        /// <summary>Credits in a slot in the head, left of the cross; the title ends before it.</summary>
        private void BuildWallet()
        {
            const float width = 190, right = CasingKit.Pad + 42;
            CasingFrame.Span(window.Title.rectTransform, CasingKit.Pad + 6, 9, right + width + 12, 36);
            var slot = CasingKit.Sunk(window.Head, "Guthaben", 0, 0, width, 34);
            CasingFrame.Corner(slot.rectTransform, right, 12);
            CasingKit.Picture(slot.rectTransform, "Credits-Symbol", IconKit.Get(Icon.Credits), 9, 6, 22, 22, Color.white);
            var credits = CasingGauges.Readout(slot.rectTransform, "Credits", 38, 4.5f, width - 50, 20, TextAlignmentOptions.MidlineRight, false);
            wallet = credits.Value.gameObject.AddComponent<CountUp>();
        }

        /// <summary>Ruler from the landing height down to the planet heart, and the sentence that says whether it can sink (#255).</summary>
        private void BuildPlatform(RectTransform p)
        {
            platformHeading = Caption(p, 12, 10, 84);
            platformScale = CasingGauges.Scale(p, "Plattformhöhe", ScaleX, ScaleY, ScaleW, ScaleHeight, 11);
            platformGoal = CasingKit.Box(platformScale.Shape.rectTransform, 8, 0, 18, 2, CasingKit.Primary);
            platformGoal.name = "Zieltiefe";
            platformGoal.gameObject.SetActive(false);
            CasingKit.Picture(p, "Planetenherz", CasingArt.Light, 64, ScaleY + ScaleHeight - 16, 16, 16, IconKit.MaterialColor(MaterialId.CoreMaterial));
            platformDepth = CasingKit.Text(p, "Tiefe", 8, 270, 92, 18, 13, CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center);
            var strip = CasingKit.Tile(p, "Plattform", 10, 344, PaneWidth - 20, 48).rectTransform;
            platformLamp = CasingKit.Lamp(strip, "Plattformlampe", 14, 16);
            platformStatus = CasingKit.Text(strip, "Plattformzustand", 42, 4, PaneWidth - 20 - 54, 40, 14, CasingKit.Cream, TextRole.Body);
        }

        /// <summary>The barrel in section: muzzle on top, breech at the bottom, one chamber place per container of the stage.</summary>
        private void BuildBarrel(RectTransform p)
        {
            barrelHeading = Caption(p, 104, 10, 80);
            Metal(p, "Schiene", 107.5f, TrackTop, 3, TrackBottom - TrackTop + 12, CasingKit.Track);
            CasingKit.Tile(p, "Rohr", 124, 42, 52, 208);
            Metal(p, "Mündung", 118, 36, 64, 12, CasingKit.GlassLine);
            Metal(p, "Verschluss", 120, 248, 60, 16, CasingKit.GlassLine);
            for (int i = 0; i < Cards; i++)
            {
                chambers[i] = CasingKit.Sunk(p, "Kammerplatz " + (i + 1), 129, 202 - i * 48, 42, 42);
                chamberIcons[i] = CasingKit.Picture(chambers[i].rectTransform, "Material", null, 6, 6, 30, 30, Color.white);
                chamberIcons[i].gameObject.SetActive(false);
            }
            carriageImage = Metal(p, "Schlitten", 101, TrackBottom, 16, 12, CasingKit.LampOk);
            carriage = carriageImage.rectTransform;
            loader = CasingKit.Text(p, "Lader", 12, 291, 170, 44, 12, CasingKit.Dim, TextRole.Body);
        }

        private void BuildCapsules(RectTransform p)
        {
            listHeading = Caption(p, CardX, 10, RowWidth);
            for (int i = 0; i < Cards; i++)
            {
                var item = new Card { Rect = CasingKit.Tile(p, "Kapsel " + (i + 1), CardX + i * (CardW + CardGap), CardY, CardW, CardH).rectTransform };
                item.Name = CasingKit.Text(item.Rect, "Name", 4, 6, CardW - 8, 18, 14, CasingKit.Cream, TextRole.Caption, true, TextAlignmentOptions.Center);
                item.Icon = CasingKit.Picture(item.Rect, "Symbol", null, 8, 32, 38, 38, Color.white);
                // The dashed line of the tank is what the stage asks for.
                item.Tank = UiFaces.Container(item.Rect, "Füllstand", 54, 30, 50, 138);
                item.Tank.Chamfer = 9;
                item.Tank.Wall = 3;
                CasingKit.Picture(item.Rect, "Wert-Symbol", IconKit.Get(Icon.Credits), 18, 86, 18, 18, Color.white);
                item.Value = CasingKit.Text(item.Rect, "Wert", 5, 106, 45, 18, 13, CasingKit.LampWarn, TextRole.Caption, true, TextAlignmentOptions.Center);
                item.Amount = CasingKit.Text(item.Rect, "Menge", 4, 174, CardW - 8, 20, 14, CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center);
                item.Lamp = CasingKit.Lamp(item.Rect, "Zustandslampe", 9, 205, 12);
                item.State = CasingKit.Text(item.Rect, "Zustand", 27, 201, CardW - 32, 20, 12, CasingKit.Cream, TextRole.Caption, true);
                item.Rect.gameObject.SetActive(false);
                cards[i] = item;
            }
            // The containers the stage does not ask for stay closed: small, dimmed, with a lock.
            lockHeading = Caption(p, CardX, 270, RowWidth);
            for (int i = 0; i < Ring; i++)
            {
                locks[i] = CasingKit.Sunk(p, "Verschlossen " + (i + 1), CardX + i * LockStep, 290, LockW, LockH);
                lockIcons[i] = CasingKit.Picture(locks[i].rectTransform, "Material", null, 6, 3, 24, 24, new Color(1, 1, 1, .4f));
                CasingKit.Picture(locks[i].rectTransform, "Schloss", IconKit.Get(Icon.Lock, CasingKit.Dim), 11, 27, 14, 14, Color.white);
                locks[i].gameObject.SetActive(false);
            }
            // Every stage delivered: a large tick where the containers stood.
            doneSign = (RectTransform)new GameObject("Alles geliefert", typeof(RectTransform)).transform;
            doneSign.SetParent(p, false);
            doneSign.anchorMin = doneSign.anchorMax = doneSign.pivot = Vector2.up;
            doneSign.anchoredPosition = new Vector2(CardX, -CardY);
            doneSign.sizeDelta = new Vector2(RowWidth, CardH);
            CasingKit.Picture(doneSign, "Haken", CasingArt.Glyph(CasingGlyph.Check), (RowWidth - 110) * .5f, 34, 110, 110, CasingKit.Readout);
            doneHint = CasingKit.Text(doneSign, "Hinweis", 20, 166, RowWidth - 40, 40, 16, CasingKit.Cream, TextRole.Body, false, TextAlignmentOptions.Center);
            doneSign.gameObject.SetActive(false);
        }

        private void BuildStage(RectTransform p)
        {
            const float inner = SideWidth - 24, half = (inner - CasingKit.Gap) * .5f;
            stageNumber = CasingKit.Text(p, "Stufe", 12, 12, inner, 18, 13, CasingKit.Dim, TextRole.Caption, true, TextAlignmentOptions.Center);
            stageTitle = CasingKit.Text(p, "Stufentitel", 12, 30, inner, 28, 20, CasingKit.Cream, TextRole.Heading, true, TextAlignmentOptions.Center);
            dial = CasingGauges.Dial(p, "Fortschritt", 12, 60, inner, 130);
            opensTile = CasingKit.Tile(p, "Stufe öffnet", 12, 194, inner, 42).rectTransform;
            opensHeading = CasingKit.Text(opensTile, "Überschrift", 10, 3, 92, 36, 12, CasingKit.Dim, TextRole.Hint);
            for (int i = 0; i < Prizes; i++)
                prizes[i] = CasingKit.Picture(opensTile, "Preis " + (i + 1), null, 108 + i * 33, 6, 30, 30, Color.white);
            var why = CasingKit.Tile(p, "Feuerfreigabe", 12, 242, inner, 50).rectTransform;
            statusLamp = CasingKit.Lamp(why, "Kanonenlampe", 12, 17);
            status = CasingKit.Text(why, "Kanonenzustand", 38, 4, inner - 48, 42, 14, CasingKit.Cream, TextRole.Body, true);
            freightPay = CasingGauges.Stat(p, "Frachtgeld", 12, 300, half, 44, IconKit.Get(Icon.Credits));
            reward = CasingGauges.Stat(p, "Bonus", 12 + half + CasingKit.Gap, 300, half, 44, IconKit.Get(Icon.Star));
            sale = CasingGauges.Stat(p, "Verkaufssumme", 12, 350, inner, 44, IconKit.Get(Icon.ActUnload, CasingKit.Readout));
        }

        private void BuildKeys()
        {
            const float lower = 236, other = (PaneWidth - lower - CasingKit.Gap * 2) * .5f;
            lowerKey = CasingControls.Key(window.Main, "Plattform absenken", 0, KeyY, lower, CasingKit.KeyHeight, () => mining.RequestLowerPlatform());
            lowerKey.SetGlyph(CasingGlyph.ChevronDown);
            // Drone routes of every sender (#240) and the logistics overview (#301).
            routesKey = CasingControls.Key(window.Main, "Drohnenrouten", lower + CasingKit.Gap, KeyY, other, CasingKit.KeyHeight,
                () => { if (mining.Buildings) mining.Buildings.OpenCourierRoutes(); });
            routesKey.SetSymbol(IconKit.Get(Icon.Drone));
            logisticsKey = CasingControls.Key(window.Main, "Logistikübersicht", lower + other + CasingKit.Gap * 2, KeyY, other, CasingKit.KeyHeight,
                () => mining.OpenMenu(FieldMenu.Logistics));
            logisticsKey.SetSymbol(IconKit.Get(Icon.ActFlow));
            // The button answers in the same frame: one shot per stage, so it must not stay bright after the click.
            fireKey = CasingControls.Key(window.Main, "Feuer", SideX, KeyY, SideWidth, CasingKit.KeyHeight, () => { mining.RequestFire(); nextRefresh = 0; },
                KeyLook.Primary, size: 20);
            fireKey.Label.characterSpacing = 4;
        }

        private static TextMeshProUGUI Caption(RectTransform parent, float x, float y, float w) =>
            CasingKit.Text(parent, "Überschrift", x, y, w, 18, 13, CasingKit.Dim, TextRole.Caption, true);

        /// <summary>Plain part of the machine drawing.</summary>
        private static Image Metal(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour)
        {
            var part = CasingKit.Box(parent, x, y, w, h, colour);
            part.name = name;
            if (w < 8) return part;
            part.sprite = UiKit.Chip;
            part.type = Image.Type.Sliced;
            part.pixelsPerUnitMultiplier = 5;
            return part;
        }

        // ------------------------------------------------------------------ content

        private void Translate()
        {
            if (language == Localization.Revision) return;
            language = Localization.Revision;
            window.SetTitle(Localization.Text("guide.terminal"));
            platformHeading.text = Localization.Text("platform.heading");
            barrelHeading.text = Localization.Text("ship.barrel");
            listHeading.text = Localization.Text("ship.ring");
            opensHeading.text = Localization.Text("unlock.stageOpens");
            lockHeading.text = Localization.Text("ship.locked");
            doneHint.text = Localization.Text("ship.doneHint");
            freightPay.SetCaption(Localization.Text("ship.payName"));
            reward.SetCaption(Localization.Text("ship.bonusName"));
            sale.SetCaption(Localization.Text("ship.soldName"));
            fireKey.SetText(Localization.Text("ship.fire"));
            lowerKey.SetText(Localization.Text("platform.lowerButton"));
            routesKey.SetText(Localization.Text("courier.open"));
            logisticsKey.SetText(Localization.Text("logistics.open"));
            Forget();
        }

        /// <summary>Everything is written again with the next refresh.</summary>
        private void Forget()
        {
            stageSignature = dialSignature = cannonSignature = platformSignature = saleSignature = 0;
            foreach (var item in cards) item.Signature = 0;
        }

        /// <summary>Whole numbers up to 9999, thousands beyond ("125k"), so a late-game load still fits its card.</summary>
        private static string Short(long value) => value < 10000 ? value.ToString() : value < 10000000 ? value / 1000 + "k" : value / 1000000 + "M";

        private static void Glide(CasingGlide gauge, float share, bool now)
        {
            if (now) gauge.Snap(share);
            else gauge.Set(share);
        }

        /// <summary>Dims word and symbol of a key that has nothing to do now (its plate dims by itself when it is locked).</summary>
        private static void SetUsable(CasingKey key, bool usable)
        {
            float alpha = usable ? 1 : .5f;
            if (Mathf.Approximately(key.Label.alpha, alpha)) return;
            key.Label.alpha = alpha;
            Color tint = key.Symbol.color;
            tint.a = alpha;
            key.Symbol.color = tint;
        }

        private void Refresh()
        {
            var freight = mining.Elevator.Freight;
            wallet.Set(freight.Credits, "{0}");
            if (hints != InputHints.Revision)
            {
                hints = InputHints.Revision;
                fireKey.SetKeyCap(MenuKeys.Submit.Trim('[', ']'));
            }
            // Without a sender the key stays reachable: pressing it says what is missing.
            SetUsable(routesKey, mining.Buildings && mining.Buildings.Ledger.CountOf(Buildings.BuildingKind.DroneSender) > 0);
            RefreshStage(freight);
            RefreshCannon(freight);
            RefreshSale(freight);
            RefreshPlatform();
            fresh = false;
        }

        /// <summary>Order of the cards: round the cannon as one walks past the open containers (direction of their pedestals).</summary>
        private void SortByRing(IReadOnlyList<MaterialRequirement> wanted, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float at = mining.Elevator.BayAzimuth(wanted[i].Material);
                int slot = i;
                for (; slot > 0 && mining.Elevator.BayAzimuth(wanted[ring[slot - 1]].Material) > at; slot--) ring[slot] = ring[slot - 1];
                ring[slot] = i;
            }
        }

        /// <summary>The containers the stage does not ask for, in the order of the ring.</summary>
        private void ShowClosed(EarthFreight freight)
        {
            var materials = freight.Program.Materials;
            int used = 0;
            for (int i = 0; i < materials.Count && used < Ring; i++)
            {
                if (freight.StageRequired(materials[i].Id) > 0) continue;
                float at = mining.Elevator.BayAzimuth(materials[i].Id);
                int slot = used++;
                for (; slot > 0 && mining.Elevator.BayAzimuth(materials[closed[slot - 1]].Id) > at; slot--) closed[slot] = closed[slot - 1];
                closed[slot] = i;
            }
            for (int i = 0; i < Ring; i++)
            {
                locks[i].gameObject.SetActive(i < used);
                if (i < used) lockIcons[i].sprite = GameIcons.Material(materials[closed[i]].Id);
            }
        }

        /// <summary>The cards that finishing this stage will show (<see cref="UnlockFeed"/>), as many as fit.</summary>
        private void ShowPrizes(EarthFreight freight, bool running)
        {
            opens.Clear();
            var upgrades = mining.Equipment ? mining.Equipment.Upgrades : null;
            if (running) UnlockFeed.Build(freight.CompletedContracts + 1, opens, upgrades?.Catalog, freight.Program);
            opensTile.gameObject.SetActive(opens.Count > 0);
            for (int i = 0; i < Prizes; i++)
            {
                bool used = i < opens.Count;
                prizes[i].gameObject.SetActive(used);
                if (used) prizes[i].sprite = UnlockArt.Of(opens[i], CasingKit.Readout);
            }
        }

        /// <summary>The open containers of the stage: one card per requirement, in the order of the ring; the dial sums them up.</summary>
        private void RefreshStage(EarthFreight freight)
        {
            const long unit = HarvestInventory.CubicMetre;
            var current = freight.Contracts.Current;
            var wanted = current?.Requirements;
            int count = wanted != null ? Mathf.Min(wanted.Count, Cards) : 0;
            int signature = System.HashCode.Combine(freight.CompletedContracts, count, Localization.Revision) | 1;
            bool jump = fresh || signature != stageSignature;
            if (signature != stageSignature)
            {
                stageSignature = signature;
                RowCount = count;
                SortByRing(wanted, count);
                ShowClosed(freight);
                stageTitle.text = current != null ? current.Title : Localization.Text("hud.contractsDone");
                stageNumber.text = current != null ? Localization.Format("ship.stage", freight.CompletedContracts + 1) : string.Empty;
                place = current != null
                    ? Localization.Format("ship.place", freight.CompletedContracts + 1, freight.Contracts.Count)
                    : Localization.Text("ship.placeDone");
                doneSign.gameObject.SetActive(count == 0);
                ShowPrizes(freight, current != null);
                listHeading.gameObject.SetActive(count > 0);
                for (int i = 0; i < Cards; i++)
                {
                    bool used = i < count;
                    cards[i].Rect.gameObject.SetActive(used);
                    cards[i].Signature = 0;
                    if (!used) continue;
                    var material = wanted[ring[i]].Material;
                    cards[i].Name.text = material.Name();
                    cards[i].Icon.sprite = GameIcons.Material(material);
                    cards[i].Colour = IconKit.MaterialColor(material);
                }
            }
            float sum = 0;
            int chambered = 0;
            for (int i = 0; i < count; i++)
            {
                var item = cards[i];
                var material = wanted[ring[i]].Material;
                long required = wanted[ring[i]].Volume, done = freight.StageProgress(material), value = freight.ValueOf(material);
                var state = freight.State(material);
                item.Target = required > 0 ? (float)((double)done / required) : 1;
                if (jump) item.Shown = item.Target;
                sum += item.Target;
                if (state == CapsuleState.Chambered) chambered++;
                int mark = System.HashCode.Combine(done / unit, required, value, (int)state) | 1;
                if (mark == item.Signature) continue;
                item.Signature = mark;
                item.Amount.text = Localization.Format("ship.load", Short(done / unit), Short((required + unit - 1) / unit));
                item.Value.text = Short(value);
                item.State.text = Localization.Text(StateKey(state));
                Color32 tone = state == CapsuleState.Chambered ? CasingKit.LampOk : state == CapsuleState.Filling ? CasingKit.LampWarn : CasingKit.Readout;
                item.State.color = tone;
                item.Tank.color = state == CapsuleState.Chambered ? CasingKit.LampOk : CasingKit.GlassLine;
                CasingKit.SetLamp(item.Lamp, tone, state == CapsuleState.Lifting);
            }
            float share = count > 0 ? sum / count : 1;
            Glide(dial.Glide, share, jump);
            int percent = Mathf.FloorToInt(share * 100 + .001f), summary = System.HashCode.Combine(percent, chambered, count, Localization.Revision) | 1;
            if (summary == dialSignature) return;
            dialSignature = summary;
            string caption = count > 0 ? Localization.Format("ship.inBarrel", chambered, count) : string.Empty;
            dial.Readout.Set(percent.ToString(), "%", caption);
        }

        private static string StateKey(CapsuleState state) => state switch
        {
            CapsuleState.Ready => "ship.state.ready",
            CapsuleState.Lifting => "ship.state.lifting",
            CapsuleState.Chambered => "ship.state.chambered",
            _ => "ship.state.filling"
        };

        /// <summary>Barrel, loader, why the cannon does not fire yet, and the firing button.</summary>
        private void RefreshCannon(EarthFreight freight)
        {
            var current = freight.Contracts.Current;
            var wanted = current?.Requirements;
            int count = wanted != null ? Mathf.Min(wanted.Count, Cards) : 0;
            var check = mining.Elevator.PlatformAlarm ? FireCheck.Held : freight.CheckFire();
            bool busy = freight.Flying != MaterialId.None;
            int tenths = Mathf.CeilToInt(freight.ShotRemaining * 10);
            int signature = System.HashCode.Combine(freight.Revision, (int)check, tenths, (int)freight.Flying, freight.Returning, freight.Igniting, Localization.Revision) | 1;
            if (signature == cannonSignature) return;
            cannonSignature = signature;
            long pay = 0;
            for (int i = 0; i < Cards; i++)
            {
                bool used = i < count;
                chambers[i].gameObject.SetActive(used);
                if (!used) continue;
                var material = wanted[ring[i]].Material;
                bool inBarrel = freight.State(material) == CapsuleState.Chambered;
                chamberIcons[i].gameObject.SetActive(inBarrel);
                if (inBarrel) chamberIcons[i].sprite = GameIcons.Material(material);
                pay += freight.ValueOf(material);
            }
            bool ready = check == FireCheck.Ready;
            status.text = freight.ShotFlying ? Localization.Format(freight.Igniting ? "ship.ignition" : "ship.flight", tenths * .1f) : Localization.Text(EarthMining.FireKey(check));
            Color32 tone = ready || freight.ShotFlying ? CasingKit.LampOk : check == FireCheck.Held ? CasingKit.LampWarn : CasingKit.Readout;
            status.color = ready ? (Color)CasingKit.LampOk : (Color)CasingKit.Cream;
            CasingKit.SetLamp(statusLamp, tone, ready);
            window.SetStatus(place, tone, ready);
            dial.Fill = ready || freight.ShotFlying || current == null ? CasingKit.LampOk : CasingKit.Readout;
            loader.text = !busy ? Localization.Text(freight.Queue.Count > 0 ? "ship.loader.next" : "ship.loader.rest")
                : freight.Returning ? Localization.Text("ship.loader.down") : Localization.Format("ship.loader.up", freight.Flying.Name());
            freightPay.Set(Localization.Format("ship.gain", Short(pay)));
            reward.Set(Localization.Format("ship.gain", Short(current != null ? current.BonusCredits : 0)));
            fireKey.Button.interactable = ready;
            carriageImage.color = busy && !freight.Returning ? CasingKit.Needle : busy ? CasingKit.GlassLine : CasingKit.LampOk;
        }

        private void RefreshSale(EarthFreight freight)
        {
            const long unit = HarvestInventory.CubicMetre;
            int signature = System.HashCode.Combine(freight.SoldCredits, freight.SoldVolume / unit, Localization.Revision) | 1;
            if (signature == saleSignature) return;
            saleSignature = signature;
            sale.Set(Localization.Format("ship.soldValue", Localization.Number(freight.SoldCredits), Short(freight.SoldVolume / unit)));
        }

        /// <summary>Ruler with the platform's depth, why it cannot sink yet, and its button (measured at most once a second).</summary>
        private void RefreshPlatform()
        {
            var elevator = mining.Elevator;
            var check = elevator.LowerStatus(out float drop);
            bool ready = check == LowerCheck.Ready, waiting = check == LowerCheck.Busy && elevator.LowerRequested;
            float depth = elevator.PlatformDrop, deepest = Mathf.Max(1, depth + elevator.DropToHeart);
            Glide(platformScale, 1 - depth / deepest, fresh);
            int signature = System.HashCode.Combine((int)check, waiting, Mathf.RoundToInt(depth * 10), Mathf.RoundToInt(drop * 10), Mathf.RoundToInt(deepest)) | 1;
            if (signature == platformSignature) return;
            platformSignature = signature;
            bool goal = (ready || check == LowerCheck.Busy) && drop > .05f;
            platformGoal.gameObject.SetActive(goal);
            // The ruler runs from 3 px below its upper edge to 3 px above its lower one.
            platformGoal.rectTransform.anchoredPosition = new Vector2(platformGoal.rectTransform.anchoredPosition.x,
                -Mathf.Lerp(3, ScaleHeight - 3, (depth + drop) / deepest) + 1);
            platformDepth.text = Localization.Format("platform.depth", depth);
            platformStatus.text = Localization.Format(waiting ? "platform.requested" : EarthElevator.LowerKey(check), drop);
            CasingKit.SetLamp(platformLamp, ready || check == LowerCheck.OnHeart ? CasingKit.LampOk : check == LowerCheck.Busy ? CasingKit.Readout : CasingKit.LampWarn, false);
            lowerKey.Button.interactable = ready;
            SetUsable(lowerKey, ready);
        }

        private void LateUpdate()
        {
            if (!mining || mining.Elevator == null) return;
            Translate();
            bool wanted = mining.Menu == FieldMenu.Shipping;
            if (wanted != open)
            {
                open = wanted;
                if (!open) window.Reset();
                window.Root.gameObject.SetActive(open);
                if (open)
                {
                    // Words measure themselves only while they are shown.
                    fireKey.Refit();
                    lowerKey.Refit();
                    routesKey.Refit();
                    logisticsKey.Refit();
                    Forget();
                    fresh = true;
                    Refresh();
                    Navigate();
                    EventSystem.current?.SetSelectedGameObject(fireKey.Object);
                }
            }
            if (!open) return;
            MoveCarriage();
            FillTanks();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            Refresh();
        }

        /// <summary>Gamepad: the row of keys from left to right, the cross above all of them.</summary>
        private void Navigate()
        {
            Button cross = window.Close.Button, lower = lowerKey.Button, routes = routesKey.Button, map = logisticsKey.Button, fire = fireKey.Button;
            lower.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = cross, selectOnRight = routes };
            routes.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = cross, selectOnLeft = lower, selectOnRight = map };
            map.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = cross, selectOnLeft = routes, selectOnRight = fire };
            fire.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = cross, selectOnLeft = map };
            cross.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = fire };
        }

        /// <summary>The carriage follows the loader every frame: up the rail with the container, down again without.</summary>
        private void MoveCarriage()
        {
            float height = mining.Elevator.Loader.Ride;
            var at = new Vector2(carriage.anchoredPosition.x, -Mathf.Lerp(TrackBottom, TrackTop, height));
            if (carriage.anchoredPosition != at) carriage.anchoredPosition = at;
        }

        /// <summary>The loads glide to their level; a tank at rest rebuilds nothing.</summary>
        private void FillTanks()
        {
            for (int i = 0; i < RowCount; i++)
            {
                var item = cards[i];
                item.Shown = UiMotion.Approach(item.Shown, item.Target, Time.unscaledDeltaTime);
                item.Tank.SetLayer(0, item.Shown, item.Colour);
            }
        }
    }
}
