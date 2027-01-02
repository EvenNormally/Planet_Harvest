using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a drone receiver ("Gehäuse" look, ENTSCHEIDUNGEN.md #594), all of it on one glass: on the left the senders
    /// whose route ends here with number, distance and state (a click opens the sender), from each of them a pipe with its
    /// drones to the store on the right, a vessel with material layers. Below the key figures and what the store holds.
    /// Without a sender its place shows what is missing. The receiver has nothing to set: routes are chosen at the sender.
    /// </summary>
    public sealed class ReceiverFace : DevicePart
    {
        public const string PartName = "Landeplatz", VesselName = "Empfangslager", SenderPrefix = "Anflug:";
        private const int MaxSenders = CourierRules.SenderLimit, MaxDrones = MaxSenders * 3, MaxMaterials = 6;
        private const float Width = 560, PanelWidth = 588, Edge = 12, RowWidth = 220;
        private const float StoreWidth = 166, StoreHeight = 212, StoreTop = 12, StoreLeft = 8;
        private const float WindowLeft = 30, WindowTop = 70, WindowWidth = 106, WindowHeight = 100;
        private const float LabelTop = StoreTop + StoreHeight + 4, LabelHeight = 26, KeyHeight = 20;
        private const float PodSize = 38, NameX = 46, DistanceX = 122;
        private Sprite beacon;
        private float RowHeight => beacon ? 44 : 30;
        private float RowStep => beacon ? 46 : 31;
        private float FlowHeight => MaxSenders * RowStep;
        private float Inner => (beacon ? PanelWidth : Width) - Edge * 2;
        /// <summary>The pipes run between the rows and the vessel.</summary>
        private const float PipeX = Edge + RowWidth + 6, PipeWidth = 150, VesselX = PipeX + PipeWidth + 6;
        private const float StatHeight = 64, ChipHeight = 30, ChipWidth = 80;
        private float StatsY => Edge + FlowHeight + 8;
        private float MaterialsY => StatsY + StatHeight + 8;
        /// <summary>Where along its way a pipe bends (shares of its width), and how far the pipes close up at the vessel.</summary>
        private const float BendFrom = .35f, BendTo = .65f, Closer = .55f;

        private sealed class Row
        {
            public int Id, Number = -1, Metres = -1;
            public RectTransform Box;
            public Button Button;
            public Image Picture, State;
            public TextMeshProUGUI Name, Distance;
            public CasingFlow Pipe, Flow;
            /// <summary>Height of its pipe at the row and at the vessel (shares, 0 = top).</summary>
            public float From, To, PathHeight;
            public bool Flies;
        }

        private sealed class Chip
        {
            public Image Picture;
            public TextMeshProUGUI Amount;
            public long Seen = -1;
        }

        private readonly Row[] rows = new Row[MaxSenders];
        private readonly Chip[] chips = new Chip[MaxMaterials];
        private readonly PipeDrone[] drones = new PipeDrone[MaxDrones];
        private Vessel vessel;
        private CasingStat senderStat, droneStat, freeStat, contentStat;
        private TextMeshProUGUI missingName, more;
        private RectTransform missing;
        private Image missingPicture;
        private int revisionSeen = -1, sendersSeen, flyingSeen, moreSeen;
        private long freeSeen, amountSeen, capacitySeen;

        /// <summary>Senders whose route ends here (tests).</summary>
        public int Senders { get; private set; }

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Inner + Edge * 2, MaterialsY + ChipHeight + Edge);
        public override bool Glazed => false;
        public override GameObject First => rows[0].Box.gameObject.activeSelf ? rows[0].Button.gameObject : null;

        protected override void Build(float w, float h)
        {
            var store = DeviceArtLibrary.Get("Empfaenger/LandingStore");
            var drone = DeviceArtLibrary.Get("Empfaenger/ParcelCopter");
            var crate = DeviceArtLibrary.Get("Empfaenger/FreightBox");
            if (store && drone && crate) beacon = DeviceArtLibrary.Get("Empfaenger/SenderPod");
            w = Size.x;
            h = Size.y;
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, h).rectTransform;
            for (int i = 0; i < MaxSenders; i++) rows[i] = MakeRow(glass, i);
            if (beacon) BuildStore(glass, store);
            else vessel = UiFaces.Container(glass, VesselName, VesselX, Edge, w - Edge - VesselX, FlowHeight);
            for (int i = 0; i < MaxDrones; i++)
            {
                var picture = beacon
                    ? CasingKit.Picture(glass, "Drohne", drone, PipeX, Edge, PipeDrone.Width, PipeDrone.Height, Color.white)
                    : CasingKit.Picture(glass, "Drohne", IconKit.Get(Icon.Drone, CasingKit.Cream), PipeX, Edge, PipeDrone.Size, PipeDrone.Size, Color.white);
                drones[i] = picture.gameObject.AddComponent<PipeDrone>();
                if (beacon) drones[i].Mount(crate);
                picture.gameObject.SetActive(false);
            }

            // No sender yet: the building that is missing, where the rows would stand.
            const float node = 84;
            missing = CasingKit.Box(glass, Edge, Edge, RowWidth, FlowHeight, Color.clear).rectTransform;
            missing.name = "Sender fehlt";
            float xNode = (RowWidth - node) * .5f, yNode = (FlowHeight - node) * .5f;
            missingPicture = beacon ? CasingKit.Picture(missing, "Sender", beacon, xNode, yNode, node, node, Color.white)
                : CasingGauges.Node(missing, "Sender", xNode, yNode, node, null);
            missingPicture.color = new Color(1, 1, 1, .5f);
            missingName = CasingKit.Text(missing, "Hinweis", 0, (FlowHeight + node) * .5f + 4, RowWidth, 24, 15, CasingKit.LampWarn, TextRole.Value, true,
                TextAlignmentOptions.Center);
            missing.gameObject.SetActive(false);

            const float narrow = 104, middle = 128, gap = CasingKit.Gap;
            senderStat = CasingGauges.Stat(glass, "Senderzahl", Edge, StatsY, narrow, StatHeight, null);
            droneStat = CasingGauges.Stat(glass, "Drohnenzahl", Edge + narrow + gap, StatsY, narrow, StatHeight, null);
            freeStat = CasingGauges.Stat(glass, "Platz", Edge + (narrow + gap) * 2, StatsY, middle, StatHeight, null);
            const float last = (narrow + gap) * 2 + middle + gap;
            contentStat = CasingGauges.Stat(glass, "Inhalt", Edge + last, StatsY, Inner - last, StatHeight, null, true);

            for (int i = 0; i < MaxMaterials; i++)
            {
                float x = Edge + i * ChipWidth;
                var chip = chips[i] = new Chip { Picture = CasingKit.Picture(glass, "Material", null, x, MaterialsY + 3, 24, 24, Color.white) };
                chip.Amount = CasingKit.Text(glass, "Menge", x + 28, MaterialsY, ChipWidth - 32, ChipHeight, 14, CasingKit.Cream, TextRole.Caption, true);
                chip.Picture.gameObject.SetActive(false);
                chip.Amount.gameObject.SetActive(false);
            }
            more = CasingKit.Text(glass, "Weitere", Edge + MaxMaterials * ChipWidth, MaterialsY, Inner - MaxMaterials * ChipWidth, ChipHeight, 14, CasingKit.Dim,
                TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
        }

        private void BuildStore(RectTransform glass, Sprite store)
        {
            float width = Inner + Edge - VesselX;
            var hit = CasingKit.Box(glass, VesselX, Edge, width, FlowHeight, Color.clear);
            var area = hit.rectTransform;
            var part = CasingKit.Picture(area, "Landespeicher", store, StoreLeft, StoreTop, StoreWidth, StoreHeight, Color.white);
            vessel = UiFaces.Container(area, VesselName, StoreLeft + WindowLeft, StoreTop + WindowTop, WindowWidth, WindowHeight);
            vessel.Wall = 2;
            var label = CasingKit.Text(area, "Entnehmen", 0, LabelTop, width, LabelHeight, 15, CasingKit.Cream,
                TextRole.Value, true, TextAlignmentOptions.Center);
            var key = UiGauges.KeyCap(area, "Taste", (width - KeyHeight) * .5f, LabelTop + LabelHeight, KeyHeight);
            SecondOnGlass(hit, part, label, key);
        }

        private Row MakeRow(RectTransform glass, int index)
        {
            var row = new Row
            {
                PathHeight = FlowHeight,
                Pipe = CasingGauges.Path(glass, "Weg", PipeX, Edge, PipeWidth, FlowHeight, CasingKit.Track, false, 6),
                Flow = CasingGauges.Path(glass, "Flug", PipeX, Edge, PipeWidth, FlowHeight, CasingKit.GlassLine, true, 3)
            };
            row.Box = CasingKit.Tile(glass, "Sender", Edge, Edge + index * RowStep, RowWidth, RowHeight).rectTransform;
            float height = RowHeight - 4;
            if (beacon)
            {
                var hit = CasingKit.Box(row.Box, 2, 2, RowWidth - 4, height, Color.clear);
                hit.name = SenderPrefix + index;
                row.Picture = CasingKit.Picture(hit.rectTransform, "Bild", beacon, 4, 1, PodSize, PodSize, Color.white);
                row.Button = CasingControls.DiagramKey(row.Picture, () => Open(index), hit: hit);
            }
            else
            {
                row.Button = CasingControls.ListRow(row.Box, SenderPrefix + index, 2, 2, RowWidth - 4, height, () => Open(index));
                row.Picture = CasingKit.Picture((RectTransform)row.Button.transform, "Bild", null, 5, 1, 24, 24, Color.white);
            }
            var on = (RectTransform)row.Button.transform;
            float left = beacon ? NameX : 36;
            row.Name = CasingKit.Text(on, "Name", left, 0, DistanceX - left - 2, height, 14, CasingKit.Cream, TextRole.Value, true);
            row.Distance = CasingKit.Text(on, "Entfernung", DistanceX, 0, 62, height, 13, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
            row.State = CasingKit.Picture(on, "Zustand", null, RowWidth - 4 - 24, (height - 16) * .5f, 16, 16, Color.white);
            row.Box.gameObject.SetActive(false);
            row.Pipe.gameObject.SetActive(false);
            row.Flow.gameObject.SetActive(false);
            return row;
        }

        private void Open(int index)
        {
            if (rows[index].Id > 0) mining.OpenDevice(DeviceTarget.Building(rows[index].Id));
        }

        // ------------------------------------------------------------------ filling

        protected override void Fill()
        {
            var ledger = mining.Buildings.Ledger;
            var receiver = ledger.Find(target.Id);
            if (receiver == null || receiver.Content == null) return;
            if (revisionSeen != Localization.Revision) Forget();
            UiFaces.Layers(vessel, receiver.Content);

            ReadSenders(ledger, receiver);
            int flying = FillDrones(ledger, receiver);
            FillRows(ledger);
            FillFigures(ledger, receiver, flying);
            FillMaterials(receiver.Content);
        }

        /// <summary>Another language: everything that is only written on a change is written again.</summary>
        private void Forget()
        {
            revisionSeen = Localization.Revision;
            sendersSeen = flyingSeen = moreSeen = -1;
            freeSeen = amountSeen = capacitySeen = -1;
            foreach (var row in rows) row.Number = row.Metres = -1;
            foreach (var chip in chips) chip.Seen = -1;
            senderStat.SetCaption(Localization.Text("receiver.senders"));
            droneStat.SetCaption(Localization.Text("receiver.flying"));
            freeStat.SetCaption(Localization.Text("receiver.free"));
            contentStat.SetCaption(Localization.Text("device.content"));
            missingName.text = Localization.Text("receiver.none");
        }

        /// <summary>The senders whose route ends here, with number, distance and state.</summary>
        private void ReadSenders(BuildingLedger ledger, Building receiver)
        {
            var here = mining.Buildings.PadOf(receiver.Id);
            int used = 0, number = 0;
            for (int i = 0; i < ledger.Count && used < MaxSenders; i++)
            {
                var sender = ledger[i];
                if (sender.Kind != BuildingKind.DroneSender) continue;
                // Counted like in the window of the senders.
                number++;
                if (sender.Config == null || CourierRules.Target(sender.Config) != receiver.Id) continue;
                var there = mining.Buildings.PadOf(sender.Id);
                int metres = here.HasValue && there.HasValue ? Mathf.RoundToInt(CourierRules.FlightLength(there.Value, here.Value)) : 0;
                var row = rows[used++];
                row.Id = sender.Id;
                if (row.Number != number)
                {
                    row.Number = number;
                    row.Name.text = Localization.Format("courier.sender", number);
                }
                if (row.Metres == metres) continue;
                row.Metres = metres;
                row.Distance.text = Localization.Format("unit.m", metres);
            }
            for (int i = used; i < MaxSenders; i++) rows[i].Id = 0;
            Senders = used;
            // Few rows stand in the middle of the picture; the pipes close up towards the vessel.
            for (int i = 0; i < MaxSenders; i++)
            {
                rows[i].From = (Top + i * RowStep + RowHeight * .5f) / FlowHeight;
                rows[i].To = .5f + (rows[i].From - .5f) * Closer;
            }
        }

        /// <summary>Where the first row stands, from the upper edge of the picture.</summary>
        private float Top => (FlowHeight - Mathf.Max(1, Senders) * RowStep) * .5f;

        private void FillRows(BuildingLedger ledger)
        {
            // Without a sender one pipe that carries nothing leads from the gap to the store.
            for (int i = 0; i < MaxSenders; i++)
            {
                var row = rows[i];
                bool there = i < Senders, piped = there || i == 0;
                Show(row.Box, there);
                Show(row.Pipe, piped);
                Show(row.Flow, piped);
                if (!piped) continue;
                Lay(row.Pipe.Shape, row);
                Lay(row.Flow.Shape, row);
                var sender = there ? ledger.Find(row.Id) : null;
                bool still = sender == null || !CourierRules.Enabled(sender.Config) || sender.Paused;
                row.Flow.Rate = row.Flies && !still ? 1.5f : 0;
                Tint(row.Flow.Shape, row.Flies ? CasingKit.Readout : CasingKit.GlassLine);
                if (sender == null) continue;
                var at = new Vector2(Edge, -(Edge + Top + i * RowStep));
                if (row.Box.anchoredPosition != at) row.Box.anchoredPosition = at;
                if (!beacon) Put(row.Picture, GameIcons.Build(sender.Entry.Id));
                Put(row.State, still ? IconKit.Get(Icon.StateCross, CasingKit.Dim) : CourierRules.Problem(ledger, sender) != null
                    ? IconKit.Get(Icon.StateTriangle, CasingKit.LampFault) : IconKit.Get(Icon.StateTick, CasingKit.LampOk));
            }
            Show(missing, Senders == 0);
            if (Senders == 0 && !beacon) Put(missingPicture, GameIcons.Build("dronesender"));
        }

        private static void Lay(CasingShape shape, Row row)
        {
            shape.SetPoint(0, 0, row.From);
            shape.SetPoint(1, BendFrom, row.From);
            shape.SetPoint(2, BendTo, row.To);
            shape.SetPoint(3, 1, row.To);
        }

        /// <summary>Puts the drones of this receiver onto the pipes of their senders; returns how many are under way.</summary>
        private int FillDrones(BuildingLedger ledger, Building receiver)
        {
            var couriers = ledger.Couriers;
            int used = 0, flying = 0;
            foreach (var row in rows) row.Flies = false;
            for (int i = 0; i < couriers.Count; i++)
            {
                var courier = couriers[i];
                if (courier.Receiver != receiver.Id) continue;
                flying++;
                // A drone whose sender has another route by now still lands here, but has no pipe any more.
                var way = RowOf(courier.Sender);
                if (way == null || used >= MaxDrones) continue;
                way.Flies = true;
                drones[used++].Follow(courier, way, beacon ? new FlightSlot(couriers, i) : default);
            }
            for (int i = used; i < MaxDrones; i++) drones[i].Follow(null, null);
            return flying;
        }

        private Row RowOf(int sender)
        {
            for (int i = 0; i < Senders; i++) if (rows[i].Id == sender) return rows[i];
            return null;
        }

        private void FillFigures(BuildingLedger ledger, Building receiver, int flying)
        {
            const long unit = HarvestInventory.CubicMetre;
            if (sendersSeen != Senders)
            {
                sendersSeen = Senders;
                senderStat.Set(Localization.Format("unit.count", Senders));
            }
            if (flyingSeen != flying)
            {
                flyingSeen = flying;
                droneStat.Set(Localization.Format("unit.count", flying));
            }
            // Room that is not promised to a drone under way.
            long free = CourierRules.FreeRoom(receiver, ledger.Couriers) / unit;
            if (freeSeen != free)
            {
                freeSeen = free;
                freeStat.Set(Localization.Format("unit.m3", free));
                freeStat.Value.color = free <= 0 ? CasingKit.LampWarn : CasingKit.Cream;
            }
            var content = receiver.Content;
            long amount = content.Amount / unit, capacity = content.Capacity / unit;
            contentStat.Bar.Set(content.Capacity > 0 ? (float)((double)content.Amount / content.Capacity) : 0);
            Tint(contentStat.Bar.Shape, content.Free <= 0 ? CasingKit.LampWarn : CasingKit.Readout);
            if (amountSeen == amount && capacitySeen == capacity) return;
            amountSeen = amount;
            capacitySeen = capacity;
            contentStat.Set(Localization.Format("device.fill", amount, capacity));
        }

        /// <summary>What the store holds, one picture with its amount per material; the rest as a number.</summary>
        private void FillMaterials(HarvestInventory content)
        {
            const long unit = HarvestInventory.CubicMetre;
            int used = 0, rest = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = content.AmountOf((MaterialId)m);
                if (amount <= 0) continue;
                if (used >= MaxMaterials) { rest++; continue; }
                var chip = chips[used++];
                Show(chip.Picture, true);
                Show(chip.Amount, true);
                Put(chip.Picture, GameIcons.Material((MaterialId)m));
                if (chip.Seen == amount / unit) continue;
                chip.Seen = amount / unit;
                chip.Amount.text = Localization.Format("unit.m3", chip.Seen);
            }
            for (; used < MaxMaterials; used++)
            {
                Show(chips[used].Picture, false);
                Show(chips[used].Amount, false);
            }
            if (moreSeen == rest) return;
            moreSeen = rest;
            more.text = rest > 0 ? Localization.Format("mast.more", rest) : string.Empty;
        }

        // ------------------------------------------------------------------ helpers

        private static void Show(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        private static void Put(Image picture, Sprite sprite)
        {
            if (picture.sprite != sprite) picture.sprite = sprite;
            if (picture.enabled != (bool)sprite) picture.enabled = sprite;
        }

        private static void Tint(Graphic graphic, Color32 colour)
        {
            if (!((Color32)graphic.color).Equals(colour)) graphic.color = colour;
        }

        /// <summary>A courier drone on the pipe of its sender; follows its progress every frame without allocating.</summary>
        private sealed class PipeDrone : MonoBehaviour
        {
            public const float Size = 22, Width = 38, Height = 21;
            private const float Aside = 5, BoxWidth = 14, BoxHeight = 11, BoxTop = 14;
            private Image cargo;
            private FlightSlot slot;
            private float scale = 1;
            private Courier courier;
            private Row row;
            private RectTransform rect;
            private Image image;
            private float at;

            public void Mount(Sprite crate)
            {
                cargo = CasingKit.Picture((RectTransform)transform, "Kiste", crate,
                    (Width - BoxWidth) * .5f, BoxTop, BoxWidth, BoxHeight, Color.white);
            }

            /// <summary>Follows <paramref name="next"/> on the pipe of <paramref name="way"/>; null hides the drone.</summary>
            public void Follow(Courier next, Row way, FlightSlot place = default)
            {
                if (!rect)
                {
                    rect = (RectTransform)transform;
                    image = GetComponent<Image>();
                }
                bool other = next != courier;
                courier = next;
                row = way;
                if (gameObject.activeSelf != (next != null)) gameObject.SetActive(next != null);
                if (next == null) return;
                if (cargo)
                {
                    slot = place;
                    scale = slot.Shared ? .86f : 1;
                    rect.localScale = Vector3.one * scale;
                }
                if (other) at = Along;
                Place();
            }

            /// <summary>Place on the pipe, 0 = sender, 1 = receiver.</summary>
            private float Along => courier.Phase switch
            {
                CourierPhase.Loading => 0,
                CourierPhase.Out => courier.Progress,
                CourierPhase.Unloading => 1,
                _ => 1 - courier.Progress
            };

            private void Update()
            {
                if (courier == null) return;
                at = UiMotion.Approach(at, Mathf.Clamp01(Along), Time.unscaledDeltaTime);
                Place();
            }

            private void Place()
            {
                // The way out runs above the pipe, the way home below it.
                float aside = courier.Phase == CourierPhase.Back ? Aside : -Aside;
                float width = Width * scale;
                float distance = cargo ? slot.Left(at, PipeWidth, width) + width * .5f : at * PipeWidth;
                float bend = Mathf.InverseLerp(BendFrom, BendTo, distance / PipeWidth);
                float height = Mathf.Lerp(row.From, row.To, bend) * row.PathHeight;
                if (cargo)
                {
                    rect.anchoredPosition = new Vector2(PipeX + distance - width * .5f, -(Edge + height + aside - Height * scale * .5f));
                    Show(cargo, courier.Cargo.Amount > 0);
                    return;
                }
                rect.anchoredPosition = new Vector2(PipeX + at * PipeWidth - Size * .5f, -(Edge + height + aside - Size * .5f));
                // Loaded drones are orange like every load on its way, empty ones pale.
                Tint(image, courier.Cargo.Amount > 0 ? UiKit.Orange : CasingKit.Cream);
            }
        }
    }
}
