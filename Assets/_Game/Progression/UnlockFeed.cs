using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Progression
{
    /// <summary>Order of the cards of a stage: the prize, what is new, what the next stage needs, what works from now on, the rest.</summary>
    public enum UnlockGroup
    {
        /// <summary>The one thing the stage was played for (<see cref="StagePrize"/>).</summary>
        Prize = 0,
        /// <summary>A new tool, vehicle, building, licence or part of the kit.</summary>
        Thing = 1,
        /// <summary>A new material or the next share of the sea.</summary>
        Supply = 2,
        /// <summary>Something that works from now on: hardness, junctions, limits, chains per port, a new skill.</summary>
        Ability = 3,
        /// <summary>Furniture.</summary>
        Comfort = 4,
        /// <summary>Further stages of things that stood open before, on one card.</summary>
        Upgrades = 5
    }

    /// <summary>Where the player finds an unlock.</summary>
    public enum UnlockPlace
    {
        None = 0, BuildPlan, ToolWall, UpgradeRoom, Workshop, Skills, Cannon
    }

    /// <summary>One card of the feed: a single unlock, or several of a kind together (<see cref="Count"/> &gt; 1).</summary>
    public readonly struct UnlockCard
    {
        /// <summary>The unlock; of a collective card the first one (picture).</summary>
        public readonly StageUnlock Unlock;
        public readonly UnlockGroup Group;
        public readonly int Count;

        public UnlockCard(in StageUnlock unlock, UnlockGroup group, int count = 1)
        {
            Unlock = unlock;
            Group = group;
            Count = count;
        }

        /// <summary>The parts of the construction kit on one card.</summary>
        public bool IsKit => Count > 1 && Unlock.Kind == UnlockKind.Module;
    }

    /// <summary>
    /// What a finished stage brought, in the order it is told: at most a handful of cards, each with a stable key and the
    /// place where the thing is found. Derived from <see cref="StageUnlocks.Collect"/>, so host, guest and the preview of
    /// the running stage say the same. Pure.
    /// <para>The keys are written down by <see cref="UnlockMemory"/>: "tool:ResonanceFork", "tool:Scanner",
    /// "tool:Dynamite", "vehicle:Leviathan", "build:giant" (parts of the kit too), "beam:2", and for further stages the key
    /// of the thing plus its stage: "tool:Drill:2", "vehicle:HoverBike:1", "build:buffer:1", "skill:move.dash:1", "pack:4".</para>
    /// </summary>
    public static class UnlockFeed
    {
        /// <summary>From this many parts on the construction kit is one card.</summary>
        private const int KitFrom = 3;

        public const string ScannerKey = "tool:Scanner", DynamiteKey = "tool:Dynamite", PackKey = "pack", BeamKey = "beam";

        private static readonly string[] toolKeys = Keys<MiningTool>("tool:");
        private static readonly string[] vehicleKeys = Keys<VehicleKind>("vehicle:");
        private static readonly Dictionary<string, string> buildKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> skillKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly List<StageUnlock> found = new List<StageUnlock>();

        private static string[] Keys<T>(string head) where T : Enum
        {
            string[] names = Enum.GetNames(typeof(T));
            for (int i = 0; i < names.Length; i++) names[i] = head + names[i];
            return names;
        }

        /// <summary>Key of a hand tool ("tool:ResonanceFork"). No allocation.</summary>
        public static string ToolKey(MiningTool tool) => toolKeys[(int)tool];
        /// <summary>Key of a vehicle ("vehicle:Leviathan"). No allocation.</summary>
        public static string VehicleKey(VehicleKind kind) => vehicleKeys[(int)kind];
        /// <summary>Key of a card of the build plan ("build:giant"), building or part of the kit. Allocates once per id.</summary>
        public static string BuildKey(string id) => Cached(buildKeys, "build:", id);
        /// <summary>Key of a skill node ("skill:move.dash"). Allocates once per id.</summary>
        public static string SkillKey(string id) => Cached(skillKeys, "skill:", id);

        private static string Cached(Dictionary<string, string> cache, string head, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!cache.TryGetValue(id, out string key)) cache[id] = key = head + id;
            return key;
        }

        /// <summary>Stable key of an unlock; rules that need no visit have one too, so every card can be told apart.</summary>
        public static string Key(in StageUnlock unlock)
        {
            switch (unlock.Kind)
            {
                case UnlockKind.Tool: return ToolKey((MiningTool)unlock.Index);
                case UnlockKind.ToolStage: return ToolKey((MiningTool)unlock.Index) + ":" + unlock.Level;
                case UnlockKind.Scanner: return ScannerKey;
                case UnlockKind.Explosive: return DynamiteKey;
                case UnlockKind.Vehicle: return VehicleKey((VehicleKind)unlock.Index);
                case UnlockKind.VehicleStage: return VehicleKey((VehicleKind)unlock.Index) + ":" + unlock.Level;
                case UnlockKind.Building:
                case UnlockKind.Module: return BuildKey(unlock.Id);
                case UnlockKind.BuildingTier: return BuildKey(unlock.Id) + ":" + unlock.Level;
                case UnlockKind.BeamLicence: return BeamKey + ":" + unlock.Level;
                case UnlockKind.Skill: return SkillKey(unlock.Id) + ":" + unlock.Level;
                case UnlockKind.Backpack: return PackKey + ":" + unlock.Level;
                case UnlockKind.Hardness: return "rule:hardness:" + unlock.Level;
                case UnlockKind.Junction: return "rule:junction";
                case UnlockKind.Extra: return "rule:more:" + unlock.Id;
                case UnlockKind.PortLines: return "rule:lines:" + unlock.Level;
                case UnlockKind.Material: return "material:" + (Mining.MaterialId)unlock.Index;
                default: return "rule:sea:" + unlock.Level;
            }
        }

        /// <summary>Whether a menu shows the unlock on a card of its own, so that it can carry the word "new" there.</summary>
        public static bool HasCard(UnlockKind kind) => kind <= UnlockKind.Backpack;

        public static UnlockPlace Place(UnlockKind kind)
        {
            switch (kind)
            {
                case UnlockKind.Tool:
                case UnlockKind.Scanner:
                case UnlockKind.Explosive: return UnlockPlace.ToolWall;
                case UnlockKind.ToolStage:
                case UnlockKind.VehicleStage:
                case UnlockKind.BuildingTier:
                case UnlockKind.BeamLicence:
                case UnlockKind.Backpack: return UnlockPlace.UpgradeRoom;
                case UnlockKind.Vehicle: return UnlockPlace.Workshop;
                case UnlockKind.Building:
                case UnlockKind.Module:
                case UnlockKind.Extra: return UnlockPlace.BuildPlan;
                case UnlockKind.Skill: return UnlockPlace.Skills;
                case UnlockKind.PortLines:
                case UnlockKind.Material: return UnlockPlace.Cannon;
                default: return UnlockPlace.None;
            }
        }

        public static UnlockGroup GroupOf(int completed, in StageUnlock unlock)
        {
            if (StagePrize.Is(completed, unlock)) return UnlockGroup.Prize;
            if (unlock.IsFurniture) return UnlockGroup.Comfort;
            if (unlock.IsNewThing) return UnlockGroup.Thing;
            switch (unlock.Kind)
            {
                case UnlockKind.Material:
                case UnlockKind.Sea: return UnlockGroup.Supply;
                case UnlockKind.Hardness:
                case UnlockKind.Junction:
                case UnlockKind.Extra:
                case UnlockKind.PortLines: return UnlockGroup.Ability;
                // The first level of a skill is a skill the crew did not have.
                case UnlockKind.Skill: return unlock.Level <= 1 ? UnlockGroup.Ability : UnlockGroup.Upgrades;
                default: return UnlockGroup.Upgrades;
            }
        }

        /// <summary>
        /// Fills <paramref name="into"/> (cleared first) with the cards of stage <paramref name="completed"/>, in the order
        /// of <see cref="UnlockGroup"/>. Backpack sizes and materials only with their catalogues.
        /// </summary>
        public static void Build(int completed, List<UnlockCard> into, UpgradeCatalog packs = null, FreightProgram program = null)
        {
            if (into == null) return;
            into.Clear();
            found.Clear();
            StageUnlocks.Collect(completed, found, packs, program);
            for (var group = UnlockGroup.Prize; group < UnlockGroup.Upgrades; group++)
            {
                int parts = 0, firstPart = -1;
                for (int i = 0; i < found.Count; i++)
                {
                    if (GroupOf(completed, found[i]) != group) continue;
                    if (found[i].Kind == UnlockKind.Module && group == UnlockGroup.Thing)
                    {
                        if (parts++ == 0) firstPart = i;
                        continue;
                    }
                    into.Add(new UnlockCard(found[i], group));
                }
                if (parts >= KitFrom) into.Add(new UnlockCard(found[firstPart], group, parts));
                else
                    for (int i = 0; i < found.Count && parts > 0; i++)
                        if (found[i].Kind == UnlockKind.Module && GroupOf(completed, found[i]) == group)
                            into.Add(new UnlockCard(found[i], group));
            }
            int upgrades = 0, first = -1;
            for (int i = 0; i < found.Count; i++)
                if (GroupOf(completed, found[i]) == UnlockGroup.Upgrades && upgrades++ == 0) first = i;
            if (upgrades > 0) into.Add(new UnlockCard(found[first], UnlockGroup.Upgrades, upgrades));
        }

        /// <summary>Title of a card in the current language.</summary>
        public static string Name(in UnlockCard card)
        {
            if (card.Count <= 1) return StageUnlocks.Name(card.Unlock);
            return UI.Localization.Format(card.IsKit ? "unlock.kit" : "unlock.upgrades", card.Count);
        }

        /// <summary>Second line of a card: where the thing is found, or that it simply works from now on.</summary>
        public static string Where(in UnlockCard card)
        {
            // Stages of several kinds are sold at several desks of the same room; skills are the exception and stay unnamed.
            var place = card.Group == UnlockGroup.Upgrades && card.Count > 1 ? UnlockPlace.UpgradeRoom : Place(card.Unlock.Kind);
            return UI.Localization.Text(PlaceKey(place));
        }

        public static string PlaceKey(UnlockPlace place)
        {
            switch (place)
            {
                case UnlockPlace.BuildPlan: return "unlock.at.plan";
                case UnlockPlace.ToolWall: return "unlock.at.wall";
                case UnlockPlace.UpgradeRoom: return "unlock.at.upgrades";
                case UnlockPlace.Workshop: return "unlock.at.workshop";
                case UnlockPlace.Skills: return "unlock.at.skills";
                case UnlockPlace.Cannon: return "unlock.at.cannon";
                default: return "unlock.at.once";
            }
        }
    }
}
