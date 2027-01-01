using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression.Balancing;
using UnityEngine;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Material filter of a robot as a bit set over <see cref="MaterialId"/>: bit (1 &lt;&lt; id) set = the robot mines that
    /// material. 0 means every material (saves without the field). Only terrain materials may be named.
    /// </summary>
    public static class MaterialFilter
    {
        /// <summary>No filter: every material is mined.</summary>
        public const int All = 0;

        /// <summary>Bits of every material a filter may name (the terrain materials, <see cref="HarvestMaterial.IsTerrain"/>).</summary>
        public static readonly int Valid = BuildValid();

        private static int BuildValid()
        {
            int mask = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (((MaterialId)m).IsTerrain()) mask |= 1 << m;
            return mask;
        }

        public static int Bit(MaterialId material) => material > MaterialId.None && (int)material < 31 ? 1 << (int)material : 0;

        /// <summary>Filter that mines exactly the given material.</summary>
        public static int Only(MaterialId material) => Bit(material) & Valid;

        /// <summary>Adds or removes one material.</summary>
        public static int With(int filter, MaterialId material, bool mined) =>
            mined ? (filter | Bit(material)) & Valid : filter & ~Bit(material);

        /// <summary>True if a robot with this filter mines the material (0 mines everything).</summary>
        public static bool Allows(int filter, MaterialId material) => filter == All || (filter & Bit(material)) != 0;

        /// <summary>True for 0 and for filters that name terrain materials only.</summary>
        public static bool IsValid(int filter) => (filter & ~Valid) == 0;
    }

    /// <summary>
    /// One robot type of the catalog: zone sizes and depths, shells, raw rate, hopper, unload range, hardness, filter, price,
    /// unlock and limits by depot level. Immutable; pure data plus small rules. Visual parameters are only read by the scene
    /// fleets.
    /// </summary>
    public sealed class RobotSpec
    {
        /// <summary>Depth choice "as deep as possible": down to the core shell or too hard rock.</summary>
        public const int Unlimited = 0;

        private readonly int[] sides, depths, limits;

        /// <summary>Type id (save data: <see cref="RobotSnapshot.kind"/>).</summary>
        public RobotClass Class { get; }
        /// <summary>Localisation keys: display name, started, halted, finished, removed, locked (arg contracts), full (arg limit).</summary>
        public string NameKey { get; }
        public string StartedKey { get; }
        public string HaltedKey { get; }
        public string FinishedKey { get; }
        public string RemovedKey { get; }
        public string LockedKey { get; }
        public string FullKey { get; }
        /// <summary>Zone size of a new order in grid fields along one edge (<see cref="RobotZone.Side"/>).</summary>
        public int DefaultSide { get; }
        public int DefaultDepth { get; }
        /// <summary>Choosable zone sizes (fields along one edge, ascending).</summary>
        public IReadOnlyList<int> Sides => sides;
        /// <summary>Choosable depths below the stand (m), <see cref="Unlimited"/> last.</summary>
        public IReadOnlyList<int> Depths => depths;
        /// <summary>How the type divides its zone into shells and pieces.</summary>
        public ZonePlan Plan { get; }
        /// <summary>Raw rate at equal hardness (m³ per minute, display and pacing).</summary>
        public float CubicMetresPerMinute { get; }
        /// <summary>Working time per cubic metre (s).</summary>
        public float SecondsPerCubicMetre => CubicMetresPerMinute > 0 ? 60f / CubicMetresPerMinute : 0;
        public int HopperCubicMetres { get; }
        public long HopperCapacity => HopperCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Takers within this sideways distance of the zone's edge take the load (m, <see cref="RobotReach"/>).</summary>
        public float UnloadRange { get; }
        /// <summary>Hardness without depot stage 2, and with it (before the contract floors).</summary>
        public int Hardness { get; }
        public int DepotHardness { get; }
        /// <summary>True for robots with a material filter (precision robots).</summary>
        public bool Filter { get; }
        public int Price { get; }
        public int UnlockAfterContracts { get; }
        /// <summary>True if the type can only be placed with a robot depot (limit 0 without one).</summary>
        public bool NeedsDepot { get; }
        /// <summary>Free room a full robot waits for before it digs again (m³).</summary>
        public int ResumeCubicMetres { get; }
        public GameModel Model { get; }
        public PlaceableKind Placeable { get; }
        /// <summary>Box of the body (x width, y height, z length, m): fallback body, collider and reach of the stand.</summary>
        public Vector3 BodySize { get; }
        /// <summary>Walking or driving speed of the body (m/s).</summary>
        public float BodySpeed { get; }
        /// <summary>Colour of the type's zone outline.</summary>
        public Color AreaColor { get; }

        public RobotSpec(RobotClass robotClass, string[] keys, int defaultSide, int defaultDepth, int[] sides, int[] depths,
            ZonePlan plan, float cubicMetresPerMinute, int hopperCubicMetres, float unloadRange, int hardness, int depotHardness,
            bool filter, int price, int unlockAfterContracts, bool needsDepot, int[] limits, int resumeCubicMetres, GameModel model,
            PlaceableKind placeable, Vector3 bodySize, float bodySpeed, Color areaColor)
        {
            if (keys == null || keys.Length != 7) throw new ArgumentException("Seven localisation keys expected.", nameof(keys));
            if (sides == null || sides.Length == 0 || depths == null || depths.Length == 0) throw new ArgumentException("Zone options missing.");
            if (limits == null || limits.Length != RobotCatalog.DepotLevels) throw new ArgumentException("One limit per depot level.", nameof(limits));
            if (hopperCubicMetres < 1) throw new ArgumentOutOfRangeException(nameof(hopperCubicMetres));
            Class = robotClass;
            NameKey = keys[0];
            StartedKey = keys[1];
            HaltedKey = keys[2];
            FinishedKey = keys[3];
            RemovedKey = keys[4];
            LockedKey = keys[5];
            FullKey = keys[6];
            DefaultSide = defaultSide;
            DefaultDepth = defaultDepth;
            this.sides = (int[])sides.Clone();
            this.depths = (int[])depths.Clone();
            Array.Sort(this.sides);
            Array.Sort(this.depths, (a, b) => (a == Unlimited ? int.MaxValue : a).CompareTo(b == Unlimited ? int.MaxValue : b));
            Plan = plan;
            CubicMetresPerMinute = cubicMetresPerMinute;
            HopperCubicMetres = hopperCubicMetres;
            UnloadRange = unloadRange;
            Hardness = hardness;
            DepotHardness = Math.Max(hardness, depotHardness);
            Filter = filter;
            Price = price;
            UnlockAfterContracts = unlockAfterContracts;
            NeedsDepot = needsDepot;
            this.limits = (int[])limits.Clone();
            ResumeCubicMetres = Mathf.Clamp(resumeCubicMetres, 1, hopperCubicMetres);
            Model = model;
            Placeable = placeable;
            BodySize = bodySize;
            BodySpeed = bodySpeed;
            AreaColor = areaColor;
        }

        /// <summary>Copy with other tuning values (precision robot from DrillRobot.asset).</summary>
        internal RobotSpec With(int price, int unlockAfterContracts, int hopperCubicMetres, float unloadRange, float cubicMetresPerMinute) =>
            new RobotSpec(Class, new[] { NameKey, StartedKey, HaltedKey, FinishedKey, RemovedKey, LockedKey, FullKey }, DefaultSide,
                DefaultDepth, sides, depths, Plan, cubicMetresPerMinute, hopperCubicMetres, unloadRange, Hardness, DepotHardness, Filter,
                price, unlockAfterContracts, NeedsDepot, limits, ResumeCubicMetres, Model, Placeable, BodySize, BodySpeed, AreaColor);

        /// <summary>Most robots of this type at a depot level (0 none, 1, 2; clamped).</summary>
        public int LimitAt(int depotLevel) => limits[RobotCatalog.ClampDepot(depotLevel)];

        /// <summary>Largest limit of any depot level (save validation: robots stay when the depot goes).</summary>
        public int MaxLimit
        {
            get
            {
                int most = 0;
                foreach (int limit in limits) most = Math.Max(most, limit);
                return most;
            }
        }

        /// <summary>
        /// Hardness the robot cuts at a depot level after <paramref name="completedContracts"/>: depot stage 2 raises it. No
        /// robot goes beyond the floors per class (<see cref="ProgressionBalance.MinimumContracts"/>), so a robot with a
        /// depot of stage 2 still digs H3 only from the crystal resonator on and H4 only from the open-pit works on.
        /// </summary>
        public int HardnessAt(int depotLevel, int completedContracts)
        {
            int hardness = RobotCatalog.ClampDepot(depotLevel) >= RobotCatalog.MaxDepotLevel ? DepotHardness : Hardness;
            while (hardness > 1 && completedContracts < ProgressionBalance.MinimumContracts(hardness)) hardness--;
            return hardness;
        }

        /// <summary>Typical width (m) of a zone at the untouched surface: a field covers 14.8 m² there on average.</summary>
        public int SurfaceMetres(int side) => Mathf.RoundToInt(side * 3.84f);

        public bool IsValidSide(int side) => Array.IndexOf(sides, side) >= 0;
        public bool IsValidDepth(int depth) => Array.IndexOf(depths, depth) >= 0;

        /// <summary>The choice <paramref name="steps"/> further in the list of zone sizes, stopping at its ends.</summary>
        public int StepSide(int side, int steps) => Step(sides, side, steps, DefaultSide);

        /// <summary>The choice <paramref name="steps"/> further in the list of depths, stopping at its ends.</summary>
        public int StepDepth(int depth, int steps) => Step(depths, depth, steps, DefaultDepth);

        private static int Step(int[] options, int value, int steps, int fallback)
        {
            int index = Array.IndexOf(options, value);
            if (index < 0) return fallback;
            return options[Mathf.Clamp(index + steps, 0, options.Length - 1)];
        }

        /// <summary>Radius an order ends at (m): the chosen depth below the stand on a whole shell; 0 = core shell.</summary>
        public int FloorFor(float standRadius, int depth) =>
            depth <= Unlimited ? 0 : Math.Max(0, Mathf.RoundToInt((standRadius - depth) / Plan.Thickness) * Plan.Thickness);

        /// <summary>Valid filter for this type: 0, or terrain materials for filter robots.</summary>
        public bool IsValidFilter(int filter) => filter == MaterialFilter.All || (Filter && MaterialFilter.IsValid(filter));
    }

    /// <summary>
    /// The three ground robot types in one table. Type ids are <see cref="RobotClass"/> values and therefore save data. The
    /// precision robot mirrors DrillRobot.asset (checked by a test; at runtime the fleet reads the asset through
    /// <see cref="From"/>).
    /// </summary>
    public static class RobotCatalog
    {
        /// <summary>Depot levels 0 (no depot), 1 and 2.</summary>
        public const int DepotLevels = 3, MaxDepotLevel = 2;

        /// <summary>Raw rates (m³/min).</summary>
        public const float PrecisionRate = 240, SweeperRate = 900, GiantRate = 6100;

        /// <summary>Most giant robots on the planet at once.</summary>
        public const int GiantLimit = 6;

        // Zone sizes in grid fields (3–4.2 m at the surface): 2 = 6–8 m, 4 = 12–17 m, 8 = 24–33 m, 16 = 47–67 m.
        public static readonly RobotSpec Precision = new RobotSpec(RobotClass.Precision,
            new[] { "build.robot", "robot.started", "robot.halted", "precision.finished", "precision.removed", "place.lockedAfter", "place.limit" },
            2, 16, new[] { 2 }, new[] { 8, 16, 32, RobotSpec.Unlimited }, new ZonePlan(1, 1), PrecisionRate, 48, 7, 2, 4, true, 300, Gate.RobotWorks, false,
            new[] { 1, 3, 5 }, 12, GameModel.DrillRobot, PlaceableKind.DrillRobot, new Vector3(1.9f, 1.9f, 1.6f), 1.6f,
            new Color(.38f, .84f, .68f));

        public static readonly RobotSpec Sweeper = new RobotSpec(RobotClass.Sweeper,
            new[] { "sweeper.name", "sweeper.started", "sweeper.halted", "sweeper.finished", "sweeper.removed", "place.lockedAfter", "place.limit" },
            8, 8, new[] { 4, 8 }, new[] { 4, 8, 16, RobotSpec.Unlimited }, new ZonePlan(2, 1), SweeperRate, 80, 12, 2, 4, false, 600, Gate.RobotWorks, true,
            new[] { 0, 2, 4 }, 20, GameModel.AreaSweeper, PlaceableKind.Sweeper, new Vector3(3, 2.6f, 3.6f), 2.4f,
            new Color(.62f, .38f, .95f));

        public static readonly RobotSpec Giant = new RobotSpec(RobotClass.Giant,
            new[] { "giant.name", "giant.started", "giant.halted", "giant.finished", "giant.removed", "giant.locked", "giant.fleetFull" },
            16, 32, new[] { 8, 16 }, new[] { 16, 32, 64, RobotSpec.Unlimited }, new ZonePlan(4, 2), GiantRate, 600, 16, 3, 4, false, 3000, Gate.Resonator,
            false, new[] { GiantLimit, GiantLimit, GiantLimit }, 200, GameModel.MiningMech, PlaceableKind.GiantRobot, new Vector3(8, 9, 8), 3,
            new Color(1f, .72f, .2f));

        /// <summary>Number of robot types.</summary>
        public const int Count = 3;

        public static RobotSpec Spec(RobotClass robotClass) => robotClass switch
        {
            RobotClass.Giant => Giant,
            RobotClass.Sweeper => Sweeper,
            _ => Precision
        };

        public static int ClampDepot(int depotLevel) => Mathf.Clamp(depotLevel, 0, MaxDepotLevel);

        public static int LimitFor(RobotClass robotClass, int depotLevel) => Spec(robotClass).LimitAt(depotLevel);

        public static int HardnessFor(RobotClass robotClass, int depotLevel, int completedContracts) =>
            Spec(robotClass).HardnessAt(depotLevel, completedContracts);

        /// <summary>
        /// Precision robot with the tuning of DrillRobot.asset (price, unlock, hopper, unload range, rate). Null gives the
        /// code table.
        /// </summary>
        public static RobotSpec From(RobotSettings settings) => settings
            ? Precision.With(settings.Price, settings.UnlockAfterContracts, settings.HopperCubicMetres, settings.UnloadRange,
                settings.CubicMetresPerMinute)
            : Precision;
    }
}
