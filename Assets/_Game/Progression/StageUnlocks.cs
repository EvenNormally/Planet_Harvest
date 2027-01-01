using System.Collections.Generic;
using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression.Balancing;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Progression
{
    /// <summary>What a stage of the cannon opens (append only: the numbers are the order of the declaration).</summary>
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
        Skill = 9,
        /// <summary>A part of the construction kit (<see cref="StageUnlock.Id"/> = part id).</summary>
        Module = 10,
        /// <summary>A backpack size (<see cref="StageUnlock.Level"/> = level, <see cref="StageUnlock.Index"/> = its room in m³).</summary>
        Backpack = 11,
        /// <summary>A hardness class that can be dug from now on (<see cref="StageUnlock.Level"/>).</summary>
        Hardness = 12,
        /// <summary>Masts may become junctions.</summary>
        Junction = 13,
        /// <summary>More copies of a building may stand (<see cref="StageUnlock.Level"/> = the new limit).</summary>
        Extra = 14,
        /// <summary>More chains end at one port of the cannon (<see cref="StageUnlock.Level"/> = how many).</summary>
        PortLines = 15,
        /// <summary>A material the next stage asks for (<see cref="StageUnlock.Index"/> = <see cref="MaterialId"/>).</summary>
        Material = 16,
        /// <summary>The next share of the sea may be pumped (<see cref="StageUnlock.Level"/> = 1 … 3).</summary>
        Sea = 17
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
                                  Kind == UnlockKind.Vehicle || Kind == UnlockKind.Building || Kind == UnlockKind.BeamLicence ||
                                  Kind == UnlockKind.Module;

        /// <summary>A new card of the build plan: a building, a device or a part of the kit.</summary>
        public bool IsBuildCard => Kind == UnlockKind.Building || Kind == UnlockKind.Module;

        /// <summary>Furniture: nice to have, never the reason to finish a stage.</summary>
        public bool IsFurniture => Kind == UnlockKind.Building && BuildingCatalog.Entries[Index].Category == BuildingCategory.Furnishing;
    }

    /// <summary>
    /// The one thing each stage is played for: it is named first, on the stage bar as well as in the reveal. Only the
    /// choice stands here; that the stage really opens it follows from the catalogues (StageUnlocksTests).
    /// </summary>
    public static class StagePrize
    {
        private static readonly (UnlockKind kind, int index, string id)[] Prizes =
        {
            (UnlockKind.Building, 0, "route"),
            (UnlockKind.Tool, (int)MiningTool.ProspectingPick, null),
            (UnlockKind.Tool, (int)MiningTool.SuctionTrunk, null),
            (UnlockKind.Building, 0, "workshop"),
            (UnlockKind.Building, 0, "floatpump"),
            (UnlockKind.Building, 0, "robot"),
            (UnlockKind.Vehicle, (int)VehicleKind.CrystalCrawler, null),
            (UnlockKind.Vehicle, (int)VehicleKind.BucketWheel, null),
            (UnlockKind.Building, 0, "suctiontower"),
            (UnlockKind.Tool, (int)MiningTool.SingularityLauncher, null),
            (UnlockKind.Building, 0, "hovernode"),
            (UnlockKind.Vehicle, (int)VehicleKind.Leviathan, null)
        };

        public static int Count => Prizes.Length;

        /// <summary>Whether <paramref name="unlock"/> is the main prize of stage <paramref name="completed"/>.</summary>
        public static bool Is(int completed, in StageUnlock unlock)
        {
            if (completed < 1 || completed > Prizes.Length) return false;
            var prize = Prizes[completed - 1];
            return unlock.Kind == prize.kind && (prize.id != null ? unlock.Id == prize.id : unlock.Index == prize.index);
        }
    }

    /// <summary>
    /// What each stage of the cannon unlocks, derived from the catalogues that hold the thresholds (hand tools, scanner,
    /// dynamite, vehicles, buildings, beam licences, skills, construction kit) and from the rules that grow with the stages
    /// (hardness, junctions, limits, chains per port, the sea): no second table (ENTSCHEIDUNGEN.md #488). The stage bar of the
    /// HUD and <see cref="UnlockFeed"/> read it. Pure; backpack sizes and materials live in assets, so only a caller that
    /// has them gets them listed.
    /// </summary>
    public static class StageUnlocks
    {
        /// <summary>
        /// Appends what becomes available when <paramref name="completed"/> stages are done (1 = after the landing
        /// contract). New things first, in catalogue order, then stages and tiers.
        /// </summary>
        /// <param name="packs">Backpack sizes of the game (<c>ToolUpgrades.asset</c>); null leaves them out.</param>
        /// <param name="program">Contracts of the game, for the materials of the next stage; null leaves them out.</param>
        public static void Collect(int completed, List<StageUnlock> into, UpgradeCatalog packs = null, FreightProgram program = null)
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
            var modules = ConstructionCatalog.Entries;
            for (int i = 0; i < modules.Count; i++)
                if (modules[i].UnlockContracts == completed)
                    into.Add(new StageUnlock(UnlockKind.Module, i, 0, modules[i].Id));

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
            if (packs != null)
                for (int level = 1; level <= packs.MaxLevel(UpgradeAxis.Capacity); level++)
                {
                    var step = packs.Step(UpgradeAxis.Capacity, level);
                    if (step.RequiredContracts == completed) into.Add(new StageUnlock(UnlockKind.Backpack, (int)step.Value, level));
                }
            CollectRules(completed, into);
            if (program != null)
                foreach (var spec in program.Materials)
                    if (MaterialUnlocks.Stage(program, spec.Id) == completed)
                        into.Add(new StageUnlock(UnlockKind.Material, (int)spec.Id, 0));
        }

        /// <summary>What grows with the stages without being bought: hardness classes, junctions, limits, chains per port, the sea.</summary>
        private static void CollectRules(int completed, List<StageUnlock> into)
        {
            for (int hardness = 1; hardness <= HighestHardness; hardness++)
                if (ProgressionBalance.MinimumContracts(hardness) == completed)
                    into.Add(new StageUnlock(UnlockKind.Hardness, 0, hardness));
            if (BeamNetwork.JunctionContracts == completed) into.Add(new StageUnlock(UnlockKind.Junction, 0, 0));
            var entries = BuildingCatalog.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                // Only for what stood open before: the first one of its kind is the news of its own stage.
                if (!Listed(entries[i]) || entries[i].UnlockContracts(0) >= completed) continue;
                int now = BuildingCatalog.Limit(entries[i], completed, -1);
                if (now > BuildingCatalog.Limit(entries[i], completed - 1, -1))
                    into.Add(new StageUnlock(UnlockKind.Extra, i, now, entries[i].Id));
            }
            int lines = LogisticsTiers.LinesPerPort(completed);
            if (lines > LogisticsTiers.LinesPerPort(completed - 1)) into.Add(new StageUnlock(UnlockKind.PortLines, 0, lines));
            // The sea stage that runs from now on may draw its share.
            if (completed < StageGate.Ids.Length)
                for (int s = 0; s < SeaPlan.StageIds.Length; s++)
                    if (SeaPlan.StageIds[s] == StageGate.Ids[completed]) into.Add(new StageUnlock(UnlockKind.Sea, 0, s + 1));
        }

        /// <summary>Hardest rock of the planet: the core shell.</summary>
        private const int HighestHardness = 5;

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
            foreach (var module in ConstructionCatalog.Entries) highest = System.Math.Max(highest, module.UnlockContracts);
            for (int hardness = 1; hardness <= HighestHardness; hardness++)
                highest = System.Math.Max(highest, ProgressionBalance.MinimumContracts(hardness));
            return System.Math.Max(highest, BeamNetwork.JunctionContracts);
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
                case UnlockKind.Building:
                    return UI.Localization.Text(unlock.Id == "route" ? "unlock.route" : BuildingCatalog.Entries[unlock.Index].NameKey);
                case UnlockKind.BuildingTier:
                    return UI.Localization.Format("unlock.stage", UI.Localization.Text(BuildingCatalog.Entries[unlock.Index].NameKey),
                        unlock.Level + 1);
                case UnlockKind.BeamLicence:
                    return UI.Localization.Format("unlock.beam", BeamTiers.Numeral(unlock.Level));
                case UnlockKind.Module: return UI.Localization.Text(ConstructionCatalog.Entries[unlock.Index].NameKey);
                case UnlockKind.Backpack: return UI.Localization.Format("unlock.pack", UI.Localization.Number(unlock.Index));
                case UnlockKind.Hardness: return UI.Localization.Format("unlock.hardness", unlock.Level);
                case UnlockKind.Junction: return UI.Localization.Text("beam.junction");
                case UnlockKind.Extra:
                    return UI.Localization.Format("unlock.extra", UI.Localization.Text(BuildingCatalog.Entries[unlock.Index].NameKey), unlock.Level);
                case UnlockKind.PortLines: return UI.Localization.Format("unlock.lines", unlock.Level);
                case UnlockKind.Material: return ((MaterialId)unlock.Index).Name();
                case UnlockKind.Sea: return UI.Localization.Format("unlock.sea", unlock.Level, SeaPlan.StageIds.Length);
                default: return UI.Localization.Text("skill." + unlock.Id);
            }
        }

        private static readonly List<UnlockCard> scratch = new List<UnlockCard>();
        private static readonly StringBuilder text = new StringBuilder(160);

        /// <summary>Name of the first card of a stage, its main prize; empty behind the last stage.</summary>
        public static string PrizeName(int completed)
        {
            UnlockFeed.Build(completed, scratch);
            return scratch.Count > 0 ? UnlockFeed.Name(scratch[0]) : string.Empty;
        }

        /// <summary>
        /// One line for the stage bar: the main prize first (<see cref="StagePrize"/>), then further new things, at most
        /// <paramref name="most"/> names, then "+n" for the other cards of the reveal. Empty when the stage unlocks nothing.
        /// </summary>
        public static string Headline(int completed, int most = 3)
        {
            UnlockFeed.Build(completed, scratch);
            if (scratch.Count == 0) return string.Empty;
            text.Clear();
            int named = 0;
            for (int i = 0; i < scratch.Count && named < most; i++)
            {
                // A stage without a new thing names its first card instead.
                if (scratch[i].Group > UnlockGroup.Thing && named > 0) break;
                if (named > 0) text.Append(", ");
                text.Append(UnlockFeed.Name(scratch[i]));
                named++;
            }
            int rest = scratch.Count - named;
            if (rest > 0) text.Append(" +").Append(rest);
            return text.ToString();
        }
    }
}
