using System;
using System.IO;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>One node of the skill tree. Every level is bought with the shared expedition credits.</summary>
    public readonly struct SkillNode
    {
        public readonly string Id;
        /// <summary>Index of the node that needs at least one level first; -1 = none.</summary>
        public readonly int Requires;
        public readonly int[] Prices;
        /// <summary>
        /// Completed contracts needed to BUY each level (same length as <see cref="Prices"/>); null = no threshold.
        /// Only the purchase checks it, never loading a save.
        /// </summary>
        public readonly int[] Contracts;
        /// <summary>
        /// Retired node: it keeps its index (save and network format) and its old prices (validation, refunds), but it is
        /// never sold, has no effect and is hidden in the menu.
        /// </summary>
        public readonly bool Retired;
        public int MaxLevel => Prices.Length;

        public SkillNode(string id, int requires, params int[] prices) : this(id, requires, prices, null, false) { }

        public SkillNode(string id, int requires, int[] prices, int[] contracts, bool retired)
        {
            if (prices == null || prices.Length == 0) throw new ArgumentException("Fähigkeit ohne Preis.", nameof(prices));
            if (contracts != null && contracts.Length != prices.Length)
                throw new ArgumentException("Auftragsschwellen passen nicht zu den Preisen.", nameof(contracts));
            Id = id;
            Requires = requires;
            Prices = prices;
            Contracts = contracts;
            Retired = retired;
        }

        /// <summary>Completed contracts needed to buy <paramref name="level"/> (1 … MaxLevel); 0 = no threshold.</summary>
        public int ContractsFor(int level) =>
            Contracts == null || level < 1 || level > Contracts.Length ? 0 : Contracts[level - 1];
    }

    /// <summary>
    /// The branched skill catalog (character: movement, swimming, carrying and sensing). The array index is save and
    /// network data: append only, never reorder or delete; retired nodes stay in place with <see cref="SkillNode.Retired"/>.
    /// A predecessor always has a lower index.
    /// </summary>
    public static class SkillCatalog
    {
        // Indices (save and network format).
        public const int MoveSpeed = 0, MoveSprint = 1, MoveJump = 2, MoveAirJump = 3, SwimSpeed = 4, SwimDive = 5,
            CarryPack = 6, CarryRemote = 7, ToolSpeed = 8, ToolReach = 9, ToolRadius = 10, ToolSonar = 11, ToolSonarRange = 12,
            MoveDash = 13, MoveThrust = 14, CarryOre = 15, SenseBearing = 16;

        // Prices of the retired nodes as they were sold up to save version 16 (refunds and validation of old saves).
        // Declared before Nodes: static fields initialise in textual order.
        public static readonly int[] LegacyPackPrices = { 30, 90, 220 };
        public static readonly int[] LegacyToolSpeedPrices = { 25, 75, 180 };
        public static readonly int[] LegacyToolReachPrices = { 60, 150 };
        public static readonly int[] LegacyToolRadiusPrices = { 90, 220, 420 };
        /// <summary>Price of the old one-level "carry.remote" (remote unload), save version 16 and older.</summary>
        public const int LegacyRemotePrice = 450;

        public static readonly SkillNode[] Nodes =
        {
            new SkillNode("move.speed", -1, 20, 60, 150),
            new SkillNode("move.sprint", MoveSpeed, 80, 200),
            new SkillNode("move.jump", MoveSpeed, 50, 130),
            new SkillNode("move.airjump", MoveJump, 140),
            new SkillNode("swim.speed", -1, 25, 70, 160),
            new SkillNode("swim.dive", SwimSpeed, 60, 140),
            // Retired: the backpack is bought on the bank capacity axis only.
            new SkillNode("carry.pack", -1, LegacyPackPrices, null, true),
            // Backpack uplink U1–U5 (PackUplink); was the one-level remote unload.
            new SkillNode("carry.remote", -1, new[] { 350, 1500, 6000, 30000, 120000 },
                new[] { StageGate.RobotWorks, StageGate.RobotWorks, StageGate.OpenPit, StageGate.GreatEbb, StageGate.DrySea }, false),
            // Retired: tool stages are bought per tool.
            new SkillNode("tool.speed", -1, LegacyToolSpeedPrices, null, true),
            new SkillNode("tool.reach", ToolSpeed, LegacyToolReachPrices, null, true),
            new SkillNode("tool.radius", ToolSpeed, LegacyToolRadiusPrices, null, true),
            new SkillNode("tool.sonar", -1, 160),
            new SkillNode("tool.sonarrange", ToolSonar, 120, 260),
            new SkillNode("move.dash", MoveSpeed, new[] { 100, 900, 2500 },
                new[] { StageGate.Workshop, StageGate.Resonator, StageGate.GreatEbb }, false),
            new SkillNode("move.thrust", MoveJump, new[] { 200, 1200, 3500 },
                new[] { StageGate.Workshop, StageGate.Resonator, StageGate.AlloySmelter }, false),
            new SkillNode("carry.ore", -1, new[] { 150, 1200, 3000 },
                new[] { StageGate.RobotWorks, StageGate.OpenPit, StageGate.AlloySmelter }, false),
            new SkillNode("sense.bearing", ToolSonar, new[] { 250, 1000 }, new[] { StageGate.Workshop, StageGate.OpenPit }, false),
        };

        public static int Count => Nodes.Length;

        public static int IndexOf(string id)
        {
            for (int i = 0; i < Nodes.Length; i++) if (Nodes[i].Id == id) return i;
            return -1;
        }

        public static bool IsRetired(int index) => (uint)index < (uint)Nodes.Length && Nodes[index].Retired;
    }

    /// <summary>One crew member's bought skill levels (pure rule; the wallet is shared).</summary>
    public sealed class SkillSet
    {
        private readonly int[] levels = new int[SkillCatalog.Count];
        public int Revision { get; private set; }

        public int Level(int index) => levels[index];
        public int Level(string id) => levels[SkillCatalog.IndexOf(id)];
        public bool IsMaxed(int index) => levels[index] >= SkillCatalog.Nodes[index].MaxLevel;
        public bool PrerequisiteMet(int index) => SkillCatalog.Nodes[index].Requires < 0 || levels[SkillCatalog.Nodes[index].Requires] > 0;
        public int NextPrice(int index) => IsMaxed(index) ? 0 : SkillCatalog.Nodes[index].Prices[levels[index]];
        /// <summary>Completed contracts the next level asks for (0 when maxed or ungated).</summary>
        public int NextRequiredContracts(int index) => IsMaxed(index) ? 0 : SkillCatalog.Nodes[index].ContractsFor(levels[index] + 1);
        /// <summary>True if enough contracts are fulfilled for the next level (purchase rule only).</summary>
        public bool ContractsMet(int index, int completedContracts) => completedContracts >= NextRequiredContracts(index);

        /// <summary>Purchase rule: sold, not maxed, predecessor owned, contract threshold reached and enough credits.</summary>
        public bool CanBuy(int index, long credits, int completedContracts) =>
            (uint)index < (uint)SkillCatalog.Count && !SkillCatalog.Nodes[index].Retired && !IsMaxed(index) &&
            PrerequisiteMet(index) && ContractsMet(index, completedContracts) && credits >= NextPrice(index);

        /// <summary>Buys the next level; charges the wallet exactly once and only on success.</summary>
        public bool TryBuy(int index, EarthFreight wallet)
        {
            if ((uint)index >= (uint)SkillCatalog.Count || wallet == null || !CanBuy(index, wallet.Credits, wallet.CompletedContracts))
                return false;
            if (!wallet.Spend(NextPrice(index))) return false;
            levels[index]++;
            Revision++;
            return true;
        }

        /// <summary>Developer mode and presets: every level of every sold node, or none. Retired nodes stay at 0.</summary>
        internal void SetAll(bool owned)
        {
            for (int i = 0; i < levels.Length; i++)
                levels[i] = owned && !SkillCatalog.Nodes[i].Retired ? SkillCatalog.Nodes[i].MaxLevel : 0;
            Revision++;
        }

        public int[] Capture() => (int[])levels.Clone();

        /// <summary>Restores saved levels; null or shorter arrays (older saves) leave the other nodes unbought.</summary>
        public void Restore(int[] saved)
        {
            Validate(saved);
            bool changed = false;
            for (int i = 0; i < levels.Length; i++)
            {
                int value = saved != null && i < saved.Length ? saved[i] : 0;
                changed |= value != levels[i];
                levels[i] = value;
            }
            if (changed) Revision++;
        }

        /// <summary>
        /// Structural check of saved levels (range and predecessor). Contract thresholds are a purchase rule and are not
        /// checked here; retired nodes accept their old levels so older saves validate before <see cref="MigrateFromV16"/>.
        /// </summary>
        public static void Validate(int[] saved)
        {
            if (saved == null) return;
            if (saved.Length > SkillCatalog.Count) throw new InvalidDataException("Ungültige Fähigkeiten.");
            for (int i = 0; i < saved.Length; i++)
            {
                int requires = SkillCatalog.Nodes[i].Requires;
                if (saved[i] < 0 || saved[i] > SkillCatalog.Nodes[i].MaxLevel || (saved[i] > 0 && requires >= 0 && saved[requires] == 0))
                    throw new InvalidDataException("Ungültige Fähigkeiten.");
            }
        }

        // ---------- migration from save version 16 ----------

        /// <summary>Old "carry.pack" bonus per level in m³ (save version 16 and older).</summary>
        public const int PackStepCubicMetres = 8;
        /// <summary>Difference refund for owners of the old remote unload: 450 Cr paid, uplink U1 costs 350 Cr.</summary>
        public const int RemoteUplinkRefund = SkillCatalog.LegacyRemotePrice - 350;

        /// <summary>
        /// Credits paid for the retired tool nodes (tool.speed, tool.reach, tool.radius) at their old prices. Example:
        /// speed 3 + radius 2 + reach 1 = 280 + 310 + 60 = 650 Cr. Null or short arrays count as level 0.
        /// </summary>
        public static long RefundFor(int[] skills)
        {
            return Paid(skills, SkillCatalog.ToolSpeed, SkillCatalog.LegacyToolSpeedPrices)
                + Paid(skills, SkillCatalog.ToolReach, SkillCatalog.LegacyToolReachPrices)
                + Paid(skills, SkillCatalog.ToolRadius, SkillCatalog.LegacyToolRadiusPrices);
        }

        /// <summary>Old "carry.pack" backpack bonus of saved levels in whole m³ (8 m³ per level).</summary>
        public static int LegacyPackBonusCubicMetres(int[] skills)
        {
            int level = LevelIn(skills, SkillCatalog.CarryPack);
            return Math.Min(level, SkillCatalog.LegacyPackPrices.Length) * PackStepCubicMetres;
        }

        /// <summary>
        /// Save version 16 → 17: sets the retired nodes (carry.pack, tool.speed, tool.reach, tool.radius) to 0. Every
        /// other level stays; carry.remote level 1 becomes uplink U1. Call <see cref="RefundFor"/>,
        /// <see cref="LegacyPackBonusCubicMetres"/> and the <see cref="RemoteUplinkRefund"/> check before this.
        /// </summary>
        public static void MigrateFromV16(int[] skills)
        {
            if (skills == null) return;
            for (int i = 0; i < skills.Length && i < SkillCatalog.Count; i++)
                if (SkillCatalog.Nodes[i].Retired) skills[i] = 0;
        }

        private static int LevelIn(int[] skills, int index) =>
            skills != null && index < skills.Length ? Math.Max(0, skills[index]) : 0;

        private static long Paid(int[] skills, int index, int[] prices)
        {
            int level = Math.Min(LevelIn(skills, index), prices.Length);
            long sum = 0;
            for (int i = 0; i < level; i++) sum += prices[i];
            return sum;
        }

        // ---------- effects ----------
        public float WalkFactor => 1 + .1f * levels[SkillCatalog.MoveSpeed];
        public float SprintBonus => 1 + .12f * levels[SkillCatalog.MoveSprint];
        public float JumpFactor => 1 + .15f * levels[SkillCatalog.MoveJump];
        public int AirJumps => levels[SkillCatalog.MoveAirJump];
        public float SwimFactor => 1 + .25f * levels[SkillCatalog.SwimSpeed];
        public float DiveFactor => 1 + .3f * levels[SkillCatalog.SwimDive];
        /// <summary>Retired (carry.pack): always 0. The backpack grows on the bank capacity axis only.</summary>
        public long CapacityBonus => 0;
        /// <summary>
        /// Capacity bonus of saved levels for validating a saved backpack before the set is restored: the legacy
        /// carry.pack bonus, so version-16 saves still validate; 0 once <see cref="MigrateFromV16"/> ran.
        /// </summary>
        public static long CapacityBonusOf(int[] saved) => LegacyPackBonusCubicMetres(saved) * HarvestInventory.CubicMetre;
        /// <summary>Retired action (U unloads from anywhere): always false. The backpack uplink replaces it.</summary>
        public bool RemoteUnload => false;
        /// <summary>Retired (tool.speed): neutral factor 1.</summary>
        public float ToolSpeed => 1;
        /// <summary>Retired (tool.reach): no bonus.</summary>
        public float ReachBonus => 0;
        /// <summary>Retired (tool.radius): neutral factor 1.</summary>
        public float RadiusFactor => 1;
        public bool Sonar => levels[SkillCatalog.ToolSonar] > 0;
        public float SonarRange => 18 + 8 * levels[SkillCatalog.ToolSonarRange];
        /// <summary>Backpack uplink stage 0 … 5 (<see cref="PackUplink"/>).</summary>
        public int UplinkLevel => levels[SkillCatalog.CarryRemote];
        /// <summary>Side dash stage 0 … 3 (Player.MovementBoost).</summary>
        public int DashLevel => levels[SkillCatalog.MoveDash];
        /// <summary>Thruster stage 0 … 3 (Player.MovementBoost).</summary>
        public int ThrustLevel => levels[SkillCatalog.MoveThrust];
        /// <summary>Ore compartment stage 0 … 3.</summary>
        public int OreCompartmentLevel => levels[SkillCatalog.CarryOre];
        /// <summary>Extra capacity share for non-bulk material: 0 / 15 / 30 / 50 %.</summary>
        public float OreCompartmentShare => OreCompartmentShareAt(levels[SkillCatalog.CarryOre]);
        /// <summary>Extra capacity share of an ore compartment stage (menu texts, tests).</summary>
        public static float OreCompartmentShareAt(int level) => OreShares[Math.Max(0, Math.Min(level, OreShares.Length - 1))];
        private static readonly float[] OreShares = { 0, .15f, .30f, .50f };
        /// <summary>Ore bearing stage 0 … 2 (<see cref="OreBearing"/>); stage 2 prefers contract materials.</summary>
        public int BearingLevel => levels[SkillCatalog.SenseBearing];
    }
}
