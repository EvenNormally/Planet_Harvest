using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Progression.Balancing;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Economy checks of the progression overhaul (plan "Gameplay, Abbau und Progression", sections 3, 4 and 6): no dead
    /// end before a hardness gate, the first purchase, backpack and uplink tiers, the worked throughput examples and the
    /// campaign corridor of the coast world. Reads the shipped contract asset, ToolUpgrades.asset, PackUplink, the skill
    /// catalog and the shipped field; values of catalogs still in progress come from ProgressionBalance (mirrors the plan).
    /// </summary>
    public class ProgressionBalanceTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const string ContractsPath = "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset";
        private const string UpgradesPath = "Assets/_Game/ScriptableObjects/ToolUpgrades.asset";
        /// <summary>The cheapest mandatory way may cost at most this share of the contract floor (plan section 6).</summary>
        private const double MandatoryShare = .7;
        /// <summary>Tolerance of the worked examples against the plan's figures.</summary>
        private const double ExampleTolerance = .15;

        private static FreightProgram ShippedProgram()
        {
            var set = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(ContractsPath);
            Assert.NotNull(set, ContractsPath);
            return set.CreateProgram();
        }

        private static UpgradeCatalog Packs()
        {
            var set = AssetDatabase.LoadAssetAtPath<ToolUpgradeSet>(UpgradesPath);
            Assert.NotNull(set, UpgradesPath);
            return set.CreateCatalog();
        }

        private static void WriteReport(string file, string text)
        {
            string folder = Environment.GetEnvironmentVariable("PLANET_HARVEST_BALANCING_REPORT");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, file), text, new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ hardness gates

        [Test]
        public void NoDeadEndBeforeHardnessGates()
        {
            var program = ShippedProgram();
            var log = new StringBuilder();
            var sampled = SampleShallowestStrata();
            log.AppendLine("Material | Plan 3.1 | Feldstichprobe");
            foreach (var spec in program.Materials)
            {
                var planned = ProgressionBalance.PlannedShallowestStratum(spec.Id);
                log.AppendLine($"{spec.Id} | {planned} | {(sampled.TryGetValue(spec.Id, out var s) ? s.ToString() : "-")}");
            }
            // Every terrain material the program asks for occurs in the shipped field.
            foreach (var contract in program.Contracts)
            foreach (var need in contract.Requirements)
                if (ProgressionBalance.PlannedShallowestStratum(need.Material) != Stratum.None)
                    Assert.IsTrue(sampled.ContainsKey(need.Material), $"{need.Material}: not found in the field sample.\n{log}");

            var mandatory = new Dictionary<string, HardnessPath>();
            for (int c = 0; c < program.Contracts.Count; c++)
            {
                var contract = program.Contracts[c];
                long floor = ProgressionBalance.ContractFloor(program, c);
                Assert.IsTrue(CheapestCover(contract, c, sampled, out var path),
                    $"{contract.Id} (Auftrag {c + 1}): no clearance on sale after {c} contracts.\n{log}");
                log.AppendLine($"Auftrag {c + 1} {contract.Id}: {path}, Vertragsboden {floor} Cr");
                Assert.LessOrEqual(path.CumulativePrice, MandatoryShare * floor + 1e-9,
                    $"{contract.Id}: {path} costs more than 70 % of the contract floor {floor} Cr.\n{log}");
                // All mandatory ways so far together (one entry per tool or vehicle, its highest stage).
                if (!mandatory.TryGetValue(path.Name, out var owned) || owned.CumulativePrice < path.CumulativePrice)
                    mandatory[path.Name] = path;
                long together = 0;
                foreach (var way in mandatory.Values) together += way.CumulativePrice;
                Assert.LessOrEqual(together, MandatoryShare * floor + 1e-9,
                    $"{contract.Id}: the mandatory ways so far cost {together} Cr, more than 70 % of {floor} Cr.\n{log}");
            }
            Debug.Log("[QA] Sackgassen-Prüfung\n" + log);
        }

        [Test]
        public void MirroredHardnessPathsKeepTheHardFloors()
        {
            foreach (var path in ProgressionBalance.HardnessPaths)
                Assert.GreaterOrEqual(path.Contracts, ProgressionBalance.MinimumContracts(path.Most), path.ToString());

            Assert.IsFalse(ProgressionBalance.CheapestPath(3, false, 4, out _), "H3 not before contract 5 (plan decision 5)");
            Assert.IsTrue(ProgressionBalance.CheapestPath(3, false, 5, out var h3));
            Assert.AreEqual("Plasmabohrer", h3.Name);
            Assert.AreEqual(220, h3.CumulativePrice);
            Assert.IsFalse(ProgressionBalance.CheapestPath(4, false, 8, out _), "H4 not before contract 9");
            Assert.IsTrue(ProgressionBalance.CheapestPath(4, true, 9, out var brittle));
            Assert.AreEqual("Resonanzgabel", brittle.Name, "brittle rock: resonance fork stage 3");
            Assert.AreEqual(1150, brittle.CumulativePrice);
            Assert.IsTrue(ProgressionBalance.CheapestPath(4, false, 9, out var ore));
            Assert.AreEqual("Plasmabohrer", ore.Name, "gold and alien alloy are not brittle: the fork's H4 does not reach them");
            Assert.AreEqual(1370, ore.CumulativePrice);
            Assert.IsFalse(ProgressionBalance.CheapestPath(5, false, 12, out _), "H5 not before contract 13");
            Assert.IsTrue(ProgressionBalance.CheapestPath(5, false, 13, out var h5));
            Assert.AreEqual("Riesenbohrer", h5.Name);

            // The planned layers of the deep ores follow the generator's depth bands and the real profile at r 340.
            var profile = StrataProfile.For((float)CampaignModel.CoastWorldRadius);
            Assert.AreEqual(ProgressionBalance.PlannedShallowestStratum(MaterialId.Titanium),
                profile.Classify(EarthPlanetField.TitaniumDepth + .5f, 300));
            Assert.AreEqual(ProgressionBalance.PlannedShallowestStratum(MaterialId.Gold),
                profile.Classify(EarthPlanetField.GoldDepth + .5f, 280));
            Assert.AreEqual(ProgressionBalance.PlannedShallowestStratum(MaterialId.AlienAlloy),
                profile.Classify(EarthPlanetField.AlienDepth + .5f, 270));
            Assert.AreEqual(ProgressionBalance.PlannedShallowestStratum(MaterialId.CoreMaterial),
                profile.Classify(0, profile.CoreRadius - 1));
        }

        [Test]
        public void ContractFloorMatchesThePlan()
        {
            var program = ShippedProgram();
            Assert.AreEqual(0, ProgressionBalance.ContractFloor(program, 0));
            Assert.AreEqual(60, ProgressionBalance.ContractFloor(program, 1), "landing contract: 50 Cr volume + 10 bonus");
            Assert.AreEqual(150, ProgressionBalance.ContractFloor(program, 2));
            Assert.AreEqual(240, ProgressionBalance.ContractFloor(program, 3));
            Assert.AreEqual(654, ProgressionBalance.ContractFloor(program, 5));
            Assert.AreEqual(891, ProgressionBalance.ContractFloor(program, 6));
            // Water pays 1 instead of 3 Cr/m³ (#244): 80 Cr below the plan from contract 8 on; the game floors credits per material.
            Assert.AreEqual(1216, ProgressionBalance.ContractFloor(program, 8));
            Assert.AreEqual(1662, ProgressionBalance.ContractFloor(program, 9));
            for (int c = 1; c <= program.Contracts.Count; c++)
                Assert.Greater(ProgressionBalance.ContractFloor(program, c), ProgressionBalance.ContractFloor(program, c - 1));
        }

        // ------------------------------------------------------------------ first purchase

        [Test]
        public void FirstPurchaseIsAffordableAfterFirstDelivery()
        {
            var program = ShippedProgram();
            var landing = program.Contracts[0];
            const int price = ProgressionBalance.FirstPurchaseCredits;
            Assert.IsTrue(ProgressionBalance.FirstPurchase(program, price, out double volume, out long credits, out bool byShot));
            Assert.IsFalse(byShot, "shipped program: surplus stone sold on the spot is less work than the whole stage");
            Assert.AreEqual(18, volume, 1e-9, "12 m³ fill the stone container, 6 m³ are sold");
            Assert.AreEqual(15, credits);

            // The same load through the real freight rules: the container fills first, the surplus pays at once.
            var freight = new EarthFreight(program);
            long load = (long)Math.Round(volume * Unit), container = freight.StageCapacity(MaterialId.Stone);
            Assert.LessOrEqual(load, Packs().CapacityAt(0), "one starting backpack");
            Assert.AreEqual(load, freight.Load(StonePack(load), MaterialId.Stone));
            Assert.AreEqual(load - container, freight.SoldVolume);
            Assert.AreEqual(MaterialId.Stone, freight.Flying, "the full container goes to the loader arm");
            Assert.AreEqual(credits, freight.Credits, "paid without a shot");
            Assert.LessOrEqual(price, freight.Credits, "hand drill stage 1 is affordable");
            TestFreight.Settle(freight);
            Assert.AreEqual(credits, freight.Credits, "stone in the barrel pays nothing before the shot");
            Assert.AreEqual(0, freight.CompletedContracts);

            // One cubic metre less is not enough.
            var less = new EarthFreight(program);
            less.Load(StonePack(load - Unit), MaterialId.Stone);
            Assert.Less(less.Credits, price);

            // The other way, the whole stage by its shot: no credit before the arrival, then volume credits and bonus.
            var shot = new EarthFreight(program);
            long stage = 0;
            foreach (var need in landing.Requirements)
            {
                Assert.AreEqual(0, shot.Credits);
                stage += need.Volume;
                TestFreight.Deliver(shot, need.Material, (int)(need.Volume / Unit));
            }
            Assert.AreEqual(1, shot.CompletedContracts);
            Assert.AreEqual(ProgressionBalance.ContractFloor(program, 1), shot.Credits);
            Assert.Greater(stage, load, "the model takes the smaller volume");
            // Where the stage is the smaller volume, the model books exactly this shot.
            Assert.IsTrue(ProgressionBalance.FirstPurchase(program, shot.Credits, out volume, out credits, out byShot));
            Assert.IsTrue(byShot);
            Assert.AreEqual(stage / (double)Unit, volume, 1e-9);
            Assert.AreEqual(shot.Credits, credits);

            // The sale does not wait for the loader and the flight: digging, carrying and the way to the bank only.
            var model = CampaignModel.CoastWorld(program);
            var solo = model.Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres);
            double rate = CampaignModel.PlayerRate(model.Acts[0], CampaignModel.CoastWorldRadius / CampaignModel.ReferenceRadius, out _);
            Assert.AreEqual(load / (double)Unit / rate + model.BankTripMinutes, solo.FirstUpgradeMinutes, 1e-9);
            Assert.That(solo.FirstUpgradeMinutes, Is.InRange(1.5, 3.0), "plan section 4: 1.5-3 active minutes");
        }

        private static HarvestInventory StonePack(long volume)
        {
            var pack = new HarvestInventory(volume);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, volume));
            return pack;
        }

        // ------------------------------------------------------------------ backpack and uplink

        [Test]
        public void PackTiers_PriceAndCapacityRiseMonotonically()
        {
            var packs = Packs();
            int top = packs.MaxLevel(UpgradeAxis.Capacity);
            Assert.AreEqual(ProgressionBalance.PlanPackCubicMetres.Length - 1, top, "twelve backpack stages 0-11 (plan section 3.2)");
            for (int level = 1; level <= top; level++)
            {
                var step = packs.Step(UpgradeAxis.Capacity, level);
                var before = packs.Step(UpgradeAxis.Capacity, level - 1);
                Assert.Greater(step.Value, before.Value, $"capacity of stage {level}");
                if (level > 1) Assert.Greater(step.Price, before.Price, $"price of stage {level}");
                Assert.GreaterOrEqual(step.RequiredContracts, before.RequiredContracts, $"contract threshold of stage {level}");
                // Docs/Balancing/PROGRESSION.md shows the plan table; the asset must match it.
                Assert.AreEqual(ProgressionBalance.PlanPackCubicMetres[level], (int)step.Value, $"m³ of stage {level}");
                Assert.AreEqual(ProgressionBalance.PlanPackPrices[level], step.Price, $"price of stage {level}");
                Assert.AreEqual(ProgressionBalance.PlanPackContracts[level], step.RequiredContracts, $"threshold of stage {level}");
            }
            Assert.AreEqual(ProgressionBalance.PlanPackCubicMetres[0] * Unit, packs.CapacityAt(0));
        }

        [Test]
        public void PackEndCapacityIsTwoMagnitudesAboveStart()
        {
            var packs = Packs();
            double start = packs.CapacityAt(0) / (double)Unit;
            double end = packs.LargestCapacity / (double)Unit;
            double magnitudes = Math.Log10(end / start);
            Assert.That(magnitudes, Is.InRange(1.7, 2.3), $"{start} → {end} m³ is about two orders of magnitude");
            // Plan section 3.2: the largest pack holds a whole nanite swarm but stays below the large cargo holds.
            Assert.GreaterOrEqual(end, ProgressionBalance.LargestSwarmCubicMetres);
            Assert.Less(end, ProgressionBalance.HaulerStageOneCargoCubicMetres);
            Assert.Less(end, ProgressionBalance.BucketWheelCargoCubicMetres);
        }

        [Test]
        public void UplinkRateStaysBelowOneBeamChainOfItsTime()
        {
            var node = SkillCatalog.Nodes[SkillCatalog.CarryRemote];
            Assert.AreEqual(PackUplink.MaxLevel, node.MaxLevel, "one skill level per uplink stage");
            for (int level = 1; level <= PackUplink.MaxLevel; level++)
            {
                int contracts = node.ContractsFor(level);
                double chain = LogisticsBalance.ChainRate(LogisticsBalance.LicensedTier(contracts));
                double uplink = PackUplink.RateCubicMetresPerSecond(level) * 60.0;
                Assert.Less(uplink, chain, $"U{level} ({uplink} m³/min) from contract {contracts}: one chain carries {chain} m³/min");
                if (level > 1)
                {
                    Assert.Greater(PackUplink.RateCubicMetresPerSecond(level), PackUplink.RateCubicMetresPerSecond(level - 1));
                    Assert.GreaterOrEqual(contracts, node.ContractsFor(level - 1));
                }
            }
        }

        [Test]
        public void ActEquipmentIsOnSaleWhenTheActStarts()
        {
            var packs = Packs();
            var node = SkillCatalog.Nodes[SkillCatalog.CarryRemote];
            var model = CampaignModel.CoastWorld();
            int completed = 0;
            foreach (var act in model.Acts)
            {
                int level = -1;
                for (int l = 0; l <= packs.MaxLevel(UpgradeAxis.Capacity); l++)
                    if (packs.CapacityAt(l) == (long)act.BackpackCubicMetres * Unit) level = l;
                Assert.GreaterOrEqual(level, 0, $"{act.Name}: {act.BackpackCubicMetres} m³ is no backpack stage of the asset");
                Assert.LessOrEqual(packs.Step(UpgradeAxis.Capacity, level).RequiredContracts, completed, $"{act.Name}: backpack on sale");
                if (act.UplinkLevel > 0)
                    Assert.LessOrEqual(node.ContractsFor(act.UplinkLevel), completed, $"{act.Name}: uplink U{act.UplinkLevel} on sale");
                Assert.AreEqual(PackUplink.RateCubicMetresPerSecond(act.UplinkLevel), act.UplinkCubicMetresPerSecond, 1e-6);
                Assert.Greater(act.MiningCubicMetresPerMinute, 0, $"{act.Name}: tool rate");
                completed += act.Contracts;
            }
            Assert.AreEqual(ShippedProgram().Contracts.Count, completed, "the acts cover every contract");
        }

        // ------------------------------------------------------------------ throughput and campaign

        private static void AssertNear(double expected, double actual, string label) =>
            Assert.That(actual, Is.InRange(expected * (1 - ExampleTolerance), expected * (1 + ExampleTolerance)),
                $"{label}: {actual:0.#} against {expected} (±15 %)");

        [Test]
        public void EarlyMidLateThroughput_SoloAndFour()
        {
            var examples = CampaignModel.PlanExamples();
            Assert.AreEqual(3, examples.Length);
            var early = CampaignModel.Evaluate(examples[0]);
            var middle = CampaignModel.Evaluate(examples[1]);
            var end = CampaignModel.Evaluate(examples[2]);

            // Early (act 1): hand drill stage 0, backpack 24, on foot 25 m. Mining limits near the base.
            AssertNear(29, early.FillSeconds, "early fill time");
            AssertNear(34, early.Solo, "early solo");
            Assert.AreEqual(Bottleneck.Mining, early.SoloLimit);
            AssertNear(134, early.CrewHands, "early, four players");
            Assert.AreEqual(Bottleneck.Mining, early.CrewLimit, "nothing caps the crew: the hand drills limit");

            // Middle (act 3): suction trunk stage 3, backpack 250, U3, HoverBike 170 m.
            AssertNear(28, middle.FillSeconds, "middle fill time");
            AssertNear(63, middle.FillSecondsWithUplink, "middle fill time with uplink");
            AssertNear(242, middle.SoloWithoutUplink, "middle solo without uplink");
            AssertNear(300, middle.SoloStanding, "middle solo standing");
            AssertNear(349, middle.Solo, "middle solo commuting");
            Assert.AreEqual(Bottleneck.Uplink, middle.SoloLimit, "between uplink and tool");
            AssertNear(1396, middle.CrewHands, "middle, four players");
            Assert.AreEqual(Bottleneck.Uplink, middle.CrewLimit);

            // End (act 5): twin rotor stage 4, backpack 1 100, U5: the uplink keeps up, the backpack is a buffer.
            AssertNear(1320, end.Solo, "end solo");
            Assert.AreEqual(Bottleneck.Mining, end.SoloLimit);
            Assert.IsTrue(double.IsPositiveInfinity(end.FillSecondsWithUplink), "U5 outpaces the twin rotor");
            AssertNear(5280, end.CrewHands, "end, four players");
            Assert.AreEqual(end.CrewHands + ProgressionBalance.BucketWheelCubicMetresPerMinute, end.CrewTotal, 1e-6);
            Assert.AreEqual(Bottleneck.Machines, end.CrewLimit, "the excavator digs more than four twin rotors");

            // The model's acts 3 and 5 carry exactly this equipment; act 1 is the far case (the way limits).
            var coast = CampaignModel.CoastWorld();
            double scale = CampaignModel.CoastWorldRadius / CampaignModel.ReferenceRadius;
            AssertSameEquipment(coast.Acts[2], examples[1], scale);
            AssertSameEquipment(coast.Acts[4], examples[2], scale);
            Assert.AreEqual(middle.Solo, CampaignModel.PlayerRate(coast.Acts[2], scale, out _), 1e-6);
            Assert.AreEqual(end.Solo, CampaignModel.PlayerRate(coast.Acts[4], scale, out _), 1e-6);
            CampaignModel.PlayerRate(coast.Acts[0], scale, out var far);
            Assert.AreEqual(Bottleneck.Travel, far, "act 1 at 71 m: the way limits");
            Assert.AreEqual(examples[0].BackpackCubicMetres, coast.Acts[0].BackpackCubicMetres);
            Assert.AreEqual(examples[0].MiningCubicMetresPerMinute, coast.Acts[0].MiningCubicMetresPerMinute);

            WriteReport("PROGRESSION_RECHENBEISPIELE.md", CampaignModel.ExampleTable(examples));
        }

        private static void AssertSameEquipment(ActPlan act, ThroughputExample example, double scale)
        {
            Assert.AreEqual(example.BackpackCubicMetres, act.BackpackCubicMetres, act.Name);
            Assert.AreEqual(example.MiningCubicMetresPerMinute, act.MiningCubicMetresPerMinute, 1e-9, act.Name);
            Assert.AreEqual(example.UplinkLevel, act.UplinkLevel, act.Name);
            Assert.AreEqual(example.MoveSpeed, act.MoveSpeed, 1e-9, act.Name);
            Assert.AreEqual(example.TripMetres, act.TripMetres * scale, 1e-6, act.Name);
        }

        [Test]
        public void CampaignStaysInCorridor()
        {
            var program = ShippedProgram();
            var planned = CampaignModel.CoastWorld(program);
            var measured = CampaignModel.CoastWorld(program, true);
            double radius = CampaignModel.CoastWorldRadius, volume = CampaignModel.CoastWorldCubicMetres;
            var solo = planned.Estimate(radius, 1, volume);
            var crew = planned.Estimate(radius, 4, volume);
            var soloMeasured = measured.Estimate(radius, 1, volume);
            var crewMeasured = measured.Estimate(radius, 4, volume);
            string tables = "## Ausrüstung je Akt\n\n" + planned.EquipmentTable(radius)
                + "\n## Leviathan wie geplant (450 000 m³/min)\n\n" + CampaignModel.Table(solo) + "\n" + CampaignModel.Table(crew)
                + "\n## Leviathan wie gemessen (QA-008, 245 000 m³/min)\n\n" + CampaignModel.Table(soloMeasured) + "\n"
                + CampaignModel.Table(crewMeasured);

            foreach (var (one, four, label) in new[] { (solo, crew, "planned"), (soloMeasured, crewMeasured, "measured") })
            {
                Assert.That(one.TotalHours, Is.InRange(15.0, 30.0), $"{label} solo\n{tables}");
                Assert.Less(four.TotalHours, one.TotalHours, $"{label}: four players are faster");
                Assert.Greater(four.TotalHours, one.TotalHours * .4, $"{label}: four players share chains and machines");
                foreach (var estimate in new[] { one, four })
                {
                    double last = 0;
                    foreach (var milestone in estimate.Milestones)
                    {
                        Assert.GreaterOrEqual(milestone.Minutes, last - 1e-9, $"{label}, {estimate.Players} players: {milestone.Name} in order\n{tables}");
                        Assert.IsTrue(milestone.Affordable, $"{label}, {estimate.Players} players: {milestone.Name} affordable\n{tables}");
                        last = milestone.Minutes;
                    }
                }
            }
            Assert.Greater(soloMeasured.TotalHours, solo.TotalHours, "the measured leviathan is slower than planned");

            // Milestone corridors of plan section 4 that the model reproduces (solo, active or wall-clock minutes).
            Assert.That(solo.MilestoneOf(MilestoneKind.FirstPurchase).Minutes, Is.InRange(1.5, 3.0), tables);
            Assert.That(solo.MilestoneOf(MilestoneKind.FirstLockedLayer).Minutes, Is.InRange(4.0, 10.0), tables);
            Assert.That(solo.MilestoneOf(MilestoneKind.FirstSuction).Minutes, Is.InRange(20.0, 45.0), tables);
            Assert.That(solo.MilestoneOf(MilestoneKind.Uplink).Minutes, Is.InRange(50.0, 80.0), tables);
            Assert.That(solo.MilestoneOf(MilestoneKind.Hardness3).Minutes, Is.InRange(90.0, 150.0), tables);
            Assert.That(crew.MilestoneOf(MilestoneKind.FirstSuction).Minutes, Is.InRange(15.0, 25.0), tables);
            Assert.That(crew.MilestoneOf(MilestoneKind.Hardness3).Minutes, Is.InRange(60.0, 90.0), tables);
            Assert.AreEqual(ProgressionBalance.DrillRobotContracts, solo.MilestoneOf(MilestoneKind.FirstMachine).Contracts,
                "drill robot from contract 3 (plan decision 3)");

            // r 120 only as a comparison: the same acts on the small sphere.
            var small = planned.Estimate(CampaignModel.ReferenceRadius, 1);
            var smallCrew = planned.Estimate(CampaignModel.ReferenceRadius, 4);
            Assert.Less(small.TotalHours, solo.TotalHours);
            Debug.Log("[QA] " + tables);
            WriteReport("PROGRESSION_KAMPAGNE.md", tables + "\n## Vergleich r 120 m\n\n" + CampaignModel.Table(small) + "\n"
                + CampaignModel.Table(smallCrew));
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Hardness a material needs: the deeper of the plan's layer and the shallowest layer the field sample found.</summary>
        private static int RequiredHardness(MaterialId material, Dictionary<MaterialId, Stratum> sampled)
        {
            var planned = ProgressionBalance.PlannedShallowestStratum(material);
            if (planned == Stratum.None) return 0;
            var layer = sampled.TryGetValue(material, out var found) && found > planned ? found : planned;
            return StrataMap.Hardness(layer);
        }

        /// <summary>Cheapest single way on sale after <paramref name="completed"/> contracts that cuts every material of a contract.</summary>
        private static bool CheapestCover(ContractSpec contract, int completed, Dictionary<MaterialId, Stratum> sampled, out HardnessPath best)
        {
            best = default;
            bool found = false;
            foreach (var candidate in ProgressionBalance.HardnessPaths)
            {
                if (candidate.Contracts > completed) continue;
                bool covers = true;
                foreach (var need in contract.Requirements)
                {
                    int hardness = RequiredHardness(need.Material, sampled);
                    if (completed < ProgressionBalance.MinimumContracts(hardness)
                        || candidate.For(ProgressionBalance.IsBrittle(need.Material)) < hardness)
                    {
                        covers = false;
                        break;
                    }
                }
                if (covers && (!found || candidate.CumulativePrice < best.CumulativePrice))
                {
                    best = candidate;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// Shallowest layer per terrain material in the shipped field, without a voxel grid: the placed veins (act-1
        /// outcrops, landing gallery, deep ore nests), 600 columns from the surface to 95 m, shells round the crystal caverns
        /// and points inside the core shell. Cells are read at their centre like the voxel grid does. A sample can only
        /// overestimate the depth (it may miss a shallower occurrence), so it is used as an upper bound.
        /// </summary>
        private static Dictionary<MaterialId, Stratum> SampleShallowestStrata()
        {
            var field = ShippedWorld.Field;
            var map = new StrataMap(field);
            var found = new Dictionary<MaterialId, Stratum>();
            foreach (var vein in ShippedWorld.World.Veins)
                for (int k = 0; k <= 8; k++)
                    Note(field, map, found, Vector3.Lerp(vein.A, vein.B, k / 8f));
            const int columns = 600;
            for (int i = 0; i < columns; i++)
            {
                Vector3 n = ShippedWorld.Fibonacci(i, columns).normalized;
                float surface = field.SurfaceRadius(n);
                for (float depth = .5f; depth < 96; depth += 1) Note(field, map, found, n * (surface - depth));
            }
            const int shellDirections = 200;
            foreach (var (centre, radius) in field.CrystalCaverns)
                for (int i = 0; i < shellDirections; i++)
                {
                    Vector3 n = ShippedWorld.Fibonacci(i, shellDirections).normalized;
                    for (float shell = .3f; shell < 1.6f; shell += .5f) Note(field, map, found, centre + n * (radius + shell));
                }
            float core = map.Profile.CoreRadius;
            for (int i = 0; i < 64; i++) Note(field, map, found, ShippedWorld.Fibonacci(i, 64).normalized * (core - 2));
            return found;
        }

        private static void Note(EarthPlanetField field, StrataMap map, Dictionary<MaterialId, Stratum> found, Vector3 point)
        {
            var cell = Vector3Int.FloorToInt(point);
            var material = field.MaterialAt(new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f));
            if (!material.IsTerrain()) return;
            var stratum = map.At(cell);
            if (stratum == Stratum.None || stratum == Stratum.Heart) return;
            if (!found.TryGetValue(material, out var shallowest) || stratum < shallowest) found[material] = stratum;
        }
    }
}
