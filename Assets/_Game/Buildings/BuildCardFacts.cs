using System;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>What a number on a build card measures (bar comparison happens per kind within one category).</summary>
    public enum FactKind
    {
        /// <summary>Footprint: <see cref="CardFact.Value"/> × <see cref="CardFact.Value2"/> metres.</summary>
        Size = 0,
        /// <summary>Work or kept-free area: <see cref="CardFact.Value"/> × <see cref="CardFact.Value2"/> metres.</summary>
        Area = 1,
        /// <summary>Throughput in m³ per minute.</summary>
        Rate = 2,
        /// <summary>Reach in metres; <see cref="float.PositiveInfinity"/> = planet-wide (only in upgrade facts).</summary>
        Range = 3,
        /// <summary>Storage in m³.</summary>
        Capacity = 4,
        /// <summary>A number of things (allowed buildings, robots, drones, finds).</summary>
        Count = 5,
        /// <summary>Speed in metres per second.</summary>
        Speed = 6,
        /// <summary>Depth in metres.</summary>
        Depth = 7,
        /// <summary>Height a construction module climbs (ramp, stairs) in metres.</summary>
        Rise = 8,
        /// <summary>Radius in metres.</summary>
        Radius = 9,
        /// <summary>Height of a construction module in metres (added after the agreed list: modules without a rise).</summary>
        Height = 10
    }

    /// <summary>One number of a build card: value with unit, label and the length of its comparison bar.</summary>
    public readonly struct CardFact
    {
        public readonly FactKind Kind;
        public readonly float Value;
        /// <summary>Second dimension for <see cref="FactKind.Size"/> and <see cref="FactKind.Area"/> ("a × b m"), else 0.</summary>
        public readonly float Value2;
        /// <summary>Localization key of the unit ("unit.m", "unit.m3", "unit.m3min", "unit.count", "unit.ms").</summary>
        public readonly string UnitKey;
        /// <summary>Localization key of the label ("fact.range", "fact.drones" …): several facts share a kind.</summary>
        public readonly string LabelKey;
        /// <summary>0..1 relative to the largest value of this kind in the same category; 0 = no bar.</summary>
        public readonly float Share;

        public CardFact(FactKind kind, float value, float value2, string unitKey, string labelKey, float share)
        {
            Kind = kind;
            Value = value;
            Value2 = value2;
            UnitKey = unitKey;
            LabelKey = labelKey;
            Share = share;
        }

        /// <summary>Compared quantity: the area for sizes and areas, else the value.</summary>
        public float Measure => Kind == FactKind.Size || Kind == FactKind.Area ? Value * Value2 : Value;

        public bool HasBar => Share > 0;

        internal CardFact WithShare(float share) => new CardFact(Kind, Value, Value2, UnitKey, LabelKey, share);

        public override string ToString() => $"{LabelKey} {Value}{(Value2 != 0 ? " x " + Value2 : string.Empty)} {UnitKey} ({Share:0.00})";
    }

    /// <summary>One number that changes with an upgrade: "now → next".</summary>
    public readonly struct UpgradeFact
    {
        public readonly FactKind Kind;
        public readonly float Now;
        /// <summary>Value after the upgrade; <see cref="float.PositiveInfinity"/> = planet-wide (hangar level 3 range).</summary>
        public readonly float Next;
        public readonly string UnitKey;
        public readonly string LabelKey;

        public UpgradeFact(FactKind kind, float now, float next, string unitKey, string labelKey)
        {
            Kind = kind;
            Now = now;
            Next = next;
            UnitKey = unitKey;
            LabelKey = labelKey;
        }

        public override string ToString() => $"{LabelKey} {Now} -> {Next} {UnitKey}";
    }

    /// <summary>
    /// Current state the card numbers depend on. The default value is valid: Mk I, no contracts, code tables for the
    /// robot. Values that live in ScriptableObject settings are read from the references; a null reference gives 0 for
    /// the numbers that need it (the fact stays in place, without a bar).
    /// <para>Filling it in the scene (UI step), once per panel open or when the source changes, never per frame:
    /// <c>BeamTier = miner.Beams.License</c>; <c>CompletedContracts = miner.Elevator.Freight.CompletedContracts</c>;
    /// <c>Beam = miner.Beams.Settings</c> (or <c>miner.Elevator.BeamSettings</c>); <c>Water = miner.Elevator.WaterSettings</c>; <c>Precision = miner.Precision.Spec</c> (the precision fleet's spec), or a
    /// cached <c>RobotCatalog.From(miner.Elevator.RobotSettings)</c> – never call <c>From</c> per frame, it allocates.</para>
    /// </summary>
    public struct CardContext
    {
        /// <summary>Owned beam licence tier (0 = Mk I): hopper and mast numbers.</summary>
        public int BeamTier;
        /// <summary>Completed contracts: allowed field teleporters.</summary>
        public int CompletedContracts;
        /// <summary>Mk I beam values (range, port range, step seconds, hopper size).</summary>
        public BeamSettings Beam;
        /// <summary>Water settings (nominal volumes); the pump numbers come from <see cref="PumpRules"/> and the catalogue.</summary>
        public WaterSettings Water;
        /// <summary>Precision robot with the asset's tuning; null = <see cref="RobotCatalog.Precision"/>.</summary>
        public RobotSpec Precision;
    }

    /// <summary>
    /// The 2–3 key numbers of every build panel entry (card) and the numbers an upgrade changes (detail pane). Pure: every
    /// number comes from the rule classes and catalogs (<see cref="BuildingCatalog"/>, <see cref="BufferRules"/>,
    /// <see cref="DepotRules"/>, <see cref="PumpHubRules"/>, <see cref="HangarTiers"/>, <see cref="SurveyFinds"/>,
    /// <see cref="BeamTiers"/>, <see cref="RobotCatalog"/>, <see cref="ConstructionCatalog"/>) or the settings in the
    /// <see cref="CardContext"/>; this class holds no balancing values. Grid building cards describe level 1 (what is
    /// being placed); upgrades go through <see cref="Upgrade"/>. No allocation (callers pass the arrays).
    /// <para>Bars: <see cref="CardFact.Share"/> = measure / largest measure of the same kind among the entries of the same
    /// panel category (construction modules form one group of their own). Equal maxima all get a full bar (hopper and
    /// mast share the beam range, buffer and sorter the 4 × 4 m footprint).</para>
    /// </summary>
    public static class BuildCardFacts
    {
        /// <summary>Most facts a card has.</summary>
        public const int MaxFacts = 3;
        /// <summary>Most facts an upgrade has (hangar: drones, rate, range, speed).</summary>
        public const int MaxUpgradeFacts = 4;

        public const string UnitMetre = "unit.m", UnitCubicMetre = "unit.m3", UnitRate = "unit.m3min", UnitCount = "unit.count",
            UnitSpeed = "unit.ms";

        public const string LabelSize = "fact.size", LabelRate = "fact.rate", LabelRange = "fact.range",
            LabelPortRange = "fact.portRange", LabelWaiting = "fact.waiting", LabelHopper = "fact.hopper", LabelCapacity = "fact.capacity",
            LabelIntake = "fact.intake", LabelExit = "fact.exit", LabelBay = "fact.bay", LabelArea = "fact.area",
            LabelRadius = "fact.radius", LabelFinds = "fact.finds", LabelLimit = "fact.limit",
            LabelRobotLimit = "fact.robotLimit", LabelSweeperLimit = "fact.sweeperLimit", LabelTank = "fact.tank",
            LabelLoad = "fact.load", LabelCoupling = "fact.coupling", LabelOutlets = "fact.outlets", LabelInputs = "fact.inputs", LabelDrones = "fact.drones", LabelSpeed = "fact.speed", LabelHeight = "fact.height",
            LabelRise = "fact.rise", LabelHoverHeight = "fact.hoverHeight", LabelTransfer = "fact.transfer";

        /// <summary>Upgrade line of the beam licence (<see cref="BuildingCatalog.UpgradeLines"/>).</summary>
        public const string BeamLine = "beam";

        private const int KindCount = 11;
        private static readonly CardFact[] scratch = new CardFact[MaxFacts];
        private static float[] moduleMax;

        // ------------------------------------------------------------------ cards

        /// <summary>
        /// Writes the card facts of an entry (building catalog id or construction module id) in display order and returns
        /// their number (2..3, at most <paramref name="into"/>.Length; 0 for unknown ids).
        /// </summary>
        public static int Fill(string entryId, in CardContext context, CardFact[] into)
        {
            if (into == null || into.Length == 0 || string.IsNullOrEmpty(entryId)) return 0;
            int count = Raw(entryId, context, into);
            if (count == 0) return 0;
            bool building = BuildingCatalog.TryGet(entryId, out var entry);
            for (int i = 0; i < count; i++)
            {
                float max = building ? CategoryMax(entry.Category, into[i].Kind, context) : ModuleMax(into[i].Kind);
                into[i] = into[i].WithShare(Share(into[i].Measure, max));
            }
            return count;
        }

        /// <summary>Bar length of a measure against the largest one (0 without a positive maximum).</summary>
        public static float Share(float measure, float max)
        {
            if (float.IsNaN(measure) || float.IsNaN(max) || !(max > 0) || !(measure > 0)) return 0;
            if (float.IsPositiveInfinity(max)) return float.IsPositiveInfinity(measure) ? 1 : 0;
            return Mathf.Clamp01(measure / max);
        }

        private static float CategoryMax(BuildingCategory category, FactKind kind, in CardContext context)
        {
            float max = 0;
            var entries = BuildingCatalog.Entries;
            for (int e = 0; e < entries.Count; e++)
            {
                if (entries[e].Category != category) continue;
                int count = Raw(entries[e].Id, context, scratch);
                for (int i = 0; i < count; i++)
                    if (scratch[i].Kind == kind && !float.IsNaN(scratch[i].Measure)) max = Math.Max(max, scratch[i].Measure);
            }
            return max;
        }

        /// <summary>Largest measure per kind over every construction module (computed once; the catalog is static).</summary>
        private static float ModuleMax(FactKind kind)
        {
            if (moduleMax == null)
            {
                var max = new float[KindCount];
                foreach (var module in ConstructionCatalog.Entries)
                {
                    int count = ModuleFacts(module, scratch);
                    for (int i = 0; i < count; i++)
                    {
                        int k = (int)scratch[i].Kind;
                        if (!float.IsNaN(scratch[i].Measure)) max[k] = Math.Max(max[k], scratch[i].Measure);
                    }
                }
                moduleMax = max;
            }
            int index = (int)kind;
            return index >= 0 && index < moduleMax.Length ? moduleMax[index] : 0;
        }

        /// <summary>Facts without bars (share 0).</summary>
        private static int Raw(string id, in CardContext c, CardFact[] into)
        {
            if (!BuildingCatalog.TryGet(id, out var entry))
                return ConstructionCatalog.TryGet(id, out ModuleEntry module) ? ModuleFacts(module, into) : 0;
            int n = 0;
            int tier = BeamTiers.Clamp(c.BeamTier);
            switch (id)
            {
                case "hopper":
                case "waterbeam":
                    Put(into, ref n, FactKind.Rate, BeamRate(c, tier, id == "waterbeam"), 0, UnitRate, LabelRate);
                    Put(into, ref n, FactKind.Range, BeamRange(c, tier), 0, UnitMetre, LabelRange);
                    Put(into, ref n, FactKind.Capacity, BeamHopper(c, tier), 0, UnitCubicMetre, LabelHopper);
                    break;
                case "route":
                case "mast":
                    Put(into, ref n, FactKind.Range, BeamRange(c, tier), 0, UnitMetre, LabelRange);
                    Put(into, ref n, FactKind.Rate, BeamRate(c, tier), 0, UnitRate, LabelRate);
                    Put(into, ref n, FactKind.Range, BeamPortRange(c, tier), 0, UnitMetre, LabelPortRange);
                    break;
                case "hovernode":
                    // Always Mk IV (#197): its reach, pace and the 12 m it may float above the ground.
                    Put(into, ref n, FactKind.Range, BeamRange(c, BeamTiers.MkIV), 0, UnitMetre, LabelRange);
                    Put(into, ref n, FactKind.Rate, BeamRate(c, BeamTiers.MkIV), 0, UnitRate, LabelRate);
                    Put(into, ref n, FactKind.Range, BeamTiers.HoverMaxHeight, 0, UnitMetre, LabelHoverHeight);
                    break;
                case "workshop":
                    PutSize(into, ref n, entry);
                    if (entry.HasReserved)
                        Put(into, ref n, FactKind.Area, entry.Reserved.y * SurfaceGrid.CellSize, entry.Reserved.x * SurfaceGrid.CellSize,
                            UnitMetre, LabelExit);
                    // The bay inside the hall that builds the hover vehicles (heavy ones are assembled in front of it).
                    Put(into, ref n, FactKind.Area, WorkshopLayout.BayXMax - WorkshopLayout.BayXMin,
                        WorkshopLayout.BayZMax - WorkshopLayout.BayZMin, UnitMetre, LabelBay);
                    break;
                case "robot":
                    PutRobot(into, ref n, c.Precision ?? RobotCatalog.Precision);
                    break;
                case "sweeper":
                    PutRobot(into, ref n, RobotCatalog.Sweeper);
                    break;
                case "giant":
                    PutRobot(into, ref n, RobotCatalog.Giant);
                    break;
                case "survey":
                    Put(into, ref n, FactKind.Radius, SurveyRadius(0), 0, UnitMetre, LabelRadius);
                    Put(into, ref n, FactKind.Count, SurveyMarks(0), 0, UnitCount, LabelFinds);
                    PutSize(into, ref n, entry);
                    break;
                case "silo":
                case "greatstore":
                    Put(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(0)), 0, UnitCubicMetre, LabelCapacity);
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Count, StorageRules.Inputs(entry.Kind, 0), 0, UnitCount, LabelInputs);
                    break;
                case "dock":
                    Put(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(0)), 0, UnitCubicMetre, LabelCapacity);
                    Put(into, ref n, FactKind.Rate, DockRules.Rate(0) * 60, 0, UnitRate, LabelTransfer);
                    PutSize(into, ref n, entry);
                    break;
                case "buffer":
                    Put(into, ref n, FactKind.Capacity, CubicMetres(BufferRules.Capacity(0)), 0, UnitCubicMetre, LabelCapacity);
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Radius, BufferRules.IntakeRadius, 0, UnitMetre, LabelIntake);
                    break;
                case "teleporter":
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Count, TeleporterRules.Limit(c.CompletedContracts), 0, UnitCount, LabelLimit);
                    break;
                case "depot":
                    Put(into, ref n, FactKind.Count, DepotRules.Limit(DepotRobot.Precision, 0), 0, UnitCount, LabelRobotLimit);
                    PutSize(into, ref n, entry);
                    break;
                case "pump":
                case "floatpump":
                case "suctiontower":
                    Put(into, ref n, FactKind.Rate, PumpRules.CubicMetresPerMinute(entry.Kind, 0), 0, UnitRate, LabelRate);
                    Put(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(0)), 0, UnitCubicMetre, LabelTank);
                    Put(into, ref n, FactKind.Range, PumpRules.Reach(entry.Kind), 0, UnitMetre, LabelIntake);
                    break;
                case "balltank":
                    Put(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(0)), 0, UnitCubicMetre, LabelCapacity);
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Count, PumpRules.TankInputs, 0, UnitCount, LabelInputs);
                    break;
                case "pumphub":
                    Put(into, ref n, FactKind.Rate, PumpRate(c, 0), 0, UnitRate, LabelRate);
                    PutSize(into, ref n, entry);
                    break;
                case "sorter":
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Count, SorterRules.Outlets, 0, UnitCount, LabelOutlets);
                    Put(into, ref n, FactKind.Capacity, SorterRules.BufferCubicMetres, 0, UnitCubicMetre, LabelWaiting);
                    break;
                case "dronesender":
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Count, CourierRules.DronesOf(0), 0, UnitCount, LabelDrones);
                    Put(into, ref n, FactKind.Capacity, CourierRules.LoadOf(0), 0, UnitCubicMetre, LabelLoad);
                    Put(into, ref n, FactKind.Speed, CourierRules.Speed, 0, UnitSpeed, LabelSpeed);
                    break;
                case "collector":
                    Put(into, ref n, FactKind.Count, CollectorRules.DronesOf(0), 0, UnitCount, LabelDrones);
                    Put(into, ref n, FactKind.Capacity, CollectorRules.LoadOf(0), 0, UnitCubicMetre, LabelLoad);
                    Put(into, ref n, FactKind.Radius, CollectorRules.RadiusOf(0), 0, UnitMetre, LabelRadius);
                    break;
                case "dronereceiver":
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(0)), 0, UnitCubicMetre, LabelCapacity);
                    break;
                case "merger":
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Count, MergerRules.MaxInputs, 0, UnitCount, LabelInputs);
                    Put(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(0)), 0, UnitCubicMetre, LabelCapacity);
                    break;
                case "hangar":
                {
                    var level = HangarTiers.Tier(0);
                    Put(into, ref n, FactKind.Count, level.Drones, 0, UnitCount, LabelDrones);
                    Put(into, ref n, FactKind.Rate, level.Drones * level.CubicMetresPerMinute, 0, UnitRate, LabelRate);
                    Put(into, ref n, FactKind.Range, level.SearchRadius, 0, UnitMetre, LabelRange);
                    break;
                }
                default:
                    // elevatorBase and any later entry: footprint and how many may stand.
                    PutSize(into, ref n, entry);
                    Put(into, ref n, FactKind.Count, BuildingCatalog.Limit(entry, c.CompletedContracts, -1), 0, UnitCount, LabelLimit);
                    break;
            }
            return n;
        }

        private static int ModuleFacts(ModuleEntry module, CardFact[] into)
        {
            int n = 0;
            Put(into, ref n, FactKind.Size, module.Cells.x * SurfaceGrid.CellSize, module.Cells.y * SurfaceGrid.CellSize, UnitMetre,
                LabelSize);
            Put(into, ref n, FactKind.Height, module.Height, 0, UnitMetre, LabelHeight);
            if (module.Rise != 0) Put(into, ref n, FactKind.Rise, module.Rise, 0, UnitMetre, LabelRise);
            return n;
        }

        // ------------------------------------------------------------------ upgrades

        /// <summary>
        /// Writes the numbers that change from <paramref name="level"/> to <paramref name="level"/> + 1 of an upgrade line
        /// (<see cref="BuildingCatalog.UpgradeLines"/>: "beam" = licence tier, the others = building level index; "hopper"
        /// and "mast" are read as the licence too). Returns their number; 0 when there is no further level. Only facts
        /// whose value really changes are written (a beam setting above the Mk II table value hides that line).
        /// </summary>
        public static int Upgrade(string entryId, int level, in CardContext context, UpgradeFact[] into)
        {
            if (into == null || into.Length == 0 || level < 0 || string.IsNullOrEmpty(entryId)) return 0;
            int n = 0;
            int next = level + 1;
            if (entryId == BeamLine || entryId == "hopper" || entryId == "waterbeam" || entryId == "mast")
            {
                if (next > BeamTiers.Highest) return 0;
                Change(into, ref n, FactKind.Rate, BeamRate(context, level, entryId == "waterbeam"),
                    BeamRate(context, next, entryId == "waterbeam"), UnitRate, LabelRate);
                Change(into, ref n, FactKind.Range, BeamRange(context, level), BeamRange(context, next), UnitMetre, LabelRange);
                Change(into, ref n, FactKind.Range, BeamPortRange(context, level), BeamPortRange(context, next), UnitMetre,
                    LabelPortRange);
                Change(into, ref n, FactKind.Capacity, BeamHopper(context, level), BeamHopper(context, next), UnitCubicMetre,
                    LabelHopper);
                return n;
            }
            if (!BuildingCatalog.TryGet(entryId, out var entry) || !entry.Upgradeable || next >= entry.Tiers) return 0;
            switch (entry.Kind)
            {
                case BuildingKind.Buffer:
                case BuildingKind.Silo:
                case BuildingKind.GreatStore:
                    Change(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(level)), CubicMetres(entry.StorageVolume(next)),
                        UnitCubicMetre, LabelCapacity);
                    Change(into, ref n, FactKind.Count, StorageRules.Inputs(entry.Kind, level), StorageRules.Inputs(entry.Kind, next), UnitCount, LabelInputs);
                    Change(into, ref n, FactKind.Count, StorageRules.Outputs(entry.Kind, level), StorageRules.Outputs(entry.Kind, next), UnitCount, LabelOutlets);
                    break;
                case BuildingKind.CargoDock:
                    Change(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(level)), CubicMetres(entry.StorageVolume(next)),
                        UnitCubicMetre, LabelCapacity);
                    Change(into, ref n, FactKind.Rate, DockRules.Rate(level) * 60, DockRules.Rate(next) * 60, UnitRate, LabelTransfer);
                    Change(into, ref n, FactKind.Count, DockRules.Ports(level), DockRules.Ports(next), UnitCount, LabelOutlets);
                    break;
                case BuildingKind.Survey:
                    Change(into, ref n, FactKind.Radius, SurveyRadius(level), SurveyRadius(next), UnitMetre, LabelRadius);
                    Change(into, ref n, FactKind.Count, SurveyMarks(level), SurveyMarks(next), UnitCount, LabelFinds);
                    break;
                case BuildingKind.Depot:
                    Change(into, ref n, FactKind.Count, DepotRules.Limit(DepotRobot.Precision, level),
                        DepotRules.Limit(DepotRobot.Precision, next), UnitCount, LabelRobotLimit);
                    Change(into, ref n, FactKind.Count, DepotRules.Limit(DepotRobot.Sweeper, level),
                        DepotRules.Limit(DepotRobot.Sweeper, next), UnitCount, LabelSweeperLimit);
                    break;
                case BuildingKind.PumpHub:
                    Change(into, ref n, FactKind.Rate, PumpRate(context, level), PumpRate(context, next), UnitRate, LabelRate);
                    break;
                case BuildingKind.FloatPump:
                case BuildingKind.SuctionTower:
                    Change(into, ref n, FactKind.Rate, PumpRules.CubicMetresPerMinute(entry.Kind, level),
                        PumpRules.CubicMetresPerMinute(entry.Kind, next), UnitRate, LabelRate);
                    Change(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(level)), CubicMetres(entry.StorageVolume(next)),
                        UnitCubicMetre, LabelTank);
                    break;
                case BuildingKind.DroneSender:
                    Change(into, ref n, FactKind.Count, CourierRules.DronesOf(level), CourierRules.DronesOf(next), UnitCount, LabelDrones);
                    Change(into, ref n, FactKind.Capacity, CourierRules.LoadOf(level), CourierRules.LoadOf(next), UnitCubicMetre, LabelLoad);
                    break;
                case BuildingKind.CollectorStation:
                    Change(into, ref n, FactKind.Count, CollectorRules.DronesOf(level), CollectorRules.DronesOf(next), UnitCount, LabelDrones);
                    Change(into, ref n, FactKind.Capacity, CollectorRules.LoadOf(level), CollectorRules.LoadOf(next), UnitCubicMetre, LabelLoad);
                    Change(into, ref n, FactKind.Radius, CollectorRules.RadiusOf(level), CollectorRules.RadiusOf(next), UnitMetre, LabelRadius);
                    Change(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(level)), CubicMetres(entry.StorageVolume(next)),
                        UnitCubicMetre, LabelCapacity);
                    break;
                case BuildingKind.Merger:
                case BuildingKind.BallTank:
                case BuildingKind.DroneReceiver:
                    Change(into, ref n, FactKind.Capacity, CubicMetres(entry.StorageVolume(level)), CubicMetres(entry.StorageVolume(next)),
                        UnitCubicMetre, LabelCapacity);
                    break;
                case BuildingKind.Hangar:
                {
                    var now = HangarTiers.Tier(level);
                    var then = HangarTiers.Tier(next);
                    Change(into, ref n, FactKind.Count, now.Drones, then.Drones, UnitCount, LabelDrones);
                    Change(into, ref n, FactKind.Rate, now.Drones * now.CubicMetresPerMinute, then.Drones * then.CubicMetresPerMinute,
                        UnitRate, LabelRate);
                    Change(into, ref n, FactKind.Range, now.SearchRadius, then.SearchRadius, UnitMetre, LabelRange);
                    Change(into, ref n, FactKind.Speed, now.FlightSpeed, then.FlightSpeed, UnitSpeed, LabelSpeed);
                    break;
                }
            }
            return n;
        }

        // ------------------------------------------------------------------ sources

        /// <summary>Search radius of a survey station level in metres (1 m cells; mirrors <see cref="SurveyFinds.Configure"/>).</summary>
        public static int SurveyRadius(int level) => level >= 1 ? SurveyFinds.LevelTwoRadius : SurveyFinds.LevelOneRadius;

        /// <summary>Finds per material of a survey station level (mirrors <see cref="SurveyFinds.Configure"/>).</summary>
        public static int SurveyMarks(int level) => level >= 1 ? SurveyFinds.MaxMarks : 1;

        private static float BeamRate(in CardContext c, int tier, bool water = false) =>
            c.Beam != null ? BeamTiers.CubicMetresPerMinute(tier, c.Beam.StepSeconds, water) : 0;

        private static float BeamRange(in CardContext c, int tier) => c.Beam != null ? BeamTiers.Range(c.Beam, tier) : 0;

        private static float BeamPortRange(in CardContext c, int tier) => c.Beam != null ? BeamTiers.PortRange(c.Beam, tier) : 0;

        private static float BeamHopper(in CardContext c, int tier) => c.Beam != null ? BeamTiers.HopperCubicMetres(c.Beam, tier) : 0;

        /// <summary>Rate of the shore pump with the highest hub level (-1 = no hub): what a pump hub means in numbers.</summary>
        private static float PumpRate(in CardContext c, int hubLevel) =>
            PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0, hubLevel);

        private static float CubicMetres(long volume) => (float)((double)volume / HarvestInventory.CubicMetre);

        private static void PutRobot(CardFact[] into, ref int n, RobotSpec spec)
        {
            float side = spec.SurfaceMetres(spec.DefaultSide);
            Put(into, ref n, FactKind.Area, side, side, UnitMetre, LabelArea);
            Put(into, ref n, FactKind.Rate, spec.CubicMetresPerMinute, 0, UnitRate, LabelRate);
            Put(into, ref n, FactKind.Capacity, spec.HopperCubicMetres, 0, UnitCubicMetre, LabelHopper);
        }

        private static void PutSize(CardFact[] into, ref int n, BuildingEntry entry) =>
            Put(into, ref n, FactKind.Size, entry.Size.x, entry.Size.y, UnitMetre, LabelSize);

        private static void Put(CardFact[] into, ref int n, FactKind kind, float value, float value2, string unit, string label)
        {
            if (n >= into.Length) return;
            into[n++] = new CardFact(kind, value, value2, unit, label, 0);
        }

        private static void Change(UpgradeFact[] into, ref int n, FactKind kind, float now, float next, string unit, string label)
        {
            if (n >= into.Length || now.Equals(next)) return;
            into[n++] = new UpgradeFact(kind, now, next, unit, label);
        }
    }
}
