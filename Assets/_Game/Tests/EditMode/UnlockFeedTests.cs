using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using PlanetHarvest.Vehicles;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>The cards of the reveal: main prize first, collective cards, stable keys and a place for each.</summary>
    public class UnlockFeedTests
    {
        private static FreightProgram Program() => AssetDatabase
            .LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();

        private static UpgradeCatalog Packs() => AssetDatabase
            .LoadAssetAtPath<ToolUpgradeSet>("Assets/_Game/ScriptableObjects/ToolUpgrades.asset").CreateCatalog();

        private static List<UnlockCard> Of(int stage)
        {
            var cards = new List<UnlockCard>();
            UnlockFeed.Build(stage, cards, Packs(), Program());
            return cards;
        }

        [Test]
        public void EveryStageBeginsWithItsMainPrize()
        {
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                var cards = Of(stage);
                Assert.IsNotEmpty(cards, $"stage {stage}");
                Assert.AreEqual(UnlockGroup.Prize, cards[0].Group, $"stage {stage}");
                Assert.IsTrue(StagePrize.Is(stage, cards[0].Unlock), $"stage {stage}");
                Assert.AreEqual(1, cards.FindAll(c => c.Group == UnlockGroup.Prize).Count, $"stage {stage}: one prize");
                for (int i = 1; i < cards.Count; i++)
                    Assert.GreaterOrEqual((int)cards[i].Group, (int)cards[i - 1].Group, $"stage {stage}: order of card {i}");
            }
        }

        [Test]
        public void NothingIsLostAndNothingToldTwice()
        {
            var found = new List<StageUnlock>();
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                found.Clear();
                StageUnlocks.Collect(stage, found, Packs(), Program());
                int told = 0;
                foreach (var card in Of(stage)) told += card.Count;
                Assert.AreEqual(found.Count, told, $"stage {stage}");
                var keys = new HashSet<string>();
                foreach (var unlock in found) Assert.IsTrue(keys.Add(UnlockFeed.Key(unlock)), $"stage {stage}: {UnlockFeed.Key(unlock)} twice");
            }
        }

        [Test]
        public void KeysAreUniqueOverTheWholeCampaign()
        {
            var found = new List<StageUnlock>();
            for (int stage = 1; stage <= StageGate.Count; stage++) StageUnlocks.Collect(stage, found, Packs());
            var keys = new HashSet<string>();
            foreach (var unlock in found)
                if (UnlockFeed.HasCard(unlock.Kind)) Assert.IsTrue(keys.Add(UnlockFeed.Key(unlock)), UnlockFeed.Key(unlock) + " twice");
        }

        [Test]
        public void TheKitAndTheUpgradesTakeOneCardEach()
        {
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                var cards = Of(stage);
                Assert.LessOrEqual(cards.FindAll(c => c.Unlock.Kind == UnlockKind.Module).Count, 2, $"stage {stage}: parts of the kit");
                Assert.LessOrEqual(cards.FindAll(c => c.Group == UnlockGroup.Upgrades).Count, 1, $"stage {stage}: upgrades");
            }
            Assert.IsTrue(Of(StageGate.Landing).Exists(c => c.IsKit), "the landing brings the kit on one card");
        }

        [Test]
        public void KeysHaveTheFormTheMenusAskFor()
        {
            Assert.AreEqual("tool:" + MiningTool.ResonanceFork, UnlockFeed.ToolKey(MiningTool.ResonanceFork));
            Assert.AreEqual("vehicle:" + VehicleKind.Leviathan, UnlockFeed.VehicleKey(VehicleKind.Leviathan));
            Assert.AreEqual("build:giant", UnlockFeed.BuildKey("giant"));
            Assert.AreSame(UnlockFeed.BuildKey("giant"), UnlockFeed.BuildKey("giant"), "no new text per look");
            Assert.AreEqual("tool:Drill:2", UnlockFeed.Key(new StageUnlock(UnlockKind.ToolStage, (int)MiningTool.Drill, 2)));
            Assert.AreEqual("beam:2", UnlockFeed.Key(new StageUnlock(UnlockKind.BeamLicence, 0, 2)));
            Assert.AreEqual(UnlockFeed.ScannerKey, UnlockFeed.Key(new StageUnlock(UnlockKind.Scanner, 0, 0)));
            Assert.AreEqual(UnlockFeed.DynamiteKey, UnlockFeed.Key(new StageUnlock(UnlockKind.Explosive, 0, 0)));
            foreach (MiningTool tool in System.Enum.GetValues(typeof(MiningTool)))
                Assert.AreEqual("tool:" + tool, UnlockFeed.ToolKey(tool), "the value is the place in the list");
            foreach (VehicleKind kind in System.Enum.GetValues(typeof(VehicleKind)))
                Assert.AreEqual("vehicle:" + kind, UnlockFeed.VehicleKey(kind), "the value is the place in the list");
        }

        [Test]
        public void EveryCardHasANameAndAPlaceInBothLanguages()
        {
            var before = Localization.Language;
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    for (int stage = 1; stage <= StageGate.Count; stage++)
                    foreach (var card in Of(stage))
                    {
                        string at = $"{language}, stage {stage}, {UnlockFeed.Key(card.Unlock)}";
                        string name = UnlockFeed.Name(card), where = UnlockFeed.Where(card);
                        Assert.IsNotEmpty(name, at);
                        Assert.IsNotEmpty(where, at);
                        StringAssert.DoesNotContain("unlock.", name, at);
                        StringAssert.DoesNotContain("skill.", name, at);
                        StringAssert.DoesNotContain("{", name, at);
                        StringAssert.DoesNotContain("unlock.", where, at);
                    }
                }
            }
            finally
            {
                Localization.Language = before;
            }
        }

        [Test]
        public void EveryCardHasAPicture()
        {
            for (int stage = 1; stage <= StageGate.Count; stage++)
            foreach (var card in Of(stage))
                Assert.IsNotNull(UnlockArt.Of(card, new UnityEngine.Color32(255, 255, 255, 255)), $"stage {stage}: {UnlockFeed.Key(card.Unlock)}");
        }

        [Test]
        public void WithoutTheAssetsOnlyPacksAndMaterialsAreMissing()
        {
            var bare = new List<UnlockCard>();
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                UnlockFeed.Build(stage, bare);
                Assert.IsNotEmpty(bare, $"stage {stage}");
                Assert.IsFalse(bare.Exists(c => c.Unlock.Kind == UnlockKind.Material), $"stage {stage}");
            }
            UnlockFeed.Build(0, bare);
            Assert.IsEmpty(bare);
            UnlockFeed.Build(StageGate.Count + 1, bare);
            Assert.IsEmpty(bare);
        }
    }
}
