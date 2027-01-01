using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>The purse and the belongings of the player at this machine, read live from the game.</summary>
    public sealed class GoalHoldings : IGoalHoldings
    {
        private readonly EarthMining mining;
        public GoalHoldings(EarthMining owner) => mining = owner;

        private EarthFreight Freight => mining.Elevator.Freight;
        public long Credits => Freight.Credits;
        public int Contracts => Freight.CompletedContracts;
        public long Delivered(MaterialId material) => Freight.Delivered(material) / HarvestInventory.CubicMetre;
        public bool OwnsTool(MiningTool tool) => mining.Equipment.Tools.Owns(tool);
        public int ToolStage(MiningTool tool) => mining.Equipment.Tools.Level(tool);
        public int ScannerLevel => mining.Equipment.Tools.ScannerLevel;
        public bool OwnsVehicle(VehicleKind kind) => mining.Vehicles != null && mining.Vehicles.Owned(kind);
        public int VehicleStage(VehicleKind kind) => mining.Vehicles != null ? mining.Vehicles.Level(kind) : 0;
        public int Licence(string line) => mining.Licenses != null ? mining.Licenses.Level(line) : 0;
        public int SkillLevel(int node) => mining.Equipment.Upgrades.Skills.Level(node);
        public int PackLevel => mining.Equipment.Upgrades.Level(UpgradeAxis.Capacity);

        public bool PackStep(int level, out int price, out int contracts)
        {
            var catalog = mining.Equipment.UpgradeCatalog;
            bool there = level >= 0 && level <= catalog.MaxLevel(UpgradeAxis.Capacity);
            var step = there ? catalog.Step(UpgradeAxis.Capacity, level) : default;
            price = step.Price;
            contracts = step.RequiredContracts;
            return there;
        }

        public int Standing(string id)
        {
            switch (id)
            {
                case GoalKey.Dynamite: return mining.Equipment.Consumables.Count(ConsumableKind.Dynamite);
                case "robot": return mining.RobotCount(RobotFleet.Precision);
                case "sweeper": return mining.RobotCount(RobotFleet.Sweeper);
                case "giant": return mining.RobotCount(RobotFleet.Giant);
                case "hopper": return Nodes(true);
                case "mast": return Nodes(false);
            }
            // Grid buildings, and the devices with a count of their own (chains, hover nodes).
            return mining.Buildings && Buildings.BuildingCatalog.TryGet(id, out var entry) ? mining.Buildings.CountOf(entry) : 0;
        }

        private int Nodes(bool funnels)
        {
            var lines = mining.Beams ? mining.Beams.Lines : null;
            int count = 0;
            for (int i = 0; lines != null && i < lines.Count; i++)
            {
                int first = lines[i].NodeCount > 0 && lines[i].IsFunnel(0) ? 1 : 0;
                count += funnels ? first : lines[i].NodeCount - first;
            }
            return count;
        }
    }

    /// <summary>
    /// The key "Anheften" of a card in a menu: pins what the card sells as the savings goal of this player, a second press
    /// takes it off. Built once with the card, bound to its content whenever the card is written:
    /// <code>pin = SavingsGoalPin.Button(card, mining, x, y, w);   …   pin.Bind(new StageUnlock(UnlockKind.Vehicle, (int)kind, 0));</code>
    /// It hides itself for things that cannot be saved for (owned, free, no price). Its star is lit while the thing is
    /// pinned; <see cref="Star"/> makes a key of the star alone for a card without room for the words.
    /// </summary>
    public sealed class SavingsGoalPin
    {
        public const string ObjectName = "Anheften";
        /// <summary>Width that star and words need in both languages.</summary>
        public const float Width = 138;

        private readonly CasingKey key;
        private readonly GoalHoldings holdings;
        private readonly float width, height;
        private readonly bool starOnly;
        private StageUnlock unlock;
        /// <summary>Key of <see cref="unlock"/> (null = nothing bound yet), and the same while it can be pinned, else empty.</summary>
        private string name, goal = string.Empty;

        private SavingsGoalPin(RectTransform parent, EarthMining mining, float x, float y, float w, float h, float size, bool star)
        {
            holdings = new GoalHoldings(mining);
            width = w;
            height = h;
            starOnly = star;
            key = CasingControls.Key(parent, ObjectName, x, y, w, h, Toggle, KeyLook.Plain, ButtonVoice.Pick, size);
        }

        /// <summary>The key itself (navigation, tests).</summary>
        public CasingKey Key => key;
        /// <summary>What is bound can be pinned, so the key is there.</summary>
        public bool Shown => goal.Length > 0;
        /// <summary>Called after a press: a screen with several of these keys writes the others anew.</summary>
        public System.Action Changed;

        public static SavingsGoalPin Button(RectTransform parent, EarthMining mining, float x, float y, float w = Width,
            float h = CasingKit.KeyHeight, float size = 14) => new SavingsGoalPin(parent, mining, x, y, w, h, size, false);

        /// <summary>The star without the words.</summary>
        public static SavingsGoalPin Star(RectTransform parent, EarthMining mining, float x, float y, float w, float h) =>
            new SavingsGoalPin(parent, mining, x, y, w, h, 14, true);

        /// <summary>Shows the key for this thing. Call it whenever the card is written; it changes nothing when nothing changed.</summary>
        public void Bind(in StageUnlock content)
        {
            // The name is a new string: made once per thing, not with every writing of the card.
            if (name == null || unlock.Kind != content.Kind || unlock.Index != content.Index || unlock.Level != content.Level || unlock.Id != content.Id)
                name = GoalKey.Of(content);
            unlock = content;
            goal = SavingsGoal.Of(content, holdings, StandingOf(content)).Pinnable ? name : string.Empty;
            Write();
        }

        /// <summary>Nothing to save for here: the key goes.</summary>
        public void Hide()
        {
            goal = string.Empty;
            Write();
        }

        /// <summary>The key was pressed by other means than the pointer or the focus (a key of its own).</summary>
        public void Press()
        {
            if (Shown) key.Button.onClick.Invoke();
        }

        /// <summary>A building of the catalogue (level 0) or a further stage of it, as something to bind.</summary>
        public static StageUnlock Building(string id, int level = 0)
        {
            var entries = Buildings.BuildingCatalog.Entries;
            int index = 0;
            for (int i = 0; i < entries.Count; i++) if (entries[i].Id == id) index = i;
            return new StageUnlock(level > 0 ? UnlockKind.BuildingTier : UnlockKind.Building, index, level, id);
        }

        /// <summary>Whether this thing is the pinned goal.</summary>
        public static bool IsPinned(in StageUnlock content)
        {
            string wanted = GoalKey.Of(content);
            return wanted.Length > 0 && LogbookMemory.Current.Page.goal == wanted;
        }

        private void Write()
        {
            key.Show(goal.Length > 0);
            if (goal.Length == 0) return;
            bool pinned = LogbookMemory.Current.Page.goal == goal;
            if (!starOnly) key.SetText(Localization.Text(pinned ? "goal.pinned" : "goal.pin"));
            key.SetSymbol(IconKit.Get(Icon.Star, pinned ? CasingKit.Primary : CasingKit.Cream));
            if (!starOnly) return;
            // Without a word the star stands in the middle, above the lower lip of the key.
            var star = key.Symbol.rectTransform;
            star.anchoredPosition = new Vector2((width - star.sizeDelta.x) * .5f, -(height - 3 - star.sizeDelta.y) * .5f);
        }

        private void Toggle()
        {
            if (goal.Length == 0) return;
            var memory = LogbookMemory.Current;
            bool off = memory.Page.goal == goal;
            memory.Page.goal = off ? string.Empty : goal;
            memory.Page.goalBase = off ? 0 : StandingOf(unlock);
            memory.Save();
            Write();
            Changed?.Invoke();
        }

        private int StandingOf(in StageUnlock content) =>
            content.Kind == UnlockKind.Building ? holdings.Standing(content.Id)
            : content.Kind == UnlockKind.Explosive ? holdings.Standing(GoalKey.Dynamite) : 0;

        /// <summary>Line of the next-step card: "Laserpickel · noch 1 200 Credits".</summary>
        public static string Line(in StageUnlock content, in SavingsGoal goal)
        {
            string name = StageUnlocks.Name(content);
            switch (goal.State)
            {
                case GoalState.Locked: return Localization.Format("goal.locked", name, goal.Contracts);
                case GoalState.Delivery: return Localization.Format("goal.delivery", name, Localization.Number(goal.MissingDelivery), goal.Material.Name());
                case GoalState.Affordable: return Localization.Format("goal.affordable", name);
                default: return Localization.Format("goal.missing", name, Localization.Number(goal.Missing));
            }
        }
    }
}
