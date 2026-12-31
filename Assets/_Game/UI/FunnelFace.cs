using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a collecting funnel (#594 ff.): on its glass the backpack above it with an arrow that runs while something is
    /// thrown in, the funnel with its content as material layers, and the outlet below, which either carries material away
    /// or is closed with a cross as long as the chain has no target. Beside it the amount and what it is made of. Throwing
    /// in is the main action of the window; the face has no control of its own.
    /// </summary>
    public sealed class FunnelFace : DevicePart
    {
        public const string PartName = "Trichteransicht", VesselName = "Trichterinhalt", ClosedName = "Auslauf zu";
        private const float Width = 456, Height = 336, Edge = 14, FunnelWidth = 180, FunnelY = 108, FunnelHeight = 150, SideX = 206, Taper = .34f;
        private const float PackSize = 54, FillSeconds = 1.2f;

        private Vessel vessel;
        private StockView stock;
        private Image pack, closed;
        private FlowDashes inflow, outflow;
        private DeviceTarget seen;
        private long before;
        private float fillsUntil;

        /// <summary>Number of material layers in the funnel, something is being thrown in, the outlet has no target (tests).</summary>
        public int Layers { get; private set; }
        public bool Fills => inflow.Rate > 0;
        public bool Closed => closed.gameObject.activeSelf;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;

        protected override void Build(float w, float h)
        {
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
            Run(inflow, Time.unscaledTime < fillsUntil, UiKit.Orange);

            bool leads = target.Line.HasTarget;
            Run(outflow, leads && chain.LumpCount > 0, CasingKit.Readout);
            StoragePart.Show(closed.rectTransform, !leads);
        }

        private static void Run(FlowDashes arrow, bool runs, Color32 colour)
        {
            arrow.Rate = runs ? 1.6f : 0;
            Color32 tone = runs ? colour : UiKit.Steel;
            if (!tone.Equals((Color32)arrow.Shape.color)) arrow.Shape.color = tone;
        }
    }
}
