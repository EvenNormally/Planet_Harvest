using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>Skill catalog after the character overhaul: stable indices, contract thresholds, retired nodes, v16 migration.</summary>
    public class SkillTreeTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>Act 1 freight with plenty of credits from quartz deliveries and the given number of completed contracts.</summary>
        private static EarthFreight Wallet(int completed)
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Quartz, 150);
            Assert.AreEqual(0, freight.CompletedContracts, "the landing contract does not ask for quartz: sold at once");
            // More stages than the test program has: the building fixture's 16.
            if (completed > freight.Program.Contracts.Count) return BuildingFixture.Wallet(completed, 100000);
            TestFreight.Complete(freight, completed);
            Assert.AreEqual(completed, freight.CompletedContracts);
            return freight;
        }

        [Test]
        public void IndicesAreStableAndNewNodesAreAppended()
        {
            string[] ids =
            {
                "move.speed", "move.sprint", "move.jump", "move.airjump", "swim.speed", "swim.dive", "carry.pack", "carry.remote",
                "tool.speed", "tool.reach", "tool.radius", "tool.sonar", "tool.sonarrange",
                "move.dash", "move.thrust", "carry.ore", "sense.bearing"
            };
            Assert.AreEqual(ids.Length, SkillCatalog.Count);
            for (int i = 0; i < ids.Length; i++) Assert.AreEqual(i, SkillCatalog.IndexOf(ids[i]), ids[i]);
            Assert.AreEqual(7, SkillCatalog.CarryRemote);
            Assert.AreEqual(13, SkillCatalog.MoveDash);
            Assert.AreEqual(14, SkillCatalog.MoveThrust);
            Assert.AreEqual(15, SkillCatalog.CarryOre);
            Assert.AreEqual(16, SkillCatalog.SenseBearing);
            for (int i = 0; i < SkillCatalog.Count; i++)
                Assert.Less(SkillCatalog.Nodes[i].Requires, i, "a predecessor always has a lower index");
        }

        [Test]
        public void UplinkStagesPricesAndThresholds()
        {
            var node = SkillCatalog.Nodes[SkillCatalog.CarryRemote];
            Assert.IsFalse(node.Retired);
            Assert.AreEqual(-1, node.Requires, "the uplink needs no carry.pack any more");
            CollectionAssert.AreEqual(new[] { 350, 1500, 6000, 30000, 120000 }, node.Prices);
            for (int level = 1; level <= 5; level++)
                Assert.AreEqual(new[] { StageGate.RobotWorks, StageGate.RobotWorks, StageGate.OpenPit, StageGate.GreatEbb, StageGate.DrySea }[level - 1], node.ContractsFor(level));
            Assert.AreEqual(PackUplink.MaxLevel, node.MaxLevel);
            CollectionAssert.AreEqual(new[] { 100, 900, 2500 }, SkillCatalog.Nodes[SkillCatalog.MoveDash].Prices);
            CollectionAssert.AreEqual(new[] { StageGate.Workshop, StageGate.Resonator, StageGate.GreatEbb }, SkillCatalog.Nodes[SkillCatalog.MoveDash].Contracts);
            Assert.AreEqual(SkillCatalog.MoveSpeed, SkillCatalog.Nodes[SkillCatalog.MoveDash].Requires);
            CollectionAssert.AreEqual(new[] { 200, 1200, 3500 }, SkillCatalog.Nodes[SkillCatalog.MoveThrust].Prices);
            CollectionAssert.AreEqual(new[] { StageGate.Workshop, StageGate.Resonator, StageGate.AlloySmelter }, SkillCatalog.Nodes[SkillCatalog.MoveThrust].Contracts);
            Assert.AreEqual(SkillCatalog.MoveJump, SkillCatalog.Nodes[SkillCatalog.MoveThrust].Requires);
            CollectionAssert.AreEqual(new[] { 150, 1200, 3000 }, SkillCatalog.Nodes[SkillCatalog.CarryOre].Prices);
            CollectionAssert.AreEqual(new[] { StageGate.RobotWorks, StageGate.OpenPit, StageGate.AlloySmelter }, SkillCatalog.Nodes[SkillCatalog.CarryOre].Contracts);
            Assert.AreEqual(-1, SkillCatalog.Nodes[SkillCatalog.CarryOre].Requires);
            CollectionAssert.AreEqual(new[] { 250, 1000 }, SkillCatalog.Nodes[SkillCatalog.SenseBearing].Prices);
            CollectionAssert.AreEqual(new[] { StageGate.Workshop, StageGate.OpenPit }, SkillCatalog.Nodes[SkillCatalog.SenseBearing].Contracts);
            Assert.AreEqual(SkillCatalog.ToolSonar, SkillCatalog.Nodes[SkillCatalog.SenseBearing].Requires);
            Assert.AreEqual(-1, SkillCatalog.Nodes[SkillCatalog.ToolSonar].Requires, "the sonar lost its predecessor");
        }

        [Test]
        public void ContractThresholdBlocksPurchaseButNotLoading()
        {
            var early = Wallet(0);
            long credits = early.Credits;
            Assert.GreaterOrEqual(credits, 350);
            var skills = new SkillSet();
            Assert.IsFalse(skills.CanBuy(SkillCatalog.CarryRemote, credits, StageGate.RobotWorks - 1));
            Assert.IsFalse(skills.TryBuy(SkillCatalog.CarryRemote, early));
            Assert.AreEqual(credits, early.Credits, "nothing charged");
            Assert.AreEqual(StageGate.RobotWorks, skills.NextRequiredContracts(SkillCatalog.CarryRemote));

            // Loading never checks thresholds: a save may hold U5 at any stage.
            var levels = new int[SkillCatalog.Count];
            levels[SkillCatalog.CarryRemote] = 5;
            levels[SkillCatalog.MoveSpeed] = 1;
            levels[SkillCatalog.MoveDash] = 3;
            Assert.DoesNotThrow(() => SkillSet.Validate(levels));
            var loaded = new SkillSet();
            loaded.Restore(levels);
            Assert.AreEqual(5, loaded.UplinkLevel);
            Assert.AreEqual(3, loaded.DashLevel);

            var later = Wallet(StageGate.RobotWorks);
            Assert.IsTrue(skills.TryBuy(SkillCatalog.CarryRemote, later));
            Assert.AreEqual(1, skills.UplinkLevel);
            Assert.IsTrue(skills.TryBuy(SkillCatalog.CarryRemote, later), "U2 opens with the same stage");
            Assert.AreEqual(2, skills.UplinkLevel);
            Assert.IsFalse(skills.TryBuy(SkillCatalog.CarryRemote, later), "U3 waits for the open pit");
            Assert.AreEqual(StageGate.OpenPit, skills.NextRequiredContracts(SkillCatalog.CarryRemote));
            var act4 = Wallet(StageGate.OpenPit);
            Assert.IsTrue(skills.TryBuy(SkillCatalog.CarryRemote, act4));
            Assert.AreEqual(3, skills.UplinkLevel);
        }

        [Test]
        public void NewNodesNeedTheirPredecessor()
        {
            var skills = new SkillSet();
            Assert.IsFalse(skills.CanBuy(SkillCatalog.MoveDash, 1000000, 20), "dash needs move.speed");
            Assert.IsFalse(skills.CanBuy(SkillCatalog.MoveThrust, 1000000, 20), "thrust needs move.jump");
            Assert.IsFalse(skills.CanBuy(SkillCatalog.SenseBearing, 1000000, 20), "bearing needs the sonar");
            Assert.IsTrue(skills.CanBuy(SkillCatalog.CarryOre, 1000000, StageGate.RobotWorks));
            Assert.IsFalse(skills.CanBuy(SkillCatalog.CarryOre, 1000000, StageGate.RobotWorks - 1));
            Assert.IsTrue(skills.CanBuy(SkillCatalog.ToolSonar, 1000000, 0), "the sonar is open from the start");
        }

        [Test]
        public void RetiredNodesAreNeverSoldAndHaveNoEffect()
        {
            int[] retired = { SkillCatalog.CarryPack, SkillCatalog.ToolSpeed, SkillCatalog.ToolReach, SkillCatalog.ToolRadius };
            var skills = new SkillSet();
            var wallet = Wallet(4);
            foreach (int index in retired)
            {
                Assert.IsTrue(SkillCatalog.IsRetired(index), SkillCatalog.Nodes[index].Id);
                Assert.IsFalse(skills.CanBuy(index, long.MaxValue, 100), SkillCatalog.Nodes[index].Id);
                Assert.IsFalse(skills.TryBuy(index, wallet), SkillCatalog.Nodes[index].Id);
            }
            // An old save still loads with them; their effects are neutral.
            var levels = new int[13];
            levels[SkillCatalog.CarryPack] = 3;
            levels[SkillCatalog.CarryRemote] = 1;
            levels[SkillCatalog.ToolSpeed] = 3;
            levels[SkillCatalog.ToolReach] = 2;
            levels[SkillCatalog.ToolRadius] = 3;
            levels[SkillCatalog.ToolSonar] = 1;
            skills.Restore(levels);
            Assert.AreEqual(0, skills.CapacityBonus);
            Assert.AreEqual(1, skills.ToolSpeed);
            Assert.AreEqual(1, skills.RadiusFactor);
            Assert.AreEqual(0, skills.ReachBonus);
            Assert.IsFalse(skills.RemoteUnload, "the uplink replaces the remote unload");
            Assert.AreEqual(1, skills.UplinkLevel);
            Assert.IsTrue(skills.Sonar);
        }

        [Test]
        public void RefundForAndLegacyPackBonusOfExampleSaves()
        {
            Assert.AreEqual(0, SkillSet.RefundFor(null));
            Assert.AreEqual(0, SkillSet.RefundFor(new int[13]));
            var example = new int[13];
            example[SkillCatalog.ToolSpeed] = 3;
            example[SkillCatalog.ToolRadius] = 2;
            example[SkillCatalog.ToolReach] = 1;
            // 25 + 75 + 180, 90 + 220, 60 (plan example without the bank axes: 905 − 255 = 650).
            Assert.AreEqual(650, SkillSet.RefundFor(example));
            var full = new int[13];
            full[SkillCatalog.ToolSpeed] = 3;
            full[SkillCatalog.ToolRadius] = 3;
            full[SkillCatalog.ToolReach] = 2;
            full[SkillCatalog.CarryPack] = 3;
            full[SkillCatalog.CarryRemote] = 1;
            Assert.AreEqual(280 + 730 + 210, SkillSet.RefundFor(full), "carry.pack and carry.remote are not refunded here");
            Assert.AreEqual(24, SkillSet.LegacyPackBonusCubicMetres(full));
            Assert.AreEqual(24 * Unit, SkillSet.CapacityBonusOf(full));
            Assert.AreEqual(0, SkillSet.LegacyPackBonusCubicMetres(null));
            Assert.AreEqual(0, SkillSet.LegacyPackBonusCubicMetres(new int[3]));
            Assert.AreEqual(100, SkillSet.RemoteUplinkRefund);
        }

        [Test]
        public void MigrateFromV16ClearsRetiredNodesAndKeepsTheRest()
        {
            var levels = new int[13];
            levels[SkillCatalog.MoveSpeed] = 2;
            levels[SkillCatalog.CarryPack] = 2;
            levels[SkillCatalog.CarryRemote] = 1;
            levels[SkillCatalog.ToolSpeed] = 1;
            levels[SkillCatalog.ToolReach] = 1;
            levels[SkillCatalog.ToolSonar] = 1;
            levels[SkillCatalog.ToolSonarRange] = 2;
            Assert.DoesNotThrow(() => SkillSet.Validate(levels), "the v16 save validates before the migration");
            long refund = SkillSet.RefundFor(levels);
            SkillSet.MigrateFromV16(levels);
            Assert.AreEqual(25 + 60, refund);
            Assert.AreEqual(0, levels[SkillCatalog.CarryPack]);
            Assert.AreEqual(0, levels[SkillCatalog.ToolSpeed]);
            Assert.AreEqual(0, levels[SkillCatalog.ToolReach]);
            Assert.AreEqual(0, levels[SkillCatalog.ToolRadius]);
            Assert.AreEqual(2, levels[SkillCatalog.MoveSpeed]);
            Assert.AreEqual(1, levels[SkillCatalog.CarryRemote], "remote unload becomes uplink U1");
            Assert.AreEqual(1, levels[SkillCatalog.ToolSonar]);
            Assert.AreEqual(2, levels[SkillCatalog.ToolSonarRange]);
            Assert.DoesNotThrow(() => SkillSet.Validate(levels), "valid after the migration (no predecessor carry.pack, tool.reach)");
            Assert.AreEqual(0, SkillSet.RefundFor(levels), "refunds exactly once");
            Assert.AreEqual(0, SkillSet.CapacityBonusOf(levels));
            Assert.DoesNotThrow(() => SkillSet.MigrateFromV16(null));
        }

        [Test]
        public void ValidationStillRejectsBrokenSaves()
        {
            var tooHigh = new int[SkillCatalog.Count];
            tooHigh[SkillCatalog.CarryRemote] = 6;
            Assert.Throws<InvalidDataException>(() => SkillSet.Validate(tooHigh));
            var orphan = new int[SkillCatalog.Count];
            orphan[SkillCatalog.MoveDash] = 1;
            Assert.Throws<InvalidDataException>(() => SkillSet.Validate(orphan), "dash without move.speed");
            Assert.Throws<InvalidDataException>(() => SkillSet.Validate(new int[SkillCatalog.Count + 1]));
        }

        [Test]
        public void OreCompartmentShares()
        {
            Assert.AreEqual(0, SkillSet.OreCompartmentShareAt(0));
            Assert.AreEqual(.15f, SkillSet.OreCompartmentShareAt(1), 1e-6f);
            Assert.AreEqual(.30f, SkillSet.OreCompartmentShareAt(2), 1e-6f);
            Assert.AreEqual(.50f, SkillSet.OreCompartmentShareAt(3), 1e-6f);
        }
    }
}
