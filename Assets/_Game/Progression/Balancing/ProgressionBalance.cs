using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;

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
    /// Progression targets of the plan "Gameplay, Abbau und Progression" (sections 3 and 4) as plain data for the campaign
    /// model and its tests, plus pure helpers on the freight program (contract floor, first purchase). Values of systems
    /// that are finished are read from them where they are used (ToolUpgrades.asset, PackUplink, SkillCatalog,
    /// StrataProfile, contract asset). Values of the hand tool catalog, the vehicle stages, the drill robot asset and the
    /// brittle rule are mirrored here from the plan; ProgressionMirrorTests compares every mirrored value with the catalogs
    /// the game uses, so the model cannot drift from the game unnoticed.
    /// </summary>
    public static class ProgressionBalance
    {
        // ---------- first purchases and milestones (mirrors plan sections 3.3, 3.4 and 4) ----------

        /// <summary>Hand drill stage 1 "Bohrkern" (mirrors plan section 3.3): the new first purchase.</summary>
        public const int FirstPurchaseCredits = 15;
        /// <summary>Laser pick, the cheapest H2 clearance from the start (mirrors plan section 3.3).</summary>
        public const int LaserPickPrice = 25;
        /// <summary>Suction trunk, the first continuous tool (mirrors plan section 3.3).</summary>
        public const int SuctionTrunkContracts = 2, SuctionTrunkPrice = 90;
        /// <summary>Drill robot, the first larger machine (mirrors plan decision 3 and DrillRobot.asset price 80).</summary>
        public const int DrillRobotContracts = 3, DrillRobotPrice = 80;
        /// <summary>Giant drill plus its ramp profile (stage 1): access for the open pit (mirrors plan section 3.4).</summary>
        public const int RampContracts = 6, RampPrice = 900 + 1800;
        /// <summary>Bucket-wheel excavator, the open-pit machine (mirrors plan section 3.4).</summary>
        public const int BucketWheelContracts = 8, BucketWheelPrice = 6000;
        /// <summary>Raw intake of the bucket-wheel excavator stage 0 (m³/min, [Sim] in plan section 3.4).</summary>
        public const double BucketWheelCubicMetresPerMinute = 5600;
        /// <summary>Cargo of the bucket-wheel excavator stage 0 and of the transporter stage 1 (m³, plan section 3.4).</summary>
        public const double BucketWheelCargoCubicMetres = 6000, HaulerStageOneCargoCubicMetres = 4000;
        /// <summary>Cells of the largest nanite swarm (stage 3, plan section 3.3): the backpack should hold one swarm.</summary>
        public const double LargestSwarmCubicMetres = 1600;

        // ---------- raw cutting rates of the hand tools (m³/min, mirrors plan section 3.3 [Sim]) ----------

        /// <summary>Hand drill stage 0: one cell per tap at 50 taps per minute.</summary>
        public const double HandDrillRate = 50;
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
        public static readonly int[] PlanPackContracts = { 0, 0, 0, 1, 2, 3, 4, 6, 8, 9, 12, 14 };

        // ---------- geology ----------

        /// <summary>
        /// Brittle rock: the materials the resonance fork cuts with its full reach (mirrors Mining.Clearance.IsBrittle, which
        /// reads AlienToolRules.ResonanceShare: stone, quartz, crystal, regolith). Gold and alien alloy are not brittle.
        /// </summary>
        public static bool IsBrittle(MaterialId material) =>
            material == MaterialId.Stone || material == MaterialId.Quartz || material == MaterialId.Crystal || material == MaterialId.Regolith;

        /// <summary>
        /// Hard lower bound per hardness class (plan decision 5): H3 from contract 5, H4 from 9, H5 from 13, whatever the
        /// price. Returns the completed contracts needed.
        /// </summary>
        public static int MinimumContracts(int hardness) => hardness >= 5 ? 13 : hardness == 4 ? 9 : hardness == 3 ? 5 : 0;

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

        /// <summary>
        /// Every way to a hardness class with cumulative prices (mirrors plan sections 3.3 and 3.4; the hand tool and vehicle
        /// catalogs are still being built). Only the stages that raise the hardness are listed, plus the bare purchase.
        /// </summary>
        public static readonly HardnessPath[] HardnessPaths =
        {
            // Hand tools: name, stage, contracts, cumulative price, hardness (, brittle hardness).
            new HardnessPath("Handbohrer", 0, 0, 0, 1),
            new HardnessPath("Handbohrer", 3, 1, 15 + 40 + 90, 2),
            new HardnessPath("Laserpickel", 0, 0, 25, 2),
            new HardnessPath("Laserpickel", 3, 5, 25 + 30 + 70 + 140, 3),
            new HardnessPath("Bohrhandschuh", 0, 1, 45, 2),
            new HardnessPath("Bohrhandschuh", 2, 5, 45 + 60 + 120, 3),
            new HardnessPath("Saugrüssel", 0, 2, 90, 1),
            new HardnessPath("Saugrüssel", 2, 2, 90 + 120 + 220, 2),
            new HardnessPath("Resonanzgabel", 0, 3, 140, 2),
            new HardnessPath("Resonanzgabel", 2, 5, 140 + 160 + 300, 3),
            // Stage 3: H4 for brittle rock only.
            new HardnessPath("Resonanzgabel", 3, 9, 140 + 160 + 300 + 550, 3, 4),
            new HardnessPath("Plasma-Peitsche", 0, 4, 260, 2),
            new HardnessPath("Plasma-Peitsche", 2, 5, 260 + 300 + 480, 3),
            // H3 from 75 % heat at stage 0, H4 from 95 % at stage 3.
            new HardnessPath("Plasmabohrer", 0, 5, 220, 3),
            new HardnessPath("Plasmabohrer", 3, 9, 220 + 200 + 350 + 600, 4),
            new HardnessPath("Gravitationsgreifer", 0, 6, 380, 2),
            new HardnessPath("Gravitationsgreifer", 2, 6, 380 + 450 + 700, 3),
            new HardnessPath("Doppelrotor", 0, 7, 520, 2),
            new HardnessPath("Doppelrotor", 2, 7, 520 + 400 + 650, 3),
            new HardnessPath("Phasen-Zerleger", 0, 8, 900, 3),
            new HardnessPath("Phasen-Zerleger", 3, 9, 900 + 1200 + 1800 + 2700, 4),
            new HardnessPath("Nanit-Schwarm", 0, 11, 1800, 3),
            new HardnessPath("Nanit-Schwarm", 3, 11, 1800 + 2400 + 3600 + 5400, 4),
            new HardnessPath("Singularität", 0, 14, 12000, 4),
            new HardnessPath("Singularität", 1, 14, 12000 + 30000, 5),
            // Vehicles (one per type, stages per type).
            new HardnessPath("Riesenbohrer", 0, 5, 900, 2),
            new HardnessPath("Riesenbohrer", 2, 7, 900 + 1800 + 3600, 3),
            new HardnessPath("Riesenbohrer", 3, 11, 900 + 1800 + 3600 + 7200, 4),
            new HardnessPath("Riesenbohrer", 4, 13, 900 + 1800 + 3600 + 7200 + 15000, 5),
            new HardnessPath("Schaufelradbagger", 0, 8, 6000, 2),
            new HardnessPath("Schaufelradbagger", 2, 10, 6000 + 4000 + 12000, 3),
            new HardnessPath("Kristall-Krabbler", 0, 10, 2400, 3),
            new HardnessPath("Kristall-Krabbler", 3, 13, 2400 + 7200 + 19200 + 30000, 4),
            new HardnessPath("Leviathan", 0, 16, 60000, 5),
            // Machines and consumables (no own upgrade path).
            new HardnessPath("Bohrroboter", 0, DrillRobotContracts, DrillRobotPrice, 2),
            new HardnessPath("Großroboter", 0, 6, 1200, 3),
            new HardnessPath("Dynamit", 0, 3, 12, 2),
        };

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

        /// <summary>
        /// Smallest volume (whole m³, as the terrain is cut) after which the wallet holds <paramref name="price"/> in the
        /// first stage. Stage material pays only when the stage's shot arrives, so there are two ways:
        /// the shot (every requirement of the first contract, volume credits and bonus, <paramref name="byShot"/> true; the
        /// loader and the flight take <see cref="EarthFreight.StageLaunchSeconds"/> on top), or the surplus of one stage
        /// material: its container is filled first and pays nothing yet, every m³ beyond it is sold on the spot.
        /// The smaller volume wins, the sale on a tie because it does not wait for the shot. Shipped program and hand drill
        /// stage 1 (15 Cr): the surplus of stone, 12 m³ into the container + 6 m³ sold = 18 m³ for exactly 15 Cr; the shot
        /// needs 20 m³ soil + 12 m³ stone = 32 m³ and pays 60 Cr. Materials the stage does not ask for (sold from the first
        /// m³, but veins have to be found) are left out. <paramref name="credits"/> is what the chosen way pays. False if
        /// neither way ever pays the price.
        /// </summary>
        public static bool FirstPurchase(FreightProgram program, long price, out double cubicMetres, out long credits, out bool byShot)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));
            cubicMetres = 0;
            credits = 0;
            byShot = false;
            if (price <= 0) return true;
            if (program.Contracts.Count == 0) return false;
            var requirements = program.Contracts[0].Requirements;
            long best = long.MaxValue, stage = 0;
            for (int i = 0; i < requirements.Count; i++)
            {
                stage += requirements[i].Volume;
                var spec = program.Material(requirements[i].Material);
                if (spec.CreditsFor(HarvestInventory.CubicMetre * 1000) <= 0) continue;
                long sold = HarvestInventory.CubicMetre;
                while (spec.CreditsFor(sold) < price) sold += HarvestInventory.CubicMetre;
                if (requirements[i].Volume + sold >= best) continue;
                best = requirements[i].Volume + sold;
                credits = spec.CreditsFor(sold);
            }
            long shot = ContractFloor(program, 1);
            if (shot >= price && stage < best)
            {
                best = stage;
                credits = shot;
                byShot = true;
            }
            if (best == long.MaxValue) return false;
            cubicMetres = best / (double)HarvestInventory.CubicMetre;
            return true;
        }

        private static long VolumeCredits(FreightProgram program, long[] delivered)
        {
            long sum = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count; i++) sum += materials[i].CreditsFor(delivered[(int)materials[i].Id]);
            return sum;
        }
    }
}
