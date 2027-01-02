using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a collecting funnel (#594 ff.): on its glass the backpack above it with an arrow that runs while something is
    /// thrown in, the funnel with its content as material layers, and the outlet below, which either carries material away
    /// or is closed with a cross as long as the chain has no target. Beside it the amount and what it is made of. Throwing
    /// in is the main action of the window. The painted intake takes that action and the outlet can start a connection.
    /// </summary>
    public sealed class FunnelFace : DevicePart
    {
        public const string PartName = "Trichteransicht", VesselName = "Trichterinhalt", ClosedName = "Auslauf zu";
        private const float Width = 456, Height = 336, Edge = 14, FunnelWidth = 180, FunnelY = 108, FunnelHeight = 150, SideX = 206, Taper = .34f;
        private const float PackSize = 54, FillSeconds = 1.2f;

        // A single target from the backpack through to the outlet of the funnel. Below it a separate connection socket.
        private const float GlassWidth = 490, GlassHeight = 386, StockX = 240, Left = 10, Top = 9, Area = 222, Centre = Area * .5f;
        private const float IntakeY = 108, IntakeWidth = 208, IntakeHeight = 158, IntakeEnd = IntakeY + IntakeHeight, PackY = 4;
        private const float LabelY = 59, ThrowY = 86, DropY = 100, CapX = Centre + 43, CapY = 22;
        private const float PaneY = IntakeY + 31, PaneWidth = 154, PaneHeight = 89, Slope = .293f;
        private const float DrainY = Top + IntakeEnd + 4, DrainHeight = 96, PortSize = 50, PortY = 20, PortCaption = 70;
        private const float CrossSize = 18, RingSize = 41;

        private CasingFlow falling, running;
        private Image inletArrow, outletArrow, connect;
        private TextMeshProUGUI destination, connectLabel;
        private Written nameSeen;

        private Vessel vessel;
        private StockView stock;
        private Image pack, closed;
        private FlowDashes inflow, outflow;
        private DeviceTarget seen;
        private long before;
        private float fillsUntil;

        /// <summary>Number of material layers in the funnel, something is being thrown in, the outlet has no target (tests).</summary>
        public int Layers { get; private set; }
        public bool Fills => falling ? falling.Rate > 0 : inflow.Rate > 0;
        public bool Closed => closed.gameObject.activeSelf;

        protected override string ObjectName => PartName;
        public override Vector2 Size => HasMain ? new Vector2(GlassWidth, GlassHeight) : new Vector2(Width, Height);
        public override bool Glazed => false;
        public override bool Offers(SheetFix fix) => HasMain && fix == SheetFix.LinkOut;

        protected override void Build(float w, float h)
        {
            var intake = DeviceArtLibrary.Get("Trichter/Intake");
            var backpack = DeviceArtLibrary.Get("Trichter/PackShell");
            var socket = DeviceArtLibrary.Get("Sortierer/Outlet");
            var tube = DeviceArtLibrary.Get("Zusammenfuehrer/FeedTube");
            if (intake && backpack && socket && tube)
            {
                BuildGlass(intake, backpack, socket, tube);
                return;
            }

            const float middle = Edge + FunnelWidth * .5f, inLength = 36, inWidth = 30, outLength = 54, outWidth = 38, cross = 34;
            const float outY = FunnelY + FunnelHeight + 5 + outLength * .5f;
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, h).rectTransform;
            pack = CasingKit.Picture(glass, "Rucksack", IconKit.Get(Icon.Backpack), middle - PackSize * .5f, 10, PackSize, PackSize, Color.white);
            // The arrows are laid out lying and turned downwards around their middle.
            inflow = UiFaces.Arrow(glass, "Einwurf", middle - inLength * .5f, 86 - inWidth * .5f, inLength, inWidth, UiKit.Steel, -90, 3);
            vessel = UiFaces.Container(glass, VesselName, Edge, FunnelY, FunnelWidth, FunnelHeight, false, Taper);
            outflow = UiFaces.Arrow(glass, "Auslauf", middle - outLength * .5f, outY - outWidth * .5f, outLength, outWidth, UiKit.Steel, -90, 3);
            closed = CasingKit.Picture(glass, ClosedName, IconKit.Get(Icon.StateCross, CasingKit.LampWarn), middle - cross * .5f, outY - cross * .5f, cross, cross,
                Color.white);
            stock = new StockView(glass, SideX, Edge, w - SideX - Edge, h - Edge * 2, 40);
        }

        private void BuildGlass(Sprite intake, Sprite backpack, Sprite socket, Sprite tube)
        {
            var glass = CasingKit.Pane(root, "Glas", 0, 0, GlassWidth, GlassHeight, false).rectTransform;
            stock = new StockView(glass, StockX, Edge, GlassWidth - StockX - Edge, GlassHeight - Edge * 2, 40);
            var hit = CasingKit.Box(glass, Left, Top, Area, IntakeEnd + 2, Color.clear);
            var area = hit.rectTransform;
            pack = CasingKit.Picture(area, "Rucksack", backpack, Centre - PackSize * .5f, PackY, PackSize, PackSize, Color.white);
            var label = CasingKit.Text(area, "Einfüllen", 4, LabelY, Area - 8, 24, 16, CasingKit.Primary,
                TextRole.Value, true, TextAlignmentOptions.Center);
            var cap = UiGauges.KeyCap(area, "Taste", CapX, CapY);
            FlowFace.Route(area, "Richtung", CasingKit.Track, false, 5, new Vector2(Centre, ThrowY), new Vector2(Centre, DropY));
            falling = FlowFace.Route(area, "Einwurf", CasingKit.Readout, true, 4, new Vector2(Centre, ThrowY), new Vector2(Centre, DropY));
            inletArrow = CasingKit.Picture(area, "Einlass", CasingArt.Glyph(CasingGlyph.ChevronDown),
                Centre - 10, DropY - 10, 20, 20, CasingKit.Dim);
            var mouth = CasingKit.Picture(area, "Trichter", intake, Centre - IntakeWidth * .5f, IntakeY, IntakeWidth, IntakeHeight, Color.white);
            vessel = UiFaces.Container(area, VesselName, Centre - PaneWidth * .5f, PaneY, PaneWidth, PaneHeight, false, Slope);
            vessel.Wall = 0;
            MainOnGlass(hit, mouth, label, cap);

            // The socket always shows the outlet. Only a missing connection makes it a button.
            const float middle = Left + Centre, y = DrainY + PortY;
            FlowFace.Tube(glass, tube, middle, DrainY + 8, 30, true);
            running = FlowFace.Route(glass, "Auslauf", CasingKit.Readout, true, 4,
                new Vector2(middle, DrainY - 3), new Vector2(middle, y + 3));
            var port = CasingKit.Picture(glass, "Buchse", socket, middle - PortSize * .5f, y, PortSize, PortSize, Color.white);
            const float markX = middle - CrossSize * .5f - 1, markY = y + (PortSize - CrossSize) * .5f + 2;
            closed = CasingKit.Picture(glass, ClosedName, CasingArt.Glyph(CasingGlyph.Cross), markX, markY, CrossSize, CrossSize, CasingKit.LampWarn);
            outletArrow = CasingKit.Picture(glass, "Ziel", CasingArt.Glyph(CasingGlyph.ChevronDown), markX, markY, CrossSize, CrossSize, CasingKit.Readout);
            destination = CasingKit.Text(glass, "Zielname", Left, DrainY + PortCaption, Area, DrainHeight - PortCaption, 15, CasingKit.Cream,
                TextRole.Value, true, TextAlignmentOptions.Center);
            connect = CasingKit.Box(glass, Left, DrainY, Area, DrainHeight, Color.clear);
            connect.name = BuildingScreen.FixButton;
            connectLabel = CasingKit.Text(connect.rectTransform, "Verbinden", 0, PortCaption, Area, DrainHeight - PortCaption, 15, CasingKit.Readout,
                TextRole.Value, true, TextAlignmentOptions.Center);
            var frame = CasingKit.Picture(connect.rectTransform, "Fokus", UiKit.Ring, Centre - RingSize * .5f - 1,
                PortY + (PortSize - RingSize) * .5f + 2, RingSize, RingSize, CasingKit.Readout);
            CasingControls.DiagramKey(port, () => window.ActivateFix(), frame, hit: connect);
        }

        protected override void Fill()
        {
            var content = Content;
            if (content == null) return;
            var chain = target.Line.Chain;
            if (!seen.Same(target))
            {
                seen = target;
                fillsUntil = 0;
            }
            // Seen at the content alone, so it also runs for a guest and for what another player throws in.
            else if (content.Amount > before) fillsUntil = Time.unscaledTime + FillSeconds;
            before = content.Amount;

            Layers = UiFaces.Layers(vessel, content);
            // No size and no "full": a funnel takes whatever is thrown in (#559).
            stock.Fill(content, boundless: true);
            StoragePart.Dim(pack, mining.Inventory.Amount <= 0);
            bool leads = target.Line.HasTarget, moving = leads && chain.LumpCount > 0, filling = Time.unscaledTime < fillsUntil;
            StoragePart.Show(closed.rectTransform, !leads);
            if (!HasMain)
            {
                Run(inflow, filling, UiKit.Orange);
                Run(outflow, moving, CasingKit.Readout);
                return;
            }
            FlowFace.Run(null, falling, true, filling);
            // Packets can remain in the chain when the receiving vessel is full.
            bool blocked = window.State.Tone == SheetTone.Stopped || window.State.Tone == SheetTone.Warning;
            moving &= !blocked;
            FlowFace.Run(null, running, leads, moving);
            inletArrow.color = filling ? CasingKit.Readout : CasingKit.Dim;
            StoragePart.Show(outletArrow.rectTransform, leads);
            outletArrow.sprite = CasingArt.Glyph(blocked ? CasingGlyph.Cross : CasingGlyph.ChevronDown);
            outletArrow.color = blocked ? CasingKit.LampWarn : moving ? CasingKit.Readout : CasingKit.Dim;
            bool missing = window.State.Fix == SheetFix.LinkOut;
            StoragePart.Show(connect.rectTransform, missing);
            StoragePart.Show(destination.rectTransform, !missing);
            var line = target.Line;
            int destinationId = line.Into != null ? -line.Into.Id : line.EndpointId;
            if (nameSeen.Changed(missing ? -1 : line.Port, destinationId))
            {
                if (missing) connectLabel.text = Localization.Text("fix.LinkOut");
                else destination.text = LinkHud.TargetName(mining, line);
            }
        }

        private static void Run(FlowDashes arrow, bool runs, Color32 colour)
        {
            arrow.Rate = runs ? 1.6f : 0;
            Color32 tone = runs ? colour : UiKit.Steel;
            if (!tone.Equals((Color32)arrow.Shape.color)) arrow.Shape.color = tone;
        }
    }
}
