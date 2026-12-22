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
        public void OnlyTheFunnelCardBuildsAFunnel()
        {
            foreach (var entry in BuildingCatalog.Entries)
                Assert.AreEqual(entry.Id == "hopper" ? BeamPart.Funnel : BeamPart.Mast, BuildChoices.PartOf(entry), entry.Id);
            Assert.AreEqual(BeamPart.Mast, BuildChoices.PartOf(null));
            Assert.AreEqual("mast", BuildChoices.EntryOf(BuildChoice.Beam).Id);
        }

        [Test]
        public void TheSuctionMastIsNoCardButItsIdStaysReadable()
        {
            foreach (var entry in BuildingCatalog.Entries) Assert.AreEqual(entry.Id != "waterbeam", entry.Offered, entry.Id);
            Assert.IsTrue(BuildingCatalog.TryGet("waterbeam", out var water), "names, icons and old hotbar pins");
            Assert.AreEqual(BuildChoice.Beam, BuildChoices.ForEntry(water));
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
                                 "building.use.hangarOn", "building.use.hangarOff", "building.use.depot",
                                 // Visual build plan (plan §2): header, detail view, hotbar overlay.
                                 "panel.footerPad", "panel.close", "panel.place", "panel.pin", "panel.unpin", "panel.back",
                                 "panel.pinTitle", "panel.pinned", "panel.unpinned", "panel.slotFree", "panel.pinKeys",
                                 "panel.rowCost", "panel.rowUnlock", "panel.rowSize", "panel.rowLimit", "panel.upgradeTitle",
                                 "panel.upgradeButton", "panel.unlimited", "panel.licence", "panel.maxShort", "panel.count",
                                 "panel.countOpen", "panel.ready", "panel.size", "panel.sizeGrid", "panel.costLevels", "panel.noCost",
                                 "panel.beamLevel", "panel.beamMax", "panel.upgradeLevel", "panel.upgradeMax", "demolish.title",
                                 "fact.planetWide", "module.limit", "building.beam", "building.beam.purpose"
                             })
                        Assert.AreNotEqual(key, Localization.Text(key), key);
                    for (int c = 0; c < BuildPanel.Categories; c++)
                    {
                        string key = "building.category." + ((BuildingCategory)c).ToString().ToLowerInvariant();
                        Assert.AreNotEqual(key, Localization.Text(key), key);
                        Assert.AreEqual(((BuildingCategory)c).ToString().ToLowerInvariant(), BuildPanel.CategoryId(c),
                            "pill BuildCategory:<id> uses the lower-case category name");
                    }
                }
            }
            finally { Localization.Language = previous; }
        }

        [Test]
        public void TheConstructionKitIsTheSixthCategoryAndNoCatalogueEntryUsesIt()
        {
            Assert.AreEqual(6, BuildPanel.Categories);
            Assert.AreEqual(5, (int)BuildingCategory.Construction);
            Assert.AreEqual("construction", BuildPanel.CategoryId((int)BuildingCategory.Construction));
            foreach (var entry in BuildingCatalog.Entries)
            {
                Assert.AreNotEqual(BuildingCategory.Construction, entry.Category, entry.Id);
                Assert.AreEqual((int)entry.Category, BuildPanel.CategoryOf(entry.Id), entry.Id);
            }
            foreach (var module in Construction.ConstructionCatalog.Entries)
                Assert.AreEqual((int)BuildingCategory.Construction, BuildPanel.CategoryOf(module.Id), module.Id);
            Assert.AreEqual((int)BuildingCategory.Logistics, BuildPanel.CategoryOf(BuildPanel.LicenceId), "the beam licence is a logistics card");
            Assert.AreEqual(-1, BuildPanel.CategoryOf("noSuchEntry"));
            Assert.IsNull(BuildPanel.CategoryId(6));
        }

        [Test]
        public void EveryUpgradeLineIsShownOnACardAndHopperAndMastShowTheLicence()
        {
            // The old upgrade row is gone: each line must be reachable from the detail view of at least one card.
            foreach (var line in BuildingCatalog.UpgradeLines)
            {
                bool reached = line == BuildPanel.LicenceId && BuildPanel.UpgradeLineOf(BuildPanel.LicenceId) == line;
                foreach (var entry in BuildingCatalog.Entries) reached |= BuildPanel.UpgradeLineOf(entry.Id) == line;
                Assert.IsTrue(reached, line);
            }
            Assert.AreEqual("beam", BuildPanel.UpgradeLineOf("hopper"));
            Assert.AreEqual("beam", BuildPanel.UpgradeLineOf("mast"));
            Assert.AreEqual("beam", BuildPanel.UpgradeLineOf(BuildPanel.LicenceId));
            Assert.AreEqual("buffer", BuildPanel.UpgradeLineOf("buffer"));
            Assert.IsNull(BuildPanel.UpgradeLineOf("workshop"), "single-level buildings have no upgrade");
            foreach (var module in Construction.ConstructionCatalog.Entries) Assert.IsNull(BuildPanel.UpgradeLineOf(module.Id), module.Id);
        }

        [Test]
        public void TheUnlockShownOnACardIsTheCatalogueValue()
        {
            // BuildPanel.UnlockOf (a second unlock table in the panel) is gone: cards show BuildingEntry.UnlockContracts(0)
            // and ConstructionCatalog's value. Both must be real contract numbers the developer unlock reaches.
            int highest = DeveloperMode.HighestBuildingUnlock();
            foreach (var entry in BuildingCatalog.Entries)
            {
                if (!entry.Selectable) continue;
                Assert.GreaterOrEqual(entry.UnlockContracts(0), 0, entry.Id);
                Assert.LessOrEqual(entry.UnlockContracts(0), highest, entry.Id);
            }
            foreach (var module in Construction.ConstructionCatalog.Entries)
                Assert.That(module.UnlockContracts, Is.InRange(0, highest), module.Id);
        }

        [Test]
        public void EveryCardNumberHasItsLabelAndUnitInBothLanguages()
        {
            var previous = Localization.Language;
            var facts = new CardFact[BuildCardFacts.MaxFacts];
            var upgrades = new UpgradeFact[BuildCardFacts.MaxUpgradeFacts];
            var context = new CardContext { CompletedContracts = 20 };
            var ids = new System.Collections.Generic.List<string>();
            foreach (var entry in BuildingCatalog.Entries) ids.Add(entry.Id);
            foreach (var module in Construction.ConstructionCatalog.Entries) ids.Add(module.Id);
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var id in ids)
                    {
                        int count = BuildCardFacts.Fill(id, context, facts);
                        Assert.Greater(count, 0, id);
                        for (int i = 0; i < count; i++)
                        {
                            Assert.AreNotEqual(facts[i].LabelKey, Localization.Text(facts[i].LabelKey), $"{id}: {facts[i].LabelKey}");
                            StringAssert.Contains("12", Localization.Format(facts[i].UnitKey, "12"), $"{id}: unit {facts[i].UnitKey} is a format");
                        }
                    }
                    foreach (var line in BuildingCatalog.UpgradeLines)
                    {
                        int count = BuildCardFacts.Upgrade(line, 0, context, upgrades);
                        for (int i = 0; i < count; i++)
                        {
                            Assert.AreNotEqual(upgrades[i].LabelKey, Localization.Text(upgrades[i].LabelKey), $"{line}: {upgrades[i].LabelKey}");
                            StringAssert.Contains("12", Localization.Format(upgrades[i].UnitKey, "12"), $"{line}: {upgrades[i].UnitKey}");
                        }
                    }
                    foreach (var module in Construction.ConstructionCatalog.Entries)
                    {
                        Assert.AreNotEqual(module.NameKey, Localization.Text(module.NameKey), module.NameKey);
                        Assert.AreNotEqual(module.PurposeKey, Localization.Text(module.PurposeKey), module.PurposeKey);
                    }
                }
            }
            finally { Localization.Language = previous; }
        }

        [Test]
        public void KeysOfTheEarlierLogicStepsExistInBothLanguages()
        {
            var keys = new[]
            {
                "demolish.protected", "demolish.robotsStay", "demolish.ordersToBase", "demolish.pumpSlower", "demolish.title",
                "demolish.hint", "demolish.refund", "demolish.none", "teleport.gone", "teleport.moving", "teleport.off",
                "teleport.noSupport", "construct.carries", "construct.level", "construct.placed", "construct.removed",
                "place.tooHigh", "place.deckPartial", "place.deckOnly", "module.limit", "building.category.construction",
                DemolishRules.ProtectedKey, DemolishRules.RobotsStayKey, DemolishRules.OrdersToBaseKey, DemolishRules.PumpSlowerKey,
                TeleportTargets.GoneKey, TeleportTargets.MovingKey, TeleportTargets.OffKey, TeleportTargets.NoSupportKey
            };
            foreach (var key in keys)
            {
                bool found = false;
                foreach (var entry in Localization.All)
                    if (entry.Key == key)
                    {
                        found = !string.IsNullOrEmpty(entry.Value.de) && !string.IsNullOrEmpty(entry.Value.en);
                        break;
                    }
                Assert.IsTrue(found, key);
            }
            var previous = Localization.Language;
            try
            {
                Localization.Language = GameLanguage.German;
                Assert.AreEqual("Zu hoch: 1,5 m über der Mündung der Kanone", Localization.Format("place.tooHigh", 1.5f).Replace('.', ','));
                Assert.AreEqual("Trägt: Pufferlager", Localization.Format("construct.carries", Localization.Text("building.buffer")));
                Assert.AreEqual("Konstruktion", Localization.Text("building.category.construction"));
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
