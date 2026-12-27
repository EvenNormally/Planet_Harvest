using PlanetHarvest.Buildings;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Mapping between the build panel catalogue (<see cref="BuildingCatalog"/>), the build mode choices
    /// (<see cref="BuildChoice"/>) and the grid building types. Pure, testable in EditMode.
    /// </summary>
    public static class BuildChoices
    {
        /// <summary>
        /// Build mode choice of a catalogue entry: funnel and mast share the beam choice (<see cref="PartOf"/> tells them
        /// apart), grid buildings their own value, the elevator none (display only).
        /// </summary>
        public static BuildChoice ForEntry(BuildingEntry entry)
        {
            if (entry == null || !entry.Selectable) return BuildChoice.None;
            if (entry.IsGrid) return ForKind(entry.Kind);
            switch (entry.Id)
            {
                case "hopper":
                case "waterbeam":
                case "mast":
                case "hovernode": return BuildChoice.Beam;
                case "route": return BuildChoice.Route;
                case "robot": return BuildChoice.Robot;
                case "giant": return BuildChoice.GiantRobot;
                case "sweeper": return BuildChoice.Sweeper;
                default: return BuildChoice.None;
            }
        }

        /// <summary>What a beam card builds: the funnel card a funnel, every other one masts (never a funnel first).</summary>
        public static Logistics.BeamPart PartOf(BuildingEntry entry) =>
            entry != null && entry.Id == "hopper" ? Logistics.BeamPart.Funnel : Logistics.BeamPart.Mast;

        /// <summary>Choice of a grid building type (None for <see cref="BuildingKind.None"/> and unknown values).</summary>
        public static BuildChoice ForKind(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop: return BuildChoice.Workshop;
                case BuildingKind.Survey: return BuildChoice.Survey;
                case BuildingKind.Buffer: return BuildChoice.Buffer;
                case BuildingKind.Teleporter: return BuildChoice.TeleportPad;
                case BuildingKind.Depot: return BuildChoice.Depot;
                case BuildingKind.PumpHub: return BuildChoice.PumpHub;
                case BuildingKind.Sorter: return BuildChoice.Sorter;
                case BuildingKind.Hangar: return BuildChoice.Hangar;
                case BuildingKind.ShorePump: return BuildChoice.Pump;
                case BuildingKind.FloatPump: return BuildChoice.FloatPump;
                case BuildingKind.SuctionTower: return BuildChoice.SuctionTower;
                case BuildingKind.BallTank: return BuildChoice.BallTank;
                case BuildingKind.Merger: return BuildChoice.Merger;
                case BuildingKind.DroneSender: return BuildChoice.DroneSender;
                case BuildingKind.DroneReceiver: return BuildChoice.DroneReceiver;
                case BuildingKind.Silo: return BuildChoice.Silo;
                case BuildingKind.GreatStore: return BuildChoice.GreatStore;
                case BuildingKind.CargoDock: return BuildChoice.CargoDock;
                case BuildingKind.CollectorStation: return BuildChoice.CollectorStation;
                case BuildingKind.Bench: return BuildChoice.Bench;
                case BuildingKind.Armchair: return BuildChoice.Armchair;
                case BuildingKind.Table: return BuildChoice.Table;
                case BuildingKind.PlantPot: return BuildChoice.PlantPot;
                case BuildingKind.PlantTree: return BuildChoice.PlantTree;
                case BuildingKind.FlowerBed: return BuildChoice.FlowerBed;
                case BuildingKind.Lamp: return BuildChoice.Lamp;
                case BuildingKind.Trampoline: return BuildChoice.Trampoline;
                case BuildingKind.AirHockey: return BuildChoice.AirHockey;
                case BuildingKind.Foosball: return BuildChoice.Foosball;
                default: return BuildChoice.None;
            }
        }

        /// <summary>Grid building type a choice places; None for devices, delivery fields and the elevator.</summary>
        public static BuildingKind KindOf(BuildChoice choice)
        {
            switch (choice)
            {
                case BuildChoice.Workshop: return BuildingKind.Workshop;
                case BuildChoice.Survey: return BuildingKind.Survey;
                case BuildChoice.Buffer: return BuildingKind.Buffer;
                case BuildChoice.TeleportPad: return BuildingKind.Teleporter;
                case BuildChoice.Depot: return BuildingKind.Depot;
                case BuildChoice.PumpHub: return BuildingKind.PumpHub;
                case BuildChoice.Sorter: return BuildingKind.Sorter;
                case BuildChoice.Hangar: return BuildingKind.Hangar;
                case BuildChoice.Pump: return BuildingKind.ShorePump;
                case BuildChoice.FloatPump: return BuildingKind.FloatPump;
                case BuildChoice.SuctionTower: return BuildingKind.SuctionTower;
                case BuildChoice.BallTank: return BuildingKind.BallTank;
                case BuildChoice.Merger: return BuildingKind.Merger;
                case BuildChoice.DroneSender: return BuildingKind.DroneSender;
                case BuildChoice.DroneReceiver: return BuildingKind.DroneReceiver;
                case BuildChoice.Silo: return BuildingKind.Silo;
                case BuildChoice.GreatStore: return BuildingKind.GreatStore;
                case BuildChoice.CargoDock: return BuildingKind.CargoDock;
                case BuildChoice.CollectorStation: return BuildingKind.CollectorStation;
                case BuildChoice.Bench: return BuildingKind.Bench;
                case BuildChoice.Armchair: return BuildingKind.Armchair;
                case BuildChoice.Table: return BuildingKind.Table;
                case BuildChoice.PlantPot: return BuildingKind.PlantPot;
                case BuildChoice.PlantTree: return BuildingKind.PlantTree;
                case BuildChoice.FlowerBed: return BuildingKind.FlowerBed;
                case BuildChoice.Lamp: return BuildingKind.Lamp;
                case BuildChoice.Trampoline: return BuildingKind.Trampoline;
                case BuildChoice.AirHockey: return BuildingKind.AirHockey;
                case BuildChoice.Foosball: return BuildingKind.Foosball;
                default: return BuildingKind.None;
            }
        }

        /// <summary>True for choices that snap to a build site (2 m cells, quarter turns).</summary>
        public static bool IsGrid(BuildChoice choice) => KindOf(choice) != BuildingKind.None;

        /// <summary>Catalogue entry a choice stands for (beam: the mast), or null (delivery field, none).</summary>
        public static BuildingEntry EntryOf(BuildChoice choice)
        {
            var kind = KindOf(choice);
            if (kind != BuildingKind.None) return BuildingCatalog.Get(kind);
            string id = choice switch
            {
                BuildChoice.Beam => "mast",
                BuildChoice.Route => "route",
                BuildChoice.Robot => "robot",
                BuildChoice.GiantRobot => "giant",
                BuildChoice.Sweeper => "sweeper",
                BuildChoice.ElevatorBase => "elevatorBase",
                _ => null
            };
            return id != null && BuildingCatalog.TryGet(id, out var entry) ? entry : null;
        }

        /// <summary>Rotation step of a choice in degrees: quarter turns on the grid, 15° for free devices.</summary>
        public static float YawStep(BuildChoice choice) => IsGrid(choice) ? 90 : BuildPlanner.YawStep;

        /// <summary>Quarter turns (0–3) of a yaw in degrees.</summary>
        public static int Turns(float yaw)
        {
            int turns = UnityEngine.Mathf.RoundToInt(yaw / 90f) % 4;
            return turns < 0 ? turns + 4 : turns;
        }
    }
}
