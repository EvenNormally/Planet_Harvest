using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Bucket-wheel excavator (Plan 3.4, "Sohlenregel"): the working level is a fixed distance from the planet centre,
    /// no cell with its centre below it is ever removed, the level is kept on restart, steering and slopes and changes
    /// only by confirmation on an even stand; the slew cuts one capsule per job, at most 10° apart, so the cut does not
    /// depend on the frame rate. Runs on the analytic test sphere (radius 40, planet-local metres, cell size 1) with the
    /// same pure classes and the same <see cref="ExcavationJob"/> the driver uses.
    /// </summary>
    public class StripBenchTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const int SphereRadius = 40;
        /// <summary>Floor radius of the cleared stand (cells with their centre at or above it are removed).</summary>
        private const float StandFloor = 30.3f;
        private static readonly Vector2 Tracks = new Vector2(9, 12);
        private const float Above = 2, Below = 3.7f, Reach = VehicleUpgrades.ExcavatorBoom;

        private static HarvestInventory Hold(long cubicMetres = 10_000_000) => new HarvestInventory(cubicMetres * Unit);

        private static Vector3 Centre(Vector3Int cell) => (Vector3)cell + Vector3.one * .5f;

        private static int Run(VoxelData terrain, ExcavationJob job, List<Vector3Int> mined)
        {
            for (int guard = 0; job.Running && guard < 100000; guard++) job.Step(terrain, 1 << 20, mined);
            Assert.IsFalse(job.Running, "The job ends.");
            return job.Mined;
        }

        /// <summary>
        /// Clears an even stand on the +y side: every cell whose centre is at least <see cref="StandFloor"/> from the
        /// centre, within |x| ≤ 10 and <paramref name="back"/> ≤ z ≤ <paramref name="front"/>. Beyond it the sphere
        /// stands as a wall up to its surface (radius 40).
        /// </summary>
        private static void ClearStand(VoxelData terrain, float back = -10, float front = 14)
        {
            bool Keep(Vector3Int cell)
            {
                var c = Centre(cell);
                return !(c.y > 0 && c.magnitude >= StandFloor && Mathf.Abs(c.x) <= 10 && c.z >= back && c.z <= front);
            }
            var shape = new ExcavationShape(new Vector3(0, 35, back), new Vector3(0, 35, front), 16);
            Run(terrain, new ExcavationJob(shape, Hold(), Keep), new List<Vector3Int>());
        }

        /// <summary>Vehicle position on the stand: the ground below the +y axis point.</summary>
        private static Vector3 Stand(VoxelData terrain, Vector3 near)
        {
            float ground = StripBench.ProbeGround(terrain, 1, near, Above + 1, Below + 2);
            Assert.Greater(ground, 0, "ground below the stand");
            return near.normalized * ground;
        }

        private static BenchDecision Engage(StripBench bench, VoxelData terrain, Vector3 position, Vector3 heading, bool confirmed)
        {
            var probes = new float[StripBench.ProbeCount];
            StripBench.Measure(terrain, 1, position, heading, Tracks, Above, Below, probes);
            return bench.Engage(probes, probes.Length, confirmed);
        }

        /// <summary>One excavator job exactly as the driver builds it: capsule from the slew, level rule in the gate.</summary>
        private static ExcavationJob Job(BucketWheelSweep sweep, Vector3 position, Vector3 heading, float level, float wheel,
            HarvestInventory hold, StrataMap strata = null, int hardness = 5)
        {
            var shape = sweep.NextCut(position, heading, level, Reach, wheel, 1);
            var gate = new CellGate(strata, new Clearance(hardness), cell => !StripBench.MayRemove(cell, level, 1));
            return new ExcavationJob(shape, hold, in gate);
        }

        private static List<Vector3Int> NewlyRemoved(VoxelData terrain, HashSet<Vector3Int> before)
        {
            var list = new List<Vector3Int>();
            foreach (var cell in terrain.Removed) if (!before.Contains(cell)) list.Add(cell);
            return list;
        }

        private static void AssertAboveLevel(IEnumerable<Vector3Int> cells, float level, string context)
        {
            foreach (var cell in cells)
                Assert.GreaterOrEqual(Centre(cell).magnitude, level, $"{context}: {cell} has its centre below the level {level:0.000}");
        }

        [Test]
        public void StripBench_MayRemove_EqualsCentreRadiusRule()
        {
            const float level = 30.3f;
            var terrain = new VoxelData(SphereRadius);
            int checkedCells = 0;
            for (int x = -SphereRadius; x < SphereRadius; x++)
            for (int y = -SphereRadius; y < SphereRadius; y++)
            for (int z = -SphereRadius; z < SphereRadius; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (!terrain.IsSolid(cell)) continue;
                double r = System.Math.Sqrt((x + .5) * (x + .5) + (y + .5) * (y + .5) + (z + .5) * (z + .5));
                Assert.AreEqual(r >= level, StripBench.MayRemove(cell, level, 1), cell.ToString());
                checkedCells++;
            }
            Assert.Greater(checkedCells, 200000, "the whole sphere was checked");

            // The same rule inside a real job: a cut through the whole sphere removes exactly the cells at or above it.
            int before = terrain.SolidCount;
            var mined = new List<Vector3Int>();
            var gate = CellGate.Unrestricted(cell => !StripBench.MayRemove(cell, level, 1));
            Run(terrain, new ExcavationJob(ExcavationShape.Sphere(Vector3.zero, SphereRadius + 2), Hold(), in gate), mined);
            AssertAboveLevel(mined, level, "full cut");
            for (int x = -SphereRadius; x < SphereRadius; x++)
            for (int y = -SphereRadius; y < SphereRadius; y++)
            for (int z = -SphereRadius; z < SphereRadius; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (terrain.IsSolid(cell)) Assert.Less(Centre(cell).magnitude, level, $"{cell} stayed although it lies above the level");
            }
            Assert.AreEqual(before - mined.Count, terrain.SolidCount, "every removed cell counted once");
        }

        [Test]
        public void BucketWheel_LateralWall_RemovesNothingBelowLevel()
        {
            var terrain = new VoxelData(SphereRadius);
            ClearStand(terrain);
            var position = Stand(terrain, new Vector3(0, 31, 0));
            var heading = Vector3.forward;
            var bench = new StripBench();
            Assert.AreEqual(BenchDecision.SetFirst, Engage(bench, terrain, position, heading, false), "even stand sets the level");
            float level = bench.Level;
            Assert.Less(Mathf.Abs(level - position.magnitude), StripBench.Tolerance);

            var before = new HashSet<Vector3Int>(terrain.Removed);
            var sweep = new BucketWheelSweep();
            var stage = VehicleUpgrades.Stage(VehicleKind.BucketWheel, 0);
            sweep.Configure(stage.SlewLimit, stage.SlewRate);
            var hold = Hold();
            var mined = new List<Vector3Int>();
            // Out to one side, across to the other and back: every slew angle of the stage once in each direction.
            for (int i = 0; i < 26; i++)
            {
                sweep.Accumulate(BucketWheelSweep.JobInterval);
                int count = Run(terrain, Job(sweep, position, heading, level, stage.CutRadius, hold), mined);
                TestContext.WriteLine($"Schwenk {sweep.Angle,6:0.0}°: {count} Zellen");
            }
            var removed = NewlyRemoved(terrain, before);
            AssertAboveLevel(removed, level, "lateral wall");
            Assert.Greater(removed.Count, 500, "the wheel cuts the wall in front of the stand");
            Assert.AreEqual(removed.Count * Unit, hold.Amount, "every removed cell booked once");
        }

        [Test]
        public void ContinuousOperation_NoRadiusLoss()
        {
            var terrain = new VoxelData(SphereRadius);
            ClearStand(terrain);
            var position = Stand(terrain, new Vector3(0, 31, 0));
            var heading = Vector3.forward;
            var bench = new StripBench();
            var sweep = new BucketWheelSweep();
            var stage = VehicleUpgrades.Stage(VehicleKind.BucketWheel, 0);
            sweep.Configure(stage.SlewLimit, stage.SlewRate);
            var before = new HashSet<Vector3Int>(terrain.Removed);
            var mined = new List<Vector3Int>();
            // A small hold that fills again and again: full, stop, unload, restart.
            var hold = Hold(300);
            long booked = 0;
            float level = 0;
            int fullStops = 0;
            for (int cycle = 0; cycle < 200; cycle++)
            {
                var decision = Engage(bench, terrain, position, heading, false);
                Assert.IsFalse(StripBench.Refused(decision), $"cycle {cycle}: {decision}, stand {bench.Stand:0.00}, spread {bench.Spread:0.00}");
                if (cycle == 0) level = bench.Level;
                Assert.AreEqual(level, bench.Level, $"cycle {cycle}: the level never moves by itself");

                sweep.Accumulate(BucketWheelSweep.JobInterval);
                var job = Job(sweep, position, heading, level, stage.CutRadius, hold);
                Run(terrain, job, mined);
                if (job.State == ExcavationState.Full || hold.Free < Unit)
                {
                    // Full: stop, unload at the hopper, start again (the slew does not connect to the last cut).
                    booked += hold.Amount;
                    hold = Hold(300);
                    sweep.Break();
                    fullStops++;
                }
                if (cycle % 4 == 3)
                {
                    // Advance 0.25 m along the ground (radial ground following, heading kept tangential).
                    Vector3 next = position + heading * .25f;
                    float ground = StripBench.ProbeGround(terrain, 1, next, Above, Below);
                    Assert.Greater(ground, 0, $"cycle {cycle}: ground ahead");
                    position = next.normalized * ground;
                    heading = Vector3.ProjectOnPlane(heading, position.normalized).normalized;
                }
                float stand = StripBench.ProbeGround(terrain, 1, position, Above, Below);
                Assert.GreaterOrEqual(stand, level - .97f, $"cycle {cycle}: the machine never sinks below its level");
            }
            booked += hold.Amount;
            var removed = NewlyRemoved(terrain, before);
            AssertAboveLevel(removed, level, "continuous operation");
            Assert.Greater(removed.Count, 1000, "it really dug");
            Assert.Greater(fullStops, 0, "the hold ran full at least once");
            Assert.AreEqual(removed.Count * Unit, booked, "every removed cell booked once across all unloads");
            Assert.AreEqual(1, bench.LevelChanges, "set once, never changed");
        }

        [Test]
        public void Reengage_Hysteresis()
        {
            const float level = 30;
            var scratch = new float[StripBench.ProbeCount];
            float[] All(float r) => new[] { r, r, r, r, r, r };
            BenchDecision Decide(float l, float[] probes, bool confirmed) =>
                StripBench.Decide(l, probes, probes.Length, confirmed, scratch, out _, out _, out _);

            Assert.AreEqual(BenchDecision.Keep, Decide(level, All(level + .97f), false), "L + 0.97 keeps");
            Assert.AreEqual(BenchDecision.Keep, Decide(level, All(level - .97f), false), "L - 0.97 keeps");
            Assert.AreEqual(BenchDecision.Keep, Decide(level, All(level - 1.5f), false), "the tolerance is inclusive");
            Assert.AreEqual(BenchDecision.RefuseNeedsConfirm, Decide(level, All(level - 1.6f), false), "L - 1.6 needs a confirmation");
            Assert.AreEqual(BenchDecision.Relevel, Decide(level, All(level - 1.6f), true), "confirmed on an even stand");
            var uneven = new[] { level - 1.6f, level - 1.6f, level - 1.6f, level - 1.6f, level - .1f, level - 1.6f };
            Assert.AreEqual(BenchDecision.RefuseUneven, Decide(level, uneven, true), "spread 1.5 is refused even when confirmed");
            Assert.AreEqual(BenchDecision.RefuseUneven, Decide(0, uneven, false), "no first level on an uneven stand");
            Assert.AreEqual(BenchDecision.RefuseUneven, Decide(0, new[] { level, level, level, 0, 0, 0 }, false), "fewer than four probes");
            Assert.AreEqual(BenchDecision.RefuseUneven, Decide(level, All(0), true), "no ground at all");
            Assert.AreEqual(BenchDecision.SetFirst, Decide(0, All(level), false));

            var bench = new StripBench();
            Assert.AreEqual(BenchDecision.SetFirst, bench.Engage(All(level), 6, false));
            Assert.AreEqual(level, bench.Level);
            Assert.AreEqual(BenchDecision.RefuseNeedsConfirm, bench.Engage(All(level - 1.6f), 6, false));
            Assert.AreEqual(level, bench.Level, "a refusal keeps the level");
            Assert.AreEqual(BenchDecision.Relevel, bench.Engage(All(level - 1.6f), 6, true));
            Assert.AreEqual(level - 1.6f, bench.Level, 1e-4f);
            Assert.AreEqual(2, bench.LevelChanges);
            bench.Assign(float.NaN);
            Assert.AreEqual(0, bench.Level, "implausible levels are cleared");
        }

        [TestCase(.016f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void LowFrameRate_NoRibsNoUndercut(float frame)
        {
            var terrain = new VoxelData(SphereRadius);
            ClearStand(terrain);
            var position = Stand(terrain, new Vector3(0, 31, 0));
            var heading = Vector3.forward;
            var bench = new StripBench();
            Assert.AreEqual(BenchDecision.SetFirst, Engage(bench, terrain, position, heading, false));
            float level = bench.Level;
            var stage = VehicleUpgrades.Stage(VehicleKind.BucketWheel, 0);
            var sweep = new BucketWheelSweep();
            sweep.Configure(stage.SlewLimit, stage.SlewRate);
            var before = new HashSet<Vector3Int>(terrain.Removed);
            var hold = Hold();
            var mined = new List<Vector3Int>();
            // Frames of the given length; a job starts every half second (and never more often than a frame).
            float nextDig = 0;
            int jobs = 0;
            for (float t = 0; t < 30; t += frame)
            {
                sweep.Accumulate(frame);
                if (t < nextDig) continue;
                nextDig = t + BucketWheelSweep.JobInterval;
                Run(terrain, Job(sweep, position, heading, level, stage.CutRadius, hold), mined);
                jobs++;
            }
            Assert.Greater(jobs, 10);
            AssertAboveLevel(NewlyRemoved(terrain, before), level, $"frame {frame}");
            // No ribs: along the whole arc every column inside the wheel is cleared from the hub down to 1 m above the level.
            for (float angle = -stage.SlewLimit; angle <= stage.SlewLimit + 1e-3f; angle += 1)
            {
                Vector3 hub = BucketWheelSweep.Hub(position, heading, angle, Reach, level, stage.CutRadius);
                Vector3 down = -hub.normalized;
                for (int k = 0; k <= 3; k++)
                {
                    var cell = Vector3Int.FloorToInt(hub + down * k);
                    Assert.IsFalse(terrain.IsSolid(cell), $"frame {frame}: rib at {angle:0}°, {k} m below the hub ({cell})");
                }
            }
        }

        [TestCase(5f)]
        [TestCase(6.5f)]
        [TestCase(9f)]
        public void LargeWheel_ShapeBelowLevelIsClipped(float wheel)
        {
            var terrain = new VoxelData(SphereRadius);
            ClearStand(terrain);
            var position = Stand(terrain, new Vector3(0, 31, 0));
            var heading = Vector3.forward;
            var bench = new StripBench();
            Assert.AreEqual(BenchDecision.SetFirst, Engage(bench, terrain, position, heading, false));
            float level = bench.Level;
            var sweep = new BucketWheelSweep();
            sweep.Configure(50, 18);
            var before = new HashSet<Vector3Int>(terrain.Removed);
            var hold = Hold();
            var mined = new List<Vector3Int>();
            int clipped = 0;
            for (int i = 0; i < 14; i++)
            {
                sweep.Accumulate(BucketWheelSweep.JobInterval);
                var job = Job(sweep, position, heading, level, wheel, hold);
                // Solid cells of the shape whose centre lies below the level: the wheel reaches them, the rule keeps them.
                var shape = job.Shape;
                for (int x = shape.Min.x; x <= shape.Max.x; x++)
                for (int y = shape.Min.y; y <= shape.Max.y; y++)
                for (int z = shape.Min.z; z <= shape.Max.z; z++)
                {
                    var cell = new Vector3Int(x, y, z);
                    if (shape.Contains(cell) && terrain.IsSolid(cell) && !StripBench.MayRemove(cell, level, 1)) clipped++;
                }
                Run(terrain, job, mined);
            }
            var removed = NewlyRemoved(terrain, before);
            Assert.Greater(clipped, 0, "the wheel shape reaches below the level");
            Assert.Greater(removed.Count, 0);
            AssertAboveLevel(removed, level, $"wheel r {wheel}");
            float closest = float.MaxValue;
            foreach (var cell in removed) closest = Mathf.Min(closest, Centre(cell).magnitude - level);
            TestContext.WriteLine($"Rad r {wheel}: {removed.Count} Zellen, {clipped} unter der Ebene abgeschnitten, kleinster Abstand {closest:0.000} m");
        }

        [Test]
        public void Steering_Slope_DoNotMoveLevel()
        {
            var terrain = new VoxelData(SphereRadius);
            ClearStand(terrain);
            var position = Stand(terrain, new Vector3(0, 31, 0));
            var bench = new StripBench();
            Assert.AreEqual(BenchDecision.SetFirst, Engage(bench, terrain, position, Vector3.forward, false));
            float level = bench.Level;
            // Steering on the stand: other headings keep the level.
            foreach (float yaw in new[] { 15f, 30f, -45f, 90f })
            {
                Vector3 heading = Quaternion.AngleAxis(yaw, position.normalized) * Vector3.forward;
                Assert.AreEqual(BenchDecision.Keep, Engage(bench, terrain, position, heading, false), $"yaw {yaw}");
                Assert.AreEqual(level, bench.Level, $"yaw {yaw}");
            }
            // A sloped stand within the tolerance (tracks tilted, probes scattered) keeps it too.
            var slope = new[] { level + .4f, level + 1.1f, level - .2f, level + .6f, level + .3f, level + .9f };
            Assert.AreEqual(BenchDecision.Keep, bench.Engage(slope, slope.Length, false));
            Assert.AreEqual(level, bench.Level);
            Assert.AreEqual(1, bench.LevelChanges);
            // The hub height depends only on the level and the wheel: not on heading, slew, tilt or the stand height.
            foreach (float yaw in new[] { 0f, 40f, -70f })
            foreach (float lift in new[] { 0f, .9f, -.6f })
            foreach (float slew in new[] { -35f, 0f, 50f })
            {
                Vector3 at = position.normalized * (position.magnitude + lift) + Vector3.right * lift;
                Vector3 heading = Quaternion.AngleAxis(yaw, at.normalized) * (Vector3.forward + Vector3.up * .3f);
                Vector3 hub = BucketWheelSweep.Hub(at, heading, slew, Reach, level, 5);
                Assert.AreEqual(level + 5 - BucketWheelSweep.FloorOverlap, hub.magnitude, 1e-3f, $"yaw {yaw}, lift {lift}, slew {slew}");
            }
        }

        [Test]
        public void MixedHardnessWall_OnlyAllowedCellsRemoved()
        {
            // Stand higher up so the wall holds H3 (below about r 35.6), H2 and H1 (above about r 38.7).
            var terrain = new VoxelData(SphereRadius);
            var strata = new StrataMap(SphereRadius, 1);
            bool Keep(Vector3Int cell)
            {
                var c = Centre(cell);
                return !(c.y > 0 && c.magnitude >= 34.3f && Mathf.Abs(c.x) <= 10 && c.z >= -10 && c.z <= 14);
            }
            Run(terrain, new ExcavationJob(new ExcavationShape(new Vector3(0, 37, -10), new Vector3(0, 37, 14), 14), Hold(), Keep),
                new List<Vector3Int>());
            var position = Stand(terrain, new Vector3(0, 35, 0));
            var heading = Vector3.forward;
            var bench = new StripBench();
            Assert.AreEqual(BenchDecision.SetFirst, Engage(bench, terrain, position, heading, false));
            float level = bench.Level;
            var stage = VehicleUpgrades.Stage(VehicleKind.BucketWheel, 0);
            Assert.AreEqual(2, stage.Hardness, "stage 0 cuts up to H2");
            var sweep = new BucketWheelSweep();
            sweep.Configure(stage.SlewLimit, stage.SlewRate);
            var before = new HashSet<Vector3Int>(terrain.Removed);
            var hold = Hold();
            var mined = new List<Vector3Int>();
            int refused = 0, hardest = 0;
            for (int i = 0; i < 12; i++)
            {
                sweep.Accumulate(BucketWheelSweep.JobInterval);
                var job = Job(sweep, position, heading, level, stage.CutRadius, hold, strata, stage.Hardness);
                if (job.FullyRefused) continue;
                Run(terrain, job, mined);
                refused += job.Refused;
                hardest = Mathf.Max(hardest, job.HardestRefused);
            }
            var removed = NewlyRemoved(terrain, before);
            Assert.Greater(removed.Count, 0, "the soft layers are cut");
            Assert.Greater(refused, 0, "the hard layer stays");
            Assert.AreEqual(3, hardest, "the wall's hard layer is H3");
            AssertAboveLevel(removed, level, "mixed wall");
            foreach (var cell in removed)
                Assert.LessOrEqual(StrataMap.Hardness(strata.At(cell)), stage.Hardness, $"{cell} is harder than the clearance");
        }
    }
}
