using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Ways out of the device window: to the device on the world map, and into the mast tool with the device already
    /// chosen as one end of the new line.
    /// </summary>
    public sealed partial class EarthMining
    {
        /// <summary>Device the world map turns to; <see cref="DeviceKind.None"/> before the first request.</summary>
        public DeviceTarget MapFocus { get; private set; }
        /// <summary>Counts the requests, so the map notices a second one for the same device.</summary>
        public int MapFocusRevision { get; private set; }

        /// <summary>Opens the world map and asks it to turn to the device.</summary>
        public void ShowOnMap(in DeviceTarget target)
        {
            MapFocus = target;
            MapFocusRevision++;
            SetMenu(FieldMenu.Logistics);
        }

        /// <summary>
        /// Closes the window and takes the mast tool with the device as source, or as the target the next chain runs to
        /// (<paramref name="asTarget"/>). A chain goes on at its end; one that lacks a source is shown in the link mode,
        /// where a click on the source feeds it.
        /// </summary>
        public void StartBeamAt(in DeviceTarget target, bool asTarget)
        {
            var device = target;
            CloseMenu();
            if (!DeviceExists(device) || Location != Station.CrewLocation.Planet || Riding != null) return;
            if (device.Kind == DeviceKind.Node && asTarget)
            {
                if (StartLinking()) ChooseLinkLine(device.Line, 0, true);
                return;
            }
            StopDemolish();
            StopLinking();
            if (!Planner.SelectBeam(BeamPart.Mast)) return;
            if (device.Kind == DeviceKind.Node) Planner.ContinueChain(device.Line);
            else if (asTarget) Planner.ChooseTarget(0, device.Id);
            else if (SourceOf(device, out var source)) Planner.ChooseSource(source);
        }

        /// <summary>First outlet of a building, or the box of a robot.</summary>
        private bool SourceOf(in DeviceTarget target, out BeamLinkRef source)
        {
            source = default;
            if (target.Kind == DeviceKind.Robot)
            {
                int index = RobotIndex(target);
                if (index < 0 || !(FleetOf(target.Fleet) is MiningRobotFleet fleet)) return false;
                source = fleet.BoxLink(index);
                return true;
            }
            var sources = Beams.Sources;
            for (int i = 0; i < sources.Count; i++)
            {
                if (sources[i].Device != BeamDevice.Building || sources[i].SourceId != target.Id) continue;
                var link = BeamNetwork.LinkOf(sources[i]);
                if (!source.Valid || link.outlet < source.outlet) source = link;
            }
            return source.Valid;
        }
    }
}
