using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression.Balancing;
using UnityEngine;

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
    /// One robot type of the catalog (Plan 5.1): work area options, raw rate, hopper, unload range, hardness, filter,
    /// price, unlock and limits by depot level. Immutable; pure data plus small rules. Visual parameters are only read by
    /// the scene fleets.
    /// </summary>
    public sealed class RobotSpec
    {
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
        public int DefaultWidth { get; }
        public int DefaultLength { get; }
        public int DefaultDepth { get; }
        /// <summary>Choosable width and length values (ascending).</summary>
        public IReadOnlyList<int> Sides => sides;
        /// <summary>Choosable depth values (ascending).</summary>
        public IReadOnlyList<int> Depths => depths;
        /// <summary>Raw rate at equal hardness (m³ per minute, display and pacing).</summary>
        public float CubicMetresPerMinute { get; }
        public int HopperCubicMetres { get; }
        public long HopperCapacity => HopperCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Takers within this distance of the robot's stand take its load (m).</summary>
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
        /// <summary>Fixed pause between two strokes of a stroke robot (s); the giant robot's pace.</summary>
        public float StrokePause { get; }
        /// <summary>Wait per mined cubic metre before the next stroke (s): paces stroke robots to their raw rate; 0 = none.</summary>
        public float SecondsPerCubicMetre { get; }
        /// <summary>Free room a full stroke robot waits for before it digs again (m³).</summary>
        public int ResumeCubicMetres { get; }
        public GameModel Model { get; }
        public PlaceableKind Placeable { get; }
        /// <summary>Box the body model is fitted to (x width, y height, z length, m).</summary>
        public Vector3 BodySize { get; }
        /// <summary>Body pose relative to the current stroke: lift along up and step back along the area (m).</summary>
        public float BodyLift { get; }
        public float BodyBack { get; }
        public float BodySpeed { get; }
        public Color AreaColor { get; }
        public float EdgeWidth { get; }

        public RobotSpec(RobotClass robotClass, string[] keys, int defaultWidth, int defaultLength, int defaultDepth, int[] sides,
            int[] depths, float cubicMetresPerMinute, int hopperCubicMetres, float unloadRange, int hardness, int depotHardness,
            bool filter, int price, int unlockAfterContracts, bool needsDepot, int[] limits, float strokePause,
            float secondsPerCubicMetre, int resumeCubicMetres, GameModel model, PlaceableKind placeable, Vector3 bodySize,
            float bodyLift, float bodyBack, float bodySpeed, Color areaColor, float edgeWidth)
        {
            if (keys == null || keys.Length != 7) throw new ArgumentException("Seven localisation keys expected.", nameof(keys));
            if (sides == null || sides.Length == 0 || depths == null || depths.Length == 0) throw new ArgumentException("Area options missing.");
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
            DefaultWidth = defaultWidth;
            DefaultLength = defaultLength;
            DefaultDepth = defaultDepth;
            this.sides = (int[])sides.Clone();
            this.depths = (int[])depths.Clone();
            Array.Sort(this.sides);
            Array.Sort(this.depths);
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
            StrokePause = Mathf.Max(0, strokePause);
            SecondsPerCubicMetre = Mathf.Max(0, secondsPerCubicMetre);
            ResumeCubicMetres = Mathf.Clamp(resumeCubicMetres, 1, hopperCubicMetres);
            Model = model;
            Placeable = placeable;
            BodySize = bodySize;
            BodyLift = bodyLift;
            BodyBack = bodyBack;
            BodySpeed = bodySpeed;
            AreaColor = areaColor;
            EdgeWidth = edgeWidth;
        }

        /// <summary>Copy with other tuning values (precision robot from DrillRobot.asset).</summary>
        internal RobotSpec With(int price, int unlockAfterContracts, int width, int length, int depth, int hopperCubicMetres,
            float unloadRange, float cubicMetresPerMinute) =>
            new RobotSpec(Class, new[] { NameKey, StartedKey, HaltedKey, FinishedKey, RemovedKey, LockedKey, FullKey }, width, length,
                depth, sides, depths, cubicMetresPerMinute, hopperCubicMetres, unloadRange, Hardness, DepotHardness, Filter, price,
                unlockAfterContracts, NeedsDepot, limits, StrokePause,
                cubicMetresPerMinute > 0 ? 60f / cubicMetresPerMinute : 0, ResumeCubicMetres, Model, Placeable, BodySize, BodyLift,
                BodyBack, BodySpeed, AreaColor, EdgeWidth);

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
        /// Hardness the robot cuts at a depot level after <paramref name="completedContracts"/>: depot stage 2 adds a class,
        /// but never before the contract floors of decision #143 (H3 from 5, H4 from 9, H5 from 13).
        /// </summary>
        public int HardnessAt(int depotLevel, int completedContracts)
        {
            int hardness = RobotCatalog.ClampDepot(depotLevel) >= RobotCatalog.MaxDepotLevel ? DepotHardness : Hardness;
            while (hardness > Hardness && completedContracts < ProgressionBalance.MinimumContracts(hardness)) hardness--;
            return hardness;
        }

        public bool IsValidSide(int side) => Array.IndexOf(sides, side) >= 0;
        public bool IsValidDepth(int depth) => Array.IndexOf(depths, depth) >= 0;

        /// <summary>True for a work area the player may choose (the type's default size always counts).</summary>
        public bool IsValidArea(int width, int length, int depth) =>
            (IsValidSide(width) && IsValidSide(length) && IsValidDepth(depth)) ||
            (width == DefaultWidth && length == DefaultLength && depth == DefaultDepth);

        /// <summary>Nearest choosable size per axis (ties go to the smaller value).</summary>
        public void Clamp(ref int width, ref int length, ref int depth)
        {
            width = Nearest(sides, width);
            length = Nearest(sides, length);
            depth = Nearest(depths, depth);
        }

        private static int Nearest(int[] options, int value)
        {
            int best = options[0];
            for (int i = 1; i < options.Length; i++)
                if (Math.Abs(options[i] - value) < Math.Abs(best - value)) best = options[i];
            return best;
        }

        /// <summary>Valid filter for this type: 0, or terrain materials for filter robots.</summary>
        public bool IsValidFilter(int filter) => filter == MaterialFilter.All || (Filter && MaterialFilter.IsValid(filter));
    }

    /// <summary>
    /// The three ground robot types (Plan 5.1) in one table. Type ids are <see cref="RobotClass"/> values and therefore
    /// save data. The precision robot mirrors DrillRobot.asset (checked by a test; at runtime the fleet reads the asset
    /// through <see cref="From"/>), the giant robot reads <see cref="GiantRobotSpec"/> directly.
    /// </summary>
    public static class RobotCatalog
    {
        /// <summary>Depot levels 0 (no depot), 1 and 2.</summary>
        public const int DepotLevels = 3, MaxDepotLevel = 2;

        /// <summary>Precision robot raw rate (m³/min) and the stroke that gives it: 12 m³ every 3 s.</summary>
        public const float PrecisionRate = 240, SweeperRate = 900;
        /// <summary>Giant robot raw rate as computed by the balancing documents; its pace is <see cref="GiantRobotSpec.StrokePause"/>.</summary>
        public const float GiantRate = 6100;

        public static readonly RobotSpec Precision = new RobotSpec(RobotClass.Drill,
            new[] { "build.robot", "robot.started", "robot.halted", "precision.finished", "precision.removed", "place.lockedAfter", "place.limit" },
            8, 8, 4, new[] { 4, 6, 8 }, new[] { 2, 4, 8 }, PrecisionRate, 12, 7, 2, 3, true, 80, 3, false, new[] { 1, 3, 5 },
            0, 60f / PrecisionRate, 3, GameModel.DrillRobot, PlaceableKind.DrillRobot, new Vector3(1.4f, 1.9f, 1.6f), 1.5f, 1.5f, 2.5f,
            new Color(.38f, .84f, .68f), .05f);

        public static readonly RobotSpec Sweeper = new RobotSpec(RobotClass.Sweeper,
            new[] { "sweeper.name", "sweeper.started", "sweeper.halted", "sweeper.finished", "sweeper.removed", "place.lockedAfter", "place.limit" },
            24, 24, 2, new[] { 16, 24, 32 }, new[] { 1, 2, 3 }, SweeperRate, 80, 12, 2, 2, false, 600, 5, true, new[] { 0, 2, 4 },
            0, 60f / SweeperRate, 20, GameModel.AreaSweeper, PlaceableKind.Sweeper, new Vector3(3, 3.5f, 3), 2, 3, 3,
            new Color(.62f, .38f, .95f), .08f);

        public static readonly RobotSpec Giant = new RobotSpec(RobotClass.Giant,
            new[] { "giant.name", "giant.started", "giant.halted", "giant.finished", "giant.removed", "giant.locked", "giant.fleetFull" },
            GiantRobotSpec.Width, GiantRobotSpec.Length, GiantRobotSpec.Depth, new[] { 32, 48, 64 }, new[] { 16, 24, 32 }, GiantRate,
            GiantRobotSpec.HopperCubicMetres, GiantRobotSpec.UnloadRange, GiantRobotSpec.Hardness, GiantRobotSpec.Hardness + 1, false,
            GiantRobotSpec.Price, GiantRobotSpec.UnlockAfterContracts, false,
            new[] { GiantRobotSpec.FleetLimit, GiantRobotSpec.FleetLimit, GiantRobotSpec.FleetLimit }, GiantRobotSpec.StrokePause, 0, 16,
            GameModel.MiningMech, PlaceableKind.GiantRobot, new Vector3(7, GiantRobotSpec.BodyHeight, 7), GiantRobotSpec.StrokeSpacing * .5f,
            GiantRobotSpec.StrokeSpacing, 4, new Color(1f, .72f, .2f), .12f);

        /// <summary>Number of robot types.</summary>
        public const int Count = 3;

        public static RobotSpec Spec(RobotClass robotClass) => robotClass switch
        {
            RobotClass.Giant => Giant,
            RobotClass.Sweeper => Sweeper,
            _ => Precision
        };

        public static bool IsKnown(int kind) => kind >= 0 && kind < Count;

        public static int ClampDepot(int depotLevel) => Mathf.Clamp(depotLevel, 0, MaxDepotLevel);

        public static bool IsValidArea(RobotClass robotClass, int width, int length, int depth) =>
            Spec(robotClass).IsValidArea(width, length, depth);

        public static void Clamp(RobotClass robotClass, ref int width, ref int length, ref int depth) =>
            Spec(robotClass).Clamp(ref width, ref length, ref depth);

        public static int LimitFor(RobotClass robotClass, int depotLevel) => Spec(robotClass).LimitAt(depotLevel);

        public static int HardnessFor(RobotClass robotClass, int depotLevel, int completedContracts) =>
            Spec(robotClass).HardnessAt(depotLevel, completedContracts);

        /// <summary>
        /// Precision robot with the tuning of DrillRobot.asset (price, unlock, default area, hopper, unload range, rate =
        /// stroke volume / stroke time). Null gives the code table.
        /// </summary>
        public static RobotSpec From(RobotSettings settings) => settings
            ? Precision.With(settings.Price, settings.UnlockAfterContracts, settings.Width, settings.Length, settings.Depth,
                settings.HopperCubicMetres, settings.UnloadRange, settings.StrokeCubicMetres / settings.StrokeSeconds * 60f)
            : Precision;
    }
}
