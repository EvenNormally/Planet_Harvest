using System.Collections.Generic;
using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Progression
{
    /// <summary>What a stage of the cannon puts on sale.</summary>
    public enum UnlockKind
    {
        /// <summary>A hand tool (<see cref="StageUnlock.Index"/> = <see cref="MiningTool"/>).</summary>
        Tool = 0,
        /// <summary>A further stage of a hand tool (<see cref="StageUnlock.Level"/> = the stage).</summary>
        ToolStage = 1,
        Scanner = 2,
        Explosive = 3,
        /// <summary>A vehicle (<see cref="StageUnlock.Index"/> = <see cref="VehicleKind"/>).</summary>
        Vehicle = 4,
        VehicleStage = 5,
        /// <summary>A building or device (<see cref="StageUnlock.Id"/> = catalogue id).</summary>
        Building = 6,
        BuildingTier = 7,
        /// <summary>A tractor beam licence (<see cref="StageUnlock.Level"/> = tier).</summary>
        BeamLicence = 8,
        /// <summary>A level of a skill (<see cref="StageUnlock.Id"/> = node id).</summary>
        Skill = 9
    }

    public readonly struct StageUnlock
    {
        public readonly UnlockKind Kind;
        public readonly int Index, Level;
        public readonly string Id;

        public StageUnlock(UnlockKind kind, int index, int level, string id = null)
        {
            Kind = kind;
            Index = index;
            Level = level;
            Id = id;
        }

        /// <summary>True for what a player buys as a new thing; stages and tiers of things are the rest.</summary>
        public bool IsNewThing => Kind == UnlockKind.Tool || Kind == UnlockKind.Scanner || Kind == UnlockKind.Explosive ||
                                  Kind == UnlockKind.Vehicle || Kind == UnlockKind.Building || Kind == UnlockKind.BeamLicence;
    }

    /// <summary>
    /// What each stage of the cannon unlocks, derived from the catalogues that hold the thresholds (hand tools, scanner,
    /// dynamite, vehicles, buildings, beam licences, skills): no second table (ENTSCHEIDUNGEN.md #488). The stage bar of
    /// the HUD and the tool room of the station read it. Pure; the backpack tiers live in an asset and are added by the
    /// caller that has it.
    /// </summary>
    public static class StageUnlocks
    {
        /// <summary>
        /// Appends what becomes available when <paramref name="completed"/> stages are done (1 = after the landing
        /// contract). New things first, in catalogue order, then stages and tiers.
        /// </summary>
        public static void Collect(int completed, List<StageUnlock> into)
        {
            if (into == null || completed < 1) return;
            for (int t = 0; t < HandToolCatalog.ToolCount; t++)
                if (HandToolCatalog.Stage((MiningTool)t, 0).RequiredContracts == completed)
                    into.Add(new StageUnlock(UnlockKind.Tool, t, 0));
            if (HandToolCatalog.ScannerUnlockContracts == completed) into.Add(new StageUnlock(UnlockKind.Scanner, 0, 0));
            if (Consumables.DynamiteContracts == completed) into.Add(new StageUnlock(UnlockKind.Explosive, 0, 0));
            for (int v = 0; v < VehicleBay.Count; v++)
                if (VehicleBay.Spec((VehicleKind)v).RequiredContracts == completed)
                    into.Add(new StageUnlock(UnlockKind.Vehicle, v, 0));
            for (int tier = 1; tier <= BeamTiers.Highest; tier++)
                if (BeamTiers.LicenseContracts(tier) == completed) into.Add(new StageUnlock(UnlockKind.BeamLicence, 0, tier));
            var entries = BuildingCatalog.Entries;
            for (int i = 0; i < entries.Count; i++)
                if (Listed(entries[i]) && entries[i].UnlockContracts(0) == completed)
                    into.Add(new StageUnlock(UnlockKind.Building, i, 0, entries[i].Id));

            for (int t = 0; t < HandToolCatalog.ToolCount; t++)
            for (int s = 1; s < HandToolCatalog.StageCount; s++)
            {
                int needs = HandToolCatalog.Stage((MiningTool)t, s).RequiredContracts;
                // A stage is news of this gate only where the stage before it was open earlier.
                if (needs == completed && HandToolCatalog.Stage((MiningTool)t, s - 1).RequiredContracts < completed)
                    into.Add(new StageUnlock(UnlockKind.ToolStage, t, s));
            }
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                var kind = (VehicleKind)v;
                int before = VehicleBay.Spec(kind).RequiredContracts;
                for (int s = 1; s <= VehicleUpgrades.MaxLevel(kind); s++)
                {
                    int needs = System.Math.Max(before, VehicleUpgrades.Stage(kind, s).RequiredContracts);
                    if (needs == completed && before < completed) into.Add(new StageUnlock(UnlockKind.VehicleStage, v, s));
                    before = needs;
                }
            }
            for (int i = 0; i < entries.Count; i++)
            {
                if (!Listed(entries[i]) || IsBeamPart(entries[i])) continue;
                for (int level = 1; level < entries[i].Tiers; level++)
                    if (entries[i].UnlockContracts(level) == completed && entries[i].UnlockContracts(level - 1) < completed)
                        into.Add(new StageUnlock(UnlockKind.BuildingTier, i, level, entries[i].Id));
            }
            var nodes = SkillCatalog.Nodes;
            for (int n = 0; n < nodes.Length; n++)
            {
                if (nodes[n].Retired || nodes[n].Contracts == null) continue;
                for (int level = 0; level < nodes[n].Contracts.Length; level++)
                    if (nodes[n].Contracts[level] == completed && (level == 0 || nodes[n].Contracts[level - 1] < completed))
                        into.Add(new StageUnlock(UnlockKind.Skill, n, level + 1, nodes[n].Id));
            }
        }

        /// <summary>Buildings a player can pick: no display-only entry, not the retired water funnel.</summary>
        private static bool Listed(BuildingEntry entry) => entry.Offered && entry.Tiers > 0;

        /// <summary>Masts and hoppers follow the beam licence, which is listed on its own.</summary>
        private static bool IsBeamPart(BuildingEntry entry) => entry.Id == "mast" || entry.Id == "hopper";

        /// <summary>Highest stage any catalogue asks for (must not exceed the number of stages).</summary>
        public static int HighestGate()
        {
            int highest = System.Math.Max(HandToolCatalog.ScannerUnlockContracts, Consumables.DynamiteContracts);
            for (int t = 0; t < HandToolCatalog.ToolCount; t++)
                highest = System.Math.Max(highest, HandToolCatalog.EffectiveContracts((MiningTool)t, HandToolCatalog.MaxStage));
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                var kind = (VehicleKind)v;
                highest = System.Math.Max(highest, VehicleBay.Spec(kind).RequiredContracts);
                for (int s = 1; s <= VehicleUpgrades.MaxLevel(kind); s++)
                    highest = System.Math.Max(highest, VehicleUpgrades.Stage(kind, s).RequiredContracts);
            }
            for (int tier = 1; tier <= BeamTiers.Highest; tier++) highest = System.Math.Max(highest, BeamTiers.LicenseContracts(tier));
            foreach (var entry in BuildingCatalog.Entries)
                for (int level = 0; level < entry.Tiers; level++) highest = System.Math.Max(highest, entry.UnlockContracts(level));
            foreach (var node in SkillCatalog.Nodes)
                if (!node.Retired && node.Contracts != null)
                    foreach (int contracts in node.Contracts) highest = System.Math.Max(highest, contracts);
            return highest;
        }

        /// <summary>Display name of an unlock in the current language.</summary>
        public static string Name(in StageUnlock unlock)
        {
            switch (unlock.Kind)
            {
                case UnlockKind.Tool: return MiningTools.Spec((MiningTool)unlock.Index).Name;
                case UnlockKind.ToolStage:
                    return UI.Localization.Format("unlock.stage", MiningTools.Spec((MiningTool)unlock.Index).Name, unlock.Level);
                case UnlockKind.Scanner: return UI.Localization.Text("bank.scanner");
                case UnlockKind.Explosive: return UI.Localization.Text("bank.dynamite");
                case UnlockKind.Vehicle: return VehicleBay.Spec((VehicleKind)unlock.Index).Name;
                case UnlockKind.VehicleStage:
                    return UI.Localization.Format("unlock.stage", VehicleBay.Spec((VehicleKind)unlock.Index).Name, unlock.Level);
                case UnlockKind.Building: return UI.Localization.Text(BuildingCatalog.Entries[unlock.Index].NameKey);
                case UnlockKind.BuildingTier:
                    return UI.Localization.Format("unlock.stage", UI.Localization.Text(BuildingCatalog.Entries[unlock.Index].NameKey),
                        unlock.Level + 1);
                case UnlockKind.BeamLicence:
                    return UI.Localization.Format("unlock.beam", BeamTiers.Numeral(unlock.Level));
                default: return UI.Localization.Text("skill." + unlock.Id);
            }
        }

        private static readonly List<StageUnlock> scratch = new List<StageUnlock>();
        private static readonly StringBuilder text = new StringBuilder(160);

        /// <summary>
        /// One line for the stage bar: the new things of the stage by name, at most <paramref name="most"/>, then
        /// "+n" for the rest (stages and tiers included). Empty when the stage unlocks nothing.
        /// </summary>
        public static string Headline(int completed, int most = 3)
        {
            scratch.Clear();
            Collect(completed, scratch);
            if (scratch.Count == 0) return string.Empty;
            text.Clear();
            int named = 0;
            for (int i = 0; i < scratch.Count && named < most; i++)
            {
                var unlock = scratch[i];
                if (!unlock.IsNewThing) continue;
                if (named > 0) text.Append(", ");
                text.Append(Name(unlock));
                named++;
            }
            // A stage of tiers only: name those instead.
            for (int i = 0; i < scratch.Count && named < most && named == 0; i++)
            {
                text.Append(Name(scratch[i]));
                named++;
            }
            int rest = scratch.Count - named;
            if (rest > 0) text.Append(" +").Append(rest);
            return text.ToString();
        }
    }
}
