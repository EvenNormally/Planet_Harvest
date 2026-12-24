using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression.Balancing;
using PlanetHarvest.Vehicles;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Consistency of the tables: <see cref="ProgressionBalance"/> reads prices, stages and hardness classes for the
    /// campaign model and the dead-end check from the catalogs and mirrors rates and holds. These tests compare both with the
    /// catalogs the game really uses (<see cref="HandToolCatalog"/>, <see cref="VehicleUpgrades"/>, <see cref="VehicleBay"/>,
    /// machine specs, DrillRobot.asset), so the economy checks cannot pass on numbers the game does not have.
    /// </summary>
    public class ProgressionMirrorTests
    {
        private const string DrillRobotPath = "Assets/_Game/ScriptableObjects/DrillRobot.asset";

        private static readonly Dictionary<string, MiningTool> Tools = new Dictionary<string, MiningTool>
        {
            ["Handbohrer"] = MiningTool.Pick,
            ["Laserpickel"] = MiningTool.ProspectingPick,
            ["Bohrhandschuh"] = MiningTool.Drill,
            ["Saugrüssel"] = MiningTool.SuctionTrunk,
            ["Resonanzgabel"] = MiningTool.ResonanceFork,
            ["Plasma-Peitsche"] = MiningTool.PlasmaLash,
            ["Plasmabohrer"] = MiningTool.PlasmaDrill,
            ["Gravitationsgreifer"] = MiningTool.GravityGrapple,
            ["Doppelrotor"] = MiningTool.TwinRotorDrill,
            ["Phasen-Zerleger"] = MiningTool.PhaseSplitter,
            ["Nanit-Schwarm"] = MiningTool.NaniteSwarm,
            ["Singularität"] = MiningTool.SingularityLauncher
        };

        private static readonly Dictionary<string, VehicleKind> Vehicles = new Dictionary<string, VehicleKind>
        {
            ["Riesenbohrer"] = VehicleKind.GiantDrill,
            ["Schaufelradbagger"] = VehicleKind.BucketWheel,
            ["Kristall-Krabbler"] = VehicleKind.CrystalCrawler,
            ["Leviathan"] = VehicleKind.Leviathan
        };

        private static RobotSettings DrillRobotAsset()
        {
            var settings = AssetDatabase.LoadAssetAtPath<RobotSettings>(DrillRobotPath);
            Assert.NotNull(settings, DrillRobotPath);
            return settings;
        }

        private static int ToolPrice(MiningTool tool, int stage)
        {
            int sum = 0;
            for (int i = 0; i <= stage; i++) sum += HandToolCatalog.Stage(tool, i).Price;
            return sum;
        }

        private static int VehiclePrice(VehicleKind kind, int stage)
        {
            int sum = VehicleBay.Spec(kind).Price;
            for (int i = 1; i <= stage; i++) sum += VehicleUpgrades.Stage(kind, i).Price;
            return sum;
        }

        private static int VehicleContracts(VehicleKind kind, int stage)
        {
            int floor = VehicleBay.Spec(kind).RequiredContracts;
            for (int i = 1; i <= stage; i++) floor = Math.Max(floor, VehicleUpgrades.Stage(kind, i).RequiredContracts);
            return floor;
        }

        [Test]
        public void EveryMirroredHardnessPathMatchesTheRealCatalogs()
        {
            var robot = DrillRobotAsset();
            var wrong = new List<string>();
            foreach (var path in ProgressionBalance.HardnessPaths)
            {
                int price, contracts, hardness, brittle;
                if (Tools.TryGetValue(path.Name, out var tool))
                {
                    var clearance = HandToolCatalog.ClearanceAt(tool, path.Stage);
                    price = ToolPrice(tool, path.Stage);
                    contracts = HandToolCatalog.EffectiveContracts(tool, path.Stage);
                    hardness = clearance.Max;
                    brittle = clearance.BrittleMax;
                }
                else if (Vehicles.TryGetValue(path.Name, out var kind))
                {
                    price = VehiclePrice(kind, path.Stage);
                    contracts = VehicleContracts(kind, path.Stage);
                    hardness = brittle = VehicleUpgrades.Stage(kind, path.Stage).Hardness;
                }
                else if (path.Name == "Bohrroboter")
                {
                    price = robot.Price;
                    contracts = robot.UnlockAfterContracts;
                    hardness = brittle = RobotCatalog.Precision.Hardness;
                }
                else if (path.Name == "Großroboter")
                {
                    price = RobotCatalog.Giant.Price;
                    contracts = Math.Max(RobotCatalog.Giant.UnlockAfterContracts,
                        ProgressionBalance.MinimumContracts(RobotCatalog.Giant.Hardness));
                    hardness = brittle = RobotCatalog.Giant.Hardness;
                }
                else if (path.Name == "Dynamit")
                {
                    price = Consumables.DynamitePrice;
                    contracts = Consumables.DynamiteContracts;
                    hardness = HandToolCatalog.Dynamite.Max;
                    brittle = HandToolCatalog.Dynamite.BrittleMax;
                }
                else
                {
                    wrong.Add($"{path}: no catalog for this name");
                    continue;
                }
                if (price != path.CumulativePrice || contracts != path.Contracts || hardness != path.Hardness ||
                    Math.Max(hardness, brittle) != path.BrittleHardness)
                    wrong.Add($"{path} · game: {price} Cr, from {contracts}, H{hardness}/{Math.Max(hardness, brittle)}");
            }
            Assert.IsEmpty(wrong, "mirrored paths differ from the game:\n" + string.Join("\n", wrong));
        }

        /// <summary>Every stage of every hand tool and vehicle that raises the hardness is listed in the mirror.</summary>
        [Test]
        public void EveryHardnessStepOfTheGameIsMirrored()
        {
            var missing = new List<string>();
            foreach (var entry in Tools)
            {
                int before = 0;
                for (int stage = 0; stage <= HandToolCatalog.MaxStage; stage++)
                {
                    int most = HandToolCatalog.ClearanceAt(entry.Value, stage).Most;
                    if (most > before && !Mirrored(entry.Key, stage)) missing.Add($"{entry.Key} St. {stage} (H{most})");
                    before = Math.Max(before, most);
                }
            }
            foreach (var entry in Vehicles)
            {
                int before = 0;
                for (int stage = 0; stage <= VehicleUpgrades.MaxLevel(entry.Value); stage++)
                {
                    int hardness = VehicleUpgrades.Stage(entry.Value, stage).Hardness;
                    if (hardness > before && !Mirrored(entry.Key, stage)) missing.Add($"{entry.Key} St. {stage} (H{hardness})");
                    before = Math.Max(before, hardness);
                }
            }
            Assert.IsEmpty(missing, "hardness steps of the game without a mirrored path:\n" + string.Join("\n", missing));
        }

        private static bool Mirrored(string name, int stage)
        {
            foreach (var path in ProgressionBalance.HardnessPaths)
                if (path.Name == name && path.Stage == stage) return true;
            return false;
        }

        /// <summary>Hard floors in the real catalogs: H3 from the resonator, H4 from the open pit, H5 from the alloy smelter, whatever the price.</summary>
        [Test]
        public void HardFloorsHoldInTheRealCatalogs()
        {
            var early = new List<string>();
            foreach (MiningTool tool in Tools.Values)
                for (int stage = 0; stage <= HandToolCatalog.MaxStage; stage++)
                {
                    int most = HandToolCatalog.ClearanceAt(tool, stage).Most;
                    int contracts = HandToolCatalog.EffectiveContracts(tool, stage);
                    if (contracts < ProgressionBalance.MinimumContracts(most)) early.Add($"{tool} St. {stage}: H{most} from {contracts}");
                }
            for (int k = 0; k < VehicleUpgrades.Count; k++)
            {
                var kind = (VehicleKind)k;
                for (int stage = 0; stage <= VehicleUpgrades.MaxLevel(kind); stage++)
                {
                    int hardness = VehicleUpgrades.Stage(kind, stage).Hardness;
                    int contracts = VehicleContracts(kind, stage);
                    if (contracts < ProgressionBalance.MinimumContracts(hardness)) early.Add($"{kind} St. {stage}: H{hardness} from {contracts}");
                }
            }
            foreach (var robot in new[] { RobotCatalog.Precision, RobotCatalog.Sweeper, RobotCatalog.Giant })
                for (int depot = 0; depot <= 2; depot++)
                    for (int contracts = robot.UnlockAfterContracts; contracts <= Progression.StageGate.Count; contracts++)
                        Assert.LessOrEqual(ProgressionBalance.MinimumContracts(robot.HardnessAt(depot, contracts)), contracts,
                            $"{robot.Class}, depot {depot}");
            Assert.LessOrEqual(ProgressionBalance.MinimumContracts(RobotCatalog.Precision.Hardness), DrillRobotAsset().UnlockAfterContracts);
            Assert.IsEmpty(early, "hardness on sale before its floor:\n" + string.Join("\n", early));
        }

        [Test]
        public void MirroredMilestonesAndRatesMatchTheRealCatalogs()
        {
            var robot = DrillRobotAsset();
            Assert.AreEqual(HandToolCatalog.Stage(MiningTool.Pick, 1).Price, ProgressionBalance.FirstPurchaseCredits, "hand drill stage 1");
            Assert.AreEqual(HandToolCatalog.Stage(MiningTool.ProspectingPick, 0).Price, ProgressionBalance.LaserPickPrice, "laser pick");
            Assert.AreEqual(HandToolCatalog.Stage(MiningTool.SuctionTrunk, 0).Price, ProgressionBalance.SuctionTrunkPrice, "suction trunk price");
            Assert.AreEqual(HandToolCatalog.Stage(MiningTool.SuctionTrunk, 0).RequiredContracts, ProgressionBalance.SuctionTrunkContracts,
                "suction trunk contracts");
            Assert.AreEqual(robot.Price, ProgressionBalance.DrillRobotPrice, "drill robot price");
            Assert.AreEqual(robot.UnlockAfterContracts, ProgressionBalance.DrillRobotContracts, "drill robot contracts");
            Assert.AreEqual(VehiclePrice(VehicleKind.GiantDrill, 1), ProgressionBalance.RampPrice, "giant drill with ramp profile");
            Assert.AreEqual(VehicleContracts(VehicleKind.GiantDrill, 1), ProgressionBalance.RampContracts, "ramp contracts");
            Assert.IsTrue(VehicleUpgrades.Stage(VehicleKind.GiantDrill, 1).RampProfile, "stage 1 of the giant drill is the ramp profile");
            Assert.AreEqual(VehicleBay.Spec(VehicleKind.BucketWheel).Price, ProgressionBalance.BucketWheelPrice, "excavator price");
            Assert.AreEqual(VehicleBay.Spec(VehicleKind.BucketWheel).RequiredContracts, ProgressionBalance.BucketWheelContracts,
                "excavator contracts");
            Assert.AreEqual(ProgressionBalance.BucketWheelCargoCubicMetres, VehicleUpgrades.Stage(VehicleKind.BucketWheel, 0).CargoCubicMetres,
                "excavator hold");
            Assert.AreEqual(ProgressionBalance.HaulerStageOneCargoCubicMetres, VehicleUpgrades.Stage(VehicleKind.HoverHauler, 1).CargoCubicMetres,
                "transporter stage 1 hold");
            Assert.AreEqual(ProgressionBalance.LargestSwarmCubicMetres, HandToolCatalog.Stage(MiningTool.NaniteSwarm, 3).Cells, "largest swarm");
            Assert.AreEqual(ProgressionBalance.SuctionTrunkRate, HandToolCatalog.Stage(MiningTool.SuctionTrunk, 0).Rate * 60, 1e-3, "trunk 0");
            Assert.AreEqual(ProgressionBalance.SuctionTrunkStage3Rate, HandToolCatalog.Stage(MiningTool.SuctionTrunk, 3).Rate * 60, 1e-3, "trunk 3");
            Assert.AreEqual(ProgressionBalance.TwinRotorStage1Rate, HandToolCatalog.Stage(MiningTool.TwinRotorDrill, 1).Rate * 60, 1e-3, "rotor 1");
            Assert.AreEqual(ProgressionBalance.TwinRotorStage4Rate, HandToolCatalog.Stage(MiningTool.TwinRotorDrill, 4).Rate * 60, 1e-3, "rotor 4");
            Assert.AreEqual(1, HandToolCatalog.Stage(MiningTool.Pick, 0).Cells, "start cut: one cell per tap");
        }

        [Test]
        public void MirroredBrittleRuleMatchesTheGame()
        {
            foreach (MaterialId material in Enum.GetValues(typeof(MaterialId)))
            {
                if (material == MaterialId.None) continue;
                Assert.AreEqual(Clearance.IsBrittle(material), ProgressionBalance.IsBrittle(material), material.ToString());
            }
        }
    }
}
