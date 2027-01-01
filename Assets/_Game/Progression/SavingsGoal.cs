using System;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Progression
{
    /// <summary>What a pinned goal is compared with: the purse and the things the player owns.</summary>
    public interface IGoalHoldings
    {
        long Credits { get; }
        int Contracts { get; }
        /// <summary>Delivered volume of a material in m³.</summary>
        long Delivered(MaterialId material);
        bool OwnsTool(MiningTool tool);
        int ToolStage(MiningTool tool);
        int ScannerLevel { get; }
        bool OwnsVehicle(VehicleKind kind);
        int VehicleStage(VehicleKind kind);
        /// <summary>Highest licensed stage of an upgrade line, the beam line included (<see cref="UpgradeLicenses"/>).</summary>
        int Licence(string line);
        int SkillLevel(int node);
        int PackLevel { get; }
        /// <summary>Price and gate of a backpack size; false when there is no such level.</summary>
        bool PackStep(int level, out int price, out int contracts);
        /// <summary>How many of a building or device stand, how much dynamite is in stock (<see cref="GoalKey.Dynamite"/>).</summary>
        int Standing(string id);
    }

    public enum GoalState
    {
        /// <summary>Nothing that is bought with credits (a material, a share of the sea, a part of the kit …).</summary>
        None = 0,
        /// <summary>Bought already.</summary>
        Owned = 1,
        /// <summary>Opens after a later stage (<see cref="SavingsGoal.Contracts"/>).</summary>
        Locked = 2,
        /// <summary>Opens once more of a material is delivered.</summary>
        Delivery = 3,
        /// <summary>On sale, credits are missing.</summary>
        Saving = 4,
        Affordable = 5
    }

    /// <summary>Names a <see cref="StageUnlock"/> in a file, stable against changes of the catalogues' order.</summary>
    public static class GoalKey
    {
        public const string Dynamite = "dynamite";

        /// <summary>Key of an unlock, empty when it cannot be a goal.</summary>
        public static string Of(in StageUnlock unlock)
        {
            switch (unlock.Kind)
            {
                case UnlockKind.Tool:
                case UnlockKind.ToolStage:
                case UnlockKind.Vehicle:
                case UnlockKind.VehicleStage:
                case UnlockKind.Backpack: return unlock.Kind + ":" + unlock.Index + ":" + unlock.Level;
                case UnlockKind.Scanner:
                case UnlockKind.Explosive:
                case UnlockKind.BeamLicence: return unlock.Kind + ":0:" + unlock.Level;
                case UnlockKind.Building:
                case UnlockKind.BuildingTier:
                case UnlockKind.Skill:
                    return string.IsNullOrEmpty(unlock.Id) ? string.Empty : unlock.Kind + ":" + unlock.Id + ":" + unlock.Level;
                default: return string.Empty;
            }
        }

        /// <summary>Finds the unlock behind a key; false for an empty key and for things that no longer exist.</summary>
        public static bool TryParse(string key, out StageUnlock unlock)
        {
            unlock = default;
            if (string.IsNullOrEmpty(key)) return false;
            var parts = key.Split(':');
            if (parts.Length != 3 || !Enum.TryParse(parts[0], out UnlockKind kind) || !int.TryParse(parts[2], out int level) || level < 0) return false;
            string id = null;
            int index;
            switch (kind)
            {
                case UnlockKind.Building:
                case UnlockKind.BuildingTier:
                    id = parts[1];
                    index = -1;
                    for (int i = 0; i < BuildingCatalog.Entries.Count; i++) if (BuildingCatalog.Entries[i].Id == id) index = i;
                    if (index < 0) return false;
                    break;
                case UnlockKind.Skill:
                    id = parts[1];
                    index = -1;
                    for (int i = 0; i < SkillCatalog.Count; i++) if (SkillCatalog.Nodes[i].Id == id) index = i;
                    if (index < 0) return false;
                    break;
                default:
                    if (!int.TryParse(parts[1], out index) || index < 0) return false;
                    break;
            }
            unlock = new StageUnlock(kind, index, level, id);
            return Of(unlock) == key;
        }
    }

    /// <summary>
    /// A thing the player saves for (pure): what it still costs, whether it is on sale yet, whether the credits are there.
    /// A later stage of something counts the stages before it that are still missing. Prices and gates come from the
    /// catalogues the shops use, so the card can never promise something else than the shop.
    /// </summary>
    public readonly struct SavingsGoal
    {
        public readonly GoalState State;
        /// <summary>Credits for everything that is missing, and the credits that are there.</summary>
        public readonly long Price, Credits;
        /// <summary>Stages of the cannon it needs.</summary>
        public readonly int Contracts;
        /// <summary>For <see cref="GoalState.Delivery"/>: the material and the missing cubic metres.</summary>
        public readonly MaterialId Material;
        public readonly long MissingDelivery;

        private SavingsGoal(GoalState state, long price, long credits, int contracts, MaterialId material = MaterialId.None, long missing = 0)
        {
            State = state;
            Price = price;
            Credits = credits;
            Contracts = contracts;
            Material = material;
            MissingDelivery = missing;
        }

        /// <summary>Can be pinned: bought with credits and not owned yet.</summary>
        public bool Pinnable => State >= GoalState.Locked;
        public long Missing => Math.Max(0, Price - Credits);
        public float Share => Price <= 0 ? 1 : (float)Math.Min(1, (double)Credits / Price);

        /// <summary>
        /// Where a goal stands. <paramref name="stood"/>: how many of a building stood when it was pinned; one more than
        /// that is the goal reached.
        /// </summary>
        public static SavingsGoal Of(in StageUnlock unlock, IGoalHoldings have, int stood = 0)
        {
            long price = 0;
            int contracts = 0;
            var material = MaterialId.None;
            long delivery = 0;
            bool owned;
            switch (unlock.Kind)
            {
                case UnlockKind.Tool:
                case UnlockKind.ToolStage:
                {
                    if (unlock.Index >= HandToolCatalog.ToolCount || unlock.Level > HandToolCatalog.MaxStage) return default;
                    var tool = (MiningTool)unlock.Index;
                    int from = have.OwnsTool(tool) ? have.ToolStage(tool) + 1 : 0;
                    owned = from > unlock.Level;
                    for (int s = from; s <= unlock.Level; s++)
                    {
                        var stage = HandToolCatalog.Stage(tool, s);
                        price += stage.Price;
                        contracts = Math.Max(contracts, stage.RequiredContracts);
                    }
                    if (from == 0)
                    {
                        var spec = MiningTools.Spec(tool);
                        material = spec.DeliveredMaterial;
                        delivery = spec.DeliveredCubicMetres;
                    }
                    break;
                }
                case UnlockKind.Scanner:
                {
                    int wanted = Math.Max(1, unlock.Level);
                    if (wanted > HandToolCatalog.ScannerMaxLevel) return default;
                    owned = have.ScannerLevel >= wanted;
                    for (int l = have.ScannerLevel + 1; l <= wanted; l++) price += HandToolCatalog.ScannerPrice(l);
                    contracts = HandToolCatalog.ScannerUnlockContracts;
                    break;
                }
                case UnlockKind.Explosive:
                    owned = have.Standing(GoalKey.Dynamite) > stood;
                    price = Consumables.DynamitePrice;
                    contracts = Consumables.DynamiteContracts;
                    break;
                case UnlockKind.Vehicle:
                case UnlockKind.VehicleStage:
                {
                    if (unlock.Index >= VehicleBay.Count) return default;
                    var kind = (VehicleKind)unlock.Index;
                    if (unlock.Level > VehicleUpgrades.MaxLevel(kind)) return default;
                    bool there = have.OwnsVehicle(kind);
                    int level = there ? have.VehicleStage(kind) : 0;
                    owned = there && level >= unlock.Level;
                    if (!there)
                    {
                        var spec = VehicleBay.Spec(kind);
                        price += spec.Price;
                        contracts = spec.RequiredContracts;
                        material = spec.DeliveredMaterial;
                        delivery = spec.DeliveredCubicMetres;
                    }
                    for (int s = level + 1; s <= unlock.Level; s++)
                    {
                        var stage = VehicleUpgrades.Stage(kind, s);
                        price += stage.Price;
                        contracts = Math.Max(contracts, stage.RequiredContracts);
                    }
                    break;
                }
                case UnlockKind.Building:
                {
                    if (!BuildingCatalog.TryGet(unlock.Id, out var entry)) return default;
                    owned = have.Standing(entry.Id) > stood;
                    price = entry.Price(0);
                    contracts = entry.UnlockContracts(0);
                    break;
                }
                case UnlockKind.BuildingTier:
                case UnlockKind.BeamLicence:
                {
                    string line = unlock.Kind == UnlockKind.BeamLicence ? UpgradeLicenses.BeamLine : unlock.Id;
                    if (unlock.Level < 1 || unlock.Level > UpgradeLicenses.Highest(line)) return default;
                    int level = have.Licence(line);
                    owned = level >= unlock.Level;
                    for (int l = level + 1; l <= unlock.Level; l++)
                    {
                        price += UpgradeLicenses.LicensePrice(line, l);
                        contracts = Math.Max(contracts, UpgradeLicenses.LicenseContracts(line, l));
                    }
                    break;
                }
                case UnlockKind.Skill:
                {
                    int node = unlock.Index;
                    if (node >= SkillCatalog.Count || SkillCatalog.IsRetired(node) || unlock.Level < 1 || unlock.Level > SkillCatalog.Nodes[node].MaxLevel)
                        return default;
                    owned = have.SkillLevel(node) >= unlock.Level;
                    if (!owned) AddSkill(node, unlock.Level, have, ref price, ref contracts);
                    break;
                }
                case UnlockKind.Backpack:
                    owned = have.PackLevel >= unlock.Level;
                    for (int l = have.PackLevel + 1; l <= unlock.Level; l++)
                    {
                        if (!have.PackStep(l, out int step, out int gate)) return default;
                        price += step;
                        contracts = Math.Max(contracts, gate);
                    }
                    break;
                default: return default;
            }
            if (owned) return new SavingsGoal(GoalState.Owned, 0, have.Credits, contracts);
            // Free things are not saved for.
            if (price <= 0) return default;
            if (have.Contracts < contracts) return new SavingsGoal(GoalState.Locked, price, have.Credits, contracts);
            long missing = material == MaterialId.None ? 0 : delivery - have.Delivered(material);
            if (missing > 0) return new SavingsGoal(GoalState.Delivery, price, have.Credits, contracts, material, missing);
            return new SavingsGoal(have.Credits >= price ? GoalState.Affordable : GoalState.Saving, price, have.Credits, contracts);
        }

        /// <summary>A skill with the levels before it and the first level of what it builds on.</summary>
        private static void AddSkill(int node, int level, IGoalHoldings have, ref long price, ref int contracts)
        {
            var spec = SkillCatalog.Nodes[node];
            if (spec.Requires >= 0 && have.SkillLevel(spec.Requires) < 1) AddSkill(spec.Requires, 1, have, ref price, ref contracts);
            for (int l = have.SkillLevel(node) + 1; l <= level; l++)
            {
                price += spec.Prices[l - 1];
                contracts = Math.Max(contracts, spec.ContractsFor(l));
            }
        }
    }
}
