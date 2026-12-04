using System;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>Build panel wiring that needs no scene: catalogue → build mode choice, turn steps, texts, developer unlock.</summary>
    public class BuildPanelChoiceTests
    {
        [Test]
        public void TheOldBuildChoiceValuesKeepTheirNumbers()
        {
            Assert.AreEqual(0, (int)BuildChoice.None);
            Assert.AreEqual(1, (int)BuildChoice.Beam);
            Assert.AreEqual(2, (int)BuildChoice.Robot);
            Assert.AreEqual(3, (int)BuildChoice.GiantRobot);
        }

        [Test]
        public void EverySelectableEntryHasABuildChoiceAndTheElevatorHasNone()
        {
            foreach (var entry in BuildingCatalog.Entries)
            {
                var choice = BuildChoices.ForEntry(entry);
                if (!entry.Selectable) Assert.AreEqual(BuildChoice.None, choice, entry.Id);
                else Assert.AreNotEqual(BuildChoice.None, choice, entry.Id);
            }
            Assert.IsTrue(BuildingCatalog.TryGet("elevatorBase", out var elevator));
            Assert.AreEqual(BuildChoice.None, BuildChoices.ForEntry(elevator));
            Assert.AreEqual(elevator, BuildChoices.EntryOf(BuildChoice.ElevatorBase));
        }

        [Test]
        public void GridChoicesRoundTripTheirBuildingKind()
        {
            foreach (BuildingKind kind in Enum.GetValues(typeof(BuildingKind)))
            {
                if (kind == BuildingKind.None) continue;
                var choice = BuildChoices.ForKind(kind);
                Assert.AreNotEqual(BuildChoice.None, choice, kind.ToString());
                Assert.AreEqual(kind, BuildChoices.KindOf(choice));
                Assert.IsTrue(BuildChoices.IsGrid(choice));
                Assert.AreEqual(BuildingCatalog.Get(kind), BuildChoices.EntryOf(choice));
            }
            Assert.AreEqual(BuildChoice.TeleportPad, BuildChoices.ForKind(BuildingKind.Teleporter));
            Assert.IsFalse(BuildChoices.IsGrid(BuildChoice.Beam));
            Assert.IsFalse(BuildChoices.IsGrid(BuildChoice.Vehicle));
        }

        [Test]
        public void GridBuildingsTurnInQuarterTurnsAndDevicesInFifteenDegrees()
        {
            Assert.AreEqual(90, BuildChoices.YawStep(BuildChoice.Workshop));
            Assert.AreEqual(90, BuildChoices.YawStep(BuildChoice.TeleportPad));
            Assert.AreEqual(15, BuildChoices.YawStep(BuildChoice.Robot));
            Assert.AreEqual(15, BuildChoices.YawStep(BuildChoice.Beam));
            Assert.AreEqual(0, BuildChoices.Turns(0));
            Assert.AreEqual(1, BuildChoices.Turns(90));
            Assert.AreEqual(3, BuildChoices.Turns(270));
            Assert.AreEqual(3, BuildChoices.Turns(-90));
            Assert.AreEqual(0, BuildChoices.Turns(360));
        }

        [Test]
        public void EveryPanelAndAimTextExistsInBothLanguages()
        {
            var previous = Localization.Language;
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var key in new[]
                             {
                                 "panel.title", "panel.wallet", "panel.free", "panel.fromContract", "panel.cost", "panel.footer",
                                 "panel.upgrades", "panel.displayOnly", "panel.hintGrid", "panel.hintMove", "garage.title",
                                 "garage.order", "depot.title", "depot.recall", "aim.building", "building.use.lower",
                                 "building.use.hangarOn", "building.use.hangarOff", "building.use.depot"
                             })
                        Assert.AreNotEqual(key, Localization.Text(key), key);
                    for (int c = 0; c < 5; c++)
                    {
                        string key = "building.category." + ((BuildingCategory)c).ToString().ToLowerInvariant();
                        Assert.AreNotEqual(key, Localization.Text(key), key);
                    }
                }
            }
            finally { Localization.Language = previous; }
        }

        [Test]
        public void TheDeveloperUnlockCoversEveryBuildingLevelAndBeamLicence()
        {
            int highest = DeveloperMode.HighestBuildingUnlock();
            foreach (var entry in BuildingCatalog.Entries)
                for (int level = 0; level < entry.Tiers; level++)
                    Assert.LessOrEqual(entry.UnlockContracts(level), highest, $"{entry.Id} level {level}");
            for (int tier = 0; tier <= BeamTiers.Highest; tier++) Assert.LessOrEqual(BeamTiers.LicenseContracts(tier), highest);
        }
    }
}
