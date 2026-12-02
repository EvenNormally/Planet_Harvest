using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Player
{
    /// <summary>Hand tools. Values are save and network data (ownership bit per value): append only.</summary>
    public enum MiningTool
    {
        Pick, ProspectingPick, Drill, SuctionTrunk, PlasmaDrill, TwinRotorDrill,
        // Alien tools (ENTSCHEIDUNGEN.md #118): one host-checked excavation each.
        ResonanceFork, PlasmaLash, GravityGrapple, PhaseSplitter, NaniteSwarm, SingularityLauncher
    }

    /// <summary>How a tool removes terrain.</summary>
    public enum ToolAction
    {
        /// <summary>Small immediate cut (<see cref="DrillStroke"/>), profile chosen by the player.</summary>
        Stroke,
        /// <summary>Shaped excavation along the view through the shared scheduler.</summary>
        Excavate,
        /// <summary>Nanite swarm: the connected cells of the aimed material (<see cref="VeinJob"/>).</summary>
        Swarm,
        /// <summary>Thrown micro singularity: a sphere whose mass goes straight to orbit.</summary>
        Singularity
    }

    public readonly struct ToolSpec
    {
        private readonly string name, description;
        /// <summary>Display name in the current language (authored in German).</summary>
        public string Name => UI.Localization.Data(name);
        public string Description => UI.Localization.Data(description);
        public readonly int Price;
        /// <summary>Reach of the aim (m); the singularity's throw range.</summary>
        public readonly float Reach;
        /// <summary>Seconds between two uses (strokes, excavations, swarms, throws).</summary>
        public readonly float RepeatSeconds;
        /// <summary>Factor on the cut shape (before the radius upgrade).</summary>
        public readonly float CutScale;
        /// <summary>Contracts that must be fulfilled before the bank sells the tool.</summary>
        public readonly int RequiredContracts;
        public readonly ToolAction Action;
        /// <summary>Fixed cut shape of the alien tools (<see cref="DrillProfile.Bowl"/> for the stroke tools).</summary>
        public readonly DrillProfile Shape;
        /// <summary>Excavation: length along the view (m), radius at the contact and at the far end (m).</summary>
        public readonly float Length, RadiusNear, RadiusFar;
        /// <summary>Swarm: cells per swarm and pace (cells per second). Singularity: radius in <see cref="RadiusNear"/>.</summary>
        public readonly int Cells;
        public readonly float Pace;
        /// <summary>Delivery threshold before the bank sells the tool (orbit total of one material; not consumed).</summary>
        public readonly MaterialId DeliveredMaterial;
        public readonly long DeliveredCubicMetres;

        public ToolSpec(string name, string description, int price, float reach, float repeatSeconds, float cutScale = 1,
            int requiredContracts = 0)
            : this(name, description, price, reach, repeatSeconds, cutScale, requiredContracts, ToolAction.Stroke,
                DrillProfile.Bowl, 0, 0, 0) { }

        public ToolSpec(string name, string description, int price, float reach, float repeatSeconds, float cutScale,
            int requiredContracts, ToolAction action, DrillProfile shape, float length, float radiusNear, float radiusFar,
            int cells = 0, float pace = 0, MaterialId deliveredMaterial = MaterialId.None, long deliveredCubicMetres = 0)
        {
            this.name = name;
            this.description = description;
            Price = price;
            Reach = reach;
            RepeatSeconds = repeatSeconds;
            CutScale = cutScale;
            RequiredContracts = requiredContracts;
            Action = action;
            Shape = shape;
            Length = length;
            RadiusNear = radiusNear;
            RadiusFar = radiusFar;
            Cells = cells;
            Pace = pace;
            DeliveredMaterial = deliveredMaterial;
            DeliveredCubicMetres = deliveredCubicMetres;
        }

        public bool Alien => Action != ToolAction.Stroke;
    }

    /// <summary>
    /// Tool tiers: the v2 Blender set (hand drill T0 … twin-rotor drill T3, small strokes through <see cref="DrillStroke"/>)
    /// and six alien tools (ENTSCHEIDUNGEN.md #118), each one excavation with its own cut shape through the shared
    /// <see cref="ExcavationScheduler"/>. Alien tools have three levels (0–2) bought at the bank: size ×1.25 per level,
    /// the swarm doubles its cells.
    /// </summary>
    public sealed class MiningTools
    {
        public const int MaxLevel = 2;
        /// <summary>Price of a level as a multiple of the tool price (level 1, level 2).</summary>
        private static readonly int[] LevelPriceFactor = { 0, 3, 8 };

        private static readonly ToolSpec[] Catalog =
        {
            new ToolSpec("Handbohrer", "3 Bohrformen · 5 m Reichweite", 0, 5, .65f, 1f),
            new ToolSpec("Laserpickel", "Breiterer Schnitt · 8 m Reichweite", 20, 8, .46f, 1.2f),
            new ToolSpec("Bohrhandschuh", "Dauerabbau · 6 m", 50, 6, .24f, 1.45f),
            new ToolSpec("Saugrüssel", "Großer, naher Schnitt · 4 m", 90, 4, .3f, 1.75f, 4),
            new ToolSpec("Plasmabohrer", "Schnell und weit · 7 m", 160, 7, .18f, 1.6f, 6),
            new ToolSpec("Doppelrotor", "Höchstes Tempo · 6 m", 260, 6, .13f, 1.9f, 9),
            new ToolSpec("Resonanzgabel", "Schallkegel 9 m · spröder Fels weiter", 60, 9, 1f, 1, 2,
                ToolAction.Excavate, DrillProfile.Cone, 9, .8f, 3.2f),
            new ToolSpec("Plasma-Peitsche", "Schmaler Graben 16 m", 140, 16, .5f, 1, 3,
                ToolAction.Excavate, DrillProfile.Slot, 16, 1.1f, 1.1f),
            new ToolSpec("Gravitationsgreifer", "Hebt Pfropfen aus 18 m", 300, 18, 2f, 1, 5,
                ToolAction.Excavate, DrillProfile.Core, 9, 2.2f, 2.2f),
            new ToolSpec("Phasen-Zerleger", "Begehbarer Tunnel 12 m", 700, 12, 1.6f, 1, 8,
                ToolAction.Excavate, DrillProfile.Mill, 12, 3f, 3f),
            new ToolSpec("Nanit-Schwarm", "Frisst eine ganze Ader", 1800, 10, 60f, 1, 11,
                ToolAction.Swarm, DrillProfile.Vein, 0, 0, 0, 600, 40),
            new ToolSpec("Singularitäts-Werfer", "Krater 16 m · Masse direkt in den Orbit", 12000, 60, 8f, 1, 14,
                ToolAction.Singularity, DrillProfile.Sphere, 0, 16, 16, 0, 0, MaterialId.AlienAlloy, 500),
        };
        private readonly bool[] owned = new bool[Catalog.Length];
        private readonly int[] levels = new int[Catalog.Length];
        public MiningTool Active { get; private set; }
        public static int Count => Catalog.Length;
        /// <summary>Largest valid ownership bit mask.</summary>
        public static int AllOwned => (1 << Catalog.Length) - 1;
        public static ToolSpec Spec(MiningTool tool) => Catalog[(int)tool];
        public bool Owns(MiningTool tool) => owned[(int)tool];
        public int Level(MiningTool tool) => (uint)tool < (uint)Catalog.Length ? levels[(int)tool] : 0;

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

        /// <summary>Levels per tool (save v16); missing or invalid entries count as 0, unowned tools stay at 0.</summary>
        public void RestoreLevels(int[] values)
        {
            for (int i = 0; i < levels.Length; i++)
                levels[i] = values != null && i < values.Length && owned[i] && Spec((MiningTool)i).Alien
                    ? UnityEngine.Mathf.Clamp(values[i], 0, MaxLevel) : 0;
        }

        public int[] CaptureLevels() => (int[])levels.Clone();

        /// <summary>True for a valid level list of a save (length, range, only owned alien tools above 0).</summary>
        public static bool ValidLevels(int[] values, int ownership)
        {
            if (values == null) return true;
            if (values.Length > Catalog.Length) return false;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] < 0 || values[i] > MaxLevel) return false;
                if (values[i] > 0 && ((ownership & (1 << i)) == 0 || !Catalog[i].Alien)) return false;
            }
            return true;
        }

        /// <summary>True if the bank offers the tool already (enough contracts done, delivery threshold met).</summary>
        public static bool Unlocked(MiningTool tool, EarthFreight wallet)
        {
            if (wallet == null || wallet.CompletedContracts < Spec(tool).RequiredContracts) return false;
            var spec = Spec(tool);
            return spec.DeliveredMaterial == MaterialId.None ||
                wallet.Delivered(spec.DeliveredMaterial) >= spec.DeliveredCubicMetres * HarvestInventory.CubicMetre;
        }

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

        /// <summary>Credits for the next level of an owned alien tool; 0 if none can be bought.</summary>
        public int UpgradePrice(MiningTool tool)
        {
            if ((uint)tool >= (uint)Catalog.Length || !Owns(tool) || !Spec(tool).Alien || levels[(int)tool] >= MaxLevel) return 0;
            return Spec(tool).Price * LevelPriceFactor[levels[(int)tool] + 1];
        }

        /// <summary>Buys the next level of an owned alien tool at the bank (host decides for guests).</summary>
        public bool Upgrade(MiningTool tool, EarthFreight wallet, bool atShop)
        {
            int price = UpgradePrice(tool);
            if (price <= 0 || !atShop || wallet == null || !wallet.Spend(price)) return false;
            levels[(int)tool]++;
            return true;
        }

        /// <summary>Size factor of an alien tool's cut at a level (radius and length).</summary>
        public static float SizeFactor(int level) => 1 + .25f * UnityEngine.Mathf.Clamp(level, 0, MaxLevel);

        /// <summary>Cells per swarm at a level (600 / 1 200 / 2 400 for the nanite swarm).</summary>
        public static int SwarmCells(MiningTool tool, int level) => Spec(tool).Cells << UnityEngine.Mathf.Clamp(level, 0, MaxLevel);
    }
}
