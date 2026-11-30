using PlanetHarvest.Progression;

namespace PlanetHarvest.Player
{
    /// <summary>Hand tools. Values are save and network data (ownership bit per value): append only.</summary>
    public enum MiningTool { Pick, ProspectingPick, Drill, SuctionTrunk, PlasmaDrill, TwinRotorDrill }

    public readonly struct ToolSpec
    {
        private readonly string name, description;
        /// <summary>Display name in the current language (authored in German).</summary>
        public string Name => UI.Localization.Data(name);
        public string Description => UI.Localization.Data(description);
        public readonly int Price;
        public readonly float Reach, RepeatSeconds;
        /// <summary>Factor on the cut shape (before the radius upgrade).</summary>
        public readonly float CutScale;
        /// <summary>Contracts that must be fulfilled before the bank sells the tool.</summary>
        public readonly int RequiredContracts;

        public ToolSpec(string name, string description, int price, float reach, float repeatSeconds, float cutScale = 1,
            int requiredContracts = 0)
        {
            this.name = name;
            this.description = description;
            Price = price;
            Reach = reach;
            RepeatSeconds = repeatSeconds;
            CutScale = cutScale;
            RequiredContracts = requiredContracts;
        }
    }

    /// <summary>
    /// Tool tiers of the v2 Blender set: hand drill (T0), laser pick (T1 reach), drill glove (T1 continuous),
    /// suction trunk (T2, wide and close), plasma drill and twin-rotor drill (T3). All use the same mining core
    /// (DrillStroke); they differ in reach, rhythm and cut size.
    /// </summary>
    public sealed class MiningTools
    {
        private static readonly ToolSpec[] Catalog =
        {
            new ToolSpec("Handbohrer", "3 Bohrformen · 5 m Reichweite", 0, 5, .65f, 1f),
            new ToolSpec("Laserpickel", "Breiterer Schnitt · 8 m Reichweite", 20, 8, .46f, 1.2f),
            new ToolSpec("Bohrhandschuh", "Dauerabbau · 6 m", 50, 6, .24f, 1.45f),
            new ToolSpec("Saugrüssel", "Großer, naher Schnitt · 4 m", 90, 4, .3f, 1.75f, 4),
            new ToolSpec("Plasmabohrer", "Schnell und weit · 7 m", 160, 7, .18f, 1.6f, 6),
            new ToolSpec("Doppelrotor", "Höchstes Tempo · 6 m", 260, 6, .13f, 1.9f, 9),
        };
        private readonly bool[] owned = new bool[Catalog.Length];
        public MiningTool Active { get; private set; }
        public static int Count => Catalog.Length;
        /// <summary>Largest valid ownership bit mask.</summary>
        public static int AllOwned => (1 << Catalog.Length) - 1;
        public static ToolSpec Spec(MiningTool tool) => Catalog[(int)tool];
        public bool Owns(MiningTool tool) => owned[(int)tool];

        public MiningTools() => owned[0] = true;

        public int Ownership
        {
            get
            {
                int mask = 1;
                for (int i = 1; i < owned.Length; i++) if (owned[i]) mask |= 1 << i;
                return mask;
            }
        }

        public void Restore(int ownership, MiningTool active)
        {
            for (int i = 0; i < owned.Length; i++) owned[i] = (ownership & (1 << i)) != 0;
            owned[0] = true;
            Active = active;
        }

        /// <summary>True if the bank offers the tool already (enough contracts done).</summary>
        public static bool Unlocked(MiningTool tool, EarthFreight wallet) =>
            wallet != null && wallet.CompletedContracts >= Spec(tool).RequiredContracts;

        public bool Select(MiningTool tool, EarthFreight wallet, bool atShop)
        {
            if ((uint)tool >= (uint)Catalog.Length) return false;
            if (!Owns(tool))
            {
                if (!atShop || !Unlocked(tool, wallet) || !wallet.Spend(Spec(tool).Price)) return false;
                owned[(int)tool] = true;
            }
            Active = tool;
            return true;
        }
    }
}
