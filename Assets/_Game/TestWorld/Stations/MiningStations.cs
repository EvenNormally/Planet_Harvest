using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// Shared parts of the terrain stations: cuts run through the game's excavation job; what a scenario removes goes into
    /// a bin of the station and leaves the world's balance there.
    /// </summary>
    internal abstract class DigStation : TestStation
    {
        protected static readonly Clearance All = Clearance.Unrestricted;

        protected DigStation(string id, string place = null) : base(id, place) { }

        protected VoxelData Data => Kit.Planet.Data;

        /// <summary>Planet-local point of the main plot at a height above the mean radius.</summary>
        protected Vector3 Local(float x, float height, float z) => TestWorldLayout.Point(Place, x, z) * (TestWorldLayout.Radius + height);

        protected static Vector3Int Cell(Vector3 local) => Vector3Int.FloorToInt(local);

        /// <summary>Digs a shape at once with a clearance; returns the number of cells and fills <paramref name="bin"/>.</summary>
        protected int Dig(in ExcavationShape shape, Clearance clearance, HarvestInventory bin)
        {
            var job = new ExcavationJob(shape, bin, new CellGate(Kit.Planet.Strata, clearance, null));
            Miner.Excavations.RunNow(job);
            return job.Mined;
        }

        protected int Dig(in ExcavationShape shape)
        {
            var bin = NewBin();
            int mined = Dig(shape, All, bin);
            World.Ledger.Discard(bin);
            return mined;
        }

        protected static HarvestInventory NewBin() => new HarvestInventory(long.MaxValue / 4);

        /// <summary>Puts the mined ground of the station back without touching anything else.</summary>
        protected void RefillGround()
        {
            foreach (var plot in Plots) Kit.Planet.RestoreColumn(TestWorldLayout.Direction(plot), plot.Radius + 1, World.Ledger.Restore);
        }

        /// <summary>Meshes and colliders follow the cut now (the next check looks at them).</summary>
        protected void Settle()
        {
            Kit.Planet.FlushAllNow();
            Physics.SyncTransforms();
        }
    }

    /// <summary>12: every tool with its level; shows what the catalogue promises for the tool in hand.</summary>
    internal sealed class EquipmentStation : TestStation
    {
        public EquipmentStation() : base("12")
        {
            for (int stage = 0; stage <= HandToolCatalog.MaxStage; stage++)
            {
                int wanted = stage;
                Scenario("stage" + stage, () => World.SetToolStage(wanted));
            }
        }

        internal override void Collect(StationReport report)
        {
            var tools = Miner.Equipment.Tools;
            int owned = 0;
            for (int t = 0; t < MiningTools.Count; t++) if (tools.Owns((MiningTool)t)) owned++;
            if (!World.Guest) report.Compare("testworld.row.toolsOwned", MiningTools.Count, owned, StationUnit.None);
            var active = tools.Active;
            int stage = tools.Level(active);
            report.Info("testworld.row.toolStage", stage);
            report.Info("testworld.row.toolReach", HandToolCatalog.Stage(active, stage).Reach, StationUnit.Metres);
            report.Info("testworld.row.toolHardness", HandToolCatalog.ClearanceAt(active, stage).Max);
        }
    }

    /// <summary>31: one deposit of every solid material, a sample from each has to be what the sign says.</summary>
    internal sealed class GardenStation : DigStation
    {
        private readonly int[] mined = new int[TestWorldLayout.Garden.Length];
        private readonly long[] right = new long[TestWorldLayout.Garden.Length];
        private bool sampled;

        public GardenStation() : base("31") => Scenario("sample", Sample);

        internal override void OnBuild()
        {
            sampled = false;
            Array.Clear(mined, 0, mined.Length);
            Array.Clear(right, 0, right.Length);
        }

        private static int Deposits => TestWorldLayout.Garden.Length - 1;

        private Vector3 Bed(int index)
        {
            var at = TestWorldLayout.GardenBed(index);
            return Local(at.x, -1, at.y);
        }

        private void Sample()
        {
            for (int i = 0; i < Deposits; i++)
            {
                var bin = NewBin();
                mined[i] = Dig(ExcavationShape.Sphere(Bed(i), 1.2f), All, bin);
                right[i] = bin.AmountOf(TestWorldLayout.Garden[i]);
                World.Ledger.Discard(bin);
            }
            sampled = true;
        }

        internal override void Collect(StationReport report)
        {
            for (int i = 0; i < Deposits; i++)
            {
                var material = TestWorldLayout.Garden[i];
                report.Compare("testworld.row.deposit", 1, Data.OriginalMaterial(Cell(Bed(i))) == material ? 1 : 0, StationUnit.YesNo, material: material);
                if (sampled) report.Compare("testworld.row.sampled", mined[i], Metres(right[i]), material: material);
            }
        }
    }

    /// <summary>32: the four quarry floors against every hardness class a tool can have.</summary>
    internal sealed class LayerStation : DigStation
    {
        private int tried, asExpected;

        public LayerStation() : base("32") => Scenario("hardness", Hardness);

        internal override void OnBuild() => tried = asExpected = 0;

        /// <summary>Middle of the free strip of floor <paramref name="i"/> (the next deeper pit takes the centre).</summary>
        private Vector3 Floor(int i, float x, float below)
        {
            var floor = TestWorldLayout.Quarry[i];
            float inner = i + 1 < TestWorldLayout.Quarry.Length ? TestWorldLayout.Quarry[i + 1].half : 0;
            return Local(x, -floor.depth - below, inner > 0 ? (floor.half + inner) * .5f : 0);
        }

        private void Hardness()
        {
            RefillGround();
            tried = asExpected = 0;
            for (int i = 0; i < TestWorldLayout.Quarry.Length; i++)
                for (int hardness = 1; hardness <= 4; hardness++)
                {
                    var bin = NewBin();
                    int cells = Dig(ExcavationShape.Sphere(Floor(i, i == 3 ? (hardness - 2.5f) * 1.8f : (hardness - 2.5f) * 3.5f, .8f), .9f), new Clearance(hardness), bin);
                    World.Ledger.Discard(bin);
                    tried++;
                    if (cells > 0 == hardness >= i + 1) asExpected++;
                }
        }

        internal override void Collect(StationReport report)
        {
            for (int i = 0; i < TestWorldLayout.Quarry.Length; i++)
                report.Compare("testworld.row.floor" + i, i + 1, StrataMap.Hardness(Kit.Planet.Strata.At(Cell(Floor(i, 0, .8f)))), StationUnit.None);
            if (tried > 0) report.Compare("testworld.row.hardnessMatrix", tried, asExpected, StationUnit.None);
        }
    }

    /// <summary>33: every drill profile into the wall; volume, surface and collider have to agree.</summary>
    internal sealed class WallStation : DigStation
    {
        private static readonly DrillProfile[] Profiles = (DrillProfile[])Enum.GetValues(typeof(DrillProfile));
        private int worked, opened;
        private long cells, booked;

        public WallStation() : base("33") => Scenario("profiles", CutAll);

        internal override void OnBuild() => Clear();

        private void Clear()
        {
            worked = opened = 0;
            cells = booked = 0;
        }

        private void CutAll()
        {
            RefillGround();
            Settle();
            Clear();
            var changed = new List<Vector3Int>();
            for (int i = 0; i < Profiles.Length; i++)
            {
                float x = TestWorldLayout.WallX - 5 + i % 4 * 3.3f, height = 5.5f + i / 4 * 2.6f;
                Vector3 from = Kit.World(Local(x, height, TestWorldLayout.WallZ - 4)), to = Kit.World(Local(x, height, TestWorldLayout.WallZ + 4));
                Vector3 way = (to - from).normalized;
                if (!Hit(from, way, out float before)) continue;
                var contact = Cell(Kit.Local(from + way * (before + .4f)));
                var bin = NewBin();
                changed.Clear();
                Vector3 axis = Kit.Planet.transform.InverseTransformDirection(way);
                DrillStroke.Cut(Kit.Planet, bin, contact, axis, Profiles[i], 1, CellGate.Unrestricted(null), changed);
                World.Ledger.Discard(bin);
                Settle();
                if (changed.Count > 0) worked++;
                cells += changed.Count;
                booked += bin.Amount;
                // The collider moved back: a ray through the hole flies further than before.
                if (!Hit(from, way, out float after) || after > before + .4f) opened++;
            }
        }

        private static bool Hit(Vector3 from, Vector3 way, out float distance)
        {
            bool hit = Physics.Raycast(from, way, out var info, 12, PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
            distance = info.distance;
            return hit;
        }

        internal override void Collect(StationReport report)
        {
            float wall = 0;
            for (float h = 0; h < TestWorldLayout.WallHeight + 2; h++)
                if (Data.IsSolid(Cell(Local(TestWorldLayout.WallX + 5.5f, h, TestWorldLayout.WallZ + 5)))) wall = h + 1;
            report.Compare("testworld.row.wallHeight", TestWorldLayout.WallHeight, wall, StationUnit.Metres, 1.5);
            if (cells == 0) return;
            report.Compare("testworld.row.profiles", Profiles.Length, worked, StationUnit.None);
            report.Compare("testworld.row.holes", Profiles.Length, opened, StationUnit.None);
            report.Compare("testworld.row.booked", cells, Metres(booked));
        }
    }

    /// <summary>34: more tunnel, a cavern, and a block cut loose for the drones of the hangar.</summary>
    internal sealed class TunnelStation : DigStation
    {
        private int loose;

        public TunnelStation() : base("34")
        {
            Scenario("tunnel", () => Dig(new ExcavationShape(Local(3, 3, 0), Local(15, 3, 0), 2.5f)));
            Scenario("trench", () => Dig(ExcavationShape.Box(Local(-14, 0, -14), Local(-2, 0, -14), 1.5f, TestWorldLayout.Point(Place, -8, -14))));
            Scenario("cavern", () => Dig(ExcavationShape.Sphere(Local(6, 4, 6), 5)));
            Scenario("island", Island);
        }

        public override StationBudget Budget => new StationBudget().Build(BuildingKind.Hangar);

        internal override void OnBuild()
        {
            loose = 0;
            Kit.Place(BuildingKind.Hangar, Place, 14, -15);
        }

        private IslandIndex Islands => Miner.Drones ? Miner.Drones.Islands : null;

        /// <summary>A cube of rock without any contact: six slabs round it are cut away.</summary>
        private void Island()
        {
            const float half = 2, gap = 1.5f;
            Vector3 centre = Local(-9, -3, -16), up = centre.normalized;
            TestWorldLayout.Frame(Place, out _, out var forward, out var right);
            var core = new HashSet<Vector3Int>();
            int r = Mathf.CeilToInt(half + gap) + 1;
            var middle = Cell(centre);
            var ring = NewBin();
            var gate = CellGate.Unrestricted(cell =>
            {
                Vector3 d = (Vector3)(cell - middle);
                return Mathf.Max(Mathf.Abs(Vector3.Dot(d, up)), Mathf.Max(Mathf.Abs(Vector3.Dot(d, forward)), Mathf.Abs(Vector3.Dot(d, right)))) <= half;
            });
            Miner.Excavations.RunNow(new ExcavationJob(ExcavationShape.Sphere(centre, half * 1.75f + gap), ring, gate));
            World.Ledger.Discard(ring);
            loose++;
        }

        internal override void Collect(StationReport report)
        {
            var hangar = Kit.Find(Plots, BuildingKind.Hangar);
            report.Check("testworld.row.hangar", hangar != null && !hangar.Paused);
            Vector3 chamber = Local(0, TestWorldLayout.ChamberHeight, 0);
            report.Check("testworld.row.chamberOpen", !Data.IsSolid(Cell(chamber)));
            report.Check("testworld.row.roofHolds", Data.IsSolid(Cell(Local(0, TestWorldLayout.MoundHeight - 1.5f, 0))));
            if (Islands == null) return;
            int here = 0, cells = 0;
            foreach (var island in Islands.Islands)
                if (StationKit.Inside(Plots, island.Centroid)) { here++; cells += island.Cells; }
            report.Info("testworld.row.islands", here);
            if (loose > 0) report.Info("testworld.row.islandCells", cells, StationUnit.CubicMetres);
        }
    }

    /// <summary>35: a cut across the corner of eight chunks, again on the same spot, and twenty times put back.</summary>
    internal sealed class ChunkStation : DigStation
    {
        private const float Radius = 3;
        private int first = -1, second, repeats, equal;

        public ChunkStation() : base("35")
        {
            Scenario("cut", Cut);
            Scenario("repeat", Repeat);
        }

        internal override void OnBuild() { first = -1; repeats = equal = 0; }

        private static ExcavationShape Shape => ExcavationShape.Sphere(TestWorldLayout.ChunkCorner, Radius);

        private void Cut()
        {
            RefillGround();
            first = Dig(Shape);
            second = Dig(Shape);
            Settle();
        }

        private void Repeat()
        {
            Cut();
            repeats = 20;
            equal = 0;
            for (int i = 0; i < repeats; i++)
            {
                RefillGround();
                if (Dig(Shape) == first) equal++;
            }
            Settle();
        }

        internal override void Collect(StationReport report)
        {
            int solid = 0, touched = 0;
            for (int i = 0; i < 8; i++)
            {
                var step = new Vector3Int((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1);
                var cell = TestWorldLayout.ChunkCorner + new Vector3Int(Mathf.Min(step.x, 0), Mathf.Min(step.y, 0), Mathf.Min(step.z, 0));
                if (Data.IsOriginalSolid(cell)) solid++;
                if (Data.ChunkHasMined(Data.ChunkKey(cell))) touched++;
            }
            report.Compare("testworld.row.cornerSolid", 8, solid, StationUnit.None);
            if (first < 0) return;
            report.Compare("testworld.row.chunks", 8, touched, StationUnit.None);
            report.Info("testworld.row.cutCells", first, StationUnit.CubicMetres);
            report.Compare("testworld.row.secondCut", 0, second);
            if (repeats > 0) report.Compare("testworld.row.repeats", repeats, equal, StationUnit.None);
        }
    }

    /// <summary>36: depot, one robot of each type in ore, and a buffer store their boxes are linked to.</summary>
    internal sealed class RobotStation : DigStation
    {
        public RobotStation() : base("36")
        {
            Scenario("start", () => World.SwitchRobots(this, true));
            Scenario("stop", () => World.SwitchRobots(this, false));
        }

        public override StationBudget Budget => new StationBudget().Beam(1, 1).Build(BuildingKind.Depot).Build(BuildingKind.Buffer);

        internal override bool TakesMined(Vector3Int cell, MaterialId material)
        {
            if (!Kit.InRobotZone(Plots, cell)) return false;
            Audit.Feed(material, StationKit.Unit);
            return true;
        }

        internal override void OnBuild()
        {
            int depot = Kit.Place(BuildingKind.Depot, Place, 0, -22), buffer = Kit.Place(BuildingKind.Buffer, Place, -12, -8);
            if (depot > 0 && !Kit.Upgrade(depot, 1)) Notes.Add("Depot: " + Kit.LastReason);
            int robot = Kit.Robot(Miner.Precision, Place, -12, 8, 2, 8);
            Kit.Robot(Miner.Sweepers, Place, 12, 8, 4, 0);
            Kit.Robot(Miner.Fleet, Place, 1, 20, 8, 16);
            // The box of the precision robot feeds a chain into the store; the others fill their boxes and stop.
            if (robot >= 0 && buffer > 0) Kit.ChainFromBox("Roboterkiste → Puffer", Miner.Precision, robot, buffer);
            World.SwitchRobots(this, true);
        }

        internal override void Collect(StationReport report)
        {
            int count = 0, working = 0, overlaps = 0;
            var zones = new List<(MiningRobotFleet fleet, int index)>();
            foreach (var type in StationKit.Fleets)
            {
                var fleet = Miner.FleetOf(type);
                if (!fleet) continue;
                for (int i = 0; i < fleet.Count; i++)
                {
                    var robot = fleet.Robot(i);
                    if (!StationKit.Inside(Plots, robot.Stand)) continue;
                    count++;
                    if (robot.State == RobotState.Working) working++;
                    foreach (var (otherFleet, index) in zones)
                        if (robot.Zone.Overlaps(otherFleet.Robot(index).Zone)) overlaps++;
                    zones.Add((fleet, i));
                }
            }
            report.Compare("testworld.row.robots", 3, count, StationUnit.None);
            report.Info("testworld.row.robotsWorking", working);
            report.Compare("testworld.row.zoneOverlaps", 0, overlaps, StationUnit.None);
            var buffer = Kit.Find(Plots, BuildingKind.Buffer);
            if (buffer != null) report.Info("testworld.row.inStore", Metres(buffer.Content.Amount), StationUnit.CubicMetres);
            Balance(report);
        }
    }

    /// <summary>37: a store, a mast and a hover node lose the ground under them.</summary>
    internal sealed class UndermineStation : DigStation
    {
        private bool dug;
        private float mastHeight, hoverHeight;

        public UndermineStation() : base("37") => Scenario("undermine", Undermine);
        public override StationBudget Budget => new StationBudget().Beam(1, 5).Build(BuildingKind.DroneReceiver);

        internal override void OnBuild()
        {
            dug = false;
            int store = Kit.Place(BuildingKind.DroneReceiver, Place, -6, 7);
            Feed(Kit.Buildings.Find(store)?.Content, MaterialId.CoreMaterial, 40);
            var line = Kit.Chain("Kette über dem Hohlraum", At(6, 7), Kit.PortOf(MaterialId.CoreMaterial), 0, null, BeamTiers.MkIII, false, At(6, 0), At(6, -7));
            if (line == null || line.MastCount < 2) return;
            if (!Kit.Beams.TryUpgradeNode(line, 2, Kit.Freight, out string reason, BeamTiers.MkIV)) Notes.Add("Schwebeknoten: " + reason);
            mastHeight = line.NodeLocal(1).magnitude;
            hoverHeight = line.NodeLocal(2).magnitude;
        }

        private void Undermine()
        {
            var line = Kit.LineAt(At(6, 7));
            var store = Kit.Find(Plots, BuildingKind.DroneReceiver);
            if (store != null) Pit(Kit.FootOf(store.Id), 4.2f);
            if (line != null && line.MastCount >= 2) { Pit(line.NodeLocal(1), 2.6f); Pit(line.NodeLocal(2), 2.6f); }
            dug = true;
        }

        private void Pit(Vector3 foot, float radius)
        {
            Vector3 up = foot.normalized;
            Dig(new ExcavationShape(foot + up, foot - up * 5, radius));
        }

        internal override void Collect(StationReport report)
        {
            var store = Kit.Find(Plots, BuildingKind.DroneReceiver);
            var line = Kit.LineAt(At(6, 7));
            report.Check("testworld.row.storeStands", store != null);
            report.Check("testworld.row.chainStands", line != null);
            if (store == null || line == null || line.MastCount < 2) return;
            report.Compare("testworld.row.pausedWithoutSupport", store.Support == SupportState.Lost ? 1 : 0, store.Paused ? 1 : 0, StationUnit.YesNo);
            report.Info("testworld.row.supportShare", store.SupportShare * 100);
            if (dug && !World.Guest)
            {
                report.Check("testworld.row.supportLost", store.Support == SupportState.Lost, true);
                report.Check("testworld.row.mastSank", mastHeight - line.NodeLocal(1).magnitude > 1, true);
                report.Compare("testworld.row.hoverStays", 0, hoverHeight - line.NodeLocal(2).magnitude, StationUnit.Metres, .3);
            }
            Balance(report);
        }
    }

    /// <summary>38: at the bottom of the shaft the core shell is hard but minable, the heart below is not.</summary>
    internal sealed class CoreStation : DigStation
    {
        private int shell = -1, soft, heart;

        public CoreStation() : base("38") => Scenario("probe", Probe);

        internal override void OnBuild() => shell = -1;

        private float Core => Kit.Planet.Strata.Profile.CoreRadius;
        private Vector3 Axis => TestWorldLayout.Direction(Place);

        internal override Vector3? StandAt(StationKit kit)
        {
            // Standing on the chamber floor, a little beside its middle.
            for (float r = Core + TestWorldLayout.ShaftChamber; r > Core - 8; r -= .5f)
                if (Data.IsSolid(Cell(Axis * r)))
                {
                    Vector3 world = kit.World(Axis * (r + 1));
                    kit.Planet.EnsureLoadedAround(world, 24);
                    Physics.SyncTransforms();
                    return world;
                }
            return null;
        }

        /// <summary>Two metres into the floor of the chamber, below everything the baked shaft took out.</summary>
        private Vector3 Floor()
        {
            float r = Core + TestWorldLayout.ShaftChamber;
            while (r > Kit.Planet.Strata.Profile.HeartRadius && !Data.IsOriginalSolid(Cell(Axis * r))) r -= .5f;
            return Axis * (r - 2);
        }

        private void Probe()
        {
            RefillGround();
            Vector3 floor = Floor();
            var bin = NewBin();
            soft = Dig(ExcavationShape.Sphere(floor, 1.2f), new Clearance(4), bin);
            shell = Dig(ExcavationShape.Sphere(floor, 1.2f), new Clearance(5), bin);
            heart = Dig(ExcavationShape.Sphere(Axis * (Kit.Planet.Strata.Profile.HeartRadius - 3), 1.2f), All, bin);
            World.Ledger.Discard(bin);
        }

        internal override void Collect(StationReport report)
        {
            report.Compare("testworld.row.coreHardness", 5, StrataMap.Hardness(Kit.Planet.Strata.At(Cell(Floor()))), StationUnit.None);
            if (shell < 0) return;
            report.Compare("testworld.row.coreSoftTool", 0, soft);
            report.Check("testworld.row.coreCut", shell > 0);
            report.Compare("testworld.row.heartCut", 0, heart);
        }
    }
}
