using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Water lines and the elevator's water connection (ENTSCHEIDUNGEN.md #239).</summary>
    public sealed class WaterLineTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static FreightProgram Program() => new FreightProgram(
            new[]
            {
                new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white),
                new MaterialSpec(MaterialId.Water, "Wasser", 1000, 2, 30, ContainerKind.Barrel, Color.blue)
            },
            new[]
            {
                new ContractSpec("c0", "Auftrag", "Akt 1", 10, new MaterialRequirement(MaterialId.Water, 50)),
                new ContractSpec("c1", "Auftrag", "Akt 1", 10, new MaterialRequirement(MaterialId.Soil, 50))
            });

        [Test]
        public void WaterGoesStraightUpWithoutAContainerAndNothingIsBookedTwice()
        {
            Assert.IsTrue(EarthFreight.IsDirect(MaterialId.Water));
            Assert.IsFalse(EarthFreight.IsDirect(MaterialId.Soil));
            var freight = new EarthFreight(Program());
            var pack = new HarvestInventory(100 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Water, 7 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 3 * Unit));
            long credits = freight.Credits;
            Assert.AreEqual(7 * Unit, freight.Load(pack, MaterialId.Water));
            Assert.AreEqual(0, freight.Container(MaterialId.Water).Amount, "no water container");
            Assert.AreEqual(7 * Unit, freight.Delivered(MaterialId.Water), "delivered at once");
            Assert.Greater(freight.Credits, credits, "paid like a cabin arrival");
            Assert.AreEqual(MaterialId.None, freight.Flying, "no cabin trip for water");

            // The intake hopper sorts the backpack: water goes up, soil into its container.
            Assert.IsTrue(pack.TryAdd(MaterialId.Water, 2 * Unit));
            var result = freight.Unload(pack);
            Assert.AreEqual(5 * Unit, result.Moved);
            Assert.AreEqual(9 * Unit, freight.Delivered(MaterialId.Water));
            Assert.AreEqual(3 * Unit, freight.Container(MaterialId.Soil).Amount);
            Assert.AreEqual(12 * Unit, freight.AtDock + freight.InFlight + freight.TotalDelivered, "every cm³ once");
        }

        [Test]
        public void WaterWaitingInAnOldContainerIsDeliveredOnLoading()
        {
            var program = Program();
            var saved = new EarthFreight(program).Capture();
            saved.loadsByMaterial[(int)MaterialId.Water] = 4 * Unit;
            saved.queue = new[] { (int)MaterialId.Water };
            var freight = new EarthFreight(program);
            freight.Restore(saved);
            Assert.AreEqual(0, freight.Container(MaterialId.Water).Amount);
            Assert.AreEqual(4 * Unit, freight.Delivered(MaterialId.Water), "a save before version 24 sends its water up");
            Assert.IsFalse(freight.IsQueued(MaterialId.Water));
            Assert.Greater(freight.Credits, saved.credits, "and is paid for it, after the saved credits");
        }

        [Test]
        public void AWaterSourceNeverFeedsASolidLine()
        {
            Assert.AreEqual("link.medium", BeamLinks.FeedProblem(true, false, 0, false, 1, 10, false, true));
            Assert.IsNull(BeamLinks.FeedProblem(true, false, 0, false, 1, 10, false, false));
            var snapshot = JsonUtility.FromJson<BeamLineSnapshot>(JsonUtility.ToJson(new BeamLineSnapshot { water = true, linked = true }));
            Assert.IsTrue(snapshot.water, "the medium is saved");
        }
    }
}
