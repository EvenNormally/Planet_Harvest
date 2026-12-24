using System;
using System.Collections.Generic;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Progression.Balancing
{
    /// <summary>
    /// One way to reach a hardness class: a hand tool, vehicle or machine bought up to a stage. The price is cumulative
    /// (purchase plus every stage up to this one); <see cref="Contracts"/> is the latest contract threshold on the way.
    /// </summary>
    public readonly struct HardnessPath
    {
        public readonly string Name;
        public readonly int Stage;
        /// <summary>Completed contracts before the whole path is on sale (tool and every stage).</summary>
        public readonly int Contracts;
        public readonly int CumulativePrice;
        /// <summary>Highest hardness class for every material.</summary>
        public readonly int Hardness;
        /// <summary>Highest hardness class for brittle rock (<see cref="ProgressionBalance.IsBrittle"/>), at least <see cref="Hardness"/>.</summary>
        public readonly int BrittleHardness;

        public HardnessPath(string name, int stage, int contracts, int cumulativePrice, int hardness, int brittleHardness = 0)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Pfad ohne Namen.", nameof(name));
            if (stage < 0) throw new ArgumentOutOfRangeException(nameof(stage));
            if (contracts < 0) throw new ArgumentOutOfRangeException(nameof(contracts));
            if (cumulativePrice < 0) throw new ArgumentOutOfRangeException(nameof(cumulativePrice));
            if (hardness < 1) throw new ArgumentOutOfRangeException(nameof(hardness));
            Name = name;
            Stage = stage;
            Contracts = contracts;
            CumulativePrice = cumulativePrice;
            Hardness = hardness;
            BrittleHardness = Math.Max(hardness, brittleHardness);
        }

        /// <summary>Highest hardness class for a material of the given kind.</summary>
        public int For(bool brittle) => brittle ? BrittleHardness : Hardness;

        /// <summary>Higher of both limits.</summary>
        public int Most => Math.Max(Hardness, BrittleHardness);

        public override string ToString() => $"{Name} St. {Stage} ({CumulativePrice} Cr, ab {Contracts}, H{Hardness}/{BrittleHardness})";
    }

    /// <summary>
    /// Progression targets as plain data for the campaign model and its tests, plus pure helpers on the freight program
    /// (contract floor). Stage thresholds come from <see cref="StageGate"/>, prices and hardness classes from the catalogs
    /// the game sells from (<see cref="HandToolCatalog"/>, <see cref="VehicleBay"/>, <see cref="VehicleUpgrades"/>,
    /// <see cref="RobotCatalog"/>, <see cref="Consumables"/>), so there is no second table. Raw rates, holds and the brittle
    /// rule are mirrored; ProgressionMirrorTests compares them with the game.
    /// </summary>
    public static class ProgressionBalance
    {
        // ---------- first purchases and milestones ----------

        /// <summary>Hand drill stage 1 "Bohrkern": the first purchase, open once the landing contract has been fired.</summary>
        public static int FirstPurchaseCredits => HandToolCatalog.Stage(MiningTool.Pick, 1).Price;
        public static int FirstPurchaseContracts => HandToolCatalog.EffectiveContracts(MiningTool.Pick, 1);
        /// <summary>Laser pick, the first new tool of the tool forge stage.</summary>
        public static int LaserPickPrice => HandToolCatalog.Stage(MiningTool.ProspectingPick, 0).Price;
        public static int LaserPickContracts => HandToolCatalog.Stage(MiningTool.ProspectingPick, 0).RequiredContracts;
        /// <summary>Suction trunk, the first continuous tool.</summary>
        public static int SuctionTrunkPrice => HandToolCatalog.Stage(MiningTool.SuctionTrunk, 0).Price;
        public static int SuctionTrunkContracts => HandToolCatalog.Stage(MiningTool.SuctionTrunk, 0).RequiredContracts;
        /// <summary>Drill robot, the first larger machine (the catalog mirrors DrillRobot.asset, checked by a test).</summary>
        public static int DrillRobotPrice => RobotCatalog.Precision.Price;
        public static int DrillRobotContracts => RobotCatalog.Precision.UnlockAfterContracts;
        /// <summary>Giant drill plus its ramp profile (stage 1): access for the open pit.</summary>
        public static int RampPrice => VehiclePrice(VehicleKind.GiantDrill, 1);
        public static int RampContracts => VehicleContracts(VehicleKind.GiantDrill, 1);
        /// <summary>Bucket-wheel excavator, the open-pit machine.</summary>
        public static int BucketWheelPrice => VehicleBay.Spec(VehicleKind.BucketWheel).Price;
        public static int BucketWheelContracts => VehicleBay.Spec(VehicleKind.BucketWheel).RequiredContracts;
        /// <summary>Raw intake of the bucket-wheel excavator stage 0 (m³/min, [Sim] in plan section 3.4).</summary>
        public const double BucketWheelCubicMetresPerMinute = 5600;
        /// <summary>Cargo of the bucket-wheel excavator stage 0 and of the transporter stage 1 (m³, plan section 3.4).</summary>
        public const double BucketWheelCargoCubicMetres = 6000, HaulerStageOneCargoCubicMetres = 4000;
        /// <summary>Cells of the largest nanite swarm (stage 3, plan section 3.3): the backpack should hold one swarm.</summary>
        public const double LargestSwarmCubicMetres = 1600;

        // ---------- raw cutting rates of the hand tools (m³/min, mirrors plan section 3.3 [Sim]) ----------

        /// <summary>Taps per minute the rates of the tap tools assume.</summary>
        public const double TapsPerMinute = 50;
        /// <summary>Hand drill stage 0: one cell per tap.</summary>
        public const double HandDrillRate = TapsPerMinute;
        /// <summary>Hand drill stage 1: two cells per tap.</summary>
        public const double HandDrillStage1Rate = 2 * TapsPerMinute;
        /// <summary>Hand drill stages 2 and 3: seven cells per tap.</summary>
        public const double HandDrillStage3Rate = 7 * TapsPerMinute;
        /// <summary>Suction trunk stage 0: 4 m³/s.</summary>
        public const double SuctionTrunkRate = 4 * 60;
        /// <summary>Suction trunk stage 3 "Weitkegel": 9 m³/s.</summary>
        public const double SuctionTrunkStage3Rate = 9 * 60;
        /// <summary>Twin rotor stage 1: 15 m³/s.</summary>
        public const double TwinRotorStage1Rate = 15 * 60;
        /// <summary>Twin rotor stage 4: 22 m³/s.</summary>
        public const double TwinRotorStage4Rate = 22 * 60;

        // ---------- movement (m/s) ----------

        /// <summary>Walking (MvpSettings.moveSpeed 4 m/s, DURCHSATZ.md).</summary>
        public const double WalkSpeed = 4;
        /// <summary>HoverBike stage 0: walking × 2.6 (plan section 3.4 [Code]).</summary>
        public const double HoverBikeSpeed = 4 * 2.6;

        // ---------- backpack tiers of plan section 3.2 (the asset is checked against this table) ----------

        public static readonly int[] PlanPackCubicMetres = { 24, 32, 44, 60, 85, 120, 170, 250, 400, 650, 1100, 2000 };
        public static readonly int[] PlanPackPrices = { 0, 20, 45, 90, 180, 350, 700, 1500, 4000, 10000, 25000, 60000 };
        public static readonly int[] PlanPackContracts =
        {
            StageGate.Start, StageGate.Landing, StageGate.Landing, StageGate.ToolForge, StageGate.ToolForge, StageGate.Suction,
            StageGate.Workshop, StageGate.RobotWorks, StageGate.OpenPit, StageGate.GreatEbb, StageGate.DrySea, StageGate.CoreBore
        };

        // ---------- geology ----------

        /// <summary>
        /// Brittle rock: the materials the resonance fork cuts with its full reach (mirrors Mining.Clearance.IsBrittle, which
        /// reads AlienToolRules.ResonanceShare: stone, quartz, crystal, regolith). Gold and alien alloy are not brittle.
        /// </summary>
        public static bool IsBrittle(MaterialId material) =>
            material == MaterialId.Stone || material == MaterialId.Quartz || material == MaterialId.Crystal || material == MaterialId.Regolith;

        /// <summary>
        /// Hard lower bound per hardness class, whatever the price: H3 from the crystal resonator, H4 from the open-pit works,
        /// H5 from the alloy smelter (ENTSCHEIDUNGEN.md #143, new thresholds with <see cref="StageGate"/>). Returns the
        /// completed stages needed.
        /// </summary>
        public static int MinimumContracts(int hardness) => hardness >= 5 ? StageGate.AlloySmelter
            : hardness == 4 ? StageGate.OpenPit : hardness == 3 ? StageGate.Resonator : StageGate.Start;

        /// <summary>
        /// Shallowest layer in which a material occurs on the coast world (mirrors plan section 3.1). Soil, stone, copper,
        /// iron and quartz have outcrops in the topsoil (placed veins round the base), crystal starts at the roof of the
        /// crystal cavern (sediment), titanium from 28 m (basalt), gold from 42 m and alien alloy from 55 m (deep rock),
        /// core material in the core shell. Water and biomass are pumped or harvested: None (no layer gate).
        /// </summary>
        public static Stratum PlannedShallowestStratum(MaterialId material) => material switch
        {
            MaterialId.Regolith or MaterialId.Stone or MaterialId.Soil or MaterialId.IronOre or MaterialId.CopperOre
                or MaterialId.Quartz => Stratum.Topsoil,
            MaterialId.Crystal => Stratum.Sediment,
            MaterialId.Titanium => Stratum.Basalt,
            MaterialId.Gold or MaterialId.AlienAlloy => Stratum.Deep,
            MaterialId.CoreMaterial => Stratum.CoreShell,
            _ => Stratum.None
        };

        private static HardnessPath[] paths;

        /// <summary>
        /// Every way to a hardness class with cumulative prices, read from the catalogs: the bare purchase of every hand tool,
        /// digging vehicle, robot and of dynamite, plus every stage that raises the hardness.
        /// </summary>
        public static HardnessPath[] HardnessPaths => paths ??= BuildPaths();

        private static HardnessPath[] BuildPaths()
        {
            var found = new List<HardnessPath>();
            for (int t = 0; t < HandToolCatalog.ToolCount; t++)
            {
                var tool = (MiningTool)t;
                int price = 0, before = 0;
                for (int stage = 0; stage <= HandToolCatalog.MaxStage; stage++)
                {
                    price += HandToolCatalog.Stage(tool, stage).Price;
                    var clearance = HandToolCatalog.ClearanceAt(tool, stage);
                    // Hardness for ore and for brittle rock count apart: the fork's H4 is for brittle rock only.
                    int reach = clearance.Max + clearance.BrittleMax;
                    if (stage > 0 && reach <= before) continue;
                    before = reach;
                    found.Add(new HardnessPath(NameOf(tool), stage, HandToolCatalog.EffectiveContracts(tool, stage), price,
                        clearance.Max, clearance.BrittleMax));
                }
            }
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                var kind = (VehicleKind)v;
                int before = 0;
                for (int stage = 0; stage <= VehicleUpgrades.MaxLevel(kind); stage++)
                {
                    int hardness = VehicleUpgrades.Stage(kind, stage).Hardness;
                    if (hardness <= before) continue;
                    before = hardness;
                    found.Add(new HardnessPath(NameOf(kind), stage, VehicleContracts(kind, stage), VehiclePrice(kind, stage), hardness));
                }
            }
            foreach (var robot in new[] { RobotCatalog.Precision, RobotCatalog.Giant })
                found.Add(new HardnessPath(robot.Class == RobotClass.Giant ? "Großroboter" : "Bohrroboter", 0,
                    Math.Max(robot.UnlockAfterContracts, MinimumContracts(robot.Hardness)), robot.Price, robot.Hardness));
            found.Add(new HardnessPath("Dynamit", 0, Consumables.DynamiteContracts, Consumables.DynamitePrice,
                HandToolCatalog.Dynamite.Max, HandToolCatalog.Dynamite.BrittleMax));
            return found.ToArray();
        }

        /// <summary>German report name of a hand tool (the reports do not follow the game language).</summary>
        public static string NameOf(MiningTool tool) => tool switch
        {
            MiningTool.Pick => "Handbohrer",
            MiningTool.ProspectingPick => "Laserpickel",
            MiningTool.Drill => "Bohrhandschuh",
            MiningTool.SuctionTrunk => "Saugrüssel",
            MiningTool.ResonanceFork => "Resonanzgabel",
            MiningTool.PlasmaLash => "Plasma-Peitsche",
            MiningTool.PlasmaDrill => "Plasmabohrer",
            MiningTool.GravityGrapple => "Gravitationsgreifer",
            MiningTool.TwinRotorDrill => "Doppelrotor",
            MiningTool.PhaseSplitter => "Phasen-Zerleger",
            MiningTool.NaniteSwarm => "Nanit-Schwarm",
            MiningTool.SingularityLauncher => "Singularität",
            _ => tool.ToString()
        };

        /// <summary>German report name of a vehicle.</summary>
        public static string NameOf(VehicleKind kind) => kind switch
        {
            VehicleKind.GiantDrill => "Riesenbohrer",
            VehicleKind.BucketWheel => "Schaufelradbagger",
            VehicleKind.CrystalCrawler => "Kristall-Krabbler",
            _ => kind.ToString()
        };

        /// <summary>Price of a vehicle with every stage up to <paramref name="stage"/>.</summary>
        public static int VehiclePrice(VehicleKind kind, int stage)
        {
            int sum = VehicleBay.Spec(kind).Price;
            for (int i = 1; i <= stage; i++) sum += VehicleUpgrades.Stage(kind, i).Price;
            return sum;
        }

        /// <summary>Completed stages before a vehicle can stand at <paramref name="stage"/> (stages are bought in order).</summary>
        public static int VehicleContracts(VehicleKind kind, int stage)
        {
            int floor = VehicleBay.Spec(kind).RequiredContracts;
            for (int i = 1; i <= stage; i++) floor = Math.Max(floor, VehicleUpgrades.Stage(kind, i).RequiredContracts);
            return floor;
        }

        /// <summary>
        /// Cheapest single path that cuts <paramref name="hardness"/> in a material of the given kind after
        /// <paramref name="completed"/> contracts, respecting the hard lower bound per class. False if none is on sale.
        /// </summary>
        public static bool CheapestPath(int hardness, bool brittle, int completed, out HardnessPath path)
        {
            path = default;
            if (completed < MinimumContracts(hardness)) return false;
            bool found = false;
            for (int i = 0; i < HardnessPaths.Length; i++)
            {
                var candidate = HardnessPaths[i];
                if (candidate.Contracts > completed || candidate.For(brittle) < hardness) continue;
                if (!found || candidate.CumulativePrice < path.CumulativePrice)
                {
                    path = candidate;
                    found = true;
                }
            }
            return found;
        }

        // ---------- contract program ----------

        /// <summary>
        /// Credits the first <paramref name="completed"/> contracts pay for sure: volume credits of their minimum deliveries
        /// (per material on the cumulative volume, as the shot of each stage pays it) plus their bonuses. Spoil is not counted.
        /// </summary>
        public static long ContractFloor(FreightProgram program, int completed)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));
            var delivered = new long[HarvestInventory.MaterialSlots];
            long bonus = 0;
            int count = Math.Min(Math.Max(0, completed), program.Contracts.Count);
            for (int c = 0; c < count; c++)
            {
                var contract = program.Contracts[c];
                bonus += contract.BonusCredits;
                var requirements = contract.Requirements;
                for (int i = 0; i < requirements.Count; i++)
                    delivered[(int)requirements[i].Material] += requirements[i].Volume;
            }
            return VolumeCredits(program, delivered) + bonus;
        }

        /// <summary>What the shot of stage <paramref name="stage"/> (1-based) pays: volume credits of its materials plus the bonus.</summary>
        public static long StagePay(FreightProgram program, int stage) => ContractFloor(program, stage) - ContractFloor(program, stage - 1);

        private static long VolumeCredits(FreightProgram program, long[] delivered)
        {
            long sum = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count; i++) sum += materials[i].CreditsFor(delivered[(int)materials[i].Id]);
            return sum;
        }
    }
}
