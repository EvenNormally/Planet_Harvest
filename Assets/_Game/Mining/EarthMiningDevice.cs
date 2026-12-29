using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    public enum DeviceKind { None, Building, Node, Robot }

    /// <summary>
    /// What the building window shows: a grid building, a hopper or mast of a chain, or a robot (with its box). Buildings
    /// and robots are named by their stable id, so a removal elsewhere never turns the window to another object.
    /// </summary>
    public readonly struct DeviceTarget
    {
        public readonly DeviceKind Kind;
        /// <summary>Building id or the robot's stable id within its type.</summary>
        public readonly int Id;
        public readonly BeamLine Line;
        public readonly int Node;
        public readonly RobotFleet Fleet;

        private DeviceTarget(DeviceKind kind, int id, BeamLine line, int node, RobotFleet fleet)
        {
            Kind = kind;
            Id = id;
            Line = line;
            Node = node;
            Fleet = fleet;
        }

        public static DeviceTarget Building(int id) => new DeviceTarget(DeviceKind.Building, id, null, 0, default);
        public static DeviceTarget Of(BeamLine line, int node) => new DeviceTarget(DeviceKind.Node, 0, line, node, default);
        public static DeviceTarget Robot(RobotFleet fleet, int id) => new DeviceTarget(DeviceKind.Robot, id, null, 0, fleet);

        public bool Same(in DeviceTarget other) => Kind == other.Kind && Id == other.Id && ReferenceEquals(Line, other.Line) &&
            Node == other.Node && Fleet == other.Fleet;
    }

    /// <summary>
    /// The one window of every building and device (ENTSCHEIDUNGEN.md #246): E opens it, it reads its status from
    /// <see cref="BuildingSheet"/>, and every button goes through the commands the build mode uses (a guest asks the host).
    /// </summary>
    public sealed partial class EarthMining
    {
        /// <summary>What the building window shows (kept after it closed; <see cref="DeviceKind.None"/> before the first).</summary>
        public DeviceTarget Device { get; private set; }

        /// <summary>The interact control was pressed while a menu is open (the window's main action).</summary>
        public bool MenuInteract => player && player.MenuInteractPressed;

        /// <summary>Opens the window (from the field, from another window or from the shipping terminal). False when the target is gone.</summary>
        public bool OpenDevice(in DeviceTarget target)
        {
            if (Menu != FieldMenu.Closed && Menu != FieldMenu.Building && Menu != FieldMenu.Shipping && Menu != FieldMenu.Logistics) return false;
            if (!DeviceExists(target)) return false;
            Device = target;
            deviceOpened = true;
            if (Menu != FieldMenu.Building) SetMenu(FieldMenu.Building);
            return true;
        }

        private bool deviceOpened;
        /// <summary>One building stands and no window was opened yet: the moment for the one-time tip.</summary>
        public bool FirstBuildingWaits => !deviceOpened && Buildings && Buildings.Ledger.Count == 1 &&
                                          !global::PlanetHarvest.Fun.Furnishings.Is(Buildings.Ledger[0].Kind);

        public bool DeviceExists(in DeviceTarget target)
        {
            switch (target.Kind)
            {
                case DeviceKind.Building: return Buildings && Buildings.Ledger.Find(target.Id) != null;
                case DeviceKind.Node: return Beams && LineIndex(target.Line) >= 0 && target.Node >= 0 && target.Node < target.Line.NodeCount;
                case DeviceKind.Robot: return RobotIndex(target) >= 0;
                default: return false;
            }
        }

        /// <summary>Index of the window's robot in its fleet now, -1 when it is gone.</summary>
        public int RobotIndex(in DeviceTarget target)
        {
            if (target.Kind != DeviceKind.Robot || !(FleetOf(target.Fleet) is MiningRobotFleet f) || !f) return -1;
            for (int i = 0; i < f.Count; i++) if (f.Robot(i).Id == target.Id) return i;
            return -1;
        }

        /// <summary>World position of the device, for the reach of actions that need the player there.</summary>
        public Vector3 DevicePosition(in DeviceTarget target)
        {
            switch (target.Kind)
            {
                case DeviceKind.Building:
                    var root = Buildings ? Buildings.RootOf(target.Id) : null;
                    return root ? root.position : CrewPosition;
                case DeviceKind.Node: return Beams.Orb(target.Line, target.Node);
                case DeviceKind.Robot:
                    int index = RobotIndex(target);
                    return index >= 0 ? FleetOf(target.Fleet).Body(index).position : CrewPosition;
                default: return CrewPosition;
            }
        }

        /// <summary>
        /// The player stands at the device: moving, dismantling and handing over material need that (the window can also be
        /// opened from afar, for drone routes at the shipping terminal).
        /// </summary>
        public bool AtDevice(in DeviceTarget target)
        {
            if (Location != Station.CrewLocation.Planet) return false;
            if (target.Kind == DeviceKind.Building) return Buildings && Buildings.InReach(target.Id, CrewPosition, BuildReach);
            if (target.Kind == DeviceKind.Robot)
            {
                // The same 16 m the host grants a guest; a box lies at the zone's edge, away from the body.
                int index = RobotIndex(target);
                return index >= 0 && (Vector3.Distance(CrewPosition, DevicePosition(target)) <= 16 ||
                    Vector3.Distance(CrewPosition, FleetOf(target.Fleet).BoxWorld(index)) <= 16);
            }
            return Vector3.Distance(CrewPosition, DevicePosition(target)) <= BuildReach + 2;
        }

        // ------------------------------------------------------------------ status

        public SheetStatus DeviceStatus(in DeviceTarget target)
        {
            if (!DeviceExists(target)) return new SheetStatus(SheetTone.Stopped, "place.gridChanged");
            switch (target.Kind)
            {
                case DeviceKind.Building: return BuildingSheet.Status(FactsOf(target.Id));
                case DeviceKind.Node: return BuildingSheet.Status(FactsOf(target.Line));
                default: return BuildingSheet.Status(FactsOf(FleetOf(target.Fleet), RobotIndex(target)));
            }
        }

        private BuildingFacts FactsOf(int id)
        {
            const long unit = HarvestInventory.CubicMetre;
            var building = Buildings.Ledger.Find(id);
            var hint = Buildings.Hint(id);
            var facts = new BuildingFacts
            {
                Kind = building.Kind, Moving = building.Moving, SupportLost = building.Support == Planets.Placement.SupportState.Lost,
                SupportShare = building.SupportShare, SwitchedOff = ShownSwitchedOff(building), Stored = hint.Stored / unit,
                Capacity = hint.Capacity / unit, Pump = hint.Pump, Rate = hint.PumpRate, BodyRemaining = hint.BodyRemaining / unit,
                StuckOutlet = -1, In = Beams ? Beams.LinesAtEndpoint(id) : 0
            };
            if (Beams)
            {
                var lines = Beams.Lines;
                for (int l = 0; l < lines.Count; l++)
                {
                    var feeders = lines[l].FeederList;
                    for (int s = 0; s < feeders.Count; s++)
                    {
                        if (!feeders[s].IsBuilding || feeders[s].id != id) continue;
                        facts.Out++;
                        facts.OutWorks |= BeamLinks.Healthy(Beams.FeedState(lines[l], feeders[s]));
                    }
                }
            }
            var ledger = Buildings.Ledger;
            switch (building.Kind)
            {
                case BuildingKind.Silo:
                    var only = StorageRules.Only(building.Config);
                    facts.NoMaterial = only == MaterialId.None;
                    facts.ForeignRest = !facts.NoMaterial && building.Content.Amount > building.Content.AmountOf(only);
                    break;
                case BuildingKind.Sorter:
                    facts.StuckOutlet = Buildings.StuckOutlet(id, out var stuck);
                    facts.StuckMaterial = stuck.Name();
                    facts.Splits = SorterRules.Splits(building.Config);
                    break;
                case BuildingKind.DroneSender:
                    facts.Problem = CourierRules.Problem(ledger, building);
                    facts.Count = CourierRules.Away(ledger.Couriers, id);
                    break;
                case BuildingKind.DroneReceiver:
                    for (int i = 0; i < ledger.Count; i++)
                        if (ledger[i].Kind == BuildingKind.DroneSender && CourierRules.Target(ledger[i].Config) == id) facts.In++;
                    break;
                case BuildingKind.Workshop:
                    for (int i = 0; i < global::PlanetHarvest.Vehicles.VehicleBay.Count; i++)
                        if (Vehicles.OrderOpen((global::PlanetHarvest.Vehicles.VehicleKind)i)) facts.Count++;
                    break;
                case BuildingKind.Depot:
                    for (var fleet = RobotFleet.Precision; fleet <= RobotFleet.Giant; fleet++)
                    {
                        if (!(FleetOf(fleet) is MiningRobotFleet f) || !f) continue;
                        facts.Count += f.Count;
                        for (int i = 0; i < f.Count; i++) if (f.Robot(i).State == RobotState.Working) facts.Working++;
                    }
                    break;
                case BuildingKind.PumpHub:
                    for (int i = 0; i < ledger.Count; i++) if (PumpRules.IsPump(ledger[i].Kind)) facts.Count++;
                    facts.Working = Mathf.RoundToInt((PumpHubRules.Factor(Buildings.HubLevel) - 1) * 100);
                    break;
                case BuildingKind.Hangar:
                    facts.Line = Drones != null ? Drones.HangarStatus(id) : null;
                    break;
                case BuildingKind.CollectorStation:
                {
                    var collectors = ledger.Collectors;
                    facts.Count = CollectorRules.Away(collectors, id);
                    facts.Problem = CollectorRules.Problem(building, collectors);
                    var pad = Buildings.PadOf(id);
                    var crates = Buildings.Crates;
                    int radius = CollectorRules.Radius(building.Config, building.Level);
                    for (int i = 0; pad.HasValue && i < crates.Count; i++)
                        if (CollectorRules.Selected(building.Config, crates[i].Key) && CollectorRules.InReach(pad.Value, crates[i], radius)) facts.Working++;
                    break;
                }
                case BuildingKind.CargoDock:
                    facts.Count = DockRules.Mode(building.Config) == DockMode.Load ? 1 : 0;
                    if (Buildings.TryDocked(building, out var docked))
                    {
                        var hold = Vehicles.Cargo(docked);
                        var program = Elevator.Freight.Program;
                        facts.Line = global::PlanetHarvest.Vehicles.VehicleBay.Spec(docked).Name;
                        facts.ForeignRest = DockRules.Done(building, hold, program);
                        facts.NoMaterial = !facts.ForeignRest && DockRules.Blocked(building, hold, program);
                        facts.Rate = DockRules.Rate(building.Level) * 60;
                    }
                    break;
            }
            return facts;
        }

        private ChainFacts FactsOf(BeamLine line)
        {
            const long unit = HarvestInventory.CubicMetre;
            var status = Beams.Status(line);
            var facts = new ChainFacts
            {
                Masts = line.Masts, Sources = line.FeederList.Count, HasTarget = line.HasTarget, Connected = status.Connected,
                TargetFull = status.Bottleneck == BeamBottleneck.Target, Replica = Beams.Replica || Crew.IsGuest,
                Broken = status.Bottleneck == BeamBottleneck.Interrupted, BreakDistance = status.BreakDistance, BreakRange = status.BreakRange,
                Rate = status.CubicMetresPerMinute, Hopper = line.Chain.Hopper.Amount / unit, HopperCapacity = line.Chain.Hopper.Capacity / unit
            };
            for (int i = 0; i < line.FeederList.Count; i++)
                if (BeamLinks.Healthy(Beams.FeedState(line, line.FeederList[i]))) facts.HealthySources++;
            return facts;
        }

        private RobotFacts FactsOf(MiningRobotFleet fleet, int index)
        {
            const long unit = HarvestInventory.CubicMetre;
            var robot = fleet.Robot(index);
            return new RobotFacts
            {
                Stopped = robot.State == RobotState.Stopped, Working = robot.State == RobotState.Working, Full = robot.State == RobotState.Full,
                Finished = robot.State == RobotState.Finished, NoTaker = robot.NoTaker, Progress = robot.Progress,
                Stored = robot.Hopper.Amount / unit, Capacity = robot.Hopper.Capacity / unit,
                Out = Beams ? Beams.LinkCount(fleet.BoxLink(index)) : 0, Phase = MachineStatusText.Robot(robot)
            };
        }

        /// <summary>A drone sender is switched by its route setting, every other building by its own flag.</summary>
        public static bool IsSwitchedOff(Building building) => building != null &&
            (building.SwitchedOff || (building.Kind == BuildingKind.DroneSender && !CourierRules.Enabled(building.Config)));

        /// <summary>
        /// The same as the local player sees it in the device window: a guest's click on the switch of a drone sender shows
        /// at once (<see cref="ShownConfig"/>), so label, status and the next click agree. The game itself asks
        /// <see cref="IsSwitchedOff"/>.
        /// </summary>
        public bool ShownSwitchedOff(Building building) => building != null &&
            (building.SwitchedOff || (building.Kind == BuildingKind.DroneSender && !CourierRules.Enabled(ShownConfig(building.Id))));

        // ------------------------------------------------------------------ commands

        /// <summary>Switches a building or robot of the window on or off.</summary>
        public bool SwitchDevice(in DeviceTarget target)
        {
            if (target.Kind == DeviceKind.Robot)
            {
                int index = RobotIndex(target);
                return index >= 0 && SwitchRobot(target.Fleet, index);
            }
            bool on = target.Kind == DeviceKind.Building && Buildings && ShownSwitchedOff(Buildings.Ledger.Find(target.Id));
            return HeardAnswer(SwitchBuilding(target), on ? SoundId.DeviceSwitchOn : SoundId.DeviceSwitchOff);
        }

        private bool SwitchBuilding(in DeviceTarget target)
        {
            if (target.Kind != DeviceKind.Building || !Buildings) return false;
            var building = Buildings.Ledger.Find(target.Id);
            if (building == null || !BuildingSheet.Switchable(building.Kind)) return false;
            if (building.Kind == BuildingKind.DroneSender && !building.SwitchedOff)
            {
                // From the rules as shown: a guest's route click a moment ago is not undone by the switch.
                var shown = CourierRules.OrDefault(ShownConfig(target.Id));
                return ConfigureCourier(target.Id, CourierRules.With(shown, CourierRules.EnabledField, CourierRules.Enabled(shown) ? 0 : 1));
            }
            return Buildings.TrySwitch(target.Id, !building.SwitchedOff);
        }

        /// <summary>Takes the content of a store, tank, pump or robot box into the backpack.</summary>
        public bool TakeFromDevice(in DeviceTarget target)
        {
            if (target.Kind == DeviceKind.Building) return HeardAnswer(Buildings && Buildings.TryTake(target.Id), SoundId.StoreOut);
            int index = RobotIndex(target);
            return HeardAnswer(index >= 0 && TakeFromBox(target.Fleet, index), SoundId.StoreOut);
        }

        /// <summary>Fills the backpack into the hopper of a chain (a guest asks the host).</summary>
        public bool FillHopper(BeamLine line)
        {
            if (line == null) return false;
            if (!line.HasTarget)
            {
                SoundBoard.Play(SoundId.UiDenied);
                Notify(Localization.Text("hint.hopperNoPort"));
                return false;
            }
            if (Crew.IsGuest)
            {
                Crew.Request("hopper", 0);
                return HeardAnswer(true, SoundId.HopperFill);
            }
            long moved = Beams.LoadHopper(Inventory, line);
            HeardAnswer(moved > 0, SoundId.HopperFill);
            // Whatever the target takes is in the funnel now; anything left is material this chain does not carry.
            Notify(moved > 0 ? Localization.Format(Inventory.Amount > 0 ? "sheet.filledRest" : "sheet.filled",
                    (moved / (double)HarvestInventory.CubicMetre).ToString("0.#"))
                : Localization.Text("sheet.nothingFits"));
            return moved > 0;
        }

        /// <summary>Starts or stops a robot (host and solo).</summary>
        public bool SwitchRobot(RobotFleet fleet, int index, int owner)
        {
            if (!TryFleet(fleet, index, out var f)) { NoticeTo(owner, "place.blocked"); return false; }
            SayTo(owner, f.Switch(index));
            return true;
        }

        /// <summary>Local player: starts or stops a robot (a guest asks the host).</summary>
        public bool SwitchRobot(RobotFleet fleet, int index)
        {
            if (TryFleet(fleet, index, out var f))
            {
                // A finished robot has nothing left to switch.
                var state = f.Robot(index).State;
                HeardAnswer(state != RobotState.Finished, state == RobotState.Stopped ? SoundId.DeviceSwitchOn : SoundId.DeviceSwitchOff);
            }
            if (Crew.IsGuest) { Crew.RequestRobot("robot_switch", fleet, index); return true; }
            return SwitchRobot(fleet, index, RiderId);
        }

        /// <summary>Closes the window and picks the device up for moving (free of charge).</summary>
        public bool MoveDevice(in DeviceTarget target)
        {
            if (!DeviceExists(target)) return false;
            CloseMenu();
            switch (target.Kind)
            {
                case DeviceKind.Building: return Planner.BeginMoveBuilding(target.Id);
                case DeviceKind.Node: return Planner.BeginMoveNode(target.Line, target.Node);
                default: return Planner.BeginMoveRobot(target.Fleet, RobotIndex(target));
            }
        }

        /// <summary>What dismantling the device gives back, where its content goes, or why it is locked.</summary>
        public DemolishTarget DescribeDemolish(in DeviceTarget target)
        {
            if (!DeviceExists(target)) return default;
            switch (target.Kind)
            {
                case DeviceKind.Building: return Describe(DemolishKind.Building, target.Id, null, -1, default, -1, 0, null);
                case DeviceKind.Node: return Describe(DemolishKind.BeamNode, 0, target.Line, target.Node, default, -1, 0, null);
                default: return Describe(DemolishKind.Robot, 0, null, -1, target.Fleet, RobotIndex(target), 0, null);
            }
        }

        /// <summary>Dismantles the device and closes the window when that worked (a guest asks the host).</summary>
        public bool DemolishDevice(in DeviceTarget target)
        {
            var described = DescribeDemolish(target);
            if (described.Kind == DemolishKind.None) return false;
            if (!described.Allowed)
            {
                SoundBoard.Play(SoundId.UiDenied);
                Notify(described.LockArgument != null ? Localization.Format(described.LockReason, described.LockArgument)
                    : Localization.Text(described.LockReason));
                return false;
            }
            bool done = target.Kind == DeviceKind.Building ? Buildings.TryRemove(target.Id)
                : target.Kind == DeviceKind.Node ? RemoveBeamNode(target.Line, target.Node)
                : RemoveRobot(target.Fleet, RobotIndex(target), described.ExpectedCount);
            HeardAnswer(done, SoundId.Demolish);
            if (done) CloseMenu();
            return done;
        }

        /// <summary>Closes the window and shows a chain in the world: the link mode starts with it, every partner in reach glows.</summary>
        public bool ShowLine(BeamLine line, bool sources)
        {
            if (line == null) return false;
            CloseMenu();
            return StartLinking() && ChooseLinkLine(line, sources ? 0 : line.MastCount, sources);
        }
    }
}
