using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Card numbers and upgrade numbers of the build panel (<see cref="BuildCardFacts"/>): all from the catalogs.</summary>
    public class BuildCardFactsTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private BeamSettings beam;
        private WaterSettings water;

        [SetUp]
        public void CreateSettings()
        {
            beam = ScriptableObject.CreateInstance<BeamSettings>();
            water = ScriptableObject.CreateInstance<WaterSettings>();
        }

        [TearDown]
        public void DestroySettings()
        {
            Object.DestroyImmediate(beam);
            Object.DestroyImmediate(water);
        }

        private CardContext Context(int beamTier = 0, int contracts = 0) =>
            new CardContext { BeamTier = beamTier, CompletedContracts = contracts, Beam = beam, Water = water };

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static CardFact Find(CardFact[] facts, int count, string label)
        {
            for (int i = 0; i < count; i++) if (facts[i].LabelKey == label) return facts[i];
            Assert.Fail($"No fact {label}");
            return default;
        }

        [Test]
        public void EveryCatalogEntryHasTwoOrThreeFiniteFactsWithUnits()
        {
            var context = Context();
            var facts = new CardFact[BuildCardFacts.MaxFacts];
            foreach (var entry in BuildingCatalog.Entries)
            {
                int count = BuildCardFacts.Fill(entry.Id, context, facts);
                Assert.That(count, Is.InRange(2, BuildCardFacts.MaxFacts), entry.Id);
                for (int i = 0; i < count; i++)
                {
                    var fact = facts[i];
                    Assert.IsFalse(string.IsNullOrEmpty(fact.UnitKey), $"{entry.Id} fact {i}: unit");
                    Assert.IsFalse(string.IsNullOrEmpty(fact.LabelKey), $"{entry.Id} fact {i}: label");
                    Assert.IsTrue(Finite(fact.Value) && Finite(fact.Value2), $"{entry.Id} {fact}");
                    Assert.Greater(fact.Value, 0, $"{entry.Id} {fact}: settings given, every number is known");
                    Assert.That(fact.Share, Is.InRange(0f, 1f), $"{entry.Id} {fact}");
                    if (fact.Kind == FactKind.Size || fact.Kind == FactKind.Area) Assert.Greater(fact.Value2, 0, $"{entry.Id} {fact}");
                    else Assert.AreEqual(0, fact.Value2, $"{entry.Id} {fact}");
                }
            }
            Assert.AreEqual(0, BuildCardFacts.Fill("unknown", context, facts));
            Assert.AreEqual(0, BuildCardFacts.Fill("hopper", context, Array.Empty<CardFact>()));
            Assert.AreEqual(1, BuildCardFacts.Fill("hopper", context, new CardFact[1]), "never more than the array holds");
        }

        [Test]
        public void TheLargestValuePerCategoryAndKindHasTheFullBar()
        {
            var context = Context();
            var facts = new CardFact[BuildCardFacts.MaxFacts];
            var max = new Dictionary<(BuildingCategory, FactKind), float>();
            var full = new Dictionary<(BuildingCategory, FactKind), int>();
            foreach (var entry in BuildingCatalog.Entries)
            {
                int count = BuildCardFacts.Fill(entry.Id, context, facts);
                for (int i = 0; i < count; i++)
                {
                    var key = (entry.Category, facts[i].Kind);
                    max[key] = Math.Max(max.TryGetValue(key, out float m) ? m : 0, facts[i].Measure);
                }
            }
            foreach (var entry in BuildingCatalog.Entries)
            {
                int count = BuildCardFacts.Fill(entry.Id, context, facts);
                for (int i = 0; i < count; i++)
                {
                    var key = (entry.Category, facts[i].Kind);
                    Assert.AreEqual(facts[i].Measure / max[key], facts[i].Share, 1e-5f, $"{entry.Id} {facts[i]}");
                    if (facts[i].Share == 1)
                    {
                        Assert.AreEqual(max[key], facts[i].Measure, $"{entry.Id} {facts[i]}: only the maximum is full");
                        full[key] = (full.TryGetValue(key, out int n) ? n : 0) + 1;
                    }
                }
            }
            foreach (var key in max.Keys)
                Assert.GreaterOrEqual(full.TryGetValue(key, out int n) ? n : 0, 1, $"{key}: one full bar");
            // Unique maxima have exactly one full bar.
            Assert.AreEqual(1, full[(BuildingCategory.Robots, FactKind.Area)], "the giant's work area");
            Assert.AreEqual(1, full[(BuildingCategory.Robots, FactKind.Rate)]);
            Assert.AreEqual(1, full[(BuildingCategory.Base, FactKind.Size)], "the elevator base");
        }

        [Test]
        public void NumbersComeFromTheRuleClasses()
        {
            var context = Context();
            var facts = new CardFact[BuildCardFacts.MaxFacts];

            int count = BuildCardFacts.Fill("buffer", context, facts);
            Assert.AreEqual(FactKind.Capacity, facts[0].Kind, "capacity first");
            Assert.AreEqual(BufferRules.Capacity(0) / Unit, facts[0].Value, 1e-3f);
            Assert.AreEqual(BuildingCatalog.Get(BuildingKind.Buffer).Size.x, Find(facts, count, BuildCardFacts.LabelSize).Value);
            Assert.AreEqual(BufferRules.IntakeRadius, Find(facts, count, BuildCardFacts.LabelIntake).Value);

            count = BuildCardFacts.Fill("hopper", context, facts);
            Assert.AreEqual(BeamTiers.CubicMetresPerMinute(0, beam.StepSeconds), Find(facts, count, BuildCardFacts.LabelRate).Value);
            Assert.AreEqual(BeamTiers.Range(beam, 0), Find(facts, count, BuildCardFacts.LabelRange).Value);
            for (int i = 0; i < count; i++) Assert.AreNotEqual(BuildCardFacts.LabelHopper, facts[i].LabelKey, "a funnel takes any amount (#559)");
            count = BuildCardFacts.Fill("mast", Context(2), facts);
            Assert.AreEqual(BeamTiers.Range(beam, 2), Find(facts, count, BuildCardFacts.LabelRange).Value, "the owned licence counts");
            Assert.AreEqual(BeamTiers.PortRange(beam, 2), Find(facts, count, BuildCardFacts.LabelPortRange).Value);

            count = BuildCardFacts.Fill("mast", Context(BeamTiers.MkIV), facts);
            Assert.AreEqual(BeamTiers.Range(beam, BeamTiers.MkIII), Find(facts, count, BuildCardFacts.LabelRange).Value, "a mast ends at Mk III (#565)");

            count = BuildCardFacts.Fill("robot", context, facts);
            Assert.AreEqual(8, Find(facts, count, BuildCardFacts.LabelArea).Value, "typical zone width at the surface");
            Assert.AreEqual(RobotCatalog.Precision.CubicMetresPerMinute, Find(facts, count, BuildCardFacts.LabelRate).Value);
            count = BuildCardFacts.Fill("sweeper", context, facts);
            Assert.AreEqual(31, Find(facts, count, BuildCardFacts.LabelArea).Value);
            Assert.AreEqual(RobotCatalog.Sweeper.HopperCubicMetres, Find(facts, count, BuildCardFacts.LabelHopper).Value);

            count = BuildCardFacts.Fill("pump", context, facts);
            Assert.AreEqual(100, Find(facts, count, BuildCardFacts.LabelRate).Value, 1e-3f);
            Assert.AreEqual(10, Find(facts, count, BuildCardFacts.LabelTank).Value);
            Assert.AreEqual(PumpRules.Reach(BuildingKind.ShorePump), Find(facts, count, BuildCardFacts.LabelIntake).Value);
            count = BuildCardFacts.Fill("pumphub", context, facts);
            Assert.AreEqual(150, Find(facts, count, BuildCardFacts.LabelRate).Value, 1e-3f, "the shore pump with a hub of level 1");
            count = BuildCardFacts.Fill("suctiontower", context, facts);
            Assert.AreEqual(600, Find(facts, count, BuildCardFacts.LabelRate).Value, 1e-3f);
            Assert.AreEqual(120, Find(facts, count, BuildCardFacts.LabelTank).Value);
            count = BuildCardFacts.Fill("balltank", context, facts);
            Assert.AreEqual(500, Find(facts, count, BuildCardFacts.LabelCapacity).Value);

            count = BuildCardFacts.Fill("hangar", context, facts);
            var tier = HangarTiers.Tier(0);
            Assert.AreEqual(tier.Drones, Find(facts, count, BuildCardFacts.LabelDrones).Value);
            Assert.AreEqual(tier.Drones * tier.CubicMetresPerMinute, Find(facts, count, BuildCardFacts.LabelRate).Value);
            Assert.AreEqual(tier.SearchRadius, Find(facts, count, BuildCardFacts.LabelRange).Value);

            count = BuildCardFacts.Fill("depot", context, facts);
            Assert.AreEqual(DepotRules.Limit(DepotRobot.Precision, 0), Find(facts, count, BuildCardFacts.LabelRobotLimit).Value);
            count = BuildCardFacts.Fill("teleporter", Context(0, BuildingCatalog.SecondTeleporterContracts), facts);
            Assert.AreEqual(TeleporterRules.Limit(BuildingCatalog.SecondTeleporterContracts),
                Find(facts, count, BuildCardFacts.LabelLimit).Value);
            count = BuildCardFacts.Fill("survey", context, facts);
            Assert.AreEqual(SurveyFinds.LevelOneRadius, Find(facts, count, BuildCardFacts.LabelRadius).Value);
        }

        [Test]
        public void MissingSettingsGiveZeroWithoutBars()
        {
            var facts = new CardFact[BuildCardFacts.MaxFacts];
            int count = BuildCardFacts.Fill("hopper", default, facts);
            Assert.AreEqual(2, count, "the card keeps its layout");
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(0, facts[i].Value);
                Assert.AreEqual(0, facts[i].Share);
            }
            // The pump numbers come from the rules and the catalogue: known without any settings.
            count = BuildCardFacts.Fill("pump", default, facts);
            Assert.AreEqual(100, Find(facts, count, BuildCardFacts.LabelRate).Value);
            count = BuildCardFacts.Fill("pumphub", default, facts);
            Assert.AreEqual(150, Find(facts, count, BuildCardFacts.LabelRate).Value, 1e-3f);
        }

        [Test]
        public void EveryUpgradeLineChangesItsNumbers()
        {
            var context = Context();
            var facts = new UpgradeFact[BuildCardFacts.MaxUpgradeFacts];
            foreach (string line in BuildingCatalog.UpgradeLines)
            {
                int levels = line == BuildCardFacts.BeamLine ? BeamTiers.Count : BuildingCatalog.TryGet(line, out var entry) ? entry.Tiers : 0;
                Assert.Greater(levels, 1, line);
                for (int level = 0; level + 1 < levels; level++)
                {
                    int count = BuildCardFacts.Upgrade(line, level, context, facts);
                    Assert.Greater(count, 0, $"{line} {level} → {level + 1}");
                    for (int i = 0; i < count; i++)
                    {
                        Assert.AreNotEqual(facts[i].Now, facts[i].Next, $"{line} {level}: {facts[i]}");
                        Assert.IsFalse(string.IsNullOrEmpty(facts[i].UnitKey), $"{line}: unit");
                        Assert.IsFalse(string.IsNullOrEmpty(facts[i].LabelKey), $"{line}: label");
                    }
                }
                Assert.AreEqual(0, BuildCardFacts.Upgrade(line, levels - 1, context, facts), $"{line}: no level after the last");
            }
            Assert.AreEqual(0, BuildCardFacts.Upgrade("workshop", 0, context, facts), "one level only");
            Assert.AreEqual(0, BuildCardFacts.Upgrade("buffer", -1, context, facts));
        }

        [Test]
        public void UpgradeNumbersEqualTheirSources()
        {
            var context = Context();
            var facts = new UpgradeFact[BuildCardFacts.MaxUpgradeFacts];
            for (int level = 0; level < 2; level++)
            {
                Assert.AreEqual(level == 0 ? 3 : 2, BuildCardFacts.Upgrade("buffer", level, context, facts), "capacity, inlets and – once – an outlet");
                Assert.AreEqual(FactKind.Capacity, facts[0].Kind);
                Assert.AreEqual(BufferRules.Capacity(level) / Unit, facts[0].Now, 1e-3f);
                Assert.AreEqual(BufferRules.Capacity(level + 1) / Unit, facts[0].Next, 1e-3f);
            }

            int count = BuildCardFacts.Upgrade("beam", 0, context, facts);
            Assert.AreEqual(3, count, "rate, range, port range");
            Assert.AreEqual(BeamTiers.CubicMetresPerMinute(0, beam.StepSeconds), facts[0].Now);
            Assert.AreEqual(BeamTiers.CubicMetresPerMinute(1, beam.StepSeconds), facts[0].Next);
            Assert.AreEqual(BeamTiers.Range(beam, 1), facts[1].Next);
            Assert.AreEqual(BeamTiers.PortRange(beam, 1), facts[2].Next);

            count = BuildCardFacts.Upgrade("depot", 0, context, facts);
            Assert.AreEqual(2, count);
            Assert.AreEqual(DepotRules.Limit(DepotRobot.Precision, 0), facts[0].Now);
            Assert.AreEqual(DepotRules.Limit(DepotRobot.Precision, 1), facts[0].Next);
            Assert.AreEqual(DepotRules.Limit(DepotRobot.Sweeper, 1), facts[1].Next);

            count = BuildCardFacts.Upgrade("survey", 0, context, facts);
            Assert.AreEqual(2, count);
            Assert.AreEqual(SurveyFinds.LevelOneRadius, facts[0].Now);
            Assert.AreEqual(SurveyFinds.LevelTwoRadius, facts[0].Next);
            Assert.AreEqual(SurveyFinds.MaxMarks, facts[1].Next);

            count = BuildCardFacts.Upgrade("pumphub", 0, context, facts);
            Assert.AreEqual(1, count);
            Assert.AreEqual(150, facts[0].Now, 1e-3f);
            Assert.AreEqual(250, facts[0].Next, 1e-3f);
            count = BuildCardFacts.Upgrade("floatpump", 0, context, facts);
            Assert.AreEqual(2, count);
            Assert.AreEqual(520, facts[0].Next, 1e-3f);
            Assert.AreEqual(80, facts[1].Next, 1e-3f);
            count = BuildCardFacts.Upgrade("balltank", 0, context, facts);
            Assert.AreEqual(1, count);
            Assert.AreEqual(2500, facts[0].Next, 1e-3f);

            count = BuildCardFacts.Upgrade("hangar", 1, context, facts);
            Assert.AreEqual(4, count);
            Assert.AreEqual(HangarTiers.Tier(2).Drones, facts[0].Next);
            Assert.IsTrue(float.IsPositiveInfinity(facts[2].Next), "level 3 searches planet-wide");
            Assert.AreEqual(HangarTiers.Tier(2).FlightSpeed, facts[3].Next);

            Assert.AreEqual(2, BuildCardFacts.Upgrade("hangar", 0, context, new UpgradeFact[2]), "never more than the array holds");
        }

        [Test]
        public void ConstructionModulesShowTheirSize()
        {
            var facts = new CardFact[BuildCardFacts.MaxFacts];
            int modules = 0;
            foreach (var module in ConstructionCatalog.Entries)
            {
                modules++;
                int count = BuildCardFacts.Fill(module.Id, default, facts);
                Assert.That(count, Is.InRange(2, BuildCardFacts.MaxFacts), module.Id);
                Assert.AreEqual(FactKind.Size, facts[0].Kind);
                Assert.AreEqual(module.Cells.x * 2f, facts[0].Value, 1e-4f, module.Id);
                Assert.AreEqual(module.Cells.y * 2f, facts[0].Value2, 1e-4f, module.Id);
                for (int i = 0; i < count; i++)
                {
                    Assert.IsTrue(Finite(facts[i].Value), $"{module.Id} {facts[i]}");
                    Assert.That(facts[i].Share, Is.InRange(0f, 1f), $"{module.Id} {facts[i]}");
                    Assert.IsFalse(string.IsNullOrEmpty(facts[i].UnitKey));
                }
            }
            Assert.Greater(modules, 0, "the construction catalog has modules");
        }
    }
}
