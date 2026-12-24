using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// One upgrade stage of a vehicle type (Plan 3.4). Values are absolute (not deltas): a stage describes the whole
    /// vehicle at that level. Stage 0 is the vehicle as bought (its price and unlock live in <see cref="VehicleSpec"/>).
    /// </summary>
    public readonly struct VehicleStage
    {
        /// <summary>Credits for this stage (0 for stage 0).</summary>
        public readonly int Price;
        /// <summary>Fulfilled contracts needed to buy this stage (checked at purchase only, never when loading).</summary>
        public readonly int RequiredContracts;
        /// <summary>Cargo hold in cubic metres (0 = none).</summary>
        public readonly int CargoCubicMetres;
        /// <summary>Hover vehicles: walking speed factor while riding (0 for heavy vehicles).</summary>
        public readonly float SpeedFactor;
        /// <summary>Hover vehicles: sprint factor while riding (0 = the rider's normal sprint).</summary>
        public readonly float SprintFactor;
        /// <summary>Heavy vehicles: driving and digging speed (m/s).</summary>
        public readonly float DriveSpeed, DigSpeed;
        /// <summary>Heavy vehicles: cut radius (tube, bucket wheel, crawler field, maw), metres.</summary>
        public readonly float CutRadius;
        /// <summary>Crystal crawler: length of its dissolving swath across the heading (m); 0 for the others.</summary>
        public readonly float CutLength;
        /// <summary>Bucket-wheel excavator: slew limit (± degrees) and slew rate (degrees per second).</summary>
        public readonly float SlewLimit, SlewRate;
        /// <summary>Highest hardness class the vehicle cuts (<see cref="Planets.StrataMap.Hardness"/>); 0 digs nothing.</summary>
        public readonly int Hardness;
        /// <summary>Drift collector: pack share that counts as full and the reach of its gathering beam (m).</summary>
        public readonly float CollectShare, CollectRange;
        /// <summary>
        /// Transfer beam (hauler) or beam throw (excavator): cubic metres per second and reach (m); 0 = none.
        /// </summary>
        public readonly float TransferRate, TransferRange;
        /// <summary>Hauler: takes the excavator's beam throw while parked (docking automation).</summary>
        public readonly bool PassiveIntake;
        /// <summary>Giant borer: may switch to the ramp profile (box 12 × 6 m, level floor on the pitched track plane).</summary>
        public readonly bool RampProfile;

        internal VehicleStage(int price = 0, int contracts = 0, int cargo = 0, float speed = 0, float sprint = 0,
            float drive = 0, float dig = 0, float radius = 0, float length = 0, float slewLimit = 0, float slewRate = 0,
            int hardness = 0, float collectShare = 0, float collectRange = 0, float transferRate = 0, float transferRange = 0,
            bool passive = false, bool ramp = false)
        {
            Price = price;
            RequiredContracts = contracts;
            CargoCubicMetres = cargo;
            SpeedFactor = speed;
            SprintFactor = sprint;
            DriveSpeed = drive;
            DigSpeed = dig;
            CutRadius = radius;
            CutLength = length;
            SlewLimit = slewLimit;
            SlewRate = slewRate;
            Hardness = hardness;
            CollectShare = collectShare;
            CollectRange = collectRange;
            TransferRate = transferRate;
            TransferRange = transferRange;
            PassiveIntake = passive;
            RampProfile = ramp;
        }

        public long CargoCapacity => CargoCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Clearance of the cell gate for this stage (heavy vehicles).</summary>
        public Clearance Clearance => new Clearance(Hardness);
    }

    /// <summary>Why the next stage cannot be bought (bank cards); Ok if it can.</summary>
    public enum UpgradeBlock : byte { Ok, NotOwned, MaxLevel, Contracts, Credits, NotAtShop, StaleLevel }

    /// <summary>
    /// Upgrade stages per vehicle type (Plan 3.4), a plain code table: one purchase applies to that type only, the stage
    /// index is save and network data (<see cref="VehicleSnapshot.level"/>). Stages 1–2 of the drift collector, the
    /// crystal crawler and the leviathan keep their v16 values and prices (paid purchases stay valid); every hold is at
    /// least as large as in v16 at the same level.
    /// </summary>
    public static class VehicleUpgrades
    {
        /// <summary>Bucket-wheel excavator: hub distance from the slew centre (m) and the base wheel radius.</summary>
        public const float ExcavatorBoom = 16;

        private static readonly VehicleStage[][] Table =
        {
            // HoverBike: 150 Cr from the workshop stage, ×2.6.
            new[]
            {
                new VehicleStage(speed: 2.6f),
                new VehicleStage(200, 0, speed: 3.2f),
                new VehicleStage(450, Gate.FirstEbb, cargo: 120, speed: 3.2f),
                new VehicleStage(1000, Gate.Resonator, cargo: 120, speed: 3.2f, sprint: 2.4f)
            },
            // HoverHauler: 420 Cr from the great ebb, ×2.
            new[]
            {
                new VehicleStage(cargo: 1500, speed: 2),
                new VehicleStage(900, 0, cargo: 4000, speed: 2),
                new VehicleStage(2000, Gate.AlloySmelter, cargo: 4000, speed: 2, transferRate: 250, transferRange: 25),
                new VehicleStage(5000, Gate.DrySea, cargo: 12000, speed: 2.8f, transferRate: 250, transferRange: 25),
                new VehicleStage(12000, Gate.CoreBore, cargo: 30000, speed: 2.8f, transferRate: 250, transferRange: 25, passive: true)
            },
            // GiantDrill: 900 Cr from the open-pit stage, tube r 4 m, H2.
            new[]
            {
                new VehicleStage(cargo: 1500, drive: 6, dig: 2.5f, radius: 4, hardness: 2),
                new VehicleStage(1800, Gate.OpenPit, cargo: 1500, drive: 6, dig: 2.5f, radius: 4, hardness: 2, ramp: true),
                new VehicleStage(3600, Gate.GreatEbb, cargo: 3000, drive: 6, dig: 2.5f, radius: 4, hardness: 3, ramp: true),
                new VehicleStage(7200, Gate.AlloySmelter, cargo: 3000, drive: 6, dig: 3, radius: 5.5f, hardness: 4, ramp: true),
                new VehicleStage(15000, Gate.DrySea, cargo: 8000, drive: 6, dig: 3, radius: 5.5f, hardness: 5, ramp: true)
            },
            // BucketWheel: 6000 Cr from the open-pit stage, wheel Ø 10 m, pendulum ±35° at 14°/s (by hand all the way round), H2.
            new[]
            {
                new VehicleStage(cargo: 6000, drive: 3, dig: .5f, radius: 5, slewLimit: 35, slewRate: 14, hardness: 2),
                new VehicleStage(4000, Gate.GreatEbb, cargo: 6000, drive: 3, dig: .5f, radius: 5, slewLimit: 50, slewRate: 18, hardness: 2),
                new VehicleStage(12000, Gate.AlloySmelter, cargo: 12000, drive: 3, dig: .5f, radius: 5, slewLimit: 50, slewRate: 18, hardness: 3),
                new VehicleStage(30000, Gate.DrySea, cargo: 12000, drive: 3, dig: .5f, radius: 6.5f, slewLimit: 50, slewRate: 18, hardness: 3),
                new VehicleStage(60000, Gate.CoreBore, cargo: 20000, drive: 3, dig: .5f, radius: 6.5f, slewLimit: 50, slewRate: 18, hardness: 3,
                    transferRate: 200, transferRange: 25)
            },
            // DriftCollector: 350 Cr from the workshop stage, ×2.4, takes packs from 75 % within 30 m.
            new[]
            {
                new VehicleStage(cargo: 400, speed: 2.4f, collectShare: .75f, collectRange: 30),
                new VehicleStage(1050, 0, cargo: 800, speed: 2.4f, collectShare: .75f, collectRange: 30),
                new VehicleStage(2800, 0, cargo: 1600, speed: 2.4f, collectShare: .75f, collectRange: 30),
                new VehicleStage(4000, Gate.OpenPit, cargo: 1600, speed: 2.4f, collectShare: .25f, collectRange: 50),
                new VehicleStage(9000, Gate.DrySea, cargo: 4000, speed: 2.4f, collectShare: .25f, collectRange: 50)
            },
            // CrystalCrawler: 2400 Cr from the resonator stage (+200 m³ crystal), swath 14 m, H3.
            new[]
            {
                new VehicleStage(cargo: 6000, drive: 5, dig: 3, radius: 2.5f, length: 14, hardness: 3),
                new VehicleStage(7200, 0, cargo: 12000, drive: 5, dig: 3, radius: 2.5f, length: 14, hardness: 3),
                new VehicleStage(19200, 0, cargo: 24000, drive: 5, dig: 3, radius: 2.5f, length: 14, hardness: 3),
                new VehicleStage(30000, Gate.DrySea, cargo: 24000, drive: 5, dig: 3, radius: 3.5f, length: 22, hardness: 4)
            },
            // Leviathan: 60000 Cr from the core bore stage (+200 m³ core material), maw r 16 m, H5, no hold.
            new[]
            {
                new VehicleStage(drive: 12, dig: 8, radius: 16, hardness: 5),
                new VehicleStage(180000, 0, drive: 12, dig: 8, radius: 20, hardness: 5),
                new VehicleStage(480000, 0, drive: 12, dig: 8, radius: 24, hardness: 5),
                new VehicleStage(600000, Gate.CoreBore, drive: 15, dig: 10, radius: 24, hardness: 5)
            }
        };

        /// <summary>Bank card text keys per type and stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"), built once.</summary>
        private static readonly string[][] StageKeys = BuildKeys();

        private static string[][] BuildKeys()
        {
            var keys = new string[Table.Length][];
            for (int k = 0; k < Table.Length; k++)
            {
                keys[k] = new string[Table[k].Length];
                for (int s = 0; s < Table[k].Length; s++) keys[k][s] = "vehicle.stage." + (VehicleKind)k + "." + s;
            }
            return keys;
        }

        /// <summary>Number of vehicle types in the table (same as <see cref="VehicleBay.Count"/>).</summary>
        public static int Count => Table.Length;

        /// <summary>Highest stage of a type (0 for unknown types).</summary>
        public static int MaxLevel(VehicleKind kind) => (uint)kind < (uint)Table.Length ? Table[(int)kind].Length - 1 : 0;

        /// <summary>Stage of a type; the level is clamped to 0..<see cref="MaxLevel"/>.</summary>
        public static VehicleStage Stage(VehicleKind kind, int level)
        {
            if ((uint)kind >= (uint)Table.Length) return default;
            var stages = Table[(int)kind];
            return stages[level < 0 ? 0 : level >= stages.Length ? stages.Length - 1 : level];
        }

        /// <summary>Text key of a stage's bank card ("vehicle.stage.BucketWheel.2"); null for unknown entries.</summary>
        public static string StageKey(VehicleKind kind, int level) =>
            (uint)kind < (uint)StageKeys.Length && level >= 0 && level < StageKeys[(int)kind].Length ? StageKeys[(int)kind][level] : null;

        /// <summary>True if any stage of the type has a cargo hold (the hover bike gets one at stage 2).</summary>
        public static bool EverHasCargo(VehicleKind kind)
        {
            if ((uint)kind >= (uint)Table.Length) return false;
            foreach (var stage in Table[(int)kind]) if (stage.CargoCubicMetres > 0) return true;
            return false;
        }

        /// <summary>Largest cut radius over all stages (the leviathan's suction buffer is sized for it).</summary>
        public static float MaxCutRadius(VehicleKind kind)
        {
            if ((uint)kind >= (uint)Table.Length) return 0;
            float radius = 0;
            foreach (var stage in Table[(int)kind]) radius = Math.Max(radius, stage.CutRadius);
            return radius;
        }

        /// <summary>
        /// Whether the next stage could be bought now (bank card state). The contract gate counts at purchase only;
        /// loading a save never checks it.
        /// </summary>
        public static UpgradeBlock Check(VehicleKind kind, VehicleSnapshot state, EarthFreight wallet, bool atShop)
        {
            if (!atShop) return UpgradeBlock.NotAtShop;
            if (state == null || !state.owned) return UpgradeBlock.NotOwned;
            if (state.level >= MaxLevel(kind)) return UpgradeBlock.MaxLevel;
            var next = Stage(kind, state.level + 1);
            if (wallet == null || wallet.CompletedContracts < next.RequiredContracts) return UpgradeBlock.Contracts;
            if (wallet.Credits < next.Price) return UpgradeBlock.Credits;
            return UpgradeBlock.Ok;
        }

        /// <summary>
        /// Pure purchase rule of one stage (host decides; also the guest's <c>vehicle_upgrade</c> intent): the vehicle is
        /// owned, its current level is <paramref name="expectedLevel"/> (a repeated click or a stale guest request buys
        /// nothing), the stage exists, its contract gate is met and the credits suffice. Changes only this type's level.
        /// </summary>
        public static bool TryPurchase(VehicleKind kind, VehicleSnapshot state, EarthFreight wallet, bool atShop, int expectedLevel)
        {
            if ((uint)kind >= (uint)Table.Length || state == null || wallet == null || !atShop || !state.owned) return false;
            if (state.level != expectedLevel || state.level < 0 || state.level >= MaxLevel(kind)) return false;
            var next = Stage(kind, state.level + 1);
            if (wallet.CompletedContracts < next.RequiredContracts) return false;
            if (!wallet.Spend(next.Price)) return false;
            state.level++;
            return true;
        }
    }
}
