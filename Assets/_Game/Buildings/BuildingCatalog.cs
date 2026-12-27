using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Grid building types. The numbers are save and network format (<see cref="BuildingSnapshot.kind"/>): never
    /// renumber, only append.
    /// </summary>
    public enum BuildingKind
    {
        None = 0,
        Workshop = 1,
        Survey = 2,
        Buffer = 3,
        Teleporter = 4,
        Depot = 5,
        PumpHub = 6,
        Sorter = 7,
        Hangar = 8,
        /// <summary>Pump on the shore of any water body (entry id <c>pump</c>).</summary>
        ShorePump = 9,
        /// <summary>Pump on pontoons out on the water.</summary>
        FloatPump = 10,
        /// <summary>Large pump with a long suction pipe.</summary>
        SuctionTower = 11,
        /// <summary>Water store between pumps and beam chains.</summary>
        BallTank = 12,
        /// <summary>Joins up to four chains into one (ENTSCHEIDUNGEN.md #238).</summary>
        Merger = 13,
        /// <summary>Drone sender: takes chains and sends by courier drones to a receiver (ENTSCHEIDUNGEN.md #240).</summary>
        DroneSender = 14,
        /// <summary>Drone receiver: hands out what courier drones bring, like a store (#240).</summary>
        DroneReceiver = 15,
        /// <summary>Material silo: one material, four times the volume of a buffer store of its level (#298).</summary>
        Silo = 16,
        /// <summary>Industrial store: 4 × 4 cells, four inlets and four outlets (#298).</summary>
        GreatStore = 17,
        /// <summary>Cargo dock: 4 × 4 cells and a free 4 × 4 pad; unloads or loads a parked vehicle (#305).</summary>
        CargoDock = 18,
        /// <summary>Collection drone station: its drones empty robot boxes in a circle into its store (#306).</summary>
        CollectorStation = 19,
        // Furniture of a base (#545, Fun.Furnishings): no window, no store, no ports; one level.
        /// <summary>Bench for two.</summary>
        Bench = 20,
        Armchair = 21,
        Table = 22,
        /// <summary>Fern in a tub.</summary>
        PlantPot = 23,
        /// <summary>Small tree in a tub.</summary>
        PlantTree = 24,
        /// <summary>Planter with glowing flowers.</summary>
        FlowerBed = 25,
        /// <summary>Floor lamp (glows, casts no light).</summary>
        Lamp = 26,
        /// <summary>Throws whoever lands on it back up (#546).</summary>
        Trampoline = 27,
        /// <summary>Game table for two, played in the world (#547).</summary>
        AirHockey = 28,
        Foosball = 29
    }

    /// <summary>Category tab of the build panel.</summary>
    public enum BuildingCategory
    {
        Logistics = 0,
        Vehicles = 1,
        Robots = 2,
        Resources = 3,
        Base = 4,
        /// <summary>Construction kit (plates, stairs, walls …). No catalogue entry uses it: the modules live in Construction.ConstructionCatalog.</summary>
        Construction = 5,
        /// <summary>Furniture and game tables of a base (#545).</summary>
        Furnishing = 6
    }

    /// <summary>How an entry is placed.</summary>
    public enum BuildingPlacement
    {
        /// <summary>Grid building of the <see cref="BuildingLedger"/> (snaps to a build site, 2 m cells).</summary>
        Grid = 0,
        /// <summary>Free device of an existing system (hopper and masts, robots): 1 m sub-grid, own system and save data.</summary>
        Device = 1,
        /// <summary>Built on a fixed site the world defines (unused since the pump became a grid building; the number stays).</summary>
        FixedSite = 2,
        /// <summary>Shown in the panel, never selectable (the elevator stands from the start).</summary>
        DisplayOnly = 3
    }

    /// <summary>What happens when the ground below an object is mined away (plan §8).</summary>
    public enum GroundLoss
    {
        /// <summary>Sinks by itself to the next ground below (hopper, mast; <see cref="UndergroundRule.Hover"/>).</summary>
        Sinks = 0,
        /// <summary>Stays in place and pauses until the player lowers, moves or dismantles it (<see cref="UndergroundRule.KeepWithSupports"/>).</summary>
        Pauses = 1,
        /// <summary>Floats in place and keeps working (robots, decision #14).</summary>
        Floats = 2,
        /// <summary>Has its own lowering (the elevator platform, <c>PlatformLowering</c>).</summary>
        OwnLowering = 3
    }

    /// <summary>
    /// One entry of the build panel (immutable). Prices and unlocks are per level (level 0 = the building itself, level
    /// k = upgrade k). For devices and the pump the values are the panel display; their systems keep their own settings.
    /// </summary>
    public sealed class BuildingEntry
    {
        private readonly int[] prices, unlocks;

        public string Id { get; }
        /// <summary>Grid building type; <see cref="BuildingKind.None"/> for devices, fixed sites and display entries.</summary>
        public BuildingKind Kind { get; }
        public BuildingCategory Category { get; }
        public BuildingPlacement Placement { get; }
        /// <summary>Grid buildings: size in cells (x width along the building's right, y depth along its forward).</summary>
        public Vector2Int Cells { get; }
        /// <summary>Size in metres (grid: cells × 2 m; devices: their body; the elevator: diameter in x and y).</summary>
        public Vector2 Size { get; }
        /// <summary>
        /// Cells kept free next to the building (workshop exit): x = cells outward from the building's left side, y = cells
        /// along that side (centred). Zero = none. See <see cref="BuildingCatalog.ReservedCells"/>.
        /// </summary>
        public Vector2Int Reserved { get; }
        /// <summary>Grid buildings: their placement rules (size = cells × 2 m). Null for other entries (see <see cref="Placeable"/>).</summary>
        public PlacementFootprint Footprint { get; }
        /// <summary>Devices, fixed sites and the elevator: their type in the <see cref="PlacementCatalog"/>, if it has one.</summary>
        public PlaceableKind? Placeable { get; }
        public GroundLoss GroundLoss { get; }
        /// <summary>Building it needs a robot depot first (<c>place.needsDepot</c>).</summary>
        public bool NeedsDepot { get; }
        /// <summary>False for display entries (the elevator).</summary>
        public bool Selectable { get; }
        /// <summary>
        /// False for entries the build panel no longer shows: the suction mast (a chain takes its medium from its first source
        /// or target). Its id stays for standing water funnels, hotbar pins and names.
        /// </summary>
        public bool Offered => Id != "waterbeam";
        /// <summary>Panel storage line: content capacity per level in m³ (empty = no storage).</summary>
        private readonly int[] storage;
        public string NameKey { get; }
        public string PurposeKey { get; }
        public string PortsKey { get; }

        internal BuildingEntry(string id, BuildingKind kind, BuildingCategory category, BuildingPlacement placement,
            Vector2Int cells, Vector2 size, Vector2Int reserved, PlacementFootprint footprint, PlaceableKind? placeable,
            GroundLoss groundLoss, bool needsDepot, int[] prices, int[] unlocks, int[] storage = null)
        {
            if (prices == null || unlocks == null || prices.Length != unlocks.Length)
                throw new ArgumentException($"Preise und Freischaltungen von {id} passen nicht zusammen.");
            Id = id;
            Kind = kind;
            Category = category;
            Placement = placement;
            Cells = cells;
            Size = size;
            Reserved = reserved;
            Footprint = footprint;
            Placeable = placeable;
            GroundLoss = groundLoss;
            NeedsDepot = needsDepot;
            Selectable = placement != BuildingPlacement.DisplayOnly;
            this.prices = (int[])prices.Clone();
            this.unlocks = (int[])unlocks.Clone();
            this.storage = storage != null ? (int[])storage.Clone() : Array.Empty<int>();
            NameKey = "building." + id;
            PurposeKey = "building." + id + ".purpose";
            PortsKey = "building." + id + ".ports";
        }

        /// <summary>Number of levels (1 = no upgrade; 0 for display entries without a price).</summary>
        public int Tiers => prices.Length;
        public bool IsGrid => Placement == BuildingPlacement.Grid;
        /// <summary>Grid building with more than one level (upgrade line <c>BuildingUpgrade:&lt;id&gt;</c>, T at the building).</summary>
        public bool Upgradeable => IsGrid && prices.Length > 1;
        public bool HasReserved => Reserved.x > 0 && Reserved.y > 0;

        /// <summary>Price of a level: building (0) or the upgrade to it (k). 0 outside the range.</summary>
        public int Price(int level) => level >= 0 && level < prices.Length ? prices[level] : 0;

        /// <summary>Completed contracts a level needs. 0 outside the range.</summary>
        public int UnlockContracts(int level) => level >= 0 && level < unlocks.Length ? unlocks[level] : 0;

        /// <summary>Credits invested in a building of this level (building plus every upgrade): the refund on removal.</summary>
        public int Invested(int level)
        {
            int sum = 0;
            for (int i = 0; i <= level && i < prices.Length; i++) sum += prices[i];
            return sum;
        }

        /// <summary>Content capacity of a level in cm³ (0 = no storage).</summary>
        public long StorageVolume(int level)
        {
            if (storage.Length == 0) return 0;
            int index = level < 0 ? 0 : level >= storage.Length ? storage.Length - 1 : level;
            return storage[index] * HarvestInventory.CubicMetre;
        }

        public bool HasStorage => storage.Length > 0;

        public override string ToString() => Id;
    }

    /// <summary>
    /// The build panel catalogue (plan §4, test contract <c>Docs/QA/Testvertrag.md</c>) as a static table in code. Grid
    /// buildings carry their footprint (cells × 2 m) and placement limits; devices and fixed sites point to the existing
    /// systems. Pure data, no assets.
    /// <para>Footprint limits of the grid buildings, reasoned from the existing types (<see cref="PlacementCatalog"/>):
    /// 2×2 buildings (4 m) use the generic building values (22°, 1.6 m foundation) like the teleporter pad (20°, 1.8 m);
    /// 3×3 buildings (6 m) allow 20° and 2 m, because the same slope gives a larger height difference over a wider base;
    /// the walk-in workshop hall (7 × 6 cells = 14 × 12 m, <see cref="WorkshopLayout.HallCells"/>) allows only 15° and
    /// 2 m so vehicles leave it on a level floor; it keeps a 3 × 6-cell apron (6 × 12 m) free in front of its gate on the
    /// left (−right) side. Clearance is the free space above the aimed point: 4 m for ordinary buildings, 6 m for the
    /// workshop hall, 30 m (free sky) for the hangar and the field teleporter. All grid buildings keep their place on
    /// ground loss (pause).</para>
    /// <para>Workshops saved before version 19 keep the old footprint (<see cref="LegacyWorkshopCells"/>,
    /// <see cref="LegacyWorkshopReserved"/>) while they carry <see cref="BuildingFlags.LegacyWorkshop"/>.</para>
    /// </summary>
    public static class BuildingCatalog
    {
        /// <summary>No limit (hopper: one chain per port is the network's rule).</summary>
        public const int Unlimited = int.MaxValue;
        public const int MastLimit = 1024;
        public const int SorterLimit = 8;
        public const int MergerLimit = 16;
        public const int HangarLimit = 2;
        public const int GiantLimit = 6;
        /// <summary>Assumptions (not fixed by the plan): see the report of the building logic wave.</summary>
        public const int WorkshopLimit = 2, SurveyLimit = 2, BufferLimit = 16, SiloLimit = 12, GreatStoreLimit = 3, DockLimit = DockRules.Limit, DepotLimit = 1, PumpHubLimit = 1;
        /// <summary>Negative sink of the workshop: its foot lies this far above the highest ground point (metres).</summary>
        public const float WorkshopFloorLift = -.1f;
        /// <summary>Contracts from which a second field teleporter is allowed.</summary>
        public const int SecondTeleporterContracts = Gate.GreatEbb;
        /// <summary>Footprint of a workshop saved before version 19 (<see cref="BuildingFlags.LegacyWorkshop"/>): 4 × 5 cells.</summary>
        public static readonly Vector2Int LegacyWorkshopCells = new Vector2Int(4, 5);
        /// <summary>Exit of a workshop saved before version 19: 4 cells outward, 3 along its left side.</summary>
        public static readonly Vector2Int LegacyWorkshopReserved = new Vector2Int(4, 3);

        private static readonly BuildingEntry[] entries;
        private static readonly BuildingEntry[] byKind;
        private static readonly string[] upgradeLines =
            { "beam", "buffer", "silo", "greatstore", "dock", "collector", "survey", "depot", "pumphub", "hangar", "floatpump", "suctiontower", "balltank", "merger", "dronesender", "dronereceiver" };

        static BuildingCatalog()
        {
            entries = new[]
            {
                // The way into the beam network (#294): a whole route in one go. Its price is the one of a mast.
                Device("route", BuildingCategory.Logistics, new Vector2(1, 1), PlaceableKind.TractorMast, GroundLoss.Sinks,
                    new[] { 40 }, new[] { Gate.Landing }),
                Device("hopper", BuildingCategory.Logistics, new Vector2(1.8f, 1.8f), PlaceableKind.BeamHopper, GroundLoss.Sinks,
                    new[] { 30, 120, 480, 1920 }, new[] { Gate.Landing, Gate.FirstEbb, Gate.GreatEbb, Gate.DrySea }),
                Device("mast", BuildingCategory.Logistics, new Vector2(1, 1), PlaceableKind.TractorMast, GroundLoss.Sinks,
                    new[] { 40, 160, 640, 2560 }, new[] { Gate.Landing, Gate.FirstEbb, Gate.GreatEbb, Gate.DrySea }),
                // Mk IV hover node (#197): a mast that floats in place; licence Mk IV with the dry sea.
                Device("hovernode", BuildingCategory.Logistics, new Vector2(1.2f, 1.2f), PlaceableKind.TractorMast, GroundLoss.Floats,
                    new[] { 2560 }, new[] { Gate.DrySea }),
                // The hall is walked and driven into: its thin floor lies above the highest ground point instead of
                // sinking into it like the solid buildings (grass and bumps would come through the floor otherwise).
                Grid("workshop", BuildingKind.Workshop, BuildingCategory.Vehicles, new Vector2Int(7, 6), new Vector2Int(3, 6),
                    15, 2f, 6, new[] { 120 }, new[] { Gate.Workshop }, sink: WorkshopFloorLift),
                Device("robot", BuildingCategory.Robots, new Vector2(1.4f, 1.6f), PlaceableKind.DrillRobot, GroundLoss.Floats,
                    new[] { 300 }, new[] { Gate.RobotWorks }),
                Grid("survey", BuildingKind.Survey, BuildingCategory.Resources, new Vector2Int(2, 2), Vector2Int.zero,
                    22, 1.6f, 4, new[] { 350, 2500 }, new[] { Gate.RobotWorks, Gate.GreatEbb }),
                Grid("buffer", BuildingKind.Buffer, BuildingCategory.Logistics, new Vector2Int(2, 2), Vector2Int.zero,
                    22, 1.6f, 4, new[] { 250, 1500, 9000 }, new[] { Gate.RobotWorks, Gate.OpenPit, Gate.AlloySmelter }, new[] { 400, 1600, 6400 }),
                // Stores of plan LOGISTIKNETZ §11.3 (#298): the silo is cheap for its size but keeps one material only.
                Grid("silo", BuildingKind.Silo, BuildingCategory.Logistics, new Vector2Int(2, 2), Vector2Int.zero,
                    20, 1.8f, 10, new[] { 400, 2400, 14000 }, new[] { Gate.RobotWorks, Gate.GreatEbb, Gate.DrySea }, new[] { 1600, 6400, 25600 }),
                Grid("greatstore", BuildingKind.GreatStore, BuildingCategory.Logistics, new Vector2Int(4, 4), Vector2Int.zero,
                    18, 2.4f, 10, new[] { 60000, 250000 }, new[] { Gate.DrySea, Gate.CoreBore }, new[] { 40000, 160000 }),
                // Cargo dock of plan LOGISTIKNETZ §11.4 (#305): the pad on its left side stays free for the vehicle.
                Grid("dock", BuildingKind.CargoDock, BuildingCategory.Logistics, new Vector2Int(4, 4), new Vector2Int(4, 4),
                    16, 2.2f, 10, new[] { 1200, 9000, 60000 }, new[] { Gate.OpenPit, Gate.AlloySmelter, Gate.DrySea }, new[] { 2000, 8000, 30000 }),
                // Collection drone station of plan LOGISTIKNETZ §11.5 (#306): the drone sender's kit, a pad on its roof.
                Grid("collector", BuildingKind.CollectorStation, BuildingCategory.Logistics, new Vector2Int(3, 3), Vector2Int.zero,
                    18, 2f, 10, new[] { 2000, 12000, 50000 }, new[] { Gate.OpenPit, Gate.AlloySmelter, Gate.DrySea }, new[] { 240, 1000, 4000 }),
                Grid("teleporter", BuildingKind.Teleporter, BuildingCategory.Base, new Vector2Int(2, 2), Vector2Int.zero,
                    20, 1.8f, 30, new[] { 500 }, new[] { Gate.Workshop }),
                Grid("depot", BuildingKind.Depot, BuildingCategory.Robots, new Vector2Int(3, 3), Vector2Int.zero,
                    20, 2f, 4, new[] { 400, 4000 }, new[] { Gate.Workshop, Gate.OpenPit }),
                // The pumps (ENTSCHEIDUNGEN.md #208 ff.): their tank is the building's content (water only). The shore
                // pump and the suction tower stand on the ground near water (WaterIntake), the floating pump on the water.
                Grid("pump", BuildingKind.ShorePump, BuildingCategory.Resources, new Vector2Int(2, 2), Vector2Int.zero,
                    22, 1.6f, 4, new[] { 60 }, new[] { Gate.Suction }, new[] { 10 }),
                Grid("pumphub", BuildingKind.PumpHub, BuildingCategory.Resources, new Vector2Int(2, 2), Vector2Int.zero,
                    22, 1.6f, 4, new[] { 300, 1200 }, new[] { Gate.FirstEbb, Gate.GreatEbb }),
                Grid("floatpump", BuildingKind.FloatPump, BuildingCategory.Resources, new Vector2Int(3, 3), Vector2Int.zero,
                    90, 0, 4, new[] { 1500, 8000 }, new[] { Gate.FirstEbb, Gate.GreatEbb }, new[] { 40, 80 }, loss: GroundLoss.Floats),
                Grid("suctiontower", BuildingKind.SuctionTower, BuildingCategory.Resources, new Vector2Int(3, 3), Vector2Int.zero,
                    20, 2f, 12, new[] { 12000, 45000 }, new[] { Gate.GreatEbb, Gate.DrySea }, new[] { 120, 200 }),
                Grid("balltank", BuildingKind.BallTank, BuildingCategory.Resources, new Vector2Int(2, 2), Vector2Int.zero,
                    22, 1.6f, 6, new[] { 200, 1500 }, new[] { Gate.Suction, Gate.FirstEbb }, new[] { 500, 2500 }),
                // Water line (#239): the funnel of a water chain. Kept for names, icons and pins, no longer a card (Offered).
                Device("waterbeam", BuildingCategory.Resources, new Vector2(1.8f, 1.8f), PlaceableKind.BeamHopper, GroundLoss.Sinks,
                    new[] { 30, 120, 480, 1920 }, new[] { Gate.Landing, Gate.FirstEbb, Gate.GreatEbb, Gate.DrySea }),
                // The area sweeper places with its own 3 × 3 m body (PlaceableKind.Sweeper).
                new BuildingEntry("sweeper", BuildingKind.None, BuildingCategory.Robots, BuildingPlacement.Device,
                    Vector2Int.zero, new Vector2(3, 3), Vector2Int.zero, null, PlaceableKind.Sweeper, GroundLoss.Floats, true,
                    new[] { 600 }, new[] { Gate.RobotWorks }),
                Grid("sorter", BuildingKind.Sorter, BuildingCategory.Logistics, new Vector2Int(2, 2), Vector2Int.zero,
                    22, 1.6f, 4, new[] { 600 }, new[] { Gate.RobotWorks }, new[] { SorterRules.StorageCubicMetres }),
                Grid("merger", BuildingKind.Merger, BuildingCategory.Logistics, new Vector2Int(2, 2), Vector2Int.zero,
                    22, 1.6f, 4, new[] { 300, 1800 }, new[] { Gate.RobotWorks, Gate.OpenPit }, MergerRules.StorageCubicMetres),
                // Drone stations (#240): beside the hangar, 3 × 3 cells with a landing pad on the roof.
                Grid("dronesender", BuildingKind.DroneSender, BuildingCategory.Logistics, new Vector2Int(3, 3), Vector2Int.zero,
                    20, 1.6f, 8, new[] { 1500, 6000, 18000 }, new[] { Gate.OpenPit, Gate.AlloySmelter, Gate.DrySea }, CourierRules.SenderStorage),
                Grid("dronereceiver", BuildingKind.DroneReceiver, BuildingCategory.Logistics, new Vector2Int(3, 3), Vector2Int.zero,
                    20, 1.6f, 8, new[] { 1000, 4000, 12000 }, new[] { Gate.OpenPit, Gate.AlloySmelter, Gate.DrySea }, CourierRules.ReceiverStorage),
                Device("giant", BuildingCategory.Robots, new Vector2(7, 7), PlaceableKind.GiantRobot, GroundLoss.Floats,
                    new[] { 3000 }, new[] { Gate.RobotWorks }),
                Grid("hangar", BuildingKind.Hangar, BuildingCategory.Base, new Vector2Int(3, 3), Vector2Int.zero,
                    20, 2f, 30, HangarTiers.Prices(), HangarTiers.Contracts()),
                // Furniture (#545): one 2 m cell, light, on the ground or on a deck; it comes a little with every stage.
                Furniture("bench", BuildingKind.Bench, 1, 1, 40, Gate.Landing),
                Furniture("plantpot", BuildingKind.PlantPot, 1, 1, 30, Gate.Landing),
                Furniture("table", BuildingKind.Table, 1, 1, 50, Gate.ToolForge),
                Furniture("armchair", BuildingKind.Armchair, 1, 1, 60, Gate.ToolForge),
                Furniture("lamp", BuildingKind.Lamp, 1, 1, 45, Gate.ToolForge),
                Furniture("planttree", BuildingKind.PlantTree, 1, 1, 80, Gate.Suction),
                Furniture("flowerbed", BuildingKind.FlowerBed, 1, 1, 60, Gate.Suction),
                Furniture("trampoline", BuildingKind.Trampoline, 1, 1, 150, Gate.Suction),
                Furniture("airhockey", BuildingKind.AirHockey, 1, 2, 400, Gate.Workshop),
                Furniture("foosball", BuildingKind.Foosball, 1, 1, 300, Gate.FirstEbb),
                new BuildingEntry("elevatorBase", BuildingKind.None, BuildingCategory.Base, BuildingPlacement.DisplayOnly,
                    Vector2Int.zero, new Vector2(35, 35), Vector2Int.zero, null, PlaceableKind.ElevatorBase,
                    GroundLoss.OwnLowering, false, Array.Empty<int>(), Array.Empty<int>())
            };
            int highest = 0;
            foreach (var entry in entries) highest = Math.Max(highest, (int)entry.Kind);
            byKind = new BuildingEntry[highest + 1];
            foreach (var entry in entries)
            {
                if (entry.Kind == BuildingKind.None) continue;
                if (byKind[(int)entry.Kind] != null) throw new InvalidOperationException($"Gebäudetyp {entry.Kind} doppelt.");
                byKind[(int)entry.Kind] = entry;
            }
        }

        private static BuildingEntry Device(string id, BuildingCategory category, Vector2 size, PlaceableKind placeable,
            GroundLoss loss, int[] prices, int[] unlocks) =>
            new BuildingEntry(id, BuildingKind.None, category, BuildingPlacement.Device, Vector2Int.zero, size, Vector2Int.zero,
                null, placeable, loss, false, prices, unlocks);

        /// <summary>A piece of furniture: light, no plinth to speak of, sinks only a finger's breadth, keeps standing when the ground goes.</summary>
        private static BuildingEntry Furniture(string id, BuildingKind kind, int cellsX, int cellsZ, int price, int gate) =>
            Grid(id, kind, BuildingCategory.Furnishing, new Vector2Int(cellsX, cellsZ), Vector2Int.zero, 20, 1.2f, 3, new[] { price },
                new[] { gate }, sink: .02f);

        private static BuildingEntry Grid(string id, BuildingKind kind, BuildingCategory category, Vector2Int cells,
            Vector2Int reserved, float maxSlope, float maxFoundation, float clearance, int[] prices, int[] unlocks,
            int[] storage = null, float sink = .12f, GroundLoss loss = GroundLoss.Pauses)
        {
            var size = new Vector2(cells.x * SurfaceGrid.CellSize, cells.y * SurfaceGrid.CellSize);
            var footprint = new PlacementFootprint(id, FootprintShape.Rectangle, size, maxSlope: maxSlope,
                maxFoundation: maxFoundation, foundation: true, align: PlacementAlign.PlanetUp, clearance: clearance,
                sink: sink, bodyHeight: 2.5f, underground: UndergroundRule.KeepWithSupports);
            return new BuildingEntry(id, kind, category, BuildingPlacement.Grid, cells, size, reserved, footprint, null,
                loss, false, prices, unlocks, storage);
        }

        /// <summary>Every entry in panel order.</summary>
        public static IReadOnlyList<BuildingEntry> Entries => entries;

        /// <summary>
        /// Upgrade lines of the build panel (<c>BuildingUpgrade:&lt;id&gt;</c>): the beam licence plus every grid building
        /// with more than one level.
        /// </summary>
        public static IReadOnlyList<string> UpgradeLines => upgradeLines;

        public static bool TryGet(string id, out BuildingEntry entry)
        {
            for (int i = 0; i < entries.Length; i++)
                if (string.Equals(entries[i].Id, id, StringComparison.Ordinal))
                {
                    entry = entries[i];
                    return true;
                }
            entry = null;
            return false;
        }

        /// <summary>Entry of a grid building type, or null for <see cref="BuildingKind.None"/> and unknown values.</summary>
        public static BuildingEntry Get(BuildingKind kind) =>
            kind > BuildingKind.None && (int)kind < byKind.Length ? byKind[(int)kind] : null;

        public static bool IsGridKind(BuildingKind kind) => Get(kind) != null;

        /// <summary>
        /// How many of an entry may stand: <paramref name="completedContracts"/> for the field teleporter and the shore pump,
        /// <paramref name="depotLevel"/> (-1 = no depot) for the robots.
        /// </summary>
        public static int Limit(BuildingEntry entry, int completedContracts, int depotLevel)
        {
            if (entry == null) return 0;
            switch (entry.Id)
            {
                case "hopper":
                case "route":
                case "waterbeam": return Unlimited;
                case "mast":
                case "hovernode": return MastLimit;
                case "workshop": return WorkshopLimit;
                case "robot": return DepotRules.Limit(DepotRobot.Precision, depotLevel);
                case "survey": return SurveyLimit;
                case "buffer": return BufferLimit;
                case "silo": return SiloLimit;
                case "greatstore": return GreatStoreLimit;
                case "dock": return DockLimit;
                case "collector": return CollectorRules.StationLimit(completedContracts);
                case "teleporter": return TeleporterRules.Limit(completedContracts);
                case "depot": return DepotLimit;
                case "pump": return PumpRules.ShoreLimit(completedContracts);
                case "pumphub": return PumpHubLimit;
                case "floatpump": return PumpRules.FloatPumpLimit;
                case "suctiontower": return PumpRules.SuctionTowerLimit;
                case "balltank": return PumpRules.BallTankLimit;
                case "sweeper": return DepotRules.Limit(DepotRobot.Sweeper, depotLevel);
                case "sorter": return SorterLimit;
                case "merger": return MergerLimit;
                case "dronesender": return CourierRules.SenderLimit;
                case "dronereceiver": return CourierRules.ReceiverLimit;
                case "giant": return DepotRules.Limit(DepotRobot.Giant, depotLevel);
                case "hangar": return HangarLimit;
                case "elevatorBase": return 1;
                // Furniture (#545): plenty, the game tables a few.
                default: return Math.Max(0, Fun.Furnishings.LimitOf(entry.Kind));
            }
        }

        /// <summary>Highest limit an entry can ever reach (save validation: contracts and depots only grow it).</summary>
        public static int MaxLimit(BuildingEntry entry) =>
            Math.Max(Limit(entry, int.MaxValue, DepotRules.HighestLevel), Limit(entry, 0, -1));

        /// <summary>
        /// Cells kept free next to a grid building (workshop exit) for an address: on the building's left side
        /// (−right), <see cref="BuildingEntry.Reserved"/>.x cells outward and .y cells along the side, centred on its depth.
        /// Width 0 for buildings without such an area.
        /// </summary>
        public static RectInt ReservedCells(BuildingKind kind, GridAddress address)
        {
            var entry = Get(kind);
            if (entry == null || !entry.HasReserved) return new RectInt(address.Cell, Vector2Int.zero);
            return ReservedCells(address, entry.Cells, entry.Reserved);
        }

        /// <summary>
        /// Footprint of a standing building of <paramref name="kind"/> with saved <paramref name="flags"/>: the catalogue
        /// cells, or <see cref="LegacyWorkshopCells"/> for a workshop with <see cref="BuildingFlags.LegacyWorkshop"/>.
        /// Zero for unknown kinds.
        /// </summary>
        public static Vector2Int CellsOf(BuildingKind kind, BuildingFlags flags)
        {
            var entry = Get(kind);
            if (entry == null) return Vector2Int.zero;
            return IsLegacyWorkshop(kind, flags) ? LegacyWorkshopCells : entry.Cells;
        }

        /// <summary>Kept-free size (outward, along) of a standing building: the catalogue value or the legacy workshop exit.</summary>
        public static Vector2Int ReservedOf(BuildingKind kind, BuildingFlags flags)
        {
            var entry = Get(kind);
            if (entry == null) return Vector2Int.zero;
            return IsLegacyWorkshop(kind, flags) ? LegacyWorkshopReserved : entry.Reserved;
        }

        /// <summary>
        /// Kept-free cells of a standing building with saved <paramref name="flags"/> (legacy workshops keep their old exit);
        /// width 0 for buildings without such an area.
        /// </summary>
        public static RectInt ReservedCells(BuildingKind kind, GridAddress address, BuildingFlags flags)
        {
            var entry = Get(kind);
            if (entry == null || !entry.HasReserved) return new RectInt(address.Cell, Vector2Int.zero);
            return ReservedCells(address, CellsOf(kind, flags), ReservedOf(kind, flags));
        }

        /// <summary>True for a workshop that still has the footprint of a save before version 19.</summary>
        public static bool IsLegacyWorkshop(BuildingKind kind, BuildingFlags flags) =>
            kind == BuildingKind.Workshop && (flags & BuildingFlags.LegacyWorkshop) != 0;

        /// <summary>Left-side area of <paramref name="reserved"/> (outward, along) next to a building of <paramref name="cells"/>.</summary>
        public static RectInt ReservedCells(GridAddress address, Vector2Int cells, Vector2Int reserved)
        {
            Vector2Int extent = SurfaceGrid.Extent(cells, address.Turns);
            Vector2Int right = SurfaceGrid.RightAxis(address.Turns);
            int depth = Math.Max(1, reserved.x), width = Math.Max(1, reserved.y);
            int offset = (Math.Max(1, cells.y) - width) / 2;
            Vector2Int c = address.Cell;
            if (right.x != 0)
            {
                // Left is along x; the building's depth runs along y.
                int x = right.x > 0 ? c.x - depth : c.x + extent.x;
                return new RectInt(x, c.y + offset, depth, width);
            }
            // Left is along y; the depth runs along x.
            int y = right.y > 0 ? c.y - depth : c.y + extent.y;
            return new RectInt(c.x + offset, y, width, depth);
        }
    }
}
