using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Water lines (ENTSCHEIDUNGEN.md #239) and water as an ordinary stage material of the cannon.</summary>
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
        public void WaterFillsItsStageContainerLikeEveryMaterialAndNothingIsBookedTwice()
        {
            var freight = new EarthFreight(Program());
            var pack = new HarvestInventory(100 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Water, 7 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 3 * Unit));
            Assert.AreEqual(7 * Unit, freight.Load(pack, MaterialId.Water));
            Assert.AreEqual(7 * Unit, freight.StageLoad(MaterialId.Water), "the stage asks for water: into its container");
            Assert.AreEqual(0, freight.Delivered(MaterialId.Water));
            Assert.AreEqual(0, freight.Credits);

            // The intake hopper: water into the container, soil is not asked for and is sold.
            Assert.IsTrue(pack.TryAdd(MaterialId.Water, 2 * Unit));
            var result = freight.Unload(pack);
            Assert.AreEqual(5 * Unit, result.Moved);
            Assert.AreEqual(2 * Unit, result.Stored);
            Assert.AreEqual(9 * Unit, freight.StageLoad(MaterialId.Water));
            Assert.AreEqual(3 * Unit, freight.Delivered(MaterialId.Soil));
            Assert.AreEqual(3, freight.Credits);
            Assert.AreEqual(12 * Unit, TestFreight.Booked(freight), "every cm³ once");

            TestFreight.Deliver(freight, MaterialId.Water, 41);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(3 + 100 + 10, freight.Credits);
            // The next stage needs no water: sold at once.
            TestFreight.Deliver(freight, MaterialId.Water, 1);
            Assert.AreEqual(51 * Unit, freight.Delivered(MaterialId.Water));
            Assert.AreEqual(113 + 2, freight.Credits);
        }

        [Test]
        public void WaterWaitingInAnOldContainerFillsTheStageOnLoadingAndIsPaidOnce()
        {
            var program = Program();
            var saved = new EarthFreight(program).Capture();
            saved.credits = 20;
            saved.deliveredByMaterial[(int)MaterialId.Water] = 10 * Unit;
            saved.loadsByMaterial[(int)MaterialId.Water] = 4 * Unit;
            saved.queue = new[] { (int)MaterialId.Water };
            saved.UpgradeToCannon(program);
            var freight = new EarthFreight(program);
            freight.Restore(saved);
            Assert.AreEqual(20, freight.Credits, "nothing is paid by loading");
            Assert.AreEqual(40 * Unit, freight.StageCapacity(MaterialId.Water), "10 of 50 m³ are up already");
            Assert.AreEqual(4 * Unit, freight.StageLoad(MaterialId.Water));
            Assert.AreEqual(14 * Unit, freight.StageProgress(MaterialId.Water));
            Assert.IsFalse(freight.IsQueued(MaterialId.Water));
            TestFreight.Deliver(freight, MaterialId.Water, 36);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(20 + 80 + 10, freight.Credits, "the 40 m³ that were not paid yet, and the bonus");
            Assert.AreEqual(50 * Unit, freight.Delivered(MaterialId.Water));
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
