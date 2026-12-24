using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>Which way a cargo dock moves material (saved in its config: append only).</summary>
    public enum DockMode
    {
        /// <summary>From the vehicle on the pad into the dock's buffer; chains draw from the buffer.</summary>
        Unload = 0,
        /// <summary>Chains fill the buffer; the buffer fills the vehicle on the pad.</summary>
        Load = 1
    }

    /// <summary>What a cargo dock does with the vehicle on its pad (display and notices; derived, never saved or sent).</summary>
    public enum DockActivity
    {
        /// <summary>No vehicle with a hold on the pad.</summary>
        Idle = 0,
        Unloading = 1,
        Loading = 2,
        /// <summary>Material waits: the buffer is full (unload) or empty (load).</summary>
        Blocked = 3,
        /// <summary>Nothing left to move for this vehicle.</summary>
        Done = 4,
        /// <summary>The dock is switched off.</summary>
        Paused = 5
    }

    /// <summary>
    /// Cargo dock (plan LOGISTIKNETZ §5.2 and §11.4, ENTSCHEIDUNGEN.md #305, #474), pure: a 4 × 4 building with a free 4 × 4 pad
    /// on its left. A vehicle with a hold on the pad, parked or with its rider still on it, is served at once: the dock moves
    /// material between the hold and its own buffer at the rate of its level, one way only (<see cref="DockMode"/>),
    /// optionally one material only. Nothing drives by itself: the dock waits for a vehicle a player brought, and stops as
    /// soon as it leaves the pad. Every transfer is one
    /// <see cref="HarvestInventory.TransferTo(HarvestInventory, MaterialId, long)"/>, so nothing is booked twice.
    /// </summary>
    public static class DockRules
    {
        public const int ModeField = 0, MaterialField = 1, Fields = 2;
        public const int Limit = 4;
        /// <summary>The scene moves material this often (s): a quarter second, like vehicles at a hopper.</summary>
        public const float StepSeconds = .25f;
        /// <summary>A vehicle counts as on the pad when its centre lies within the pad grown by this much (m).</summary>
        public const float PadMargin = 1.5f;
        /// <summary>... and its height differs from the dock's floor by no more than this (m).</summary>
        public const float PadHeight = 8;

        /// <summary>Transfer rate per level (m³ per second).</summary>
        private static readonly float[] rates = { 40, 150, 500 };

        public static float Rate(int level) => rates[Mathf.Clamp(level, 0, rates.Length - 1)];

        /// <summary>Chains that may end at it (load) or draw from it (unload): one, two, three by level.</summary>
        public static int Ports(int level) => Mathf.Clamp(level + 1, 1, rates.Length);

        public static int[] Default() => new[] { (int)DockMode.Unload, (int)MaterialId.None };

        public static bool Valid(int[] config)
        {
            if (config == null || config.Length != Fields) return false;
            if (config[ModeField] != (int)DockMode.Unload && config[ModeField] != (int)DockMode.Load) return false;
            int material = config[MaterialField];
            return material == (int)MaterialId.None || material > 0 && material < HarvestInventory.MaterialSlots &&
                   material != (int)MaterialId.Water && HarvestInventory.IsResource((MaterialId)material);
        }

        public static int[] OrDefault(int[] config) => Valid(config) ? config : Default();

        public static DockMode Mode(int[] config) => (DockMode)OrDefault(config)[ModeField];

        /// <summary>The only material it moves, or None for every material of the program.</summary>
        public static MaterialId Material(int[] config) => (MaterialId)OrDefault(config)[MaterialField];

        public static int[] With(int[] config, int field, int value)
        {
            var copy = (int[])OrDefault(config).Clone();
            copy[field] = value;
            return copy;
        }

        public static int[] WithMode(int[] config, DockMode mode) => With(config, ModeField, (int)mode);
        public static int[] WithMaterial(int[] config, MaterialId material) => With(config, MaterialField, (int)material);

        /// <summary>The dock moves this material (program material and its filter).</summary>
        public static bool Passes(FreightProgram program, int[] config, MaterialId material)
        {
            var only = Material(config);
            return BufferRules.Takes(program, material) && (only == MaterialId.None || only == material);
        }

        /// <summary>Chains end at it only while it loads, and draw from it only while it unloads.</summary>
        public static bool Inflows(Building dock) => dock != null && dock.Kind == BuildingKind.CargoDock && Mode(dock.Config) == DockMode.Load;

        public static bool Outflows(Building dock) => dock != null && dock.Kind == BuildingKind.CargoDock && Mode(dock.Config) == DockMode.Unload;

        /// <summary>Room the buffer keeps for an arriving packet (0 while it unloads or for other materials).</summary>
        public static long Room(Building dock, FreightProgram program, MaterialId material) =>
            Inflows(dock) && Passes(program, dock.Config, material) ? dock.Content.FreeFor(material) : 0;

        /// <summary>Beam intake while loading; returns the moved volume.</summary>
        public static long Accept(Building dock, FreightProgram program, HarvestInventory source, MaterialId material, long volume)
        {
            if (!Inflows(dock) || source == null || volume <= 0 || !Passes(program, dock.Config, material)) return 0;
            return source.TransferTo(dock.Content, material, volume);
        }

        /// <summary>Hands to a chain while unloading; returns the moved volume.</summary>
        public static long Supply(Building dock, FreightProgram program, HarvestInventory hopper, MaterialId material, long limit)
        {
            if (!Outflows(dock) || hopper == null || limit <= 0 || !BufferRules.Takes(program, material)) return 0;
            return dock.Content.TransferTo(hopper, material, limit);
        }

        /// <summary>
        /// One transfer step between the dock's buffer and a parked hold, at most <c>rate × seconds</c>. Unload: hold →
        /// buffer; load: buffer → hold. Returns the moved volume (cm³).
        /// </summary>
        public static long Transfer(Building dock, HarvestInventory hold, FreightProgram program, float seconds)
        {
            if (dock == null || dock.Content == null || hold == null || seconds <= 0 || dock.Paused) return 0;
            bool unload = Mode(dock.Config) == DockMode.Unload;
            var from = unload ? hold : dock.Content;
            var to = unload ? dock.Content : hold;
            if (from.Amount == 0) return 0;
            long budget = (long)Math.Round(Rate(dock.Level) * (double)seconds * HarvestInventory.CubicMetre);
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots && moved < budget; m++)
            {
                var material = (MaterialId)m;
                if (from.AmountOf(material) > 0 && Passes(program, dock.Config, material)) moved += from.TransferTo(to, material, budget - moved);
            }
            return moved;
        }

        /// <summary>
        /// Nothing left to do with this hold: unloaded empty (of what the dock moves), or loaded full or out of material. A
        /// full buffer while unloading is not done but <see cref="Blocked"/>.
        /// </summary>
        public static bool Done(Building dock, HarvestInventory hold, FreightProgram program)
        {
            if (dock == null || hold == null) return true;
            bool unload = Mode(dock.Config) == DockMode.Unload;
            var from = unload ? hold : dock.Content;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (from.AmountOf(material) > 0 && Passes(program, dock.Config, material) && (unload || hold.FreeFor(material) > 0)) return false;
            }
            return true;
        }

        /// <summary>
        /// The next <see cref="Transfer"/> would move something: a material the dock passes lies on the giving side and the
        /// taking side has room for it. The same on host and guest, from the replicated hold and buffer.
        /// </summary>
        public static bool Moves(Building dock, HarvestInventory hold, FreightProgram program)
        {
            if (dock == null || dock.Content == null || hold == null || dock.Paused) return false;
            bool unload = Mode(dock.Config) == DockMode.Unload;
            var from = unload ? hold : dock.Content;
            var to = unload ? dock.Content : hold;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (from.AmountOf(material) > 0 && Passes(program, dock.Config, material) && to.FreeFor(material) > 0) return true;
            }
            return false;
        }

        /// <summary>What the dock does with the hold on its pad (<paramref name="hold"/> null: no vehicle).</summary>
        public static DockActivity Activity(Building dock, HarvestInventory hold, FreightProgram program)
        {
            if (dock == null || hold == null) return DockActivity.Idle;
            if (dock.Paused) return DockActivity.Paused;
            if (Moves(dock, hold, program)) return Mode(dock.Config) == DockMode.Unload ? DockActivity.Unloading : DockActivity.Loading;
            // A buffer that is full (unload) or empty (load) keeps the vehicle waiting; anything else is finished.
            return Blocked(dock, hold, program) || !Done(dock, hold, program) ? DockActivity.Blocked : DockActivity.Done;
        }

        /// <summary>Material is on its way between vehicle and dock.</summary>
        public static bool Runs(DockActivity activity) => activity == DockActivity.Unloading || activity == DockActivity.Loading;

        /// <summary>
        /// The material a dock shows on its way now: the next one after <paramref name="last"/> that the giving side holds
        /// and the dock passes (so a mixed hold shows all its materials in turn), None when nothing moves.
        /// </summary>
        public static MaterialId Shown(Building dock, HarvestInventory hold, FreightProgram program, MaterialId last)
        {
            if (dock == null || dock.Content == null || hold == null) return MaterialId.None;
            var from = Mode(dock.Config) == DockMode.Unload ? hold : dock.Content;
            int slots = HarvestInventory.MaterialSlots;
            for (int step = 1; step < slots; step++)
            {
                int m = ((int)last + step - 1) % (slots - 1) + 1;
                if (from.AmountOf((MaterialId)m) > 0 && Passes(program, dock.Config, (MaterialId)m)) return (MaterialId)m;
            }
            return MaterialId.None;
        }

        /// <summary>Why a docked transfer does not run: the buffer is full (unload) or empty (load).</summary>
        public static bool Blocked(Building dock, HarvestInventory hold, FreightProgram program)
        {
            if (dock == null || hold == null) return false;
            bool unload = Mode(dock.Config) == DockMode.Unload;
            return unload ? hold.Amount > 0 && dock.Content.Free <= 0 : dock.Content.Amount == 0 && hold.Free > 0;
        }

        /// <summary>Whether a vehicle centre (plane coordinates of the site, m) stands on a pad of <paramref name="pad"/> cells.</summary>
        public static bool OnPad(RectInt pad, Vector2 plane)
        {
            float size = SurfaceGrid.CellSize;
            return plane.x >= pad.xMin * size - PadMargin && plane.x <= pad.xMax * size + PadMargin &&
                   plane.y >= pad.yMin * size - PadMargin && plane.y <= pad.yMax * size + PadMargin;
        }
    }
}
