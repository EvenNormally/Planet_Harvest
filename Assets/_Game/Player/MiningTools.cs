using System;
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
        /// <summary>Small immediate cut with a fixed cell pattern (<see cref="DrillStroke"/>, <see cref="StrokePattern"/>).</summary>
        Stroke,
        /// <summary>Shaped excavation along the view through the shared scheduler.</summary>
        Excavate,
        /// <summary>Nanite swarm: the connected cells of the aimed material (<see cref="VeinJob"/>).</summary>
        Swarm,
        /// <summary>Thrown micro singularity: a sphere whose mass goes straight to orbit.</summary>
        Singularity,
        /// <summary>Cuts while held at a rate in m³/s (<see cref="ContinuousCut"/>: suction trunk, twin rotor).</summary>
        Continuous
    }

    /// <summary>
    /// Fixed facts of a tool (name, purchase, stage-0 values). The values of the bought stage come from
    /// <see cref="HandToolCatalog.Stage"/> / <see cref="MiningTools.Current"/>.
    /// </summary>
    public readonly struct ToolSpec
    {
        private readonly string name, description;
        /// <summary>Display name in the current language (authored in German).</summary>
        public string Name => UI.Localization.Data(name);
        public string Description => UI.Localization.Data(description);
        public readonly int Price;
        /// <summary>Reach of the aim at stage 0 (m); the singularity's throw range.</summary>
        public readonly float Reach;
        /// <summary>Seconds between two uses at stage 0 (0 for continuous tools).</summary>
        public readonly float RepeatSeconds;
        /// <summary>Kept for old callers: the stroke tools no longer scale a shape (always 1).</summary>
        public readonly float CutScale;
        /// <summary>Contracts that must be fulfilled before the bank sells the tool.</summary>
        public readonly int RequiredContracts;
        public readonly ToolAction Action;
        /// <summary>Fixed cut shape of the alien tools (<see cref="DrillProfile.Bowl"/> for the stroke tools).</summary>
        public readonly DrillProfile Shape;
        /// <summary>Excavation at stage 0: length along the view (m), radius at the contact and at the far end (m).</summary>
        public readonly float Length, RadiusNear, RadiusFar;
        /// <summary>Swarm at stage 0: cells per swarm and pace (cells per second). Singularity: radius in <see cref="RadiusNear"/>.</summary>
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

        /// <summary>The six alien tools (excavation, swarm, singularity).</summary>
        public bool Alien => Action == ToolAction.Excavate || Action == ToolAction.Swarm || Action == ToolAction.Singularity;
    }

    /// <summary>
    /// The crew member's hand tools: ownership, the active tool and one stage (0–4) per tool, bought one after the other
    /// at the bank (Plan 3.3). Every value of a stage is absolute (<see cref="HandToolCatalog"/>); buying a stage of one tool
    /// never changes another tool. The residue scanner's stage (0–3) lives here as well.
    /// </summary>
    public sealed class MiningTools
    {
        /// <summary>Highest stage of every tool.</summary>
        public const int MaxStage = HandToolCatalog.MaxStage;

        private static readonly ToolSpec[] Catalog = BuildCatalog();

        private static ToolSpec[] BuildCatalog()
        {
            // German name, German description (Localization.Data translates), cut shape of the alien tools.
            (string name, string description, ToolAction action, DrillProfile shape)[] facts =
            {
                ("Handbohrer", "Einstich · 5 m", ToolAction.Stroke, DrillProfile.Bowl),
                ("Laserpickel", "Schnittlinie · 10 m · Erz weiter", ToolAction.Stroke, DrillProfile.Bowl),
                ("Bohrhandschuh", "Riss · 3 m", ToolAction.Stroke, DrillProfile.Bowl),
                ("Saugrüssel", "Dauersaugen · 3,5 m", ToolAction.Continuous, DrillProfile.Bowl),
                ("Plasmabohrer", "Aufheizen und brechen · 6 m", ToolAction.Stroke, DrillProfile.Bowl),
                ("Doppelrotor", "Zwei Bahnen im Dauerbetrieb · 4 m", ToolAction.Continuous, DrillProfile.Bowl),
                ("Resonanzgabel", "Schallkegel 8 m · spröder Fels weiter", ToolAction.Excavate, DrillProfile.Cone),
                ("Plasma-Peitsche", "Graben ziehen · 12 m", ToolAction.Excavate, DrillProfile.Slot),
                ("Gravitationsgreifer", "Aufladen, Pfropfen heben · 18 m", ToolAction.Excavate, DrillProfile.Core),
                ("Phasen-Zerleger", "Tunnel planen · 12 m", ToolAction.Excavate, DrillProfile.Mill),
                ("Nanit-Schwarm", "Frisst eine ganze Ader", ToolAction.Swarm, DrillProfile.Vein),
                ("Singularitäts-Werfer", "Krater 16 m · Masse direkt in den Orbit", ToolAction.Singularity, DrillProfile.Sphere),
            };
            var specs = new ToolSpec[facts.Length];
            for (int i = 0; i < facts.Length; i++)
            {
                var tool = (MiningTool)i;
                var s = HandToolCatalog.Stage(tool, 0);
                bool singularity = tool == MiningTool.SingularityLauncher;
                specs[i] = new ToolSpec(facts[i].name, facts[i].description, s.Price, s.Reach, s.RepeatSeconds, 1,
                    s.RequiredContracts, facts[i].action, facts[i].shape, s.Length, s.RadiusNear, s.RadiusFar,
                    tool == MiningTool.NaniteSwarm ? s.Cells : 0, tool == MiningTool.NaniteSwarm ? s.Rate : 0,
                    singularity ? MaterialId.AlienAlloy : MaterialId.None, singularity ? 500 : 0);
            }
            return specs;
        }

        private readonly bool[] owned = new bool[Catalog.Length];
        private readonly int[] levels = new int[Catalog.Length];
        public MiningTool Active { get; private set; }
        public static int Count => Catalog.Length;
        /// <summary>Largest valid ownership bit mask.</summary>
        public static int AllOwned => (1 << Catalog.Length) - 1;
        public static ToolSpec Spec(MiningTool tool) => Catalog[(int)tool];
        public bool Owns(MiningTool tool) => (uint)tool < (uint)owned.Length && owned[(int)tool];
        /// <summary>Bought stage of a tool (0–<see cref="MaxStage"/>).</summary>
        public int Level(MiningTool tool) => (uint)tool < (uint)Catalog.Length ? levels[(int)tool] : 0;
        /// <summary>Highest stage of a tool (every tool has five stages, 0–4).</summary>
        public static int MaxLevel(MiningTool tool) => MaxStage;
        /// <summary>Changes with every purchase and restore (UI refresh).</summary>
        public int Revision { get; private set; }

        /// <summary>Values of the stage this crew member owns.</summary>
        public HandToolStage Current(MiningTool tool) => HandToolCatalog.Stage(tool, Level(tool));
        public static HandToolStage Stage(MiningTool tool, int level) => HandToolCatalog.Stage(tool, level);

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
            Revision++;
        }

        /// <summary>
        /// Stages per tool (save v17); missing or invalid entries count as 0, unowned tools stay at 0. The contract gates of
        /// the stages are purchase rules only and are not checked here.
        /// </summary>
        public void RestoreLevels(int[] values)
        {
            for (int i = 0; i < levels.Length; i++)
                levels[i] = values != null && i < values.Length && owned[i] ? Math.Max(0, Math.Min(MaxStage, values[i])) : 0;
            Revision++;
        }

        public int[] CaptureLevels() => (int[])levels.Clone();

        /// <summary>True for a valid stage list of a save (length, range, only owned tools above 0).</summary>
        public static bool ValidLevels(int[] values, int ownership)
        {
            if (values == null) return true;
            if (values.Length > Catalog.Length) return false;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] < 0 || values[i] > MaxStage) return false;
                if (values[i] > 0 && i > 0 && (ownership & (1 << i)) == 0) return false;
            }
            return true;
        }

        // Up to save version 16 only the six alien tools had levels 1–2, priced at 3× and 8× the tool price.
        private const int FirstLegacyAlien = (int)MiningTool.ResonanceFork;
        private static readonly int[] LegacyAlienPrices = { 60, 140, 300, 700, 1800, 12000 };
        private static readonly int[] LegacyLevelFactor = { 0, 3, 8 };

        /// <summary>
        /// Save version 16 → 17 (called before <c>MinerSnapshot.Validate</c>, never throws): the old alien levels are
        /// refunded at 100 % of what the bank charged for them (level 1: 3× the old tool price, level 2: another 8×) and
        /// every entry of <paramref name="toolLevels"/> is set to 0. Only owned alien tools could have levels; anything
        /// else in the array is reset without refund. Returns the credits to pay back.
        /// </summary>
        public static long MigrateFromV16(int owned, int[] toolLevels)
        {
            if (toolLevels == null) return 0;
            long refund = 0;
            for (int i = 0; i < toolLevels.Length; i++)
            {
                int old = toolLevels[i];
                toolLevels[i] = 0;
                int legacy = i - FirstLegacyAlien;
                if (legacy < 0 || legacy >= LegacyAlienPrices.Length || i >= 31 || (owned & (1 << i)) == 0) continue;
                int level = Math.Max(0, Math.Min(LegacyLevelFactor.Length - 1, old));
                for (int l = 1; l <= level; l++) refund += (long)LegacyAlienPrices[legacy] * LegacyLevelFactor[l];
            }
            return refund;
        }

        /// <summary>True if the bank offers the tool already (enough contracts done, delivery threshold met).</summary>
        public static bool Unlocked(MiningTool tool, EarthFreight wallet)
        {
            if ((uint)tool >= (uint)Catalog.Length) return false;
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
                Revision++;
            }
            Active = tool;
            return true;
        }

        /// <summary>Credits of a stage (1–4); 0 for stage 0 and out of range.</summary>
        public static int StagePrice(MiningTool tool, int level) =>
            (uint)tool >= (uint)Catalog.Length || level < 1 || level > MaxStage ? 0 : HandToolCatalog.Stage(tool, level).Price;

        /// <summary>Contracts the bank wants before it sells a stage (purchase only, never checked on load).</summary>
        public static int StageContracts(MiningTool tool, int level) =>
            (uint)tool >= (uint)Catalog.Length ? 0 : HandToolCatalog.Stage(tool, level).RequiredContracts;

        /// <summary>True when the tool is owned and has a stage left.</summary>
        public bool CanUpgrade(MiningTool tool) => Owns(tool) && Level(tool) < MaxStage;

        /// <summary>Credits for the next stage of an owned tool; 0 if none can be bought.</summary>
        public int UpgradePrice(MiningTool tool) => CanUpgrade(tool) ? StagePrice(tool, Level(tool) + 1) : 0;

        /// <summary>Contracts before the next stage is sold (0 if there is none).</summary>
        public int NextRequiredContracts(MiningTool tool) => CanUpgrade(tool) ? StageContracts(tool, Level(tool) + 1) : 0;

        /// <summary>True when the next stage exists and its contract gate is met.</summary>
        public bool NextUnlocked(MiningTool tool, EarthFreight wallet) =>
            CanUpgrade(tool) && wallet != null && wallet.CompletedContracts >= NextRequiredContracts(tool);

        /// <summary>
        /// Buys the next stage of one owned tool at the bank (host decides for guests with the same call): contract gate,
        /// price, nothing else changes.
        /// </summary>
        public bool Upgrade(MiningTool tool, EarthFreight wallet, bool atShop)
        {
            int price = UpgradePrice(tool);
            if (price <= 0 || !atShop || !NextUnlocked(tool, wallet) || !wallet.Spend(price)) return false;
            levels[(int)tool]++;
            Revision++;
            return true;
        }

        // ------------------------------------------------------------------ residue scanner (Plan 3.3)

        /// <summary>Bought scanner stage (0–3). Saved by the snapshot through <see cref="CaptureScanner"/>.</summary>
        public int ScannerLevel { get; private set; }

        public static bool ScannerUnlocked(EarthFreight wallet) =>
            wallet != null && wallet.CompletedContracts >= HandToolCatalog.ScannerUnlockContracts;

        public int ScannerUpgradePrice => ScannerLevel >= HandToolCatalog.ScannerMaxLevel ? 0
            : HandToolCatalog.ScannerPrice(ScannerLevel + 1);

        public bool UpgradeScanner(EarthFreight wallet, bool atShop)
        {
            int price = ScannerUpgradePrice;
            if (price <= 0 || !atShop || !ScannerUnlocked(wallet) || !wallet.Spend(price)) return false;
            ScannerLevel++;
            Revision++;
            return true;
        }

        public int CaptureScanner() => ScannerLevel;

        /// <summary>Restores a saved scanner stage (clamped; older saves pass 0).</summary>
        public void RestoreScanner(int level)
        {
            ScannerLevel = Math.Max(0, Math.Min(HandToolCatalog.ScannerMaxLevel, level));
            Revision++;
        }

        public static bool ValidScanner(int level) => level >= 0 && level <= HandToolCatalog.ScannerMaxLevel;
    }
}
