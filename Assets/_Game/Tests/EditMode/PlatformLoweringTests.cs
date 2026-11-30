using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Rules of the sinking platform (Paket 4).</summary>
    public class PlatformLoweringTests
    {
        private static readonly float[] Rest = { -1, -1, -1, -1 };

        [Test]
        public void LoweringStartsWhenEnoughLegsLostTheirGround()
        {
            // 1 of 4 legs hangs: below the 50 % threshold.
            Assert.IsFalse(PlatformLowering.LegsLostGround(new float?[] { -5, -1, -1.2f, -1 }, Rest, .5f, 2));
            // 2 of 4 hang more than 2 m: lowers.
            Assert.IsTrue(PlatformLowering.LegsLostGround(new float?[] { -5, -4, -1.2f, -1 }, Rest, .5f, 2));
            // A leg over a hole without any ground counts as lost.
            Assert.IsTrue(PlatformLowering.LegsLostGround(new float?[] { null, -3.5f, -1, -1 }, Rest, .5f, 2));
            // Small dips below the threshold do not count.
            Assert.IsFalse(PlatformLowering.LegsLostGround(new float?[] { -2.5f, -2.9f, -2.9f, -2.5f }, Rest, .5f, 2));
            Assert.IsFalse(PlatformLowering.LegsLostGround(new float?[0], new float[0], .5f, 2));
        }

        [Test]
        public void TargetRestsTheSlabOnTheHighestRemainingGroundAndRespectsTheCore()
        {
            const float slab = .4f;
            // Highest ground left under the footprint is 6 m below the origin: the slab may sink 6.35 m.
            Assert.AreEqual(6.35f, PlatformLowering.TargetDrop(new float?[] { -9, -6, -12, null }, slab, 50), 1e-4f);
            // A single ledge of rock keeps the platform up (no sinking into a hill).
            Assert.AreEqual(0, PlatformLowering.TargetDrop(new float?[] { -9, 1, -12 }, slab, 50));
            // Never below the core margin.
            Assert.AreEqual(4, PlatformLowering.TargetDrop(new float?[] { -30 }, slab, 4), 1e-4f);
            // Only holes left: down to the limit.
            Assert.AreEqual(20, PlatformLowering.TargetDrop(new float?[] { null, null }, slab, 20));
        }

        [Test]
        public void AnchorPillarCellsTheSlabSweepsAreDeliveredExactlyOnce()
        {
            var field = new EarthPlanetField(7219, 80, 4);
            var data = new VoxelData(field, 16);
            var remove = typeof(VoxelData).GetMethod("TryRemove", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            // Platform at the north pole: origin on the surface, slab bottom 0.4 m above it, pillar radius 3 m.
            Vector3 origin = Vector3.up * field.SurfaceRadius(Vector3.up);
            var platformToPlanet = Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one);
            var cells = new List<Vector3Int>();
            PlatformLowering.SweptAnchorCells(platformToPlanet, 3, .4f + .5f, .4f - 6, cell => data.IsSolid(cell), cells);
            Assert.Greater(cells.Count, 100, "A 6-m piece of a 3-m pillar");
            Assert.Less(cells.Count, Mathf.PI * 3.6f * 3.6f * 7.5f, "Only the pillar column");
            foreach (var cell in cells)
            {
                Vector3 centre = (Vector3)cell + Vector3.one * .5f - origin;
                Assert.LessOrEqual(new Vector2(centre.x, centre.z).magnitude, 3 + 1e-3f);
            }
            // Remove and deliver: every removed cell is in orbit, none twice; a second sweep finds nothing.
            var freight = new EarthFreight(TestFreight.Act1());
            var booked = new long[HarvestInventory.MaterialSlots];
            foreach (var cell in cells)
            {
                var args = new object[] { cell, MaterialId.None };
                Assert.IsTrue((bool)remove.Invoke(data, args));
                booked[(int)(MaterialId)args[1]] += HarvestInventory.CubicMetre;
            }
            long deliveredBefore = freight.TotalDelivered;
            for (int m = 1; m < booked.Length; m++)
                if (booked[m] > 0 && freight.Program.Contains((MaterialId)m)) freight.DeliverDirect((MaterialId)m, booked[m]);
            long total = 0;
            for (int m = 1; m < booked.Length; m++) total += booked[m];
            Assert.AreEqual(total, freight.TotalDelivered - deliveredBefore, "Every swept cell reached the orbit");
            Assert.AreEqual(data.InitialCount - cells.Count, data.SolidCount);
            PlatformLowering.SweptAnchorCells(platformToPlanet, 3, .4f + .5f, .4f - 6, cell => data.IsSolid(cell), cells);
            Assert.IsEmpty(cells);
        }

        [Test]
        public void DirectDeliveryCountsForContractsAndCreditsLikeACabin()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            long credits = freight.Credits;
            freight.DeliverDirect(MaterialId.Stone, 4 * HarvestInventory.CubicMetre);
            Assert.AreEqual(4 * HarvestInventory.CubicMetre, freight.Delivered(MaterialId.Stone));
            Assert.Greater(freight.Credits, credits);
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Stone, 0));
        }

        [Test]
        public void HeldCabinWaitsAndStartsWhenReleased()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(20 * HarvestInventory.CubicMetre);
            pack.TryAdd(MaterialId.Stone, 2 * HarvestInventory.CubicMetre);
            freight.Load(pack, MaterialId.Stone);
            freight.Hold = true;
            freight.Ship(MaterialId.Stone);
            Assert.AreEqual(MaterialId.None, freight.Flying, "The cabin waits while the platform sinks");
            freight.Hold = false;
            Assert.AreEqual(MaterialId.Stone, freight.Flying);
        }
    }
}
