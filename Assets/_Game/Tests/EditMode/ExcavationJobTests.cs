using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class ExcavationJobTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        /// <summary>Stone test sphere: everything within radius 11 is stone, the outer shell regolith.</summary>
        private const int MoonRadius = 12;

        /// <summary>Runs a job in small steps (like the scheduler) and returns every removed cell.</summary>
        private static List<Vector3Int> Run(ExcavationJob job, VoxelData terrain, int budget = 97)
        {
            var all = new List<Vector3Int>();
            var step = new List<Vector3Int>();
            for (int guard = 0; job.Running && guard < 100000; guard++)
            {
                step.Clear();
                job.Step(terrain, budget, step);
                all.AddRange(step);
            }
            Assert.IsFalse(job.Running, "The job ends.");
            return all;
        }

        /// <summary>Solid cells whose centre lies inside the shape (what a blast may remove at most).</summary>
        private static int CountInside(ExcavationShape shape, VoxelData terrain, System.Predicate<Vector3Int> skip = null)
        {
            int count = 0;
            var min = shape.Min;
            var max = shape.Max;
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (shape.Contains(cell) && terrain.IsSolid(cell) && (skip == null || !skip(cell))) count++;
            }
            return count;
        }

        [Test]
        public void SphereBooksExactlyTheRemovedCellsIntoTheTarget()
        {
            var terrain = new VoxelData(MoonRadius);
            var shape = ExcavationShape.Sphere(new Vector3(.5f, .5f, .5f), 3.5f);
            int expected = CountInside(shape, terrain);
            int before = terrain.SolidCount;
            var target = new HarvestInventory(1000 * Unit);
            var job = new ExcavationJob(shape, target);
            int ended = 0;
            job.Ended += _ => ended++;
            var mined = Run(job, terrain);
            Assert.AreEqual(ExcavationState.Finished, job.State);
            Assert.AreEqual(1, ended, "Ended fires once.");
            Assert.Greater(expected, 100, "A 3.5 m sphere is a real crater.");
            Assert.AreEqual(expected, job.Mined);
            Assert.AreEqual(expected, mined.Count);
            Assert.AreEqual(expected, new HashSet<Vector3Int>(mined).Count, "Every cell once.");
            Assert.AreEqual(before - expected, terrain.SolidCount);
            Assert.AreEqual(expected * Unit, target.Amount);
            Assert.AreEqual(expected * Unit, target.AmountOf(MaterialId.Stone));
            foreach (var cell in mined)
            {
                Assert.IsTrue(shape.Contains(cell));
                Assert.IsFalse(terrain.IsSolid(cell));
            }
        }

        [Test]
        public void OverflowCatchesWhatTheBackpackCannotHold()
        {
            var terrain = new VoxelData(MoonRadius);
            var shape = ExcavationShape.Sphere(Vector3.zero, 3.5f);
            int expected = CountInside(shape, terrain);
            var target = new HarvestInventory(10 * Unit);
            var overflow = new HarvestInventory(DynamiteCharge.OverflowCapacity(3.5f));
            var job = new ExcavationJob(shape, target, null, overflow);
            Run(job, terrain);
            Assert.AreEqual(ExcavationState.Finished, job.State);
            Assert.AreEqual(expected, job.Mined);
            Assert.AreEqual(10 * Unit, target.Amount, "The backpack fills first.");
            Assert.AreEqual((expected - 10) * Unit, overflow.Amount, "The rest is caught, nothing is lost.");
            Assert.AreEqual(job.Mined * Unit, target.Amount + overflow.Amount);
        }

        [Test]
        public void ProtectedCellsStayUntouched()
        {
            var terrain = new VoxelData(MoonRadius);
            var shape = ExcavationShape.Sphere(Vector3.zero, 4f);
            System.Predicate<Vector3Int> foundation = cell => cell.y >= 0;
            int expected = CountInside(shape, terrain, foundation);
            var target = new HarvestInventory(1000 * Unit);
            var job = new ExcavationJob(shape, target, foundation);
            var mined = Run(job, terrain);
            Assert.AreEqual(expected, job.Mined);
            foreach (var cell in mined) Assert.Less(cell.y, 0, "Only unprotected cells are removed.");
            var min = shape.Min;
            var max = shape.Max;
            for (int x = min.x; x <= max.x; x++)
            for (int y = 0; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (shape.Contains(cell)) Assert.IsTrue(terrain.IsSolid(cell), $"{cell} is protected");
            }
        }

        [Test]
        public void JobWithoutOverflowStopsFullAndRemovesNothingMore()
        {
            var terrain = new VoxelData(MoonRadius);
            var shape = ExcavationShape.Sphere(Vector3.zero, 3.5f);
            int before = terrain.SolidCount;
            var target = new HarvestInventory(5 * Unit);
            var job = new ExcavationJob(shape, target);
            int ended = 0;
            job.Ended += _ => ended++;
            Run(job, terrain);
            Assert.AreEqual(ExcavationState.Full, job.State);
            Assert.AreEqual(1, ended);
            Assert.AreEqual(5, job.Mined);
            Assert.AreEqual(0, target.Free);
            Assert.AreEqual(before - 5, terrain.SolidCount, "Material is never removed without a place to book it.");
            Assert.AreEqual(0, job.Step(terrain, 1000, new List<Vector3Int>()), "An ended job does no more work.");
        }

        [Test]
        public void BlastOverflowGoesToTheCannonAndTheBalanceHolds()
        {
            var terrain = new VoxelData(MoonRadius);
            var freight = new EarthFreight(TestFreight.Act1());
            var shape = ExcavationShape.Sphere(Vector3.zero, 3.5f);
            var target = new HarvestInventory(10 * Unit);
            var job = new ExcavationJob(shape, target, null, new HarvestInventory(DynamiteCharge.OverflowCapacity(3.5f)));
            long delivered = -1;
            job.Ended += ended => delivered = DynamiteCharge.Settle(ended, freight);
            Run(job, terrain);
            long removed = job.Mined * Unit;
            Assert.AreEqual((job.Mined - 10) * Unit, delivered);
            Assert.AreEqual(0, job.Overflow.Amount, "The overflow is empty after the delivery.");
            Assert.Greater(delivered, 12 * Unit, "precondition: more than the stage asks for");
            Assert.AreEqual(12 * Unit, freight.CabinLoad, "The stage's stone container is filled first.");
            Assert.AreEqual(delivered - 12 * Unit, freight.Delivered(MaterialId.Stone), "The rest goes straight up.");
            Assert.AreEqual(removed, target.Amount + TestFreight.Booked(freight), "Every blasted m³ is booked once.");
            // B-06 (ENTSCHEIDUNGEN.md #124, changes #105): the overflow counts for the stage and the quota but pays no
            // volume credits, neither now nor with the shot.
            Assert.AreEqual(0, freight.Credits, "Blasted stone pays no volume credits.");
            Assert.AreEqual(0, freight.ValueOf(MaterialId.Stone));
        }

        [Test]
        public void ShapeContainsCellCentresOfACapsule()
        {
            var capsule = new ExcavationShape(Vector3.zero, new Vector3(6, 0, 0), 1.5f);
            Assert.IsTrue(capsule.Contains(new Vector3Int(3, 0, 0)));
            Assert.IsTrue(capsule.Contains(new Vector3Int(-1, -1, -1)), "Centre (-.5,-.5,-.5) is within 1.5 of the start.");
            Assert.IsFalse(capsule.Contains(new Vector3Int(3, 2, 0)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => ExcavationShape.Sphere(Vector3.zero, 0));
        }
    }
}
