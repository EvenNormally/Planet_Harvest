using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Tests
{
    /// <summary>What a pinned goal costs, when it can be bought, and that its key survives a file.</summary>
    public sealed class SavingsGoalTests
    {
        private sealed class Purse : IGoalHoldings
        {
            public long Money;
            public int Done;
            public long Shipped = long.MaxValue;
            public readonly Dictionary<MiningTool, int> Tools = new Dictionary<MiningTool, int>();
            public readonly Dictionary<VehicleKind, int> Vehicles = new Dictionary<VehicleKind, int>();
            public readonly Dictionary<string, int> Licences = new Dictionary<string, int>(), Stands = new Dictionary<string, int>();
            public int Scanner, Pack;

            public long Credits => Money;
            public int Contracts => Done;
            public long Delivered(MaterialId material) => Shipped;
            public bool OwnsTool(MiningTool tool) => Tools.ContainsKey(tool);
            public int ToolStage(MiningTool tool) => Tools[tool];
            public int ScannerLevel => Scanner;
            public bool OwnsVehicle(VehicleKind kind) => Vehicles.ContainsKey(kind);
            public int VehicleStage(VehicleKind kind) => Vehicles[kind];
            public int Licence(string line) => Licences.TryGetValue(line, out int level) ? level : 0;
            public int SkillLevel(int node) => 0;
            public int PackLevel => Pack;
            public bool PackStep(int level, out int price, out int contracts)
            {
                price = level * 100;
                contracts = 1;
                return level <= 3;
            }
            public int Standing(string id) => Stands.TryGetValue(id, out int count) ? count : 0;
        }

        private static List<StageUnlock> All()
        {
            var all = new List<StageUnlock>();
            for (int stage = 0; stage <= StageGate.Count; stage++) StageUnlocks.Collect(stage, all);
            return all;
        }

        [Test]
        public void EveryPinnableUnlockComesBackFromItsKey()
        {
            int pinnable = 0;
            foreach (var unlock in All())
            {
                string key = GoalKey.Of(unlock);
                if (key.Length == 0)
                {
                    Assert.IsFalse(SavingsGoal.Of(unlock, new Purse()).Pinnable, unlock.Kind + " has no key, so it cannot be pinned");
                    continue;
                }
                Assert.IsTrue(GoalKey.TryParse(key, out var back), key);
                Assert.AreEqual(unlock.Kind, back.Kind, key);
                Assert.AreEqual(unlock.Index, back.Index, key);
                Assert.AreEqual(unlock.Level, back.Level, key);
                if (SavingsGoal.Of(unlock, new Purse()).Pinnable) pinnable++;
            }
            Assert.Greater(pinnable, 20);
        }

        [Test]
        public void UnknownKeysAreNoGoal()
        {
            foreach (string key in new[] { null, "", "Tool", "Tool:x:0", "Tool:-1:0", "Building:nirgends:0", "Skill:nichts:1", "Sea:0:0", "Vehicle:0:-1" })
                Assert.IsFalse(GoalKey.TryParse(key, out _), key ?? "null");
        }

        [Test]
        public void AVehicleIsLockedThenSavedForThenAffordableThenOwned()
        {
            var bike = new StageUnlock(UnlockKind.Vehicle, (int)VehicleKind.HoverBike, 0);
            var spec = VehicleBay.Spec(VehicleKind.HoverBike);
            Assert.Greater(spec.RequiredContracts, 0, "precondition");
            var purse = new Purse { Done = spec.RequiredContracts - 1, Money = spec.Price };
            var goal = SavingsGoal.Of(bike, purse);
            Assert.AreEqual(GoalState.Locked, goal.State);
            Assert.AreEqual(spec.RequiredContracts, goal.Contracts);
            purse.Done++;
            purse.Money = spec.Price - 1;
            goal = SavingsGoal.Of(bike, purse);
            Assert.AreEqual(GoalState.Saving, goal.State);
            Assert.AreEqual(1, goal.Missing);
            Assert.Less(goal.Share, 1f);
            purse.Money++;
            Assert.AreEqual(GoalState.Affordable, SavingsGoal.Of(bike, purse).State);
            purse.Vehicles[VehicleKind.HoverBike] = 0;
            goal = SavingsGoal.Of(bike, purse);
            Assert.AreEqual(GoalState.Owned, goal.State);
            Assert.IsFalse(goal.Pinnable);
        }

        [Test]
        public void ALaterToolStageCountsTheOnesBeforeIt()
        {
            var tool = MiningTool.Drill;
            var third = new StageUnlock(UnlockKind.ToolStage, (int)tool, 3);
            var purse = new Purse { Done = StageGate.Count };
            purse.Tools[tool] = 1;
            Assert.AreEqual(HandToolCatalog.Stage(tool, 2).Price + HandToolCatalog.Stage(tool, 3).Price, SavingsGoal.Of(third, purse).Price);
            purse.Tools[tool] = 3;
            Assert.AreEqual(GoalState.Owned, SavingsGoal.Of(third, purse).State);
        }

        [Test]
        public void ABuildingIsReachedWithOneMoreThanStoodThere()
        {
            foreach (var unlock in All())
            {
                if (unlock.Kind != UnlockKind.Building) continue;
                var purse = new Purse { Done = StageGate.Count };
                purse.Stands[unlock.Id] = 2;
                if (!SavingsGoal.Of(unlock, purse, 2).Pinnable) continue;
                purse.Stands[unlock.Id] = 3;
                Assert.AreEqual(GoalState.Owned, SavingsGoal.Of(unlock, purse, 2).State, unlock.Id);
                return;
            }
            Assert.Fail("no building can be pinned");
        }

        /// <summary>
        /// The key "Anheften" of the menus: it is there for every thing they sell as long as it is not owned, its name
        /// survives the file, and it hides itself once the thing is owned or there is no further stage.
        /// </summary>
        [Test]
        public void EverythingTheMenusOfferCanBePinnedUntilItIsOwned()
        {
            var purse = new Purse();
            void Offered(StageUnlock thing)
            {
                string key = GoalKey.Of(thing);
                Assert.IsTrue(SavingsGoal.Of(thing, purse).Pinnable, key + " can be pinned");
                Assert.IsTrue(GoalKey.TryParse(key, out var back) && back.Index == thing.Index, key + " is found again");
                Assert.IsNotEmpty(StageUnlocks.Name(back), key);
            }
            void Hidden(StageUnlock thing) => Assert.IsFalse(SavingsGoal.Of(thing, purse).Pinnable, GoalKey.Of(thing) + " is hidden");

            // Workshop and the desk of the vehicles.
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var kind = (VehicleKind)i;
                Offered(new StageUnlock(UnlockKind.Vehicle, i, 0));
                int highest = VehicleUpgrades.MaxLevel(kind);
                for (int level = 0; level < highest; level++)
                {
                    purse.Vehicles[kind] = level;
                    Offered(new StageUnlock(UnlockKind.VehicleStage, i, level + 1));
                }
                purse.Vehicles[kind] = highest;
                Hidden(new StageUnlock(UnlockKind.Vehicle, i, 0));
                Hidden(new StageUnlock(UnlockKind.VehicleStage, i, highest + 1));
            }
            // Tool stages, backpack, licences.
            for (int i = 0; i < HandToolCatalog.ToolCount; i++)
            {
                for (int level = 0; level < HandToolCatalog.MaxStage; level++)
                {
                    purse.Tools[(MiningTool)i] = level;
                    Offered(new StageUnlock(UnlockKind.ToolStage, i, level + 1));
                }
                Hidden(new StageUnlock(UnlockKind.ToolStage, i, HandToolCatalog.MaxStage + 1));
            }
            Offered(new StageUnlock(UnlockKind.Backpack, 40, 1));
            purse.Pack = 1;
            Hidden(new StageUnlock(UnlockKind.Backpack, 40, 1));
            foreach (string line in BuildingCatalog.UpgradeLines)
            {
                if (line == UpgradeLicenses.BeamLine) continue;
                int highest = UpgradeLicenses.Highest(line);
                for (int level = 1; level <= highest; level++) Offered(SavingsGoalPin.Building(line, level));
                purse.Licences[line] = highest;
                Hidden(SavingsGoalPin.Building(line, highest));
                Hidden(SavingsGoalPin.Building(line, highest + 1));
            }
            for (int tier = 1; tier <= UpgradeLicenses.Highest(UpgradeLicenses.BeamLine); tier++) Offered(new StageUnlock(UnlockKind.BeamLicence, 0, tier));
            // Skill tree.
            for (int n = 0; n < SkillCatalog.Count; n++)
            {
                if (SkillMenu.TabOf(n) < 0) continue;
                Offered(new StageUnlock(UnlockKind.Skill, n, 1, SkillCatalog.Nodes[n].Id));
                Hidden(new StageUnlock(UnlockKind.Skill, n, SkillCatalog.Nodes[n].MaxLevel + 1, SkillCatalog.Nodes[n].Id));
            }
            // Build plan: every card that can be placed; parts of the kit are no goal.
            foreach (var entry in BuildingCatalog.Entries)
                if (entry.Offered && entry.Selectable && entry.Price(0) > 0) Offered(SavingsGoalPin.Building(entry.Id));
            Hidden(new StageUnlock(UnlockKind.Module, 0, 0, ConstructionCatalog.Entries[0].Id));
        }

        [Test]
        public void EveryStateHasItsLineInBothLanguages()
        {
            var bike = new StageUnlock(UnlockKind.Vehicle, (int)VehicleKind.HoverBike, 0);
            var purses = new[]
            {
                new Purse(), new Purse { Done = StageGate.Count }, new Purse { Done = StageGate.Count, Money = 100000000 }
            };
            var language = Localization.Language;
            try
            {
                foreach (var spoken in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = spoken;
                    foreach (var purse in purses)
                        StringAssert.DoesNotContain("goal.", SavingsGoalPin.Line(bike, SavingsGoal.Of(bike, purse)));
                }
            }
            finally { Localization.Language = language; }
        }

        [Test]
        public void TheGoalIsTheLastThingTheCardSays()
        {
            Assert.AreEqual(CardTopic.Goal, Tutorial.Card(false, false, false, true, MaterialId.None, true));
            Assert.AreEqual(CardTopic.Prospect, Tutorial.Card(false, false, false, true, MaterialId.IronOre, true));
            Assert.AreEqual(CardTopic.Step, Tutorial.Card(false, false, true, true, MaterialId.None, true));
            Assert.AreEqual(CardTopic.None, Tutorial.Card(false, false, false, true, MaterialId.None));
        }
    }
}
