using System;
using System.Collections.Generic;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Player-built construction modules. The numbers are save and network format (<see cref="ModuleLedger.Capture"/>):
    /// never renumber, only append.
    /// </summary>
    public enum ModuleKind
    {
        None = 0,
        Floor = 1,
        Platform = 2,
        Stairs = 3,
        Ramp = 4,
        Wall = 5,
        DoorFrame = 6,
        Railing = 7,
        Corner = 8,
        // Doors, gate and window (#548): edge parts like the wall; the leaves move by <see cref="DoorRule"/>.
        /// <summary>Door frame with a sliding leaf.</summary>
        Door = 9,
        /// <summary>Door frame with a sliding lattice leaf.</summary>
        BarDoor = 10,
        /// <summary>Wide gate with two swinging leaves (3.2 m clear).</summary>
        Gate = 11,
        /// <summary>Wall with an open window hatch.</summary>
        Window = 12
    }

    /// <summary>Where a module sits in the grid of its build site.</summary>
    public enum ModuleSlot
    {
        /// <summary>Covers a rectangle of cells (plates, stairs, ramps).</summary>
        Floor = 0,
        /// <summary>Runs along a cell side (walls, door frames, railings).</summary>
        Edge = 1,
        /// <summary>Stands on a cell corner (corner posts).</summary>
        Vertex = 2
    }

    /// <summary>One construction module type (immutable).</summary>
    public sealed class ModuleEntry
    {
        internal ModuleEntry(string id, ModuleKind kind, ModuleSlot slot, Vector2Int cells, float height, float rise, int price,
            int unlockContracts)
        {
            Id = id;
            Kind = kind;
            Slot = slot;
            Cells = cells;
            Height = height;
            Rise = rise;
            Price = price;
            UnlockContracts = unlockContracts;
            NameKey = "construct." + id;
            PurposeKey = NameKey + ".purpose";
        }

        /// <summary>Stable string id (localization keys, panel entries).</summary>
        public string Id { get; }
        public ModuleKind Kind { get; }
        public ModuleSlot Slot { get; }
        /// <summary>
        /// Floor slot: size in cells (x width along the module's right, y depth along its forward). Edge slot: x = length in
        /// cells along the side, y = 0. Vertex slot: zero.
        /// </summary>
        public Vector2Int Cells { get; }
        /// <summary>Height above its level (metres). Plates have 0: they hang <see cref="ConstructionCatalog.PlateThickness"/> below it.</summary>
        public float Height { get; }
        /// <summary>Height a walker gains from the back to the front edge (stairs, ramps), 0 otherwise.</summary>
        public float Rise { get; }
        /// <summary>Credits booked when built and refunded in full when removed.</summary>
        public int Price { get; }
        /// <summary>Completed contracts needed to build it.</summary>
        public int UnlockContracts { get; }
        public string NameKey { get; }
        public string PurposeKey { get; }

        /// <summary>Floor or platform: a walkable deck whose top lies exactly at its level (ground for buildings).</summary>
        public bool IsDeck => Kind == ModuleKind.Floor || Kind == ModuleKind.Platform;
        /// <summary>Stairs or ramp: rises from its back (−forward) to its front edge and stands on its level instead of hanging below it.</summary>
        public bool Sloped => Rise > 0;

        public override string ToString() => Id;
    }

    /// <summary>
    /// Address of a construction module: build site, cell, quarter turns, level and side. Save and network format
    /// (packed by <see cref="ModuleLedger.Capture"/>); the pose is always recomputed from it (<see cref="ModuleRules.Pose"/>).
    /// <para>Floor slot: <see cref="Cell"/> = min corner of the rotated footprint like <see cref="PlanetHarvest.Planets.Placement.GridAddress"/>,
    /// <see cref="Turns"/> = clockwise quarter turns, <see cref="Edge"/> = 0.</para>
    /// <para>Edge slot: <see cref="Edge"/> 0..3 = side of <see cref="Cell"/> (0 = +y, 1 = +x, 2 = −y, 3 = −x, the
    /// <see cref="PlanetHarvest.Planets.Placement.SurfaceGrid.ForwardAxis"/> of that number); the module runs
    /// <see cref="ModuleEntry.Cells"/>.x cells from <see cref="Cell"/> along the positive grid axis of that side. Canonical form:
    /// side 2 (horizontal grid line y = Cell.y) or 3 (vertical grid line x = Cell.x). <see cref="Turns"/> says which way its
    /// front looks (#477): <see cref="Edge"/> (the outward normal of that side, the form of every older save) or the
    /// opposite quarter turn (the part turned over).</para>
    /// <para>Vertex slot: <see cref="Cell"/> names the grid vertex at the min corner of that cell; canonical
    /// <see cref="Turns"/> = <see cref="Edge"/> = 0.</para>
    /// <para><see cref="Level"/> = height of the module in <see cref="ConstructionCatalog.LevelStep"/> steps above the
    /// tangent plane of its site (may be negative).</para>
    /// </summary>
    [Serializable]
    public struct ModuleAddress : IEquatable<ModuleAddress>
    {
        public int Site;
        public Vector2Int Cell;
        public int Turns;
        public int Level;
        public int Edge;

        public ModuleAddress(int site, Vector2Int cell, int turns, int level, int edge = 0)
        {
            Site = site;
            Cell = cell;
            Turns = turns;
            Level = level;
            Edge = edge;
        }

        /// <summary>
        /// Canonical form for a slot: the same physical edge reached from the neighbouring cell (or the same vertex)
        /// compares equal afterwards. Turns and edge are taken modulo 4 first.
        /// </summary>
        public ModuleAddress Canonical(ModuleSlot slot)
        {
            var a = this;
            switch (slot)
            {
                case ModuleSlot.Floor:
                    a.Turns &= 3;
                    a.Edge = 0;
                    return a;
                case ModuleSlot.Edge:
                    int edge = a.Edge & 3;
                    if (edge == 0)
                    {
                        a.Cell = new Vector2Int(a.Cell.x, a.Cell.y + 1);
                        edge = 2;
                    }
                    else if (edge == 1)
                    {
                        a.Cell = new Vector2Int(a.Cell.x + 1, a.Cell.y);
                        edge = 3;
                    }
                    a.Edge = edge;
                    // The front looks along the normal of the line, one way or the other; anything else means "not turned over".
                    int turns = a.Turns & 3;
                    a.Turns = ((turns ^ edge) & 1) == 0 ? turns : edge;
                    return a;
                default:
                    a.Turns = 0;
                    a.Edge = 0;
                    return a;
            }
        }

        /// <summary>True if the address is already in the canonical form of the slot (save validation).</summary>
        public bool IsCanonical(ModuleSlot slot)
        {
            if ((uint)Turns > 3 || (uint)Edge > 3) return false;
            return Equals(Canonical(slot));
        }

        public bool Equals(ModuleAddress other) =>
            Site == other.Site && Cell == other.Cell && Turns == other.Turns && Level == other.Level && Edge == other.Edge;

        public override bool Equals(object obj) => obj is ModuleAddress other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Site * 397 ^ Cell.GetHashCode();
                hash = hash * 31 + Turns;
                hash = hash * 31 + Level;
                return hash * 31 + Edge;
            }
        }

        public static bool operator ==(ModuleAddress a, ModuleAddress b) => a.Equals(b);
        public static bool operator !=(ModuleAddress a, ModuleAddress b) => !a.Equals(b);

        public override string ToString() => $"site {Site} cell ({Cell.x}, {Cell.y}) turns {Turns} level {Level} edge {Edge}";
    }

    /// <summary>
    /// The construction modules (plates, platforms, stairs, ramps, walls, door frames, railings, corner posts) as a static
    /// table in code. Modules float freely: they need no ground, stack in storeys of <see cref="Storey"/> levels and their
    /// decks count as standing ground for buildings. Pure data, no assets.
    /// </summary>
    public static class ConstructionCatalog
    {
        /// <summary>Height of one level (metres).</summary>
        public const float LevelStep = 1f;
        /// <summary>Levels per storey (4 m).</summary>
        public const int Storey = 4;
        /// <summary>
        /// Cells of one module (4 m): the raster every part snaps to (#476). Plates cover whole modules, edge parts exactly
        /// one module side, corner posts stand on module corners.
        /// </summary>
        public const int ModuleCells = 2;
        /// <summary>Thickness of a deck plate; it hangs below its level so its top surface lies exactly at the level.</summary>
        public const float PlateThickness = .3f;
        /// <summary>Thickness of walls, door frames, railings and corner posts (bounds and display).</summary>
        public const float WallThickness = .3f;
        public const int MinLevel = -64;
        public const int MaxLevel = 255;
        /// <summary>Most modules on a planet (limit and save validation).</summary>
        public const int MaxModules = 1024;

        private static readonly ModuleEntry[] entries;
        private static readonly ModuleEntry[] byKind;

        static ConstructionCatalog()
        {
            entries = new[]
            {
                new ModuleEntry("floor", ModuleKind.Floor, ModuleSlot.Floor, new Vector2Int(2, 2), 0, 0, 10, StageGate.Landing),
                new ModuleEntry("platform", ModuleKind.Platform, ModuleSlot.Floor, new Vector2Int(4, 4), 0, 0, 35, StageGate.Landing),
                // Stairs and ramps rise one storey (4 m), but their hand rails (Blender: up to 4.96 m) and curbs (4.25 m)
                // stand above the upper landing: the rule volume is rise + 1 m, so nothing is built into them.
                new ModuleEntry("stairs", ModuleKind.Stairs, ModuleSlot.Floor, new Vector2Int(1, 3), 5, 4, 25, StageGate.Landing),
                new ModuleEntry("ramp", ModuleKind.Ramp, ModuleSlot.Floor, new Vector2Int(2, 4), 5, 4, 40, StageGate.Landing),
                new ModuleEntry("wall", ModuleKind.Wall, ModuleSlot.Edge, new Vector2Int(2, 0), 4, 0, 8, StageGate.Landing),
                new ModuleEntry("doorframe", ModuleKind.DoorFrame, ModuleSlot.Edge, new Vector2Int(2, 0), 4, 0, 10, StageGate.Landing),
                new ModuleEntry("door", ModuleKind.Door, ModuleSlot.Edge, new Vector2Int(2, 0), 4, 0, 16, StageGate.ToolForge),
                new ModuleEntry("bardoor", ModuleKind.BarDoor, ModuleSlot.Edge, new Vector2Int(2, 0), 4, 0, 14, StageGate.ToolForge),
                new ModuleEntry("gate", ModuleKind.Gate, ModuleSlot.Edge, new Vector2Int(2, 0), 4, 0, 30, StageGate.Workshop),
                new ModuleEntry("window", ModuleKind.Window, ModuleSlot.Edge, new Vector2Int(2, 0), 4, 0, 10, StageGate.Resonator),
                new ModuleEntry("railing", ModuleKind.Railing, ModuleSlot.Edge, new Vector2Int(2, 0), 1.1f, 0, 4, StageGate.Landing),
                new ModuleEntry("corner", ModuleKind.Corner, ModuleSlot.Vertex, Vector2Int.zero, 1.1f, 0, 3, StageGate.Landing)
            };
            int highest = 0;
            foreach (var entry in entries) highest = Math.Max(highest, (int)entry.Kind);
            byKind = new ModuleEntry[highest + 1];
            foreach (var entry in entries)
            {
                if (entry.Kind == ModuleKind.None || byKind[(int)entry.Kind] != null)
                    throw new InvalidOperationException($"Bauteiltyp {entry.Kind} doppelt oder ungültig.");
                byKind[(int)entry.Kind] = entry;
            }
        }

        /// <summary>Every module type in panel order.</summary>
        public static IReadOnlyList<ModuleEntry> Entries => entries;

        /// <summary>Entry of a module type, or null for <see cref="ModuleKind.None"/> and unknown values.</summary>
        public static ModuleEntry Get(ModuleKind kind) =>
            kind > ModuleKind.None && (int)kind < byKind.Length ? byKind[(int)kind] : null;

        public static bool TryGet(string id, out ModuleEntry entry)
        {
            for (int i = 0; i < entries.Length; i++)
                if (string.Equals(entries[i].Id, id, StringComparison.Ordinal))
                {
                    entry = entries[i];
                    return true;
                }
            entry = null;
            return false;
        }

        /// <summary>Canonical address of a module type (unknown kinds: unchanged).</summary>
        public static ModuleAddress Canonical(ModuleKind kind, ModuleAddress address)
        {
            var entry = Get(kind);
            return entry != null ? address.Canonical(entry.Slot) : address;
        }
    }
}
