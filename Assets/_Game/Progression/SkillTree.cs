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
        public int MaxLevel => Prices.Length;

        public SkillNode(string id, int requires, params int[] prices)
        {
            Id = id;
            Requires = requires;
            Prices = prices;
        }
    }

    /// <summary>
    /// The branched skill catalog (character: movement, swimming and carrying; tools). The array index is save and
    /// network data: append only, never reorder. A predecessor always has a lower index.
    /// </summary>
    public static class SkillCatalog
    {
        public static readonly SkillNode[] Nodes =
        {
            new SkillNode("move.speed", -1, 20, 60, 150),
            new SkillNode("move.sprint", 0, 80, 200),
            new SkillNode("move.jump", 0, 50, 130),
            new SkillNode("move.airjump", 2, 140),
            new SkillNode("swim.speed", -1, 25, 70, 160),
            new SkillNode("swim.dive", 4, 60, 140),
            new SkillNode("carry.pack", -1, 30, 90, 220),
            new SkillNode("carry.remote", 6, 450),
            new SkillNode("tool.speed", -1, 25, 75, 180),
            new SkillNode("tool.reach", 8, 60, 150),
            new SkillNode("tool.radius", 8, 90, 220, 420),
            new SkillNode("tool.sonar", 9, 160),
            new SkillNode("tool.sonarrange", 11, 120, 260),
        };

        public static int Count => Nodes.Length;

        public static int IndexOf(string id)
        {
            for (int i = 0; i < Nodes.Length; i++) if (Nodes[i].Id == id) return i;
            return -1;
        }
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
        public bool CanBuy(int index, long credits) => !IsMaxed(index) && PrerequisiteMet(index) && credits >= NextPrice(index);

        /// <summary>Buys the next level; charges the wallet exactly once and only on success.</summary>
        public bool TryBuy(int index, EarthFreight wallet)
        {
            if ((uint)index >= (uint)SkillCatalog.Count || wallet == null || !CanBuy(index, wallet.Credits)) return false;
            if (!wallet.Spend(NextPrice(index))) return false;
            levels[index]++;
            Revision++;
            return true;
        }

        /// <summary>Developer mode and presets: every level, or none.</summary>
        internal void SetAll(bool owned)
        {
            for (int i = 0; i < levels.Length; i++) levels[i] = owned ? SkillCatalog.Nodes[i].MaxLevel : 0;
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

        // ---------- effects ----------
        public float WalkFactor => 1 + .1f * Level("move.speed");
        public float SprintBonus => 1 + .12f * Level("move.sprint");
        public float JumpFactor => 1 + .15f * Level("move.jump");
        public int AirJumps => Level("move.airjump");
        public float SwimFactor => 1 + .25f * Level("swim.speed");
        public float DiveFactor => 1 + .3f * Level("swim.dive");
        public const int PackStepCubicMetres = 8;
        public long CapacityBonus => Level("carry.pack") * PackStepCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Capacity bonus of saved levels (validation of a backpack before the set is restored).</summary>
        public static long CapacityBonusOf(int[] saved)
        {
            int index = SkillCatalog.IndexOf("carry.pack");
            return saved != null && index < saved.Length ? saved[index] * PackStepCubicMetres * HarvestInventory.CubicMetre : 0;
        }
        public bool RemoteUnload => Level("carry.remote") > 0;
        public float ToolSpeed => 1 + .08f * Level("tool.speed");
        public float ReachBonus => 1.5f * Level("tool.reach");
        public float RadiusFactor => 1 + .06f * Level("tool.radius");
        public bool Sonar => Level("tool.sonar") > 0;
        public float SonarRange => 18 + 8 * Level("tool.sonarrange");
    }
}
