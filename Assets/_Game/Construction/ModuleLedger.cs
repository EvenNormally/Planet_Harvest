using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>A standing construction module. Changed only through <see cref="ModuleLedger"/> (and <see cref="ModuleRules"/>).</summary>
    public sealed class Module
    {
        internal Module(int id, ModuleKind kind, ModuleAddress address)
        {
            Id = id;
            Kind = kind;
            Entry = ConstructionCatalog.Get(kind);
            Address = address;
            ModuleLedger.Interval(Entry, address.Level, out float bottom, out float top);
            Bottom = bottom;
            Top = top;
            Cells = ModuleLedger.FloorCells(Entry, address);
        }

        /// <summary>Stable id &gt; 0 (save, network). Ids rise and are never reused.</summary>
        public int Id { get; }
        public ModuleKind Kind { get; }
        public ModuleEntry Entry { get; }
        /// <summary>Canonical address (<see cref="ModuleAddress.Canonical"/>).</summary>
        public ModuleAddress Address { get; }
        /// <summary>Lowest height of its volume above the site's tangent plane (metres).</summary>
        public float Bottom { get; }
        /// <summary>Highest height of its volume above the site's tangent plane (metres).</summary>
        public float Top { get; }
        /// <summary>Floor slot: occupied cells. Edge and vertex slot: an empty rectangle at <see cref="ModuleAddress.Cell"/>.</summary>
        public RectInt Cells { get; }

        public override string ToString() => $"{Entry.Id} #{Id} at {Address}";
    }

    /// <summary>
    /// The standing construction modules of a world (pure; host state, synchronised to guests). Ids rise and are never
    /// reused; <see cref="All"/> is in ascending id order, so every query is deterministic. A per-site slot index (floor
    /// cells, unit edge segments, vertices) answers column and overlap queries without scanning all modules and without
    /// allocating.
    /// <para>Overlap rules (open intervals, <see cref="BuildVolumes.Epsilon"/>): floor-slot modules occupy their cells times
    /// [level − <see cref="ConstructionCatalog.PlateThickness"/>, level + height]; two of them conflict when their cells and
    /// intervals overlap. Edge modules occupy their unit segments of a grid line times [level, level + height] and conflict
    /// only with edge modules on a shared segment; vertex modules only with the same vertex. A building conflicts with a
    /// floor-slot module by the same rule and with edge and vertex modules strictly inside its cells
    /// (<see cref="OverlapsBox"/>).</para>
    /// </summary>
    public sealed class ModuleLedger
    {
        /// <summary>Ints per module in <see cref="Capture"/>: id, kind | turns &lt;&lt; 8 | edge &lt;&lt; 10, site, cell x, cell y, level.</summary>
        public const int PackedStride = 6;

        private const byte CellLayer = 0, HorizontalLayer = 1, VerticalLayer = 2, VertexLayer = 3;

        /// <summary>Key of the slot index: a floor cell, a unit grid-line segment or a vertex.</summary>
        private readonly struct SlotKey : IEquatable<SlotKey>
        {
            private readonly int x, y;
            private readonly byte layer;

            public SlotKey(int x, int y, byte layer)
            {
                this.x = x;
                this.y = y;
                this.layer = layer;
            }

            public bool Equals(SlotKey other) => x == other.x && y == other.y && layer == other.layer;
            public override bool Equals(object obj) => obj is SlotKey other && Equals(other);
            public override int GetHashCode() => unchecked((x * 73856093) ^ (y * 19349663) ^ (layer * 83492791));
        }

        private sealed class SiteIndex
        {
            public readonly List<Module> Modules = new List<Module>(8);
            public readonly Dictionary<SlotKey, List<Module>> Slots = new Dictionary<SlotKey, List<Module>>(32);
            /// <summary>Distinct levels of the decks (floors, platforms) of the site, ascending.</summary>
            public readonly List<int> DeckLevels = new List<int>(2);
            public readonly Dictionary<int, int> DeckLevelUse = new Dictionary<int, int>(2);
        }

        private readonly List<Module> modules = new List<Module>(16);
        private readonly Dictionary<int, Module> byId = new Dictionary<int, Module>(16);
        private readonly Dictionary<int, SiteIndex> bySite = new Dictionary<int, SiteIndex>(4);
        /// <summary>Ids of the sites holding modules, ascending.</summary>
        private readonly List<int> indexedSites = new List<int>(4);

        public int Count => modules.Count;
        /// <summary>Id the next module gets.</summary>
        public int NextId { get; private set; } = 1;
        /// <summary>Changes with every add, removal and restore (network sync, scene rebuild).</summary>
        public int Revision { get; private set; }
        /// <summary>Every module in ascending id order.</summary>
        public IReadOnlyList<Module> All => modules;

        // ------------------------------------------------------------------ geometry (static, pure)

        /// <summary>Floor slot: occupied cells of an address. Edge and vertex slot: an empty rectangle at its cell.</summary>
        public static RectInt FloorCells(ModuleEntry entry, ModuleAddress address)
        {
            if (entry == null || entry.Slot != ModuleSlot.Floor) return new RectInt(address.Cell, Vector2Int.zero);
            return new RectInt(address.Cell, SurfaceGrid.Extent(entry.Cells, address.Turns));
        }

        /// <summary>
        /// Vertical interval (heights above the site's tangent plane) of a module at <paramref name="level"/>: plates
        /// [level − plate, level], stairs and ramps [level, level + height] (they stand on their level, so also on a plate
        /// of that level, #478), edge and vertex slot [level, level + height].
        /// </summary>
        public static void Interval(ModuleEntry entry, int level, out float bottom, out float top)
        {
            float at = level * ConstructionCatalog.LevelStep;
            float height = entry != null ? entry.Height : 0;
            bottom = entry != null && entry.Slot == ModuleSlot.Floor && !entry.Sloped ? at - ConstructionCatalog.PlateThickness : at;
            top = at + height;
        }

        /// <summary>
        /// Phase of the module raster at a point of a site (plane coordinates in cells; each component 0 …
        /// <see cref="ConstructionCatalog.ModuleCells"/> − 1): that of the nearest deck, without a deck that of the nearest
        /// edge or corner part, on an empty site the origin (0, 0). So everything joins what already stands, also parts of
        /// older saves that stand off the raster of the origin. Ties: the older part. No allocation.
        /// </summary>
        public Vector2Int PhaseAt(int site, double u, double v)
        {
            if (!bySite.TryGetValue(site, out var index)) return Vector2Int.zero;
            Module best = null;
            double nearest = double.MaxValue;
            bool bestDeck = false;
            for (int i = 0; i < index.Modules.Count; i++)
            {
                var module = index.Modules[i];
                var entry = module.Entry;
                bool deck = entry.IsDeck;
                // Stairs and ramps follow the raster of their decks, they never set it; edges only while no deck stands.
                if (!deck && (bestDeck || entry.Slot == ModuleSlot.Floor)) continue;
                var cell = module.Address.Cell;
                double x1 = cell.x, y1 = cell.y;
                if (deck)
                {
                    x1 += module.Cells.width;
                    y1 += module.Cells.height;
                }
                else if (entry.Slot == ModuleSlot.Edge)
                {
                    if (module.Address.Edge == 2) x1 += Math.Max(1, entry.Cells.x);
                    else y1 += Math.Max(1, entry.Cells.x);
                }
                double dx = Math.Max(Math.Max(cell.x - u, u - x1), 0), dy = Math.Max(Math.Max(cell.y - v, v - y1), 0);
                double distance = dx * dx + dy * dy;
                if (best != null && deck == bestDeck && distance >= nearest) continue;
                best = module;
                nearest = distance;
                bestDeck = deck;
            }
            return best == null ? Vector2Int.zero : new Vector2Int(Residue(best.Address.Cell.x), Residue(best.Address.Cell.y));
        }

        /// <summary>Non-negative remainder of a cell coordinate in the module raster.</summary>
        public static int Residue(int cell)
        {
            int r = cell % ConstructionCatalog.ModuleCells;
            return r < 0 ? r + ConstructionCatalog.ModuleCells : r;
        }

        /// <summary>
        /// True if a module (canonical address) conflicts with a box of <paramref name="cells"/> ×
        /// [<paramref name="bottom"/>, <paramref name="top"/>] (a building): floor slot by cells and open intervals, edge and
        /// vertex slot when they run strictly inside the cells and their intervals overlap.
        /// </summary>
        public static bool ConflictsWithBox(ModuleEntry entry, ModuleAddress address, RectInt cells, float bottom, float top)
        {
            if (entry == null || cells.width <= 0 || cells.height <= 0) return false;
            Interval(entry, address.Level, out float m0, out float m1);
            if (!BuildVolumes.Intervals(m0, m1, bottom, top)) return false;
            switch (entry.Slot)
            {
                case ModuleSlot.Floor:
                    return BuildingLedger.Overlaps(FloorCells(entry, address), cells);
                case ModuleSlot.Edge:
                    int length = Math.Max(1, entry.Cells.x);
                    if (address.Edge == 2)
                        return cells.yMin < address.Cell.y && address.Cell.y < cells.yMax &&
                               address.Cell.x < cells.xMax && address.Cell.x + length > cells.xMin;
                    return cells.xMin < address.Cell.x && address.Cell.x < cells.xMax &&
                           address.Cell.y < cells.yMax && address.Cell.y + length > cells.yMin;
                default:
                    return cells.xMin < address.Cell.x && address.Cell.x < cells.xMax &&
                           cells.yMin < address.Cell.y && address.Cell.y < cells.yMax;
            }
        }

        /// <summary>
        /// The volume of a module (canonical address) as a planet-local box, to compare with things of another site
        /// (<see cref="FrameBoxes"/>): floor slot its cells, edge and vertex slot with <see cref="ConstructionCatalog.WallThickness"/>,
        /// or against a building (<paramref name="asLine"/>) without any: a wall may stand along its outline, like within one site.
        /// </summary>
        public static FrameBox BoxOf(in BuildSite site, ModuleEntry entry, ModuleAddress address, bool asLine)
        {
            const double cell = SurfaceGrid.CellSize;
            double half = asLine ? 0 : ConstructionCatalog.WallThickness * .5;
            Interval(entry, address.Level, out float bottom, out float top);
            double x0 = address.Cell.x * cell, y0 = address.Cell.y * cell, x1 = x0, y1 = y0;
            if (entry.Slot == ModuleSlot.Floor)
            {
                RectInt cells = FloorCells(entry, address);
                x1 = cells.xMax * cell;
                y1 = cells.yMax * cell;
            }
            else
            {
                bool alongX = entry.Slot == ModuleSlot.Edge && address.Edge == 2, alongY = entry.Slot == ModuleSlot.Edge && !alongX;
                double length = Math.Max(1, entry.Cells.x) * cell;
                if (alongX) x1 += length;
                else { x0 -= half; x1 += half; }
                if (alongY) y1 += length;
                else { y0 -= half; y1 += half; }
            }
            return FrameBoxes.Upright(site, x0, y0, x1, y1, bottom, top);
        }

        // ------------------------------------------------------------------ queries

        public Module Find(int id) => byId.TryGetValue(id, out var module) ? module : null;

        public bool TryGet(int id, out Module module) => byId.TryGetValue(id, out module);

        /// <summary>Number of modules on a build site.</summary>
        public int CountInSite(int site) => bySite.TryGetValue(site, out var index) ? index.Modules.Count : 0;

        /// <summary>
        /// True if a module of <paramref name="kind"/> at <paramref name="address"/> (canonicalised here) would conflict with a
        /// standing module other than <paramref name="ignoreId"/>. Unknown kinds conflict with nothing.
        /// </summary>
        public bool Overlaps(ModuleKind kind, ModuleAddress address, int ignoreId)
        {
            var entry = ConstructionCatalog.Get(kind);
            if (entry == null || !bySite.TryGetValue(address.Site, out var index)) return false;
            address = address.Canonical(entry.Slot);
            Interval(entry, address.Level, out float bottom, out float top);
            switch (entry.Slot)
            {
                case ModuleSlot.Floor:
                    RectInt cells = FloorCells(entry, address);
                    for (int y = cells.yMin; y < cells.yMax; y++)
                    for (int x = cells.xMin; x < cells.xMax; x++)
                        if (AnyInterval(index, new SlotKey(x, y, CellLayer), bottom, top, ignoreId)) return true;
                    return false;
                case ModuleSlot.Edge:
                    int length = Math.Max(1, entry.Cells.x);
                    for (int i = 0; i < length; i++)
                        if (AnyInterval(index, SegmentKey(address, i), bottom, top, ignoreId)) return true;
                    return false;
                default:
                    return AnyInterval(index, new SlotKey(address.Cell.x, address.Cell.y, VertexLayer), bottom, top, ignoreId);
            }
        }

        /// <summary>
        /// True if a box of <paramref name="cells"/> × [<paramref name="bottom"/>, <paramref name="top"/>] on a site (a
        /// building) conflicts with a module other than <paramref name="ignoreId"/> (<see cref="ConflictsWithBox"/>).
        /// </summary>
        public bool OverlapsBox(int site, RectInt cells, float bottom, float top, int ignoreId)
        {
            if (cells.width <= 0 || cells.height <= 0 || !bySite.TryGetValue(site, out var index)) return false;
            long area = (long)cells.width * cells.height;
            if (area * 4 >= index.Modules.Count)
            {
                // Few modules on the site: test each of them.
                for (int i = 0; i < index.Modules.Count; i++)
                {
                    var module = index.Modules[i];
                    if (module.Id != ignoreId && ConflictsWithBox(module.Entry, module.Address, cells, bottom, top)) return true;
                }
                return false;
            }
            // Many modules: look only at the slots inside the rectangle.
            for (int y = cells.yMin; y < cells.yMax; y++)
            for (int x = cells.xMin; x < cells.xMax; x++)
            {
                if (AnyBox(index, new SlotKey(x, y, CellLayer), cells, bottom, top, ignoreId)) return true;
                // Segments and vertices on the inner grid lines only (strictly inside).
                if (y > cells.yMin && AnyBox(index, new SlotKey(x, y, HorizontalLayer), cells, bottom, top, ignoreId)) return true;
                if (x > cells.xMin && AnyBox(index, new SlotKey(x, y, VerticalLayer), cells, bottom, top, ignoreId)) return true;
                if (x > cells.xMin && y > cells.yMin && AnyBox(index, new SlotKey(x, y, VertexLayer), cells, bottom, top, ignoreId))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True if a planet-local box of <paramref name="ownSite"/> (a part, or a <paramref name="building"/>) overlaps a module
        /// of ANOTHER site: within one site cells and levels decide, across sites the boxes. No allocation.
        /// </summary>
        public bool OverlapsAcross(in FrameBox box, bool building, int ownSite, BuildSites sites)
        {
            if (sites == null) return false;
            for (int s = 0; s < indexedSites.Count; s++)
            {
                int id = indexedSites[s];
                if (id == ownSite || !sites.TryGet(id, out var site)) continue;
                var list = bySite[id].Modules;
                for (int i = 0; i < list.Count; i++)
                    if (FrameBoxes.Overlap(box, BoxOf(site, list[i].Entry, list[i].Address, building))) return true;
            }
            return false;
        }

        /// <summary>
        /// Distance (metres, in the site plane) from a planet-local point to the nearest module of a site; 0 above or below
        /// one, infinite on a site without modules. Modules more than <paramref name="heightReach"/> metres above or below the
        /// point do not count. No allocation.
        /// </summary>
        public double GapTo(in BuildSite site, Vector3 localPoint, double heightReach = double.PositiveInfinity)
        {
            if (!bySite.TryGetValue(site.Id, out var index)) return double.PositiveInfinity;
            new SiteFrame(site).Plane(localPoint, out double u, out double v);
            double height = SurfaceGrid.HeightAbovePlane(site, localPoint);
            const double cell = SurfaceGrid.CellSize;
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < index.Modules.Count; i++)
            {
                var module = index.Modules[i];
                if (module.Bottom - height > heightReach || height - module.Top > heightReach) continue;
                var entry = module.Entry;
                var at = module.Address.Cell;
                double x0 = at.x * cell, y0 = at.y * cell, x1 = x0, y1 = y0;
                if (entry.Slot == ModuleSlot.Floor)
                {
                    x1 = module.Cells.xMax * cell;
                    y1 = module.Cells.yMax * cell;
                }
                else if (entry.Slot == ModuleSlot.Edge)
                {
                    if (module.Address.Edge == 2) x1 += Math.Max(1, entry.Cells.x) * cell;
                    else y1 += Math.Max(1, entry.Cells.x) * cell;
                }
                double dx = Math.Max(Math.Max(x0 - u, u - x1), 0), dy = Math.Max(Math.Max(y0 - v, v - y1), 0);
                nearest = Math.Min(nearest, dx * dx + dy * dy);
            }
            return Math.Sqrt(nearest);
        }

        /// <summary>True if every cell of <paramref name="cells"/> has a floor or platform whose top is exactly at <paramref name="level"/>.</summary>
        public bool FloorCovers(int site, RectInt cells, int level)
        {
            if (cells.width <= 0 || cells.height <= 0 || !bySite.TryGetValue(site, out var index)) return false;
            for (int y = cells.yMin; y < cells.yMax; y++)
            for (int x = cells.xMin; x < cells.xMax; x++)
                if (DeckIn(index, x, y, level) == 0) return false;
            return true;
        }

        /// <summary>Id of the floor or platform whose top is at <paramref name="level"/> in a cell, or 0.</summary>
        public int FloorAt(int site, Vector2Int cell, int level) =>
            bySite.TryGetValue(site, out var index) ? DeckIn(index, cell.x, cell.y, level) : 0;

        /// <summary>Id of the corner post on a grid vertex whose foot is at <paramref name="level"/>, or 0.</summary>
        public int VertexAt(int site, Vector2Int node, int level)
        {
            if (!bySite.TryGetValue(site, out var index) || !index.Slots.TryGetValue(new SlotKey(node.x, node.y, VertexLayer), out var list))
                return 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Address.Level == level) return list[i].Id;
            return 0;
        }

        /// <summary>
        /// Strongest pull (0 … 1, <see cref="DeckField.Weight"/>) of the plates, stairs and ramps of a site on a point at plane
        /// coordinates (metres) and a height above the site plane. Looks only at the cells within
        /// <see cref="DeckField.EdgeFade"/>. No allocation.
        /// </summary>
        internal float DeckPull(int site, double u, double v, double height)
        {
            if (!bySite.TryGetValue(site, out var index)) return 0;
            const double cell = SurfaceGrid.CellSize;
            int x0 = (int)Math.Floor((u - DeckField.EdgeFade) / cell), x1 = (int)Math.Floor((u + DeckField.EdgeFade) / cell);
            int y0 = (int)Math.Floor((v - DeckField.EdgeFade) / cell), y1 = (int)Math.Floor((v + DeckField.EdgeFade) / cell);
            float best = 0;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (!index.Slots.TryGetValue(new SlotKey(x, y, CellLayer), out var list)) continue;
                double dx = Math.Max(Math.Max(x * cell - u, u - (x + 1) * cell), 0), dy = Math.Max(Math.Max(y * cell - v, v - (y + 1) * cell), 0);
                double aside = Math.Sqrt(dx * dx + dy * dy);
                for (int i = 0; i < list.Count; i++)
                {
                    double above = height - list[i].Address.Level * (double)ConstructionCatalog.LevelStep;
                    best = Math.Max(best, DeckField.Weight(aside, above, list[i].Entry.Height));
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ deck levels (DeckGround)

        /// <summary>Number of sites holding modules.</summary>
        internal int IndexedSiteCount => indexedSites.Count;

        /// <summary>Id of the <paramref name="index"/>-th site holding modules (ascending).</summary>
        internal int IndexedSite(int index) => indexedSites[index];

        /// <summary>Number of distinct deck levels of a site.</summary>
        internal int DeckLevelCount(int site) => bySite.TryGetValue(site, out var index) ? index.DeckLevels.Count : 0;

        /// <summary>The <paramref name="i"/>-th distinct deck level of a site (ascending).</summary>
        internal int DeckLevel(int site, int i) => bySite[site].DeckLevels[i];

        // ------------------------------------------------------------------ changes

        /// <summary>
        /// Enters a module (address canonicalised) and returns its new id. Only shape and range are checked here
        /// (known kind, turns and edge 0..3, level range, <see cref="ConstructionCatalog.MaxModules"/>); the rules
        /// (<see cref="ModuleRules.Place"/>) check overlap, site and credits first.
        /// </summary>
        public int Add(ModuleKind kind, ModuleAddress address)
        {
            var entry = ConstructionCatalog.Get(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));
            if ((uint)address.Turns > 3 || (uint)address.Edge > 3 || address.Level < ConstructionCatalog.MinLevel ||
                address.Level > ConstructionCatalog.MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(address));
            if (modules.Count >= ConstructionCatalog.MaxModules) throw new InvalidOperationException("too many modules");
            var module = new Module(NextId++, kind, address.Canonical(entry.Slot));
            Insert(module);
            Revision++;
            return module.Id;
        }

        /// <summary>Removes a module; false for unknown ids. The id is never handed out again.</summary>
        public bool Remove(int id)
        {
            if (!byId.TryGetValue(id, out var module)) return false;
            modules.RemoveAt(IndexOf(id));
            byId.Remove(id);
            Unindex(module);
            Revision++;
            return true;
        }

        // ------------------------------------------------------------------ save and network

        /// <summary>Every module in ascending id order, <see cref="PackedStride"/> ints each (new array).</summary>
        public int[] Capture()
        {
            var packed = new int[modules.Count * PackedStride];
            for (int i = 0; i < modules.Count; i++)
            {
                var module = modules[i];
                var a = module.Address;
                int o = i * PackedStride;
                packed[o] = module.Id;
                packed[o + 1] = (int)module.Kind | (a.Turns << 8) | (a.Edge << 10);
                packed[o + 2] = a.Site;
                packed[o + 3] = a.Cell.x;
                packed[o + 4] = a.Cell.y;
                packed[o + 5] = a.Level;
            }
            return packed;
        }

        /// <summary>
        /// Replaces every module with validated data (throws <see cref="ArgumentException"/> otherwise; nothing changes then).
        /// Sites are not checked here (pass them to <see cref="Validate"/> first). <see cref="NextId"/> becomes the larger of
        /// <paramref name="nextId"/> and the highest id + 1.
        /// </summary>
        public void Restore(int[] packed, int nextId)
        {
            if (!Validate(packed, nextId, null, out string problem)) throw new ArgumentException(problem, nameof(packed));
            modules.Clear();
            byId.Clear();
            bySite.Clear();
            indexedSites.Clear();
            int highest = 0;
            int count = packed != null ? packed.Length / PackedStride : 0;
            for (int i = 0; i < count; i++)
            {
                Unpack(packed, i, out int id, out var kind, out var address);
                Insert(new Module(id, kind, address));
                highest = Math.Max(highest, id);
            }
            NextId = Math.Max(Math.Max(1, nextId), highest + 1);
            Revision++;
        }

        /// <summary>
        /// Checks loaded or received modules: length a multiple of <see cref="PackedStride"/>, at most
        /// <see cref="ConstructionCatalog.MaxModules"/>, positive ids rising strictly and below <paramref name="nextId"/>,
        /// known kinds, no unknown bits, turns and edge 0..3 in canonical form, levels in range, known sites
        /// (<paramref name="siteKnown"/>; null = not checked) and no two modules conflicting. Null and empty are valid.
        /// </summary>
        public static bool Validate(int[] packed, int nextId, Func<int, bool> siteKnown, out string problem)
        {
            problem = null;
            if (nextId < 0) { problem = "negative module id counter"; return false; }
            if (packed == null || packed.Length == 0) return true;
            if (packed.Length % PackedStride != 0) { problem = $"module data length {packed.Length} is not a multiple of {PackedStride}"; return false; }
            int count = packed.Length / PackedStride;
            if (count > ConstructionCatalog.MaxModules) { problem = $"too many modules ({count} > {ConstructionCatalog.MaxModules})"; return false; }
            var scratch = new ModuleLedger();
            int previous = 0;
            for (int i = 0; i < count; i++)
            {
                int o = i * PackedStride;
                int id = packed[o], bits = packed[o + 1];
                if (id <= previous) { problem = $"module id {id} is not rising (after {previous})"; return false; }
                if (id >= nextId) { problem = $"module id {id} is not below the id counter {nextId}"; return false; }
                previous = id;
                if (bits < 0 || bits >> 12 != 0) { problem = $"module {id} has unknown bits"; return false; }
                Unpack(packed, i, out _, out var kind, out var address);
                var entry = ConstructionCatalog.Get(kind);
                if (entry == null) { problem = $"module {id} has the unknown kind {(int)kind}"; return false; }
                if (!address.IsCanonical(entry.Slot)) { problem = $"module {id} has an invalid turn or edge"; return false; }
                if (address.Level < ConstructionCatalog.MinLevel || address.Level > ConstructionCatalog.MaxLevel)
                { problem = $"module {id} has the level {address.Level} out of range"; return false; }
                if (address.Site < 0 || (siteKnown != null && !siteKnown(address.Site)))
                { problem = $"module {id} names the missing site {address.Site}"; return false; }
                if (scratch.Overlaps(kind, address, 0)) { problem = $"module {id} overlaps another module"; return false; }
                scratch.Insert(new Module(id, kind, address));
            }
            return true;
        }

        private static void Unpack(int[] packed, int index, out int id, out ModuleKind kind, out ModuleAddress address)
        {
            int o = index * PackedStride;
            id = packed[o];
            int bits = packed[o + 1];
            kind = (ModuleKind)(bits & 0xFF);
            address = new ModuleAddress(packed[o + 2], new Vector2Int(packed[o + 3], packed[o + 4]), (bits >> 8) & 3,
                packed[o + 5], (bits >> 10) & 3);
        }

        // ------------------------------------------------------------------ index

        private static SlotKey SegmentKey(ModuleAddress canonical, int i) => canonical.Edge == 2
            ? new SlotKey(canonical.Cell.x + i, canonical.Cell.y, HorizontalLayer)
            : new SlotKey(canonical.Cell.x, canonical.Cell.y + i, VerticalLayer);

        private static bool AnyInterval(SiteIndex index, SlotKey key, float bottom, float top, int ignoreId)
        {
            if (!index.Slots.TryGetValue(key, out var list)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var module = list[i];
                if (module.Id != ignoreId && BuildVolumes.Intervals(bottom, top, module.Bottom, module.Top)) return true;
            }
            return false;
        }

        private static bool AnyBox(SiteIndex index, SlotKey key, RectInt cells, float bottom, float top, int ignoreId)
        {
            if (!index.Slots.TryGetValue(key, out var list)) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var module = list[i];
                if (module.Id != ignoreId && ConflictsWithBox(module.Entry, module.Address, cells, bottom, top)) return true;
            }
            return false;
        }

        private static int DeckIn(SiteIndex index, int x, int y, int level)
        {
            if (!index.Slots.TryGetValue(new SlotKey(x, y, CellLayer), out var list)) return 0;
            for (int i = 0; i < list.Count; i++)
            {
                var module = list[i];
                if (module.Entry.IsDeck && module.Address.Level == level) return module.Id;
            }
            return 0;
        }

        /// <summary>Adds a module (ids must rise) to the list and the indices.</summary>
        private void Insert(Module module)
        {
            modules.Add(module);
            byId.Add(module.Id, module);
            int site = module.Address.Site;
            if (!bySite.TryGetValue(site, out var index))
            {
                index = new SiteIndex();
                bySite.Add(site, index);
                int at = indexedSites.BinarySearch(site);
                indexedSites.Insert(at < 0 ? ~at : at, site);
            }
            index.Modules.Add(module);
            ForEachKey(module, index, true);
            if (module.Entry.IsDeck)
            {
                int level = module.Address.Level;
                index.DeckLevelUse.TryGetValue(level, out int use);
                index.DeckLevelUse[level] = use + 1;
                if (use == 0)
                {
                    int at = index.DeckLevels.BinarySearch(level);
                    index.DeckLevels.Insert(at < 0 ? ~at : at, level);
                }
            }
        }

        private void Unindex(Module module)
        {
            int site = module.Address.Site;
            if (!bySite.TryGetValue(site, out var index)) return;
            index.Modules.Remove(module);
            ForEachKey(module, index, false);
            if (module.Entry.IsDeck && index.DeckLevelUse.TryGetValue(module.Address.Level, out int use))
            {
                if (use <= 1)
                {
                    index.DeckLevelUse.Remove(module.Address.Level);
                    index.DeckLevels.Remove(module.Address.Level);
                }
                else index.DeckLevelUse[module.Address.Level] = use - 1;
            }
            if (index.Modules.Count == 0)
            {
                bySite.Remove(site);
                indexedSites.Remove(site);
            }
        }

        private static void ForEachKey(Module module, SiteIndex index, bool add)
        {
            var entry = module.Entry;
            var address = module.Address;
            switch (entry.Slot)
            {
                case ModuleSlot.Floor:
                    RectInt cells = module.Cells;
                    for (int y = cells.yMin; y < cells.yMax; y++)
                    for (int x = cells.xMin; x < cells.xMax; x++)
                        Touch(index, new SlotKey(x, y, CellLayer), module, add);
                    break;
                case ModuleSlot.Edge:
                    int length = Math.Max(1, entry.Cells.x);
                    for (int i = 0; i < length; i++) Touch(index, SegmentKey(address, i), module, add);
                    break;
                default:
                    Touch(index, new SlotKey(address.Cell.x, address.Cell.y, VertexLayer), module, add);
                    break;
            }
        }

        private static void Touch(SiteIndex index, SlotKey key, Module module, bool add)
        {
            if (add)
            {
                if (!index.Slots.TryGetValue(key, out var list))
                {
                    list = new List<Module>(2);
                    index.Slots.Add(key, list);
                }
                list.Add(module);
                return;
            }
            if (!index.Slots.TryGetValue(key, out var held)) return;
            held.Remove(module);
            if (held.Count == 0) index.Slots.Remove(key);
        }

        private int IndexOf(int id)
        {
            int lo = 0, hi = modules.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                int at = modules[mid].Id;
                if (at == id) return mid;
                if (at < id) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }
    }
}
