using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a drone receiver: its landing pad from above with the drones that fly to it, stand on it or leave it (each
    /// comes from the bearing of its sender, whose number stands on the rim), the store as a vessel with material layers,
    /// and one row per sender with its distance; a click opens the sender. Without a sender the place of the rows shows
    /// what is missing.
    /// </summary>
    public sealed class ReceiverFace : DevicePart
    {
        public const string PartName = "Landeplatz", VesselName = "Empfangslager", SenderPrefix = "Anflug:";
        private const int MaxSenders = CourierRules.SenderLimit, MaxDrones = MaxSenders * 3;
        private const float PadSize = 196, SideX = 210, RowsY = 204, RowStep = 33, RowHeight = 30;
        private const float RimSize = 176, SpotSize = 72, MarkSize = 18, MarkRadius = 86;

        private sealed class Row
        {
            public int Id;
            public Button Button;
            public TextMeshProUGUI Name, Metres, Mark;
            public Glide Distance;
            public Image State, Plate;
            public Written Seen, MetresSeen;
        }

        private readonly Row[] rows = new Row[MaxSenders];
        private readonly int[] metres = new int[MaxSenders], numbers = new int[MaxSenders];
        private readonly PadDrone[] drones = new PadDrone[MaxDrones];
        private Vessel vessel;
        private StockView stock;
        private Glide spot;
        private GameObject missing;
        private Image missingPicture;

        /// <summary>Senders whose route ends here (tests).</summary>
        public int Senders { get; private set; }

        protected override string ObjectName => PartName;
        public override GameObject First => rows[0].Button.gameObject.activeSelf ? rows[0].Button.gameObject : null;

        protected override void Build(float w, float h)
        {
            BuildPad();
            vessel = UiFaces.Container(root, VesselName, SideX, 0, w - SideX, 170);
            stock = new StockView(root, SideX, 178, w - SideX, h - 178, 36);

            for (int i = 0; i < MaxSenders; i++)
            {
                int index = i;
                var row = rows[i];
                (row.Button, row.Name) = Pill(root, SenderPrefix + i, 0, RowsY + i * RowStep, PadSize, RowHeight, 12, () => Open(index));
                StoragePart.Tight(row.Name, 14, 62, RowHeight);
                row.Name.alignment = TextAlignmentOptions.MidlineLeft;
                var tile = (RectTransform)row.Button.transform;
                row.State = UiKit.Box(tile, 5, 8, 3, RowHeight - 16, UiKit.Mint);
                row.State.name = "Zustand";
                row.Distance = StoragePart.Bar(tile, "Entfernungsbalken", 80, (RowHeight - 6) * .5f - 1, 56, 6, UiKit.Cyan);
                row.Metres = Text(tile, "Entfernung", 140, 0, PadSize - 148, RowHeight - 2, 12, UiKit.Paper, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
                row.Button.gameObject.SetActive(false);
            }

            // No sender yet: the building that is missing, with an arrow to the pad.
            const float picture = 84, arrow = 48, thick = 34;
            var group = UiKit.Box(root, 0, RowsY, PadSize, h - RowsY, Color.clear).rectTransform;
            group.name = "Sender fehlt";
            missing = group.gameObject;
            UiFaces.Arrow(group, "Richtung", (PadSize - arrow) * .5f, 32 - thick * .5f, arrow, thick, UiKit.Steel, 90, 3);
            missingPicture = UiKit.Picture(group, "Sender", null, (PadSize - picture) * .5f, 66, picture, picture);
            missingPicture.color = new Color(1, 1, 1, .5f);
            missing.SetActive(false);
        }

        /// <summary>The pad from above: rim, landing spot with its H, the numbers of the senders on the rim, the drones over it.</summary>
        private void BuildPad()
        {
            var pad = ScreenKit.Panel(root, "Platz", 0, 0, PadSize, PadSize, 22).rectTransform;
            const float middle = PadSize * .5f;
            UiGauges.Ring(pad, "Rand", middle - RimSize * .5f, middle - RimSize * .5f, RimSize, UiKit.Steel, 2).Snap(1);
            spot = UiGauges.Ring(pad, "Landefeld", middle - SpotSize * .5f, middle - SpotSize * .5f, SpotSize, UiKit.Steel, 5);
            spot.Snap(1);
            UiKit.Box(pad, middle - 13, middle - 14, 5, 28, UiKit.Steel).name = "Marke";
            UiKit.Box(pad, middle + 8, middle - 14, 5, 28, UiKit.Steel).name = "Marke";
            UiKit.Box(pad, middle - 8, middle - 2.5f, 16, 5, UiKit.Steel).name = "Marke";
            for (int i = 0; i < MaxSenders; i++)
            {
                var row = rows[i] = new Row();
                row.Plate = UiKit.Box(pad, 0, 0, MarkSize, MarkSize, UiKit.DeepTile);
                row.Plate.name = "Senderrichtung";
                UiKit.Round(row.Plate, MarkSize * .5f);
                row.Mark = Text(row.Plate.rectTransform, "Nummer", 0, 0, MarkSize, MarkSize, 11, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
                row.Plate.gameObject.SetActive(false);
            }
            for (int i = 0; i < MaxDrones; i++)
            {
                var drone = UiKit.Picture(pad, "Drohne", IconKit.Get(Icon.Rotor, UiKit.Paper), 0, 0, PadDrone.Size, PadDrone.Size);
                drones[i] = drone.gameObject.AddComponent<PadDrone>();
                drone.gameObject.SetActive(false);
            }
        }

        private void Open(int index)
        {
            if (rows[index].Id > 0) mining.OpenDevice(DeviceTarget.Building(rows[index].Id));
        }

        protected override void Fill()
        {
            var ledger = mining.Buildings.Ledger;
            var receiver = ledger.Find(target.Id);
            if (receiver == null || receiver.Content == null) return;
            UiFaces.Layers(vessel, receiver.Content);
            stock.Fill(receiver.Content);
            stock.Amount.Colour = receiver.Content.Free <= 0 ? UiKit.Selection : UiKit.Paper;

            var here = mining.Buildings.PadOf(receiver.Id);
            Senders = FillSenders(ledger, receiver, here);
            if (missing.activeSelf != (Senders == 0)) missing.SetActive(Senders == 0);
            if (Senders == 0) missingPicture.sprite = GameIcons.Build("dronesender");
            FillDrones(ledger, receiver, here);
        }

        /// <summary>Rows and rim numbers of the senders whose route ends here; returns how many there are.</summary>
        private int FillSenders(BuildingLedger ledger, Building receiver, Vector3? here)
        {
            int used = 0, number = 0, farthest = 1;
            for (int i = 0; i < ledger.Count && used < MaxSenders; i++)
            {
                var sender = ledger[i];
                if (sender.Kind != BuildingKind.DroneSender) continue;
                // Counted like in the window of the senders.
                number++;
                if (sender.Config == null || CourierRules.Target(sender.Config) != receiver.Id) continue;
                var there = mining.Buildings.PadOf(sender.Id);
                rows[used].Id = sender.Id;
                numbers[used] = number;
                metres[used] = here.HasValue && there.HasValue ? Mathf.RoundToInt(CourierRules.FlightLength(there.Value, here.Value)) : 0;
                farthest = Mathf.Max(farthest, metres[used]);
                used++;
            }
            for (int i = 0; i < MaxSenders; i++)
            {
                var row = rows[i];
                bool shown = i < used;
                StoragePart.Show((RectTransform)row.Button.transform, shown);
                StoragePart.Show(row.Plate.rectTransform, shown);
                if (!shown)
                {
                    row.Id = 0;
                    continue;
                }
                var sender = ledger.Find(row.Id);
                if (row.Seen.Changed(numbers[i]))
                {
                    row.Name.text = Localization.Format("courier.sender", numbers[i]);
                    row.Mark.text = Localization.Format("unit.count", numbers[i]);
                }
                if (row.MetresSeen.Changed(metres[i])) row.Metres.text = Localization.Format("unit.m", metres[i]);
                row.Distance.Set(metres[i] / (float)farthest);
                Color32 tone = !CourierRules.Enabled(sender.Config) || sender.Paused ? UiKit.Steel
                    : CourierRules.Problem(ledger, sender) != null ? UiKit.Pink : UiKit.Mint;
                if (!tone.Equals((Color32)row.State.color)) row.State.color = tone;
                Vector2 at = Bearing(here, mining.Buildings.PadOf(row.Id)) * MarkRadius;
                const float corner = (PadSize - MarkSize) * .5f;
                row.Plate.rectTransform.anchoredPosition = new Vector2(corner + at.x, -corner + at.y);
            }
            return used;
        }

        private void FillDrones(BuildingLedger ledger, Building receiver, Vector3? here)
        {
            var couriers = ledger.Couriers;
            int used = 0;
            bool landed = false;
            for (int i = 0; i < couriers.Count && used < MaxDrones; i++)
            {
                var courier = couriers[i];
                if (courier.Receiver != receiver.Id) continue;
                landed |= courier.Phase == CourierPhase.Unloading;
                drones[used++].Show(courier, Bearing(here, mining.Buildings.PadOf(courier.Sender)));
            }
            for (int i = used; i < MaxDrones; i++) drones[i].Show(null, default);
            Color32 tone = landed ? UiKit.Mint : used > 0 ? UiKit.Cyan : UiKit.Steel;
            if (!tone.Equals((Color32)spot.Shape.color)) spot.Shape.color = tone;
        }

        /// <summary>Direction on the pad's ground in which another pad lies (length 1); up on the picture is towards the planet's pole.</summary>
        private static Vector2 Bearing(Vector3? here, Vector3? there)
        {
            if (!here.HasValue || !there.HasValue) return Vector2.up;
            Vector3 up = here.Value.normalized, offset = there.Value - here.Value;
            Vector3 east = Vector3.Cross(Mathf.Abs(up.y) < .95f ? Vector3.up : Vector3.right, up).normalized, north = Vector3.Cross(up, east);
            var flat = new Vector2(Vector3.Dot(offset, east), Vector3.Dot(offset, north));
            return flat.sqrMagnitude > .0001f ? flat.normalized : Vector2.up;
        }

        /// <summary>A courier drone over the pad; follows its progress every frame without allocating.</summary>
        private sealed class PadDrone : MonoBehaviour
        {
            public const float Size = 24;
            private const float Near = 14, Far = 72;
            private Courier courier;
            private Vector2 direction;
            private RectTransform rect;
            private Image image;
            private float at;

            /// <summary>Follows <paramref name="shown"/>, which comes from <paramref name="from"/>; null hides the drone.</summary>
            public void Show(Courier shown, Vector2 from)
            {
                if (!rect)
                {
                    rect = (RectTransform)transform;
                    image = GetComponent<Image>();
                }
                bool other = shown != courier;
                courier = shown;
                direction = from;
                if (gameObject.activeSelf != (shown != null)) gameObject.SetActive(shown != null);
                if (shown == null) return;
                if (other) at = Away;
                Place();
            }

            /// <summary>How far away it is, 0 = on the pad, 1 = at its sender.</summary>
            private float Away => courier.Phase switch
            {
                CourierPhase.Loading => 1,
                CourierPhase.Out => 1 - courier.Progress,
                CourierPhase.Unloading => 0,
                _ => courier.Progress
            };

            private void Update()
            {
                if (courier == null) return;
                at = UiMotion.Approach(at, Mathf.Clamp01(Away), Time.unscaledDeltaTime);
                Place();
            }

            private void Place()
            {
                Vector2 place = direction * Mathf.Lerp(Near, Far, at);
                const float corner = (PadSize - Size) * .5f;
                rect.anchoredPosition = new Vector2(corner + place.x, -corner + place.y);
                // Loaded drones are orange like every load on its way, empty ones pale.
                Color32 tone = courier.Cargo.Amount > 0 ? UiKit.Orange : UiKit.Paper;
                if (!tone.Equals((Color32)image.color)) image.color = tone;
            }
        }
    }
}
