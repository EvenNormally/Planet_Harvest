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
        [Test]
        public void TheButtonLowersOnlyWhenDeckAndStairsAreMined()
        {
            const float minimum = 2;
            // Deck and stairs mined 3 m deep: ready.
            Assert.AreEqual(LowerCheck.Ready, PlatformLowering.Check(3, 3.5f, 50, minimum));
            // The deck is free, but the stairs still stand on rock (#255).
            Assert.AreEqual(LowerCheck.StairsRock, PlatformLowering.Check(6, .5f, 50, minimum));
            // Rock under the deck: whatever the stairs say.
            Assert.AreEqual(LowerCheck.Rock, PlatformLowering.Check(.5f, 6, 50, minimum));
            Assert.AreEqual(LowerCheck.Rock, PlatformLowering.Check(0, 0, 50, minimum), "nothing mined at all");
            // Less than a whole step under both: nothing to lower.
            Assert.AreEqual(LowerCheck.Rock, PlatformLowering.Check(1.9f, 1.9f, 50, minimum));
            // The last metres onto the heart need no whole step.
            Assert.AreEqual(LowerCheck.Ready, PlatformLowering.Check(1.2f, 1.2f, 1.2f, minimum));
            Assert.AreEqual(LowerCheck.OnHeart, PlatformLowering.Check(0, 0, .4f, minimum));
        }

        [Test]
        public void TheStairsCorridorFollowsEachRamp()
        {
            const float from = 17, to = 38;
            Assert.IsTrue(PlatformLowering.InStairs(new Vector3(0, -2, 25), 0, from, to), "under the main ramp");
            Assert.IsTrue(PlatformLowering.InStairs(new Vector3(2.9f, -2, 37), 0, from, to), "at its edge and end");
            Assert.IsFalse(PlatformLowering.InStairs(new Vector3(3.2f, -2, 25), 0, from, to), "beside it");
            Assert.IsFalse(PlatformLowering.InStairs(new Vector3(0, -2, 40), 0, from, to), "beyond the foot");
            Assert.IsFalse(PlatformLowering.InStairs(new Vector3(0, -2, 10), 0, from, to), "under the deck, not the stairs");
            Assert.IsFalse(PlatformLowering.InStairs(new Vector3(0, -2, -25), 0, from, to), "the rear side belongs to the rear ramp");
            Assert.IsTrue(PlatformLowering.InStairs(new Vector3(0, -2, -25), 180, from, to), "under the rear ramp");
            Assert.IsTrue(PlatformLowering.InStairs(new Vector3(3.2f, -2, 25), 0, from, to, .5f), "with a margin");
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
            // Remove and deliver: every removed cell is booked at the cannon, none twice; a second sweep finds nothing.
            var freight = new EarthFreight(TestFreight.Act1());
            var booked = new long[HarvestInventory.MaterialSlots];
            foreach (var cell in cells)
            {
                var args = new object[] { cell, MaterialId.None };
                Assert.IsTrue((bool)remove.Invoke(data, args));
                booked[(int)(MaterialId)args[1]] += HarvestInventory.CubicMetre;
            }
            long bookedBefore = TestFreight.Booked(freight);
            for (int m = 1; m < booked.Length; m++)
                if (booked[m] > 0 && freight.Program.Contains((MaterialId)m)) freight.DeliverDirect((MaterialId)m, booked[m]);
            long total = 0;
            for (int m = 1; m < booked.Length; m++) total += booked[m];
            Assert.AreEqual(total, TestFreight.Booked(freight) - bookedBefore, "Every swept cell reached the cannon");
            Assert.AreEqual(data.InitialCount - cells.Count, data.SolidCount);
            PlatformLowering.SweptAnchorCells(platformToPlanet, 3, .4f + .5f, .4f - 6, cell => data.IsSolid(cell), cells);
            Assert.IsEmpty(cells);
        }

        [Test]
        public void AStumpCarriesTheSlabUntilItIsGone()
        {
            const float slab = .4f;
            // The slab rests on a stump 8 m above the heart.
            Assert.AreEqual(0, PlatformLowering.TargetDrop(new float?[] { -8, .35f }, slab, 8), 1e-4f, "the stump still carries");
            Assert.AreEqual(8, PlatformLowering.TargetDrop(new float?[] { -8, -8 }, slab, 8), "without it the way is free");
        }

        [Test]
        public void ThePlatformSinksAllTheWayOntoTheHeart()
        {
            const float slab = .4f, heart = 20, minimum = 2;
            float total = PlatformLowering.DropToHeart(344, heart, slab);
            Assert.AreEqual(heart + PlatformLowering.HeartClearance, 344 - total + slab, 1e-3f, "the slab rests on the heart");
            Assert.AreEqual(0, PlatformLowering.DropToHeart(10, heart, slab), "never upwards");

            Assert.IsTrue(PlatformLowering.WorthSinking(2, 50, minimum));
            Assert.IsFalse(PlatformLowering.WorthSinking(1.9f, 50, minimum), "small hollows trigger nothing");
            Assert.IsFalse(PlatformLowering.WorthSinking(1, 3, minimum), "rock is still left above the heart");
            Assert.IsTrue(PlatformLowering.WorthSinking(1.2f, 1.2f, minimum), "the last metre has no minimum");
            Assert.IsTrue(PlatformLowering.WorthSinking(.8f, 1.2f, minimum), "voxel bumps on the heart do not block the end");
            Assert.IsFalse(PlatformLowering.WorthSinking(.4f, .4f, minimum), "it already rests on the heart");

            // Whatever the order of the steps: once everything is clear the platform reaches the heart.
            for (float step = .3f; step < 9; step += .37f)
            {
                float drop = 0;
                for (int i = 0; i < 2000 && total - drop > PlatformLowering.HeartTolerance; i++)
                {
                    float cleared = Mathf.Min(total, (i + 1) * step), possible = cleared - drop, remaining = total - drop;
                    if (PlatformLowering.WorthSinking(possible, remaining, minimum)) drop += possible;
                }
                Assert.LessOrEqual(total - drop, PlatformLowering.HeartTolerance, $"dug in steps of {step:F2} m");
            }
        }

        [Test]
        public void DirectDeliveryFillsTheStageAndPaysWhatItDoesNotNeed()
        {
            const long unit = HarvestInventory.CubicMetre;
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Stone, 4 * unit));
            Assert.AreEqual(4 * unit, freight.StageLoad(MaterialId.Stone));
            Assert.AreEqual(0, freight.Credits, "stage material pays with the shot");
            Assert.AreEqual(10, freight.ValueOf(MaterialId.Stone), "but the platform's own volume does pay then");
            Assert.AreEqual(11, freight.DeliverDirect(MaterialId.IronOre, unit));
            Assert.AreEqual(unit, freight.Delivered(MaterialId.IronOre));
            Assert.AreEqual(11, freight.Credits);
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Stone, 0));
        }

        [Test]
        public void HeldLoaderWaitsAndStartsWhenReleased()
        {
            var freight = new EarthFreight(TestFreight.Act1()) { Hold = true };
            var pack = new HarvestInventory(20 * HarvestInventory.CubicMetre);
            pack.TryAdd(MaterialId.Stone, 12 * HarvestInventory.CubicMetre);
            freight.Load(pack, MaterialId.Stone);
            Assert.AreEqual(MaterialId.None, freight.Flying, "The loader waits while the platform sinks");
            Assert.IsTrue(freight.IsQueued(MaterialId.Stone));
            freight.Hold = false;
            Assert.AreEqual(MaterialId.Stone, freight.Flying);
        }

        [Test]
        public void ABodyUnderTheSlabIsFoundAndGoesOntoTheDeckOutsideTheTowerFoot()
        {
            const float slab = -1, deck = 0, foot = 2.5f, radius = 12;
            // Hauler (1.9 m high) in the pit 1.5 m under the slab: its roof is within reach.
            Assert.IsTrue(PlatformLowering.UnderSlab(new Vector3(5, slab - 2, 0), 1.9f, 3, slab, radius));
            Assert.IsFalse(PlatformLowering.UnderSlab(new Vector3(5, slab - 4, 0), 1.9f, 3, slab, radius), "far below: not yet");
            Assert.IsFalse(PlatformLowering.UnderSlab(new Vector3(5, deck, 0), 1.9f, 3, slab, radius), "on the deck");
            Assert.IsFalse(PlatformLowering.UnderSlab(new Vector3(radius + 4, slab - 1, 0), 1.9f, 3, slab, radius), "beside the rim");
            Assert.IsTrue(PlatformLowering.UnderSlab(new Vector3(radius + 2, slab - 1, 0), 1.9f, 3, slab, radius),
                "a wide body overlapping the rim counts");
            var spot = PlatformLowering.DeckSpot(new Vector3(0, slab - 2, 0), 3, deck, foot, radius, .15f);
            Assert.AreEqual(deck + .15f, spot.y, 1e-4f);
            Assert.GreaterOrEqual(new Vector2(spot.x, spot.z).magnitude, foot + 3, "outside the tower foot by the half footprint");
            spot = PlatformLowering.DeckSpot(new Vector3(radius + 2, slab - 1, 0), 3, deck, foot, radius, 0);
            Assert.LessOrEqual(new Vector2(spot.x, spot.z).magnitude, radius - 3 + 1e-3f, "inside the rim");
        }

        [Test]
        public void SafeHeadingIsNeverZeroAndLiesInTheGroundPlane()
        {
            // B-20 b: up = world x made the old fallback Cross(up, right) zero.
            foreach (var up in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.forward, new Vector3(1, 1, 0).normalized })
            {
                var heading = PlatformLowering.SafeHeading(up, up * 3, Vector3.zero);
                Assert.AreEqual(1, heading.magnitude, 1e-4f, $"up {up}");
                Assert.AreEqual(0, Vector3.Dot(heading, up), 1e-4f, $"up {up}");
            }
            Assert.AreEqual(Vector3.forward, PlatformLowering.SafeHeading(Vector3.up, new Vector3(0, 5, 2), Vector3.right));
            Assert.AreEqual(Vector3.right, PlatformLowering.SafeHeading(Vector3.up, Vector3.up, Vector3.right), "fallback");
        }
    }
}
