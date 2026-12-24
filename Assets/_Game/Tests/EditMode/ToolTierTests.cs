using NUnit.Framework;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Tests
{
    public class ToolTierTests
    {
        [Test]
        public void ToolTiersGrowStrongerAndUnlockWithTheCampaign()
        {
            Assert.AreEqual(12, MiningTools.Count, "6 classic and 6 alien tools (ENTSCHEIDUNGEN.md #118)");
            Assert.AreEqual(4095, MiningTools.AllOwned);
            Assert.AreEqual(6, (int)MiningTool.ResonanceFork, "alien tools are appended, older values stay");
            // Plan 3.3: absolute stage-0 values. Strokes: cells per use over recharge plus charge time (the plasma drill at
            // full heat); continuous tools: their rate in m³/s.
            float lastRate = 0;
            foreach (var tool in new[] { MiningTool.Pick, MiningTool.Drill, MiningTool.PlasmaDrill, MiningTool.TwinRotorDrill })
            {
                var stage = HandToolCatalog.Stage(tool, 0);
                float rate;
                if (HandToolCatalog.Input(tool) == ToolInput.Continuous) rate = stage.Rate;
                else
                {
                    var pattern = HandToolCatalog.PatternFor(tool, 0, 0, 1, false, out int length);
                    rate = HandToolCatalog.PatternCells(pattern, length) / (stage.RepeatSeconds + stage.ChargeSeconds);
                }
                Assert.Greater(rate, lastRate, $"{tool} cuts more per second than the tier before");
                lastRate = rate;
            }
            Assert.AreEqual(PlanetHarvest.Progression.StageGate.ToolForge, MiningTools.Spec(MiningTool.ProspectingPick).RequiredContracts,
                "the first new tool has to be worked for");
            Assert.Greater(MiningTools.Spec(MiningTool.TwinRotorDrill).RequiredContracts, MiningTools.Spec(MiningTool.SuctionTrunk).RequiredContracts);
            var freight = new PlanetHarvest.Progression.EarthFreight(TestFreight.Act1());
            Assert.IsFalse(MiningTools.Unlocked(MiningTool.SuctionTrunk, freight));
            Assert.IsFalse(MiningTools.Unlocked(MiningTool.ProspectingPick, freight));
            TestFreight.Complete(freight, PlanetHarvest.Progression.StageGate.ToolForge);
            Assert.IsTrue(MiningTools.Unlocked(MiningTool.ProspectingPick, freight));
            Assert.IsFalse(MiningTools.Unlocked(MiningTool.SuctionTrunk, freight));
        }

        [Test]
        public void OwnershipMaskRoundTripsAndAlwaysKeepsTheHandDrill()
        {
            var tools = new MiningTools();
            tools.Restore(1 | 1 << (int)MiningTool.PlasmaDrill, MiningTool.PlasmaDrill);
            Assert.IsTrue(tools.Owns(MiningTool.PlasmaDrill));
            Assert.IsFalse(tools.Owns(MiningTool.Drill));
            Assert.AreEqual(1 | 1 << (int)MiningTool.PlasmaDrill, tools.Ownership);
            tools.Restore(0, MiningTool.Pick);
            Assert.IsTrue(tools.Owns(MiningTool.Pick), "The starter drill can never be lost");
        }

        [Test]
        public void VehiclesUnlockInOrderAndValuesAreStable()
        {
            Assert.AreEqual(0, (int)VehicleKind.HoverBike);
            Assert.AreEqual(1, (int)VehicleKind.HoverHauler);
            Assert.Less(VehicleBay.Spec(VehicleKind.HoverBike).RequiredContracts, VehicleBay.Spec(VehicleKind.HoverHauler).RequiredContracts);
            Assert.Greater(VehicleBay.Spec(VehicleKind.HoverBike).SpeedFactor, 1);
            Assert.DoesNotThrow(() => VehicleBay.Validate(new[] { new VehicleSnapshot(), new VehicleSnapshot() }));
            Assert.Throws<System.IO.InvalidDataException>(() => VehicleBay.Validate(new[] { new VehicleSnapshot { rider = 0 } }),
                "Nobody rides a vehicle the crew does not own");
        }

        [Test]
        public void NewInterfaceTextsExistInBothLanguages()
        {
            foreach (var entry in Localization.All)
            {
                Assert.IsNotEmpty(entry.Value.de, entry.Key);
                Assert.IsNotEmpty(entry.Value.en, entry.Key);
            }
            Assert.AreNotEqual(Localization.Text("bank.toolRoom"), Localization.Text("bank.upgradeRoom"));
        }
    }
}
