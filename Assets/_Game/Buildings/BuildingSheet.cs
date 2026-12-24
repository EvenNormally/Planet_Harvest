using PlanetHarvest.Logistics;

namespace PlanetHarvest.Buildings
{
    /// <summary>Colour of a status sentence in the building window and the aim hint.</summary>
    public enum SheetTone { Good, Idle, Warning, Stopped }

    /// <summary>What the button next to the status sentence does.</summary>
    public enum SheetFix
    {
        None,
        /// <summary>Lowers a building without support.</summary>
        Lower,
        SwitchOn,
        /// <summary>Starts the mast tool with this device as the target: something has to flow in.</summary>
        LinkIn,
        /// <summary>Starts the mast tool with this device as the source: something has to flow out.</summary>
        LinkOut,
        /// <summary>Shows the device with its lines on the world map.</summary>
        Links,
        /// <summary>Goes to the face of the device, where the missing thing is set (sorting rules, drone routes, silo).</summary>
        Part,
        Move,
        /// <summary>Opens the build plan.</summary>
        Build,
        /// <summary>Empties the store into the backpack.</summary>
        Take
    }

    /// <summary>Main action of a device: the highlighted button, also on E inside the window.</summary>
    public enum SheetAction { None, Store, Take, Survey, Teleport, Fill, StartStop }

    /// <summary>The face of a device: the one large part its window shows. Every device has one; None is only "no device".</summary>
    public enum SheetPart
    {
        None, Vehicles, Robots, Sorting, Routes, Teleports, Junction, Storage, Merging, Dock, Collect,
        /// <summary>Ball tank, pumps, pump hub.</summary>
        Tank, Pump, Hub,
        /// <summary>Drone receiver, hangar, survey station.</summary>
        Receiver, Hangar, Survey,
        /// <summary>Collecting funnel, any other mast of a chain.</summary>
        Funnel, Route,
        /// <summary>Everything without a face of its own.</summary>
        Plain
    }

    /// <summary>One status sentence: localization key with up to three arguments, its colour and the way out.</summary>
    public readonly struct SheetStatus
    {
        public readonly SheetTone Tone;
        public readonly string Key;
        public readonly SheetFix Fix;
        public readonly object A, B, C;

        public SheetStatus(SheetTone tone, string key, SheetFix fix = SheetFix.None, object a = null, object b = null, object c = null)
        {
            Tone = tone;
            Key = key;
            Fix = fix;
            A = a;
            B = b;
            C = c;
        }
    }

    /// <summary>State of a grid building as far as its status sentence needs it (volumes in m³).</summary>
    public struct BuildingFacts
    {
        public BuildingKind Kind;
        public bool Moving, SupportLost, SwitchedOff;
        public float SupportShare;
        public long Stored, Capacity;
        /// <summary>Chains (or drone routes) that deliver into it, and chains that draw from it.</summary>
        public int In, Out;
        /// <summary>At least one of the drawing chains takes material or would (<see cref="BeamLinks.Healthy"/>).</summary>
        public bool OutWorks;
        public PumpStatus Pump;
        public float Rate;
        public long BodyRemaining;
        /// <summary>Sorter: outlet whose material no chain takes (-1 = none), and that material's name.</summary>
        public int StuckOutlet;
        public string StuckMaterial;
        /// <summary>Sorter: it divides by a ratio instead of sorting.</summary>
        public bool Splits;
        /// <summary>Drone sender: localization key of what keeps its route from running, or null.</summary>
        public string Problem;
        /// <summary>Workshop: open orders; depot: robots; pump hub: pumps; drone sender: drones under way.</summary>
        public int Count;
        /// <summary>Depot: robots at work; pump hub: extra rate in percent.</summary>
        public int Working;
        /// <summary>Silo: its material is not chosen yet, or another material still lies in it.</summary>
        public bool NoMaterial, ForeignRest;
        /// <summary>Ready-made line of a system with its own status text (hangar).</summary>
        public string Line;
    }

    /// <summary>State of one chain as its hopper and masts show it.</summary>
    public struct ChainFacts
    {
        public int Masts, Sources, HealthySources;
        public bool HasTarget, Connected, TargetFull, Replica;
        public bool Broken;
        public float BreakDistance, BreakRange;
        public float Rate;
        public long Hopper, HopperCapacity;
    }

    /// <summary>State of one mining robot.</summary>
    public struct RobotFacts
    {
        public bool Stopped, Working, Full, Finished, NoTaker;
        public float Progress;
        public long Stored, Capacity;
        public int Out;
        /// <summary>Phase text of the robot (finished with a rest, backlog of a material …).</summary>
        public string Phase;
    }

    /// <summary>
    /// What the one window of every building says and offers (ENTSCHEIDUNGEN.md #246). Pure: the same rules feed the
    /// window, the aim hint and the tests. The order of the checks is the order in which a player has to fix things:
    /// being moved, no ground, switched off, then what the building itself lacks.
    /// </summary>
    public static class BuildingSheet
    {
        public static SheetStatus Status(in BuildingFacts f)
        {
            if (f.Moving) return new SheetStatus(SheetTone.Warning, "sheet.moving");
            if (f.SupportLost) return new SheetStatus(SheetTone.Stopped, "sheet.noSupport", SheetFix.Lower, f.SupportShare * 100);
            if (f.SwitchedOff) return new SheetStatus(SheetTone.Stopped, "sheet.off", SheetFix.SwitchOn);
            switch (f.Kind)
            {
                case BuildingKind.ShorePump:
                case BuildingKind.FloatPump:
                case BuildingKind.SuctionTower: return Pump(f);
                case BuildingKind.Silo when f.NoMaterial: return new SheetStatus(SheetTone.Stopped, "sheet.silo.choose", SheetFix.Part);
                case BuildingKind.Silo when f.ForeignRest: return new SheetStatus(SheetTone.Warning, "sheet.silo.rest", SheetFix.Take);
                case BuildingKind.Buffer:
                case BuildingKind.Silo:
                case BuildingKind.GreatStore:
                case BuildingKind.Merger:
                case BuildingKind.BallTank:
                case BuildingKind.DroneReceiver: return Store(f);
                case BuildingKind.Sorter:
                    if (f.Out == 0) return new SheetStatus(SheetTone.Stopped, "sheet.sorter.noOut", SheetFix.LinkOut);
                    if (f.StuckOutlet == SorterRules.NoOutlet)
                        return new SheetStatus(SheetTone.Warning, "sheet.sorter.unnamed", SheetFix.None, f.StuckMaterial);
                    if (f.StuckOutlet >= 0)
                        return new SheetStatus(SheetTone.Warning, "sheet.sorter.stuck", SheetFix.LinkOut, (char)('A' + f.StuckOutlet), f.StuckMaterial);
                    if (f.In == 0 && f.Stored == 0) return new SheetStatus(SheetTone.Idle, "sheet.noIn", SheetFix.LinkIn);
                    return f.Stored == 0 ? new SheetStatus(SheetTone.Idle, "sheet.waiting") : new SheetStatus(SheetTone.Good,
                        f.Splits ? "sheet.sorter.splits" : "sheet.sorter.runs", SheetFix.None, f.Stored);
                case BuildingKind.DroneSender:
                    if (f.Problem != null) return new SheetStatus(SheetTone.Stopped, f.Problem, SheetFix.Part);
                    if (f.In == 0 && f.Stored == 0 && f.Count == 0) return new SheetStatus(SheetTone.Idle, "sheet.noIn", SheetFix.LinkIn);
                    return f.Count > 0 ? new SheetStatus(SheetTone.Good, "sheet.sender.away", SheetFix.None, f.Count, f.Stored)
                        : new SheetStatus(SheetTone.Idle, "sheet.sender.loading", SheetFix.None, f.Stored);
                case BuildingKind.Workshop:
                    return f.Count > 0 ? new SheetStatus(SheetTone.Good, "sheet.workshop.busy", SheetFix.None, f.Count)
                        : new SheetStatus(SheetTone.Idle, "sheet.workshop.free");
                case BuildingKind.Depot:
                    if (f.Count == 0) return new SheetStatus(SheetTone.Idle, "sheet.depot.none", SheetFix.Build);
                    return new SheetStatus(f.Working == f.Count ? SheetTone.Good : SheetTone.Warning, "sheet.depot.robots",
                        SheetFix.None, f.Working, f.Count);
                case BuildingKind.PumpHub:
                    return f.Count == 0 ? new SheetStatus(SheetTone.Idle, "sheet.hub.none", SheetFix.Build)
                        : new SheetStatus(SheetTone.Good, "sheet.hub.boosts", SheetFix.None, f.Count, f.Working);
                case BuildingKind.Hangar:
                    return string.IsNullOrEmpty(f.Line) ? new SheetStatus(SheetTone.Idle, "sheet.hangar.ready")
                        : new SheetStatus(SheetTone.Good, "sheet.line", SheetFix.None, f.Line);
                case BuildingKind.Survey: return new SheetStatus(SheetTone.Good, "sheet.survey.ready");
                case BuildingKind.Teleporter: return new SheetStatus(SheetTone.Good, "sheet.teleporter.ready");
                case BuildingKind.CargoDock: return Dock(f);
                case BuildingKind.CollectorStation:
                    if (f.Problem != null) return new SheetStatus(SheetTone.Warning, f.Problem, f.Out == 0 ? SheetFix.LinkOut : SheetFix.Take, f.Stored);
                    if (f.Count > 0) return new SheetStatus(SheetTone.Good, "sheet.collector.flying", SheetFix.None, f.Count, f.Working);
                    return new SheetStatus(SheetTone.Idle, "sheet.collector.waiting", SheetFix.None, f.Working);
                default: return new SheetStatus(SheetTone.Good, "sheet.works");
            }
        }

        private static SheetStatus Pump(in BuildingFacts f)
        {
            switch (f.Pump)
            {
                case PumpStatus.Pumping:
                    return f.Out == 0 ? new SheetStatus(SheetTone.Warning, "sheet.pump.ownTank", SheetFix.LinkOut, f.Rate)
                        : new SheetStatus(SheetTone.Good, "sheet.pump.runs", SheetFix.None, f.Rate, f.BodyRemaining);
                case PumpStatus.Full:
                    return f.Out == 0 ? new SheetStatus(SheetTone.Stopped, "sheet.pump.fullNoBeam", SheetFix.LinkOut)
                        : new SheetStatus(SheetTone.Warning, "sheet.pump.fullBeam", SheetFix.Links);
                case PumpStatus.OutOfReach: return new SheetStatus(SheetTone.Stopped, "sheet.pump.tooDeep", SheetFix.Move);
                case PumpStatus.NoWater: return new SheetStatus(SheetTone.Stopped, "sheet.pump.noWater", SheetFix.Move);
                case PumpStatus.Empty: return new SheetStatus(SheetTone.Idle, "sheet.pump.empty", SheetFix.Move);
                case PumpStatus.Reserved: return new SheetStatus(SheetTone.Idle, "sheet.pump.reserved", SheetFix.None);
                default: return new SheetStatus(SheetTone.Stopped, "sheet.off", SheetFix.SwitchOn);
            }
        }

        private static SheetStatus Store(in BuildingFacts f)
        {
            if (f.Capacity > 0 && f.Stored >= f.Capacity)
                return f.Out == 0 ? new SheetStatus(SheetTone.Stopped, "sheet.store.fullNoBeam", SheetFix.LinkOut)
                    : new SheetStatus(SheetTone.Warning, "sheet.store.fullBeam", SheetFix.Links);
            bool through = f.Kind == BuildingKind.Merger;
            if (f.In == 0 && f.Stored == 0)
                return f.Kind == BuildingKind.DroneReceiver ? new SheetStatus(SheetTone.Idle, "sheet.receiver.noRoute")
                    : new SheetStatus(SheetTone.Idle, through ? "sheet.noIn" : "sheet.store.empty", SheetFix.LinkIn);
            if (through && f.Out == 0) return new SheetStatus(SheetTone.Warning, "sheet.noOut", SheetFix.LinkOut);
            if (f.Out > 0 && !f.OutWorks) return new SheetStatus(SheetTone.Warning, "sheet.outBlocked", SheetFix.Links);
            return f.Stored == 0 ? new SheetStatus(SheetTone.Idle, "sheet.waiting")
                : new SheetStatus(SheetTone.Good, "sheet.store.holds", SheetFix.None, f.Stored, f.Capacity);
        }

        /// <summary>Hopper and masts: the first thing missing along the chain, from its end back to its sources.</summary>
        public static SheetStatus Status(in ChainFacts f)
        {
            if (f.Masts == 0) return new SheetStatus(SheetTone.Stopped, "sheet.chain.noMast", SheetFix.Build);
            if (!f.HasTarget) return new SheetStatus(SheetTone.Stopped, "sheet.chain.noTarget", SheetFix.LinkOut);
            if (f.Broken)
                return float.IsNaN(f.BreakDistance) || float.IsInfinity(f.BreakDistance)
                    ? new SheetStatus(SheetTone.Stopped, "sheet.chain.offline", SheetFix.LinkOut)
                    : new SheetStatus(SheetTone.Stopped, "sheet.chain.broken", SheetFix.Build, f.BreakDistance, f.BreakRange);
            if (f.TargetFull) return new SheetStatus(SheetTone.Warning, "sheet.chain.targetFull", SheetFix.Links);
            if (f.Sources == 0 && f.Hopper == 0) return new SheetStatus(SheetTone.Idle, "sheet.chain.noSource", SheetFix.LinkIn);
            if (f.Sources > 0 && f.HealthySources == 0) return new SheetStatus(SheetTone.Warning, "sheet.chain.sourcesBlocked", SheetFix.Links);
            // A guest's replica never steps the chain: no throughput, only that it stands complete.
            if (f.Replica) return new SheetStatus(SheetTone.Good, "sheet.chain.complete");
            return f.Rate >= .5f ? new SheetStatus(SheetTone.Good, "sheet.chain.runs", SheetFix.None, f.Rate)
                : new SheetStatus(SheetTone.Idle, "sheet.chain.waits");
        }

        public static SheetStatus Status(in RobotFacts f)
        {
            if (f.Finished) return new SheetStatus(SheetTone.Idle, "sheet.robot.done", SheetFix.Move, f.Phase);
            if (f.Full) return f.Out == 0 ? new SheetStatus(SheetTone.Stopped, "sheet.robot.fullNoBeam", SheetFix.LinkOut)
                : new SheetStatus(SheetTone.Warning, "sheet.robot.fullBeam", SheetFix.Links);
            if (f.Stopped) return new SheetStatus(SheetTone.Stopped, "sheet.robot.stopped", SheetFix.SwitchOn);
            if (f.Out == 0) return new SheetStatus(SheetTone.Warning, "sheet.robot.noBeam", SheetFix.LinkOut, f.Progress * 100);
            return new SheetStatus(SheetTone.Good, "sheet.robot.works", SheetFix.None, f.Progress * 100);
        }

        // ------------------------------------------------------------------ what a building offers

        /// <summary>Localization keys of a build plan id: what it is for, and what its ports take and give.</summary>
        public static string PurposeKey(string id) => "building." + id + ".purpose";
        public static string PortsKey(string id) => "building." + id + ".ports";

        /// <summary>The backpack can be emptied into it.</summary>
        public static bool Stores(BuildingKind kind) => StorageRules.IsStore(kind) || kind == BuildingKind.Merger ||
            kind == BuildingKind.DroneReceiver || kind == BuildingKind.BallTank;

        /// <summary>Its content can be taken into the backpack.</summary>
        public static bool Hands(BuildingKind kind) => Stores(kind) || PumpRules.IsPump(kind) || kind == BuildingKind.CollectorStation;

        public static SheetAction Main(BuildingKind kind)
        {
            if (Stores(kind)) return SheetAction.Store;
            if (PumpRules.IsPump(kind) || kind == BuildingKind.CollectorStation) return SheetAction.Take;
            return kind == BuildingKind.Survey ? SheetAction.Survey : kind == BuildingKind.Teleporter ? SheetAction.Teleport : SheetAction.None;
        }

        /// <summary>The backpack holds something this store takes (the ball tank water, the others the program's materials).</summary>
        public static bool Wants(BuildingKind kind, Progression.FreightProgram program, Mining.HarvestInventory pack)
        {
            if (pack == null || !Stores(kind)) return false;
            if (kind == BuildingKind.BallTank) return pack.AmountOf(Mining.MaterialId.Water) > 0;
            for (int m = 1; m < Mining.HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((Mining.MaterialId)m) > 0 && BufferRules.Takes(program, (Mining.MaterialId)m)) return true;
            return false;
        }

        public static SheetAction Second(BuildingKind kind) => Stores(kind) ? SheetAction.Take : SheetAction.None;

        /// <summary>Works by itself and can therefore be switched off (the others only act when asked).</summary>
        public static bool Switchable(BuildingKind kind) => PumpRules.IsPump(kind) || Stores(kind) || kind == BuildingKind.Hangar ||
            kind == BuildingKind.Sorter || kind == BuildingKind.DroneSender || kind == BuildingKind.CargoDock || kind == BuildingKind.CollectorStation;

        /// <summary>The face a building shows in its window.</summary>
        public static SheetPart Part(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop: return SheetPart.Vehicles;
                case BuildingKind.Depot: return SheetPart.Robots;
                case BuildingKind.Sorter: return SheetPart.Sorting;
                case BuildingKind.Merger: return SheetPart.Merging;
                case BuildingKind.DroneSender: return SheetPart.Routes;
                case BuildingKind.Teleporter: return SheetPart.Teleports;
                case BuildingKind.Buffer:
                case BuildingKind.Silo:
                case BuildingKind.GreatStore: return SheetPart.Storage;
                case BuildingKind.CargoDock: return SheetPart.Dock;
                case BuildingKind.CollectorStation: return SheetPart.Collect;
                case BuildingKind.BallTank: return SheetPart.Tank;
                case BuildingKind.ShorePump:
                case BuildingKind.FloatPump:
                case BuildingKind.SuctionTower: return SheetPart.Pump;
                case BuildingKind.PumpHub: return SheetPart.Hub;
                case BuildingKind.DroneReceiver: return SheetPart.Receiver;
                case BuildingKind.Hangar: return SheetPart.Hangar;
                case BuildingKind.Survey: return SheetPart.Survey;
                default: return SheetPart.Plain;
            }
        }

        /// <summary>Chains can end at it.</summary>
        public static bool HasInlet(BuildingKind kind) => StorageRules.IsStore(kind) || kind == BuildingKind.Merger ||
            kind == BuildingKind.BallTank || kind == BuildingKind.Sorter || kind == BuildingKind.DroneSender || kind == BuildingKind.CargoDock;

        /// <summary>Number of outlets chains can draw from (sorter A/B/C, stores by level, every other source one).</summary>
        public static int Outlets(Building building) => building == null || !HasOutlet(building.Kind) ? 0
            : building.Kind == BuildingKind.Sorter ? SorterRules.Outlets
            : StorageRules.IsStore(building.Kind) ? StorageRules.Outputs(building.Kind, building.Level)
            : building.Kind == BuildingKind.CargoDock ? DockRules.Ports(building.Level)
            : building.Kind == BuildingKind.CollectorStation ? CollectorRules.Outlets(building.Level) : 1;

        /// <summary>Chains can draw from it.</summary>
        public static bool HasOutlet(BuildingKind kind) => Hands(kind) || kind == BuildingKind.Sorter || kind == BuildingKind.CargoDock;

        /// <summary>
        /// Cargo dock (#305): <see cref="BuildingFacts.Line"/> names the vehicle on the pad (empty = none), <see cref="BuildingFacts.Count"/>
        /// is 1 while it loads, <see cref="BuildingFacts.NoMaterial"/> means the transfer is blocked, <see cref="BuildingFacts.ForeignRest"/>
        /// that nothing is left to move.
        /// </summary>
        private static SheetStatus Dock(in BuildingFacts f)
        {
            bool load = f.Count == 1;
            if (string.IsNullOrEmpty(f.Line))
                return new SheetStatus(SheetTone.Idle, load ? "sheet.dock.waitLoad" : "sheet.dock.waitUnload", SheetFix.None, f.Stored);
            if (f.ForeignRest) return new SheetStatus(SheetTone.Good, load ? "sheet.dock.loaded" : "sheet.dock.unloaded", SheetFix.None, f.Line);
            if (f.NoMaterial)
                return load ? new SheetStatus(SheetTone.Warning, "sheet.dock.empty", SheetFix.LinkIn, f.Line)
                    : new SheetStatus(SheetTone.Warning, "sheet.dock.full", SheetFix.LinkOut, f.Line);
            return new SheetStatus(SheetTone.Good, load ? "sheet.dock.loading" : "sheet.dock.unloading", SheetFix.None, f.Line, f.Rate);
        }
    }
}
