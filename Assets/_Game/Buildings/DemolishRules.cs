using System;

namespace PlanetHarvest.Buildings
{
    /// <summary>What the demolish mode aims at.</summary>
    public enum DemolishKind
    {
        None = 0,
        /// <summary>Grid building of the <see cref="BuildingLedger"/> (<see cref="DemolishTarget.Id"/>).</summary>
        Building = 1,
        /// <summary>Hopper or mast of a beam chain (<see cref="DemolishTarget.Line"/>, <see cref="DemolishTarget.Node"/>).</summary>
        BeamNode = 2,
        /// <summary>Robot of a fleet (<see cref="DemolishTarget.Fleet"/>, <see cref="DemolishTarget.Index"/>).</summary>
        Robot = 3,
        /// <summary>Construction module (<see cref="DemolishTarget.Id"/>).</summary>
        Module = 4,
        /// <summary>The water pump at the lake.</summary>
        Pump = 5,
        /// <summary>Something that can never be demolished (elevator, base pad): shown with its name and the lock.</summary>
        Protected = 6
    }

    /// <summary>Where the content of a demolished object goes.</summary>
    public enum ContentDestination
    {
        /// <summary>Nothing stored.</summary>
        None = 0,
        /// <summary>Everything fits into the backpack.</summary>
        Backpack = 1,
        /// <summary>The backpack takes what fits, the rest goes into a salvage capsule.</summary>
        BackpackAndCapsule = 2
    }

    /// <summary>
    /// Description of the aimed object in demolish mode: name, refund, where its content goes, or why it is locked.
    /// Display and guard only; the removal itself keeps using the existing functions (<c>BuildRules.Remove</c>,
    /// <c>BeamNetwork.TryRemoveNode</c>, <c>EarthMining.RemoveWithLoad</c>).
    /// </summary>
    public struct DemolishTarget
    {
        public DemolishKind Kind;
        /// <summary>Building id or module id.</summary>
        public int Id;
        /// <summary>Beam line and node index (0 = hopper).</summary>
        public int Line;
        public int Node;
        /// <summary>Robot fleet and index in it.</summary>
        public int Fleet;
        public int Index;
        /// <summary>Robots in the fleet when the target was described (guard against a second removal, <see cref="DemolishRules.StillValid"/>).</summary>
        public int ExpectedCount;
        /// <summary>Localization key of the name.</summary>
        public string NameKey;
        /// <summary>Credits paid back (100 % of the invested credits).</summary>
        public int Refund;
        /// <summary>Stored volume in <see cref="Mining.HarvestInventory"/> units (cm³, <c>HarvestInventory.CubicMetre</c> per m³).</summary>
        public long Content;
        public ContentDestination Destination;
        /// <summary>Localization key of the reason it cannot be demolished, or null.</summary>
        public string LockReason;
        public object LockArgument;
        /// <summary>Localization key of a consequence shown below the refund ("demolish.robotsStay" …), or null.</summary>
        public string NoteKey;
        public object NoteArgument;

        public bool Allowed => Kind != DemolishKind.None && LockReason == null;
    }

    /// <summary>
    /// Builds the <see cref="DemolishTarget"/> descriptions from primitives (pure, no scene objects). Volumes are in
    /// <see cref="Mining.HarvestInventory"/> units; <c>packRoom</c> is the volume the backpack still takes. Small integer
    /// arguments are boxed once and cached, so describing the aimed object every frame does not allocate.
    /// <para>Keys: <c>demolish.protected</c>, <c>demolish.robotsStay</c> (argument = robots), <c>demolish.ordersToBase</c>,
    /// <c>demolish.pumpSlower</c>, and the existing <c>beam.removeMastsFirst</c> (argument = masts).</para>
    /// </summary>
    public static class DemolishRules
    {
        public const string ProtectedKey = "demolish.protected";
        public const string RobotsStayKey = "demolish.robotsStay";
        public const string OrdersToBaseKey = "demolish.ordersToBase";
        public const string PumpSlowerKey = "demolish.pumpSlower";
        /// <summary>Existing key of <c>BeamNetwork.TryRemoveNode</c>.</summary>
        public const string RemoveMastsFirstKey = "beam.removeMastsFirst";

        private const int CachedBoxes = 256;
        private static readonly object[] boxes = CreateBoxes();

        private static object[] CreateBoxes()
        {
            var result = new object[CachedBoxes];
            for (int i = 0; i < result.Length; i++) result[i] = i;
            return result;
        }

        /// <summary>Boxed integer; cached for 0..255 (no allocation).</summary>
        public static object Box(int value) => value >= 0 && value < CachedBoxes ? boxes[value] : value;

        /// <summary>None for no content, Backpack when it fits the free room, otherwise backpack plus salvage capsule.</summary>
        public static ContentDestination Destination(long content, long packRoom)
        {
            if (content <= 0) return ContentDestination.None;
            return content <= Math.Max(0, packRoom) ? ContentDestination.Backpack : ContentDestination.BackpackAndCapsule;
        }

        /// <summary>
        /// A grid building of <paramref name="level"/>: refund = credits invested up to that level. Notes: a depot with
        /// <paramref name="dependentRobots"/> standing robots (they stay, limits drop), the workshop (open orders are
        /// delivered at the base), the pump hub (the pump gets slower). None for a null entry.
        /// </summary>
        public static DemolishTarget ForBuilding(int id, BuildingEntry entry, int level, long content, long packRoom, int dependentRobots)
        {
            if (entry == null) return default;
            var target = new DemolishTarget
            {
                Kind = DemolishKind.Building,
                Id = id,
                NameKey = entry.NameKey,
                Refund = entry.Invested(level),
                Content = Math.Max(0, content),
                Destination = Destination(content, packRoom)
            };
            switch (entry.Kind)
            {
                case BuildingKind.Depot:
                    if (dependentRobots > 0)
                    {
                        target.NoteKey = RobotsStayKey;
                        target.NoteArgument = Box(dependentRobots);
                    }
                    break;
                case BuildingKind.Workshop:
                    target.NoteKey = OrdersToBaseKey;
                    break;
                case BuildingKind.PumpHub:
                    target.NoteKey = PumpSlowerKey;
                    break;
            }
            return target;
        }

        /// <summary>
        /// A beam node: <paramref name="node"/> 0 is the hopper. A hopper whose chain still has masts is locked with
        /// <c>beam.removeMastsFirst</c> (argument = masts), like <c>BeamNetwork.TryRemoveNode</c>.
        /// </summary>
        public static DemolishTarget ForNode(int line, int node, bool isHopper, int mastsInChain, int refund, long content, long packRoom)
        {
            var target = new DemolishTarget
            {
                Kind = DemolishKind.BeamNode,
                Line = line,
                Node = node,
                NameKey = NameKey(isHopper ? "hopper" : "mast"),
                Refund = Math.Max(0, refund),
                Content = Math.Max(0, content),
                Destination = Destination(content, packRoom)
            };
            if (isHopper && mastsInChain > 0)
            {
                target.LockReason = RemoveMastsFirstKey;
                target.LockArgument = Box(mastsInChain);
            }
            return target;
        }

        /// <summary>Robot <paramref name="index"/> of <paramref name="fleet"/>, which holds <paramref name="count"/> robots now.</summary>
        public static DemolishTarget ForRobot(int fleet, int index, int count, string nameKey, int refund, long content, long packRoom) =>
            new DemolishTarget
            {
                Kind = DemolishKind.Robot,
                Fleet = fleet,
                Index = index,
                ExpectedCount = count,
                NameKey = nameKey,
                Refund = Math.Max(0, refund),
                Content = Math.Max(0, content),
                Destination = Destination(content, packRoom)
            };

        /// <summary>A construction module; <paramref name="lockReason"/> (null = free) comes from the construction rules.</summary>
        public static DemolishTarget ForModule(int id, string nameKey, int refund, string lockReason, object lockArgument) =>
            new DemolishTarget
            {
                Kind = DemolishKind.Module,
                Id = id,
                NameKey = nameKey,
                Refund = Math.Max(0, refund),
                LockReason = lockReason,
                LockArgument = lockReason != null ? lockArgument : null
            };

        /// <summary>The water pump with its tank.</summary>
        public static DemolishTarget ForPump(int refund, long tank, long packRoom) =>
            new DemolishTarget
            {
                Kind = DemolishKind.Pump,
                NameKey = NameKey("pump"),
                Refund = Math.Max(0, refund),
                Content = Math.Max(0, tank),
                Destination = Destination(tank, packRoom)
            };

        /// <summary>An object that is never demolished (elevator, base pad): name and the lock <c>demolish.protected</c>.</summary>
        public static DemolishTarget Protected(string nameKey) =>
            new DemolishTarget { Kind = DemolishKind.Protected, NameKey = nameKey, LockReason = ProtectedKey };

        /// <summary>
        /// Whether a described target may still be removed: false for nothing, and for a robot when its fleet's count
        /// changed since (another removal came first) or the index left the fleet. Other kinds stay valid; their removal
        /// functions check existence themselves.
        /// </summary>
        public static bool StillValid(in DemolishTarget target, int currentRobotCount)
        {
            switch (target.Kind)
            {
                case DemolishKind.None:
                    return false;
                case DemolishKind.Robot:
                    return currentRobotCount == target.ExpectedCount && target.Index >= 0 && target.Index < currentRobotCount;
                default:
                    return true;
            }
        }

        private static string NameKey(string id) =>
            BuildingCatalog.TryGet(id, out var entry) ? entry.NameKey : "building." + id;
    }
}
