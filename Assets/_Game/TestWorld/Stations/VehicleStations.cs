using System.Collections;
using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// Shared parts of the vehicle stations. A test driver takes a free guest seat and drives with the same input a guest
    /// sends (<see cref="VehicleBay.RemoteDrive"/>), so the local player can stand beside it and watch.
    /// </summary>
    internal abstract class DriveStation : TestStation
    {
        /// <summary>Limit of the visible tilt; the rules know no rolling over.</summary>
        protected const float MaxTilt = 35;

        protected DriveStation(string id) : base(id) { }

        protected VehicleBay Bay => Miner.Vehicles;

        /// <summary>A crew seat nobody sits on (the last ones first); -1 with a full crew.</summary>
        protected int FreeSeat()
        {
            for (int seat = CrewRoster.MaxPlayers - 1; seat > 0; seat--)
                if ((Miner.Crew == null || !Miner.Crew.IsLinked(seat)) && Bay.RiddenBy(seat) == null) return seat;
            return -1;
        }

        /// <summary>Puts a vehicle at a point of the main plot; its front points away from the elevator, turned clockwise by <paramref name="turn"/>.</summary>
        protected void Put(VehicleKind kind, float x, float z, float turn = 0, int level = -1)
        {
            Vector3 n = TestWorldLayout.Point(Place, x, z);
            Vector3 forward = Quaternion.AngleAxis(turn, n) * VehicleHomes.Facing(Place, x, z);
            Kit.PutVehicle(kind, At(x, z), Kit.Planet.transform.TransformDirection(forward), level < 0 ? VehicleUpgrades.MaxLevel(kind) : level, World.Ledger);
        }

        protected int Board(VehicleKind kind)
        {
            int seat = FreeSeat();
            Bay.Pose(kind, out var at, out _);
            if (seat > 0 && Bay.TryMount(kind, seat, at)) return seat;
            Notes.Add(kind + ": kein Platz für den Testfahrer");
            return -1;
        }

        protected void Leave(VehicleKind kind, int seat)
        {
            if (seat > 0 && Bay.RiddenBy(seat) == kind) Bay.Dismount(seat, Vector3.zero, Quaternion.identity);
        }

        /// <summary>Position in the main plot (x right, y away from the elevator).</summary>
        protected Vector2 Where(VehicleKind kind) => TestWorldLayout.Local(Place, Kit.VehicleAt(kind));

        /// <summary>Metres above the mean radius.</summary>
        protected float Height(VehicleKind kind) => Kit.VehicleAt(kind).magnitude - TestWorldLayout.Radius;

        /// <summary>Angle between the vehicle's own up and the radial up (degrees).</summary>
        protected float Tilt(VehicleKind kind)
        {
            Bay.Pose(kind, out var at, out var turn);
            return Vector3.Angle(turn * Vector3.up, Kit.Up(at));
        }

        /// <summary>Lets the running dig job of a vehicle end, so that mined and loaded volume belong together.</summary>
        protected IEnumerator Finish(VehicleKind kind)
        {
            for (float end = Time.time + 1; Time.time < end;) yield return null;
            Miner.Excavations.CompleteAll();
        }

        /// <summary>Runs steps inside a scenario (the station ticks one step per frame).</summary>
        protected static bool Step(IEnumerator steps) => steps.MoveNext();

        protected bool Home(VehicleKind kind) => StationKit.Inside(Plots, Kit.VehicleAt(kind));

        /// <summary>Vehicles that stand in the plots go home before the ground is put back.</summary>
        internal override void OnClear()
        {
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                var kind = (VehicleKind)v;
                if (Bay.Owned(kind) && Home(kind) && VehicleHomes.Of(kind).plot.Station != Id) World.SendHome(kind);
            }
        }
    }

    /// <summary>21: every vehicle on its place; getting on and off follows the seat rules.</summary>
    internal sealed class YardStation : DriveStation
    {
        private int boarded = -1, refused, left;

        public YardStation() : base("21")
        {
            Scenario("seats", Seats);
            Scenario("home", () => World.SendAllHome());
        }

        internal override void OnBuild()
        {
            boarded = -1;
            World.SendAllHome();
        }

        private void Seats()
        {
            World.SendAllHome();
            boarded = refused = left = 0;
            int seat = FreeSeat();
            if (seat <= 0) { Notes.Add("kein freier Platz"); return; }
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                var kind = (VehicleKind)v;
                Bay.Pose(kind, out var at, out var turn);
                if (!Bay.TryMount(kind, seat, at)) continue;
                boarded++;
                // A second driver, and the same driver on a second vehicle.
                if (!Bay.TryMount(kind, seat == 1 ? 2 : seat - 1, at) && !Bay.TryMount((VehicleKind)((v + 1) % VehicleBay.Count), seat, at)) refused++;
                if (Bay.Dismount(seat, at + Kit.Up(at) * 1.1f, turn) && Bay.Rider(kind) < 0) left++;
            }
            World.SendAllHome();
        }

        internal override void Collect(StationReport report)
        {
            int owned = 0, here = 0;
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                if (Bay.Owned((VehicleKind)v)) owned++;
                if (Home((VehicleKind)v)) here++;
            }
            report.Compare("testworld.row.vehicles", VehicleBay.Count, owned, StationUnit.None);
            report.Info("testworld.row.vehiclesHere", here);
            if (boarded < 0) return;
            report.Compare("testworld.row.boarded", VehicleBay.Count, boarded, StationUnit.None);
            report.Compare("testworld.row.secondDriver", VehicleBay.Count, refused, StationUnit.None);
            report.Compare("testworld.row.left", VehicleBay.Count, left, StationUnit.None);
        }
    }

    /// <summary>22: flat ground for speed; heavy vehicles are measured by the test driver, the ridden one live.</summary>
    internal sealed class TrackStation : DriveStation
    {
        private static readonly VehicleKind[] Heavy = { VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler, VehicleKind.Leviathan };
        private readonly float[] measured = new float[VehicleBay.Count], rolled = new float[VehicleBay.Count];
        private Vector3 last;
        private float speed, peak;

        public TrackStation() : base("22") => Scenario("speed", Measure);

        internal override void OnBuild()
        {
            System.Array.Clear(measured, 0, measured.Length);
            peak = 0;
        }

        private IEnumerator Measure()
        {
            foreach (var kind in Heavy)
            {
                Put(kind, -38, 0, 90);
                int seat = Board(kind);
                if (seat < 0) continue;
                float start = Time.time;
                while (Time.time < start + (kind == VehicleKind.Leviathan ? 4 : .6f)) { Bay.RemoteDrive(seat, new Vector3(0, 1, 0), 0); yield return null; }
                float from = Time.time;
                Vector3 a = Kit.VehicleAt(kind);
                while (Time.time < from + 1.5f) { Bay.RemoteDrive(seat, new Vector3(0, 1, 0), 0); yield return null; }
                Vector3 b = Kit.VehicleAt(kind);
                measured[(int)kind] = TestWorldLayout.Arc(a, b) / (Time.time - from);
                for (float end = Time.time + 2; Time.time < end;) { Bay.RemoteDrive(seat, Vector3.zero, 0); yield return null; }
                rolled[(int)kind] = TestWorldLayout.Arc(b, Kit.VehicleAt(kind));
                Leave(kind, seat);
                World.SendHome(kind);
            }
        }

        internal override void OnTick(float seconds)
        {
            var riding = Miner.Riding;
            Vector3 at = Miner.transform.position;
            if (seconds > 0) speed = Mathf.Lerp(speed, (at - last).magnitude / seconds, .1f);
            last = at;
            if (riding == null || !StationKit.Inside(Plots, Kit.Local(at), 25)) { peak = 0; return; }
            if (speed < 80) peak = Mathf.Max(peak, speed);
        }

        internal override void Collect(StationReport report)
        {
            var riding = Miner.Riding;
            if (riding != null)
            {
                report.Info("testworld.row.speedNow", speed, StationUnit.MetresPerSecond);
                report.Info("testworld.row.speedPeak", peak, StationUnit.MetresPerSecond);
            }
            foreach (var kind in Heavy)
            {
                if (measured[(int)kind] <= 0) continue;
                float wanted = Bay.Stage(kind).DriveSpeed;
                report.Compare("testworld.row.speed." + kind, wanted, measured[(int)kind], StationUnit.MetresPerSecond, wanted * .05f);
                report.Info("testworld.row.rolled", rolled[(int)kind], StationUnit.Metres);
            }
        }
    }

    /// <summary>23: ramps up and down. Heavy vehicles follow the ground, their visible tilt has a limit, nothing rolls over.</summary>
    internal sealed class RampStation : DriveStation
    {
        private readonly float[] reached = new float[TestWorldLayout.Ramps.Length], passed = new float[TestWorldLayout.Ramps.Length];
        private float tilt = -1;

        public RampStation() : base("23")
        {
            Scenario("ramps", () => Drive(VehicleKind.GiantDrill));
            Scenario("crawler", () => Drive(VehicleKind.CrystalCrawler));
        }

        internal override void OnBuild() => tilt = -1;

        private IEnumerator Drive(VehicleKind kind)
        {
            tilt = 0;
            System.Array.Clear(reached, 0, reached.Length);
            System.Array.Clear(passed, 0, passed.Length);
            for (int r = 0; r < TestWorldLayout.Ramps.Length; r++)
            {
                var ramp = TestWorldLayout.Ramps[r];
                float start = -(ramp.Run + TestWorldLayout.RampTop * .5f + 7);
                Put(kind, ramp.X, start);
                int seat = Board(kind);
                if (seat < 0) yield break;
                for (float end = Time.time + (-start * 2 / Bay.Stage(kind).DriveSpeed) + 1.5f; Time.time < end && Where(kind).y < -start;)
                {
                    Bay.RemoteDrive(seat, new Vector3(0, 1, 0), 0);
                    reached[r] = Mathf.Max(reached[r], Height(kind));
                    tilt = Mathf.Max(tilt, Tilt(kind));
                    yield return null;
                }
                passed[r] = Where(kind).y;
                Leave(kind, seat);
            }
            World.SendHome(kind);
        }

        internal override void Collect(StationReport report)
        {
            if (tilt < 0) return;
            report.Check("testworld.row.upright", tilt <= MaxTilt + 1);
            report.Info("testworld.row.tilt", tilt, StationUnit.Degrees);
            for (int r = 0; r < reached.Length; r++)
            {
                string key = "testworld.row.ramp" + Mathf.RoundToInt(TestWorldLayout.Ramps[r].Degrees);
                // The tracks climb steps of 1.6 m under a ten metre body: 20 degrees have to work, on the steeper ones the
                // nose meets the slope and the row only shows how far the vehicle got.
                if (TestWorldLayout.Ramps[r].Degrees <= 20) report.Check(key, passed[r] > 0 && reached[r] > TestWorldLayout.RampHeight - 1);
                else report.Info(key, reached[r], StationUnit.Metres);
            }
        }
    }

    /// <summary>24: free-standing steps against the climbing limit of each heavy vehicle.</summary>
    internal sealed class StepStation : DriveStation
    {
        private static readonly VehicleKind[] Heavy = { VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler };
        /// <summary>Highest point reached per vehicle and step; negative = not driven.</summary>
        private readonly float[,] top = new float[VehicleBay.Count, TestWorldLayout.Steps.Length];

        public StepStation() : base("24")
        {
            // A guest never builds, but it measures.
            Forget();
            foreach (var kind in Heavy)
            {
                var driven = kind;
                Scenario(kind.ToString(), () => Drive(driven));
            }
        }

        internal override void OnBuild() => Forget();

        private void Forget()
        {
            for (int v = 0; v < VehicleBay.Count; v++) for (int s = 0; s < TestWorldLayout.Steps.Length; s++) top[v, s] = -1;
        }

        private static float Climb(VehicleKind kind) => kind == VehicleKind.GiantDrill ? 1.6f : VehicleBay.Spec(kind).Climb;

        private IEnumerator Drive(VehicleKind kind)
        {
            for (int s = 0; s < TestWorldLayout.Steps.Length; s++)
            {
                float reach = VehicleBay.Spec(kind).Footprint.y * .5f, start = TestWorldLayout.StepZ - TestWorldLayout.StepHalfDepth - reach - 1.5f;
                Put(kind, TestWorldLayout.Steps[s].x, start);
                int seat = Board(kind);
                if (seat < 0) yield break;
                float height = 0, way = TestWorldLayout.StepZ - start;
                for (float end = Time.time + way / Bay.Stage(kind).DriveSpeed + .4f; Time.time < end;)
                {
                    Bay.RemoteDrive(seat, new Vector3(0, 1, 0), 0);
                    height = Mathf.Max(height, Height(kind));
                    yield return null;
                }
                top[(int)kind, s] = height;
                Leave(kind, seat);
            }
            World.SendHome(kind);
        }

        internal override void Collect(StationReport report)
        {
            foreach (var kind in Heavy)
            {
                if (top[(int)kind, 0] < 0) continue;
                int clear = 0, right = 0;
                for (int s = 0; s < TestWorldLayout.Steps.Length; s++)
                {
                    float step = TestWorldLayout.Steps[s].y, climb = Climb(kind);
                    // One-metre cells round the edge: steps close to the limit may go either way.
                    if (Mathf.Abs(step - climb) < .5f) continue;
                    clear++;
                    if (top[(int)kind, s] > step * .5f == step < climb) right++;
                }
                report.Compare("testworld.row.steps." + kind, clear, right, StationUnit.None);
            }
        }
    }

    /// <summary>25: digging with the heavy vehicles; what is missing in the ground is in the hold.</summary>
    internal sealed class VehicleMiningStation : DriveStation
    {
        private static readonly VehicleKind[] Diggers = { VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler };
        private readonly long[] loaded = new long[VehicleBay.Count];
        private readonly bool[] driven = new bool[VehicleBay.Count];
        private long mined, room;
        private bool digging, full, stopped;

        public VehicleMiningStation() : base("25")
        {
            Scenario("borer", () => Run(4.5f, VehicleKind.GiantDrill));
            Scenario("wheel", () => Run(9, VehicleKind.BucketWheel));
            Scenario("crawler", () => Run(4, VehicleKind.CrystalCrawler));
            Scenario("together", () => Run(9, Diggers));
            Scenario("full", Full);
        }

        internal override void OnBuild()
        {
            System.Array.Clear(loaded, 0, loaded.Length);
            System.Array.Clear(driven, 0, driven.Length);
            mined = 0;
            digging = full = false;
        }

        internal override bool TakesMined(Vector3Int cell, MaterialId material)
        {
            if (!digging || !StationKit.Inside(Plots, cell, 20)) return false;
            mined += StationKit.Unit;
            return true;
        }

        private void Ready(VehicleKind kind, bool together = false)
        {
            switch (kind)
            {
                case VehicleKind.GiantDrill: Put(kind, TestWorldLayout.VehicleWallX, TestWorldLayout.VehicleWallZ - 9); break;
                // The wheel hangs 16 m in front of the slew centre.
                case VehicleKind.BucketWheel: Put(kind, TestWorldLayout.VehicleBankX, TestWorldLayout.VehicleWallZ - 15); break;
                // Its swath is 22 m wide: beside the others it works on the spot, or it would dig the ground from under them.
                default: Put(kind, 0, together ? -23 : -19); break;
            }
        }

        private void Refill()
        {
            foreach (var kind in Diggers) if (Home(kind)) World.SendHome(kind);
            foreach (var plot in Plots) Kit.Planet.RestoreColumn(TestWorldLayout.Direction(plot), plot.Radius + 6, World.Ledger.Restore);
            Kit.Planet.FlushAllNow();
            Physics.SyncTransforms();
            OnBuild();
        }

        private IEnumerator Run(float seconds, params VehicleKind[] kinds)
        {
            Refill();
            var seats = new int[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                Ready(kinds[i], kinds.Length > 1);
                driven[(int)kinds[i]] = true;
                seats[i] = Board(kinds[i]);
            }
            digging = true;
            for (int i = 0; i < kinds.Length; i++)
            {
                if (HeavyControl.Profile(kinds[i]).Modes && !Bay.Driver(kinds[i]).RequestMode(seats[i])) Notes.Add(kinds[i] + ": Arbeitsmodus abgelehnt");
                // Nobody slews here: the wheel swings by itself (its default is the hand slew, #466).
                if (kinds[i] == VehicleKind.BucketWheel) Bay.SetPattern(kinds[i], DigPattern.Pendulum);
            }
            for (float end = Time.time + seconds; Time.time < end;)
            {
                for (int i = 0; i < kinds.Length; i++)
                    // The wheel works standing; borer and crawler advance while they dig.
                    Bay.RemoteDrive(seats[i], new Vector3(0, kinds[i] == VehicleKind.BucketWheel || kinds[i] == VehicleKind.CrystalCrawler && kinds.Length > 1 ? 0 : 1, kinds[i] == VehicleKind.GiantDrill ? Level(kinds[i]) : 0), HeavyControl.DigFlag);
                yield return null;
            }
            for (var rest = Finish(kinds[0]); Step(rest);) yield return null;
            digging = false;
            for (int i = 0; i < kinds.Length; i++)
            {
                loaded[(int)kinds[i]] = Bay.Cargo(kinds[i]).Amount;
                Leave(kinds[i], seats[i]);
            }
        }

        /// <summary>Lift input that brings the borer's nose to the horizon.</summary>
        private float Level(VehicleKind kind) => Mathf.Clamp(-Bay.Driver(kind).Pitch, -1, 1);

        private IEnumerator Full()
        {
            const VehicleKind kind = VehicleKind.CrystalCrawler;
            Refill();
            Ready(kind);
            driven[(int)kind] = true;
            var hold = Bay.Cargo(kind);
            room = 40 * StationKit.Unit;
            long filled = StationKit.Fill(hold, MaterialId.Stone, hold.Free - room);
            World.Ledger.Conjure(MaterialId.Stone, filled);
            int seat = Board(kind);
            digging = true;
            for (float end = Time.time + 3; Time.time < end;)
            {
                Bay.RemoteDrive(seat, new Vector3(0, 1, 0), HeavyControl.DigFlag);
                yield return null;
            }
            stopped = Bay.Driver(kind).Full && !Bay.Driver(kind).Digging;
            for (var rest = Finish(kind); Step(rest);) yield return null;
            digging = false;
            loaded[(int)kind] = hold.Amount - filled;
            full = true;
            Leave(kind, seat);
        }

        internal override void Collect(StationReport report)
        {
            long sum = 0;
            foreach (var kind in Diggers)
            {
                sum += loaded[(int)kind];
                if (!driven[(int)kind] || digging) continue;
                if (loaded[(int)kind] > 0) report.Info("testworld.row.loaded." + kind, Metres(loaded[(int)kind]), StationUnit.CubicMetres);
                else report.Check("testworld.row.loaded." + kind, false, Busy);
            }
            if (mined > 0 && !digging) report.Compare("testworld.row.minedLoaded", Metres(mined), Metres(sum));
            if (!full) return;
            report.Compare("testworld.row.roomUsed", Metres(room), Metres(sum));
            report.Check("testworld.row.fullStops", stopped);
        }
    }

    /// <summary>26: a loaded hauler at a hopper with a chain to the port in front of it; collector and transfer beam beside it.</summary>
    internal sealed class TransferStation : DriveStation
    {
        private const float HopperX = 3, HopperZ = 4;
        private const VehicleKind Hauler = VehicleKind.HoverHauler, Collector = VehicleKind.DriftCollector, Drill = VehicleKind.GiantDrill;
        private static readonly MaterialId Goods = TestWorldLayout.PortMaterial("26");
        private double beamed = -1, collected = -1, leftInPack;
        private bool loaded;

        public TransferStation() : base("26")
        {
            Scenario("unload", Unload);
            Scenario("beam", Beam);
            Scenario("collect", Collect);
        }

        public override StationBudget Budget => new StationBudget().Beam(1, 2);

        internal override void OnBuild()
        {
            beamed = collected = -1;
            Kit.Chain("Umschlag → Port", At(HopperX, HopperZ), Kit.PortOf("26"), 0);
            Load();
        }

        private void Load()
        {
            // An earlier load may have gone home with the hauler: the account starts from what is here now.
            Audit.BeginCount();
            Kit.Count(Plots, Audit);
            Audit.Rebase();
            loaded = true;
            Put(Hauler, HopperX - 7, HopperZ - 4);
            Feed(Bay.Cargo(Hauler), Goods, 300);
        }

        private IEnumerator Unload()
        {
            if (!loaded || !Home(Hauler) || Bay.Cargo(Hauler).Amount == 0) Load();
            int seat = Board(Hauler);
            if (seat < 0) yield break;
            Bay.Pose(Hauler, out var at, out var turn);
            for (float end = Time.time + 40; Time.time < end && Bay.Cargo(Hauler).Amount > 0;)
            {
                // Feeds what fits into the hopper; without room this is the key for getting off, so only with room.
                var line = Kit.LineAt(At(HopperX, HopperZ), 6);
                if (line == null) break;
                if (line.Chain.Hopper.Free > 0) Miner.Beams.Feed(Bay.Cargo(Hauler), at, VehicleBay.Spec(Hauler).UnloadRange);
                yield return null;
            }
            Bay.Dismount(seat, at + Kit.Up(at) * 1.1f, turn);
        }

        /// <summary>The hauler's transfer beam (stage 2) empties the borer beside it.</summary>
        private IEnumerator Beam()
        {
            loaded = false;
            Put(Drill, HopperX - 7, HopperZ - 14);
            var hold = Bay.Cargo(Drill);
            World.Ledger.Conjure(MaterialId.Stone, StationKit.Fill(hold, MaterialId.Stone, 200 * StationKit.Unit));
            World.SendHome(Collector);
            Put(Hauler, HopperX - 7, HopperZ - 4);
            int seat = Board(Hauler);
            for (float end = Time.time + 5; Time.time < end && hold.Amount > 0;) yield return null;
            beamed = Metres(Bay.Cargo(Hauler).AmountOf(MaterialId.Stone));
            Bay.Pose(Hauler, out var at, out var turn);
            if (seat > 0) Bay.Dismount(seat, at + Kit.Up(at) * 1.1f, turn);
            World.SendHome(Drill);
            World.SendHome(Hauler);
        }

        /// <summary>A backpack filled to four fifths beside the parked collector.</summary>
        private IEnumerator Collect()
        {
            var pack = Miner.Inventory;
            Put(Collector, HopperX + 5, HopperZ - 9);
            int missing = (int)(Metres(pack.Capacity) * .8 - Metres(pack.Amount)) + 1;
            if (missing > 0 && !World.Give(MaterialId.Stone, missing)) Notes.Add("Rucksack nimmt nichts an");
            // The uplink skill sends a little of the pack to orbit meanwhile, so only the collector's own hold counts.
            var hold = Bay.Cargo(Collector);
            for (float end = Time.time + 3; Time.time < end && hold.Amount == 0;) yield return null;
            collected = Metres(hold.Amount);
            leftInPack = Metres(pack.Amount);
        }

        internal override void Collect(StationReport report)
        {
            var line = Kit.LineAt(At(HopperX, HopperZ), 6);
            report.Check("testworld.row.connected", line != null && Kit.Beams.IsConnected(line));
            if (loaded && Home(Hauler))
            {
                Audit.BeginCount();
                Kit.Count(Plots, Audit);
                Audit.Count(Bay.Cargo(Hauler));
                Audit.Report(report, "testworld.row.balance");
                report.Info("testworld.row.inHold", Metres(Bay.Cargo(Hauler).Amount), StationUnit.CubicMetres);
            }
            if (line != null) report.Info("testworld.row.arrived", Metres(line.Chain.Delivered), StationUnit.CubicMetres, Goods);
            if (beamed >= 0) report.Compare("testworld.row.beamed", 200, beamed);
            if (collected < 0) return;
            report.Info("testworld.row.collected", collected, StationUnit.CubicMetres);
            report.Check("testworld.row.packEmpty", collected > 0 && leftInPack < 1e-3);
        }
    }

    /// <summary>27: freshly dug ground under parked vehicles.</summary>
    internal sealed class DugGroundStation : DriveStation
    {
        private const VehicleKind Bike = VehicleKind.HoverBike, Drill = VehicleKind.GiantDrill;
        private float bikeBefore = float.NaN, drillBefore;

        public DugGroundStation() : base("27")
        {
            Scenario("crater", Crater);
            Scenario("trench", () => Dig(ExcavationShape.Box(Point(-12, 0, -9), Point(12, 0, -9), 1.5f, TestWorldLayout.Point(Place, 0, -9))));
        }

        internal override void OnBuild() => bikeBefore = float.NaN;

        private Vector3 Point(float x, float height, float z) => TestWorldLayout.Point(Place, x, z) * (TestWorldLayout.Radius + height);

        private void Dig(in ExcavationShape shape)
        {
            var bin = new HarvestInventory(long.MaxValue / 4);
            Miner.Excavations.RunNow(new ExcavationJob(shape, bin, CellGate.Unrestricted(null)));
            World.Ledger.Discard(bin);
        }

        private void Crater()
        {
            Put(Bike, -7, 5);
            Put(Drill, 7, 5);
            bikeBefore = Height(Bike);
            drillBefore = Height(Drill);
            Dig(ExcavationShape.Sphere(Point(-7, 0, 5), 4));
            Dig(ExcavationShape.Sphere(Point(7, 0, 5), 5));
        }

        /// <summary>Distance of a parked vehicle to the solid ground below it.</summary>
        private float Gap(VehicleKind kind)
        {
            Vector3 at = Kit.VehicleAt(kind), up = at.normalized;
            return Kit.Planet.TryVoxelRay(at + up, -up, 40, out var point, out _, out _) ? (at - point).magnitude : 40;
        }

        internal override void Collect(StationReport report)
        {
            if (float.IsNaN(bikeBefore) || !Home(Bike) || !Home(Drill)) return;
            float bike = bikeBefore - Height(Bike), drill = drillBefore - Height(Drill);
            report.Check("testworld.row.bikeSank", bike > 2, true);
            report.Info("testworld.row.sankBy", bike, StationUnit.Metres);
            report.Check("testworld.row.drillSank", drill > 2, true);
            report.Info("testworld.row.sankBy", drill, StationUnit.Metres);
            report.Check("testworld.row.onGround", Gap(Bike) < 1.2f && Gap(Drill) < 1.2f, true);
        }
    }

    /// <summary>28: solid rock for the leviathan; everything it swallows goes straight to orbit.</summary>
    internal sealed class LeviathanStation : DriveStation
    {
        private const VehicleKind Kind = VehicleKind.Leviathan;
        private long mined, swallowed;
        private bool digging;
        private float held = -1, drift;

        public LeviathanStation() : base("28")
        {
            Scenario("maw", Maw);
            Scenario("layer", Layer);
        }

        internal override void OnBuild()
        {
            mined = swallowed = 0;
            digging = false;
            held = -1;
            World.SendHome(Kind);
        }

        internal override bool TakesMined(Vector3Int cell, MaterialId material)
        {
            if (!digging || !StationKit.Inside(Plots, cell, 50)) return false;
            mined += StationKit.Unit;
            return true;
        }

        private IEnumerator Maw()
        {
            World.SendHome(Kind);
            int seat = Board(Kind);
            if (seat < 0) yield break;
            long before = Bay.Driver(Kind).SwallowedTotal;
            mined = 0;
            digging = true;
            // Down first, so that the mouth lies in the rock: it eats its way (#579).
            for (float end = Time.time + 3; Time.time < end;) { Bay.RemoteDrive(seat, new Vector3(0, 0, -1), HeavyControl.DigFlag); yield return null; }
            for (float end = Time.time + 1.5f; Time.time < end;) { Bay.RemoteDrive(seat, new Vector3(0, 1, 0), HeavyControl.DigFlag); yield return null; }
            for (var rest = Finish(Kind); Step(rest);) yield return null;
            digging = false;
            swallowed = Bay.Driver(Kind).SwallowedTotal - before;
            Leave(Kind, seat);
        }

        private IEnumerator Layer()
        {
            World.SendHome(Kind);
            int seat = Board(Kind);
            if (seat < 0) yield break;
            for (float end = Time.time + 1.5f; Time.time < end;) { Bay.RemoteDrive(seat, new Vector3(0, 0, -1), HeavyControl.DigFlag); yield return null; }
            for (var rest = Finish(Kind); Step(rest);) yield return null;
            var driver = Bay.Driver(Kind);
            if (driver.Pattern != DigPattern.Layer) driver.RequestPattern(seat);
            held = Kit.VehicleAt(Kind).magnitude;
            drift = 0;
            // The dive keys do nothing now.
            for (float end = Time.time + 2.5f; Time.time < end;)
            {
                Bay.RemoteDrive(seat, new Vector3(0, 1, -1), 0);
                drift = Mathf.Max(drift, Mathf.Abs(Kit.VehicleAt(Kind).magnitude - held));
                yield return null;
            }
            Leave(Kind, seat);
            World.SendHome(Kind);
        }

        internal override void Collect(StationReport report)
        {
            report.Info("testworld.row.depth", Bay.Driver(Kind) ? Bay.Driver(Kind).SwimDepth : 0, StationUnit.Metres);
            if (mined > 0 && !digging) report.Compare("testworld.row.minedOrbit", Metres(mined), Metres(swallowed));
            if (held >= 0) report.Compare("testworld.row.layerDrift", 0, drift, StationUnit.Metres, .2);
        }
    }
}
