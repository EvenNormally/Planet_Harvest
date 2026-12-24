using System;
using System.IO;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Player
{
    /// <summary>Consumable items. The numeric values are save and network data: append, never renumber.</summary>
    public enum ConsumableKind
    {
        Dynamite = 0
    }

    /// <summary>
    /// One crew member's consumables (pure logic, no Unity objects): stock per <see cref="ConsumableKind"/> and the
    /// "Sprengladung" (blast charge) upgrade level that widens the dynamite crater. Bought at the station bank with the
    /// shared credits, like the tool upgrades. Save layout (<see cref="Capture"/>): one stock per kind in kind order,
    /// then the blast level at <see cref="BlastSlot"/>; null in older saves means the starter stock.
    /// </summary>
    public sealed class Consumables
    {
        /// <summary>Number of <see cref="ConsumableKind"/> values.</summary>
        public const int KindCount = 1;
        /// <summary>Index of the blast charge level in the saved array (after the stocks).</summary>
        public const int BlastSlot = KindCount;
        /// <summary>Length of the saved array.</summary>
        public const int SlotCount = KindCount + 1;
        /// <summary>Largest stack a crew member can carry per kind.</summary>
        public const int MaxStack = 20;
        /// <summary>
        /// Sticks every new expedition starts with: none (Plan 3.3, dynamite is a mid-game tool now). Sticks already in a
        /// save stay where they are.
        /// </summary>
        public const int StarterDynamite = 0;
        /// <summary>Sticks per purchase at the bank (fewer when the stack is nearly full).</summary>
        public const int BundleSize = 5;
        /// <summary>Credits per stick (Plan 3.3).</summary>
        public const int DynamitePrice = 12;
        /// <summary>Fulfilled contracts before the bank sells dynamite (Plan 3.3).</summary>
        public const int DynamiteContracts = Progression.StageGate.Workshop;

        /// <summary>Contracts before the bank sells an item.</summary>
        public static int RequiredContracts(ConsumableKind kind) => DynamiteContracts;

        /// <summary>True when the bank already sells the item to this crew.</summary>
        public static bool Unlocked(ConsumableKind kind, EarthFreight wallet) =>
            wallet != null && wallet.CompletedContracts >= RequiredContracts(kind);

        /// <summary>Blast radius in metres per Sprengladung level (level 0 = starting charge).</summary>
        private static readonly float[] BlastRadii = { 3.5f, 4.5f, 5.5f };
        /// <summary>Credits to reach each level; index 0 is the starting charge.</summary>
        private static readonly int[] BlastPrices = { 0, 60, 140 };
        public static int MaxBlastLevel => BlastRadii.Length - 1;

        private readonly int[] stock = new int[KindCount];
        public int BlastLevel { get; private set; }
        /// <summary>Changes with every stock or level change (HUD rebuilds).</summary>
        public int Revision { get; private set; }

        public Consumables() => Reset();

        public static float BlastRadiusAt(int level) => BlastRadii[Math.Max(0, Math.Min(MaxBlastLevel, level))];
        public float BlastRadius => BlastRadiusAt(BlastLevel);
        public bool BlastMaxed => BlastLevel >= MaxBlastLevel;
        public int NextBlastPrice => BlastMaxed ? 0 : BlastPrices[BlastLevel + 1];

        /// <summary>Credits per item (only dynamite so far).</summary>
        public static int Price(ConsumableKind kind) => DynamitePrice;

        public int Count(ConsumableKind kind) => (uint)kind < KindCount ? stock[(int)kind] : 0;
        public bool Has(ConsumableKind kind) => Count(kind) > 0;

        /// <summary>Sticks the next bank purchase gives (0 when the stack is full).</summary>
        public int NextBundle(ConsumableKind kind) => (uint)kind < KindCount ? Math.Min(BundleSize, MaxStack - Count(kind)) : 0;
        public int NextBundlePrice(ConsumableKind kind) => NextBundle(kind) * Price(kind);

        /// <summary>Takes one item out of the stock (throwing a stick). False if none is left.</summary>
        public bool TryUse(ConsumableKind kind)
        {
            if (!Has(kind)) return false;
            stock[(int)kind]--;
            Revision++;
            return true;
        }

        /// <summary>Gives an item back (a throw that could not happen); never beyond the stack limit.</summary>
        public void Refund(ConsumableKind kind)
        {
            if ((uint)kind >= KindCount || stock[(int)kind] >= MaxStack) return;
            stock[(int)kind]++;
            Revision++;
        }

        /// <summary>A gift (a city dug free): adds up to <paramref name="amount"/> items, never beyond the stack limit. Returns how many fitted.</summary>
        public int Give(ConsumableKind kind, int amount)
        {
            if ((uint)kind >= KindCount || amount <= 0) return 0;
            int given = Math.Min(amount, MaxStack - stock[(int)kind]);
            if (given <= 0) return 0;
            stock[(int)kind] += given;
            Revision++;
            return given;
        }

        /// <summary>Buys the next bundle at the bank if the shared wallet covers it.</summary>
        public bool TryBuy(ConsumableKind kind, EarthFreight wallet, bool atShop)
        {
            int amount = NextBundle(kind);
            if (!atShop || wallet == null || amount <= 0 || !Unlocked(kind, wallet)) return false;
            if (!wallet.Spend(amount * Price(kind))) return false;
            stock[(int)kind] += amount;
            Revision++;
            return true;
        }

        /// <summary>Buys the next Sprengladung level at the bank if the shared wallet covers it (once dynamite is sold).</summary>
        public bool TryBuyBlast(EarthFreight wallet, bool atShop)
        {
            if (!atShop || wallet == null || BlastMaxed || !Unlocked(ConsumableKind.Dynamite, wallet)) return false;
            if (!wallet.Spend(NextBlastPrice)) return false;
            BlastLevel++;
            Revision++;
            return true;
        }

        /// <summary>Starter stock, starting charge.</summary>
        public void Reset()
        {
            Array.Clear(stock, 0, stock.Length);
            stock[(int)ConsumableKind.Dynamite] = StarterDynamite;
            BlastLevel = 0;
            Revision++;
        }

        /// <summary>Saved form of the starter stock.</summary>
        private static readonly int[] Starter = new Consumables().Capture();

        public int[] Capture()
        {
            var saved = new int[SlotCount];
            Array.Copy(stock, saved, KindCount);
            saved[BlastSlot] = BlastLevel;
            return saved;
        }

        /// <summary>Restores a saved array; null (saves before version 15) gives the starter stock.</summary>
        public void Restore(int[] saved)
        {
            Validate(saved);
            // JsonUtility writes a missing array as []: both mean "no stock saved yet" = the starter stock.
            if (saved == null || saved.Length == 0) saved = Starter;
            bool changed = saved[BlastSlot] != BlastLevel;
            for (int i = 0; i < KindCount; i++) changed |= stock[i] != saved[i];
            if (!changed) return;
            Array.Copy(saved, stock, KindCount);
            BlastLevel = saved[BlastSlot];
            Revision++;
        }

        /// <summary>Throws for malformed saves: wrong length, stock outside 0..<see cref="MaxStack"/>, unknown level.</summary>
        public static void Validate(int[] saved)
        {
            if (saved == null || saved.Length == 0) return;
            if (saved.Length != SlotCount) throw new InvalidDataException("Ungültige Verbrauchsgüter.");
            for (int i = 0; i < KindCount; i++)
                if (saved[i] < 0 || saved[i] > MaxStack) throw new InvalidDataException("Ungültige Verbrauchsgüter.");
            if (saved[BlastSlot] < 0 || saved[BlastSlot] > MaxBlastLevel) throw new InvalidDataException("Ungültige Verbrauchsgüter.");
        }
    }
}
