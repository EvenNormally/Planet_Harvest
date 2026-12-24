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
    /// shipping terminal it replaced). On the left the containers of the running stage as tank columns with their load,
    /// their value and where they are (filling, full, on the arm, in the barrel), below them what was sold on the spot.
    /// On the right the barrel with one chamber place per container, the carriage on its rail, what the loader is doing
    /// and the big firing button. Below, a section through the ground with the platform's depth. Every action goes
    /// through EarthMining, which asks the host when the player is a guest. A text is only written when it would read
    /// differently.
    /// </summary>
    public sealed class ShippingMenu : MonoBehaviour
    {
        private const float Width = 860, Height = 516, Pad = 14, BodyY = 54, BodyHeight = 366;
        private const int Cards = ContractSpec.MaxRequirements;
        private const float CardW = 112, CardH = 236, CardGap = 8, ListWidth = Cards * CardW + (Cards - 1) * CardGap + 20;
        private const float SideX = Pad + ListWidth + 10, SideWidth = Width - Pad - SideX;
        /// <summary>Rail beside the barrel: top (muzzle) and bottom (deck) of the carriage inside the side panel.</summary>
        private const float TrackTop = 44, TrackBottom = 236;
        /// <summary>Section through the ground: surface and planet heart inside the picture.</summary>
        private const float CutTop = 5, CutBottom = 29;

        private sealed class Card
        {
            public RectTransform Rect;
            public Glide Fill;
            public Image Icon, Lamp;
            public TextMeshProUGUI Name, Amount, Value, State;
            public int Signature;
        }

        private EarthMining mining;
        private RectTransform veil, card, carriage, platformBar, shaft;
        private readonly Card[] cards = new Card[Cards];
        private readonly Image[] chambers = new Image[Cards], chamberIcons = new Image[Cards];
        private Image[] plots;
        /// <summary>Requirements of the stage in the order their containers stand round the cannon, from the main ramp on.</summary>
        private readonly int[] ring = new int[Cards];
        private TextMeshProUGUI title, subtitle, listHeading, stageTitle, saleHeading, sale, saleHint, cannonHeading, status, loader, reward, freightPay,
            fireLabel, fireHint, footer, platformHeading, platformDepth, platformStatus, lowerLabel, routesLabel, logisticsLabel;
        private CountUp wallet;
        private Image carriageImage, platformLamp, platformGoal, statusLamp;
        private Button fireButton, routesButton, lowerButton, logisticsButton;
        private float nextRefresh;
        private int language = -1, stageSignature, cannonSignature, platformSignature, saleSignature;
        private bool open, fresh;
        private bool? lowerShown;

        /// <summary>Containers of the running stage shown as cards (tests).</summary>
        public int RowCount { get; private set; }
        public RectTransform Root => veil;
        /// <summary>The firing button (tests, gamepad focus).</summary>
        public Button Fire => fireButton;

        // ------------------------------------------------------------------ building the screen

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Ladestand", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 24);
            BuildHeader();
            BuildCapsules();
            BuildCannon();
            BuildPlatform();
            footer = ScreenKit.KeyHint(card, Pad + 2, Height - 31, Width - Pad * 2 - 4, TextAlignmentOptions.MidlineRight);
            footer.fontSizeMax = 12;
            footer.color = UiKit.Muted;
        }

        private void BuildHeader()
        {
            UiKit.Picture(card, "Logo", IconKit.Get(Icon.ActUnload, UiKit.Orange), 16, 11, 32, 32);
            title = Text(card, "Titel", 56, 7, 260, 26, 20, UiKit.Paper, TextRole.Title, true);
            title.characterSpacing = 2;
            subtitle = Text(card, "Untertitel", 57, 32, 270, 15, 11, UiKit.Muted, TextRole.Caption, true);
            // Drone routes of every sender (#240) and the logistics overview (#301).
            (routesButton, routesLabel) = ScreenKit.Pill(card, 330, 13, 150, 28, 12, () => { if (mining.Buildings) mining.Buildings.OpenCourierRoutes(); });
            routesButton.name = "Drohnenrouten";
            (logisticsButton, logisticsLabel) = ScreenKit.Pill(card, 488, 13, 176, 28, 12, () => mining.OpenMenu(FieldMenu.Logistics));
            logisticsButton.name = "Logistikübersicht";
            UiKit.Picture(card, "Credits-Symbol", IconKit.Get(Icon.Credits), 700, 15, 24, 24);
            wallet = Text(card, "Credits", 730, 11, Width - 730 - Pad, 32, 20, UiKit.Selection, TextRole.Value, true).gameObject.AddComponent<CountUp>();
        }

        private void BuildCapsules()
        {
            var list = ScreenKit.Panel(card, "Kapseln der Stufe", Pad, BodyY, ListWidth, BodyHeight).rectTransform;
            listHeading = Heading(list, 12, 8, 190);
            stageTitle = Text(list, "Stufentitel", 204, 6, ListWidth - 216, 20, 13, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            // Dark plots behind the cards: a stage with fewer materials leaves bays empty.
            plots = new Image[Cards];
            for (int i = 0; i < Cards; i++)
            {
                float x = 10 + i * (CardW + CardGap);
                plots[i] = UiKit.Box(list, x, 30, CardW, CardH, UiKit.Ink);
                plots[i].name = "Leere Bucht";
                UiKit.Round(plots[i], 14);
                var frame = UiKit.Box(list, x, 30, CardW, CardH, UiKit.DeepTile);
                frame.name = "Kapsel " + (i + 1);
                UiKit.Round(frame, 14);
                var item = new Card { Rect = frame.rectTransform };
                item.Name = Text(item.Rect, "Name", 2, 6, CardW - 4, 18, 13, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
                item.Icon = UiKit.Picture(item.Rect, "Symbol", null, 10, 32, 38, 38);
                item.Fill = UiGauges.Column(item.Rect, "Füllstand", 62, 32, 38, 142, UiKit.Orange);
                UiKit.Picture(item.Rect, "Wert-Symbol", IconKit.Get(Icon.Credits), 9, 80, 14, 14);
                item.Value = Text(item.Rect, "Wert", 26, 78, 34, 18, 12, UiKit.Selection, TextRole.Caption, true);
                item.Amount = Text(item.Rect, "Menge", 4, 180, CardW - 8, 18, 13, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
                item.Lamp = UiGauges.Lamp(item.Rect, "Zustandslampe", 10, 209);
                item.State = Text(item.Rect, "Zustand", 26, 200, CardW - 30, 30, 11, UiKit.Paper, TextRole.Caption, true);
                item.Rect.gameObject.SetActive(false);
                cards[i] = item;
            }
            saleHeading = Heading(list, 12, 276, ListWidth - 24);
            UiKit.Picture(list, "Verkauf-Symbol", IconKit.Get(Icon.Credits), 12, 297, 20, 20);
            sale = Text(list, "Verkaufssumme", 38, 296, ListWidth - 50, 22, 15, UiKit.Selection, TextRole.Value, true);
            saleHint = Text(list, "Verkaufshinweis", 12, 322, ListWidth - 24, 34, 12, UiKit.Muted, TextRole.Body);
        }

        private void BuildCannon()
        {
            var p = ScreenKit.Panel(card, "Kanone", SideX, BodyY, SideWidth, BodyHeight).rectTransform;
            cannonHeading = Heading(p, 10, 8, SideWidth - 20);
            // The barrel in section: muzzle on top, breech at the bottom, one chamber place per container of the stage.
            UiKit.Box(p, 19.5f, TrackTop, 3, TrackBottom - TrackTop + 12, UiKit.NavyLight).name = "Schiene";
            var muzzle = UiKit.Box(p, 36, 34, 72, 14, UiKit.Steel);
            muzzle.name = "Mündung";
            UiKit.Round(muzzle, 6);
            var barrel = UiKit.Box(p, 44, 44, 56, 196, UiKit.NavyLight);
            barrel.name = "Rohr";
            UiKit.Round(barrel, 10);
            var breech = UiKit.Box(p, 34, 236, 76, 16, UiKit.Steel);
            breech.name = "Verschluss";
            UiKit.Round(breech, 6);
            for (int i = 0; i < Cards; i++)
            {
                chambers[i] = UiKit.Box(p, 51, 190 - i * 46, 42, 42, UiKit.Ink);
                chambers[i].name = "Kammerplatz " + (i + 1);
                UiKit.Round(chambers[i], 10);
                chamberIcons[i] = UiKit.Picture(chambers[i].rectTransform, "Material", null, 6, 6, 30, 30);
                chamberIcons[i].gameObject.SetActive(false);
            }
            carriageImage = UiKit.Box(p, 13, TrackBottom, 16, 12, UiKit.Orange);
            carriageImage.name = "Schlitten";
            UiKit.Round(carriageImage, 6);
            carriage = carriageImage.rectTransform;
            float x = 124, w = SideWidth - x - 10;
            statusLamp = UiGauges.Lamp(p, "Kanonenlampe", x, 44);
            status = Text(p, "Kanonenzustand", x + 18, 34, w - 18, 34, 14, UiKit.Paper, TextRole.Body, true);
            loader = Text(p, "Lader", x, 72, w, 34, 12, UiKit.Muted, TextRole.Body);
            UiKit.Picture(p, "Fracht-Symbol", IconKit.Get(Icon.Credits), x, 113, 16, 16);
            freightPay = Text(p, "Frachtgeld", x + 22, 111, w - 22, 20, 13, UiKit.Selection, TextRole.Caption, true);
            UiKit.Picture(p, "Bonus-Symbol", IconKit.Get(Icon.ActList, UiKit.Selection), x, 135, 16, 16);
            reward = Text(p, "Bonus", x + 22, 133, w - 22, 20, 13, UiKit.Selection, TextRole.Caption, true);
            // The main action of the screen: ochre with dark text.
            // The button answers in the same frame: one shot per stage, so it must not stay bright after the click.
            (fireButton, fireLabel) = ScreenKit.Pill(p, x, 166, w, 62, 22, () => { mining.RequestFire(); nextRefresh = 0; });
            fireButton.name = "Feuer";
            fireLabel.characterSpacing = 4;
            var colors = fireButton.colors;
            colors.normalColor = UiKit.Selection;
            colors.highlightedColor = colors.selectedColor = Color.Lerp(UiKit.Selection, UiKit.Paper, .4f);
            colors.pressedColor = UiKit.Orange;
            colors.disabledColor = UiKit.DeepTile;
            fireButton.colors = colors;
            fireHint = Text(p, "Feuerhinweis", x, 232, w, 34, 12, UiKit.Muted, TextRole.Body);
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
            listHeading.text = Localization.Text("ship.capsules");
            cannonHeading.text = Localization.Text("ship.cannon");
            saleHeading.text = Localization.Text("ship.sale");
            saleHint.text = Localization.Text("ship.saleHint");
            fireLabel.text = Localization.Text("ship.fire");
            routesLabel.text = Localization.Text("courier.open");
            logisticsLabel.text = Localization.Text("logistics.open");
            platformHeading.text = Localization.Text("platform.heading").ToUpperInvariant();
            lowerLabel.text = Localization.Text("platform.lowerButton");
            footer.text = UiText.Keys(Localization.Text("ship.keys"));
            Forget();
        }

        /// <summary>Everything is written again with the next refresh.</summary>
        private void Forget()
        {
            stageSignature = cannonSignature = platformSignature = saleSignature = 0;
            foreach (var item in cards) item.Signature = 0;
        }

        /// <summary>Whole numbers up to 9999, thousands beyond ("125k"), so a late-game load still fits its card.</summary>
        private static string Short(long value) => value < 10000 ? value.ToString() : value < 10000000 ? value / 1000 + "k" : value / 1000000 + "M";

        private static void Show(Glide gauge, float share, bool now)
        {
            if (now) gauge.Snap(share);
            else gauge.Set(share);
        }

        private void Refresh()
        {
            var freight = mining.Elevator.Freight;
            wallet.Set(freight.Credits, "{0}");
            ScreenKit.SetActive(routesButton, routesLabel, mining.Buildings && mining.Buildings.Ledger.CountOf(Buildings.BuildingKind.DroneSender) > 0);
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
                int place = i;
                for (; place > 0 && mining.Elevator.BayAzimuth(wanted[ring[place - 1]].Material) > at; place--) ring[place] = ring[place - 1];
                ring[place] = i;
            }
        }

        /// <summary>The open containers of the stage: one card per requirement, in the order of the ring.</summary>
        private void RefreshStage(EarthFreight freight)
        {
            const long unit = HarvestInventory.CubicMetre;
            var current = freight.Contracts.Current;
            var wanted = current?.Requirements;
            int count = wanted != null ? Mathf.Min(wanted.Count, Cards) : 0;
            int signature = System.HashCode.Combine(freight.CompletedContracts, count, Localization.Revision) | 1;
            if (signature != stageSignature)
            {
                stageSignature = signature;
                RowCount = count;
                SortByRing(wanted, count);
                stageTitle.text = current != null ? current.Title : Localization.Text("hud.contractsDone");
                subtitle.text = current != null
                    ? Localization.Format("ship.subtitle", freight.CompletedContracts + 1, freight.Contracts.Count)
                    : Localization.Text("ship.subtitleDone");
                for (int i = 0; i < Cards; i++)
                {
                    bool used = i < count;
                    cards[i].Rect.gameObject.SetActive(used);
                    cards[i].Signature = 0;
                    if (!used) continue;
                    var material = wanted[ring[i]].Material;
                    cards[i].Name.text = material.Name();
                    cards[i].Icon.sprite = GameIcons.Material(material);
                    cards[i].Fill.Shape.color = IconKit.MaterialColor(material);
                }
            }
            for (int i = 0; i < count; i++)
            {
                var item = cards[i];
                var material = wanted[ring[i]].Material;
                long required = wanted[ring[i]].Volume, done = freight.StageProgress(material), value = freight.ValueOf(material);
                var state = freight.State(material);
                Show(item.Fill, required > 0 ? (float)done / required : 1, fresh);
                int mark = System.HashCode.Combine(done / unit, required, value, (int)state) | 1;
                if (mark == item.Signature) continue;
                item.Signature = mark;
                item.Amount.text = Localization.Format("ship.amount", Short(done / unit), Short((required + unit - 1) / unit));
                item.Value.text = Short(value);
                item.State.text = Localization.Text(StateKey(state));
                Color32 tone = state == CapsuleState.Chambered ? UiKit.Mint : state == CapsuleState.Filling ? UiKit.Selection : UiKit.Cyan;
                item.State.color = tone;
                UiGauges.SetLamp(item.Lamp, tone, state == CapsuleState.Lifting);
            }
        }

        private static string StateKey(CapsuleState state) => state switch
        {
            CapsuleState.Ready => "ship.state.ready",
            CapsuleState.Lifting => "ship.state.lifting",
            CapsuleState.Chambered => "ship.state.chambered",
            _ => "ship.state.filling"
        };

        /// <summary>Barrel, loader and the firing button.</summary>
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
                chambers[i].color = inBarrel ? UiKit.TileActive : UiKit.Ink;
                chamberIcons[i].gameObject.SetActive(inBarrel);
                if (inBarrel) chamberIcons[i].sprite = GameIcons.Material(material);
                pay += freight.ValueOf(material);
            }
            bool ready = check == FireCheck.Ready;
            status.text = freight.ShotFlying ? Localization.Format(freight.Igniting ? "ship.ignition" : "ship.flight", tenths * .1f) : Localization.Text(EarthMining.FireKey(check));
            Color32 tone = ready || freight.ShotFlying ? UiKit.Mint : check == FireCheck.Held ? UiKit.Selection : UiKit.Cyan;
            status.color = ready ? (Color)UiKit.Mint : (Color)UiKit.Paper;
            UiGauges.SetLamp(statusLamp, tone, ready);
            loader.text = !busy ? Localization.Text(freight.Queue.Count > 0 ? "ship.loader.next" : "ship.loader.rest")
                : freight.Returning ? Localization.Text("ship.loader.down") : Localization.Format("ship.loader.up", freight.Flying.Name());
            freightPay.text = Localization.Format("ship.freightPay", Short(pay));
            reward.text = Localization.Format("ship.bonus", Short(current != null ? current.BonusCredits : 0));
            fireButton.interactable = ready;
            fireLabel.color = ready ? UiKit.OnBright : UiKit.Muted;
            fireHint.text = Localization.Text(current == null ? "fire.noStage" : "ship.fireHint");
            carriageImage.color = busy && !freight.Returning ? UiKit.Orange : busy ? UiKit.Steel : UiKit.Mint;
        }

        private void RefreshSale(EarthFreight freight)
        {
            const long unit = HarvestInventory.CubicMetre;
            int signature = System.HashCode.Combine(freight.SoldCredits, freight.SoldVolume / unit, Localization.Revision) | 1;
            if (signature == saleSignature) return;
            saleSignature = signature;
            sale.text = Localization.Format("ship.saleTotal", freight.SoldCredits.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' '),
                Short(freight.SoldVolume / unit));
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
                    Navigate();
                    EventSystem.current?.SetSelectedGameObject(fireButton.gameObject);
                }
            }
            if (!open) return;
            MoveCarriage();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            Refresh();
        }

        /// <summary>Gamepad: the firing button in the middle, the header buttons above, the platform button below.</summary>
        private void Navigate()
        {
            fireButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = logisticsButton, selectOnDown = lowerButton };
            lowerButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = fireButton };
            routesButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = logisticsButton, selectOnDown = fireButton };
            logisticsButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = routesButton, selectOnDown = fireButton };
        }

        /// <summary>The carriage follows the loader every frame: up the rail with the container, down again without.</summary>
        private void MoveCarriage()
        {
            float height = mining.Elevator.Loader.Ride;
            var at = new Vector2(carriage.anchoredPosition.x, -Mathf.Lerp(TrackBottom, TrackTop, height));
            if (carriage.anchoredPosition != at) carriage.anchoredPosition = at;
        }
    }
}
