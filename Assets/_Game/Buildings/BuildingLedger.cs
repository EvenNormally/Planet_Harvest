using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>Saved state bits of a building (only what cannot be computed). Unknown bits are rejected.</summary>
    [Flags]
    public enum BuildingFlags
    {
        None = 0,
        /// <summary>Switched off by the player (e.g. hangar toggle).</summary>
        SwitchedOff = 1
    }

    /// <summary>One grid building in a save or network packet.</summary>
    [Serializable]
    public sealed class BuildingSnapshot
    {
        public int id;
        /// <summary><see cref="BuildingKind"/> value (stable numbers).</summary>
        public int kind;
        /// <summary>Build site, lowest cell and quarter turns; with the kind's cells it defines the pose.</summary>
        public GridAddress address;
        /// <summary>Foot height above the site's tangent plane (metres); the pose is recomputed from it bit for bit.</summary>
        public float foot;
        /// <summary>Foundation depth below the foot at build time (display).</summary>
        public float foundation;
        /// <summary>Level index (0 = level 1).</summary>
        public int level;
        /// <summary>Support baseline (<see cref="SupportCheck.Baseline"/>), the ulong bits stored as long.</summary>
        public long baseline;
        /// <summary>Content per <see cref="MaterialId"/> in cm³ (<see cref="HarvestInventory"/> units); null for kinds without storage.</summary>
        public long[] content;
        /// <summary><see cref="BuildingFlags"/> bits.</summary>
        public int flags;
        /// <summary>Kind-specific value: sorter = coupled reserve port (0 = none); 0 for every other kind.</summary>
        public int link;
    }

    /// <summary>All grid buildings of a world.</summary>
    [Serializable]
    public sealed class BuildingsSnapshot
    {
        /// <summary>Id the next building gets (ids rise and are never reused).</summary>
        public int nextId;
        public BuildingSnapshot[] buildings;
    }

    /// <summary>
    /// A standing grid building. Saved values plus runtime state that is computed, never saved (support, moving).
    /// Changed only through <see cref="BuildRules"/> and <see cref="BuildingLedger"/>.
    /// </summary>
    public sealed class Building
    {
        internal Building(int id, BuildingKind kind, HarvestInventory content)
        {
            Id = id;
            Kind = kind;
            Entry = BuildingCatalog.Get(kind);
            Content = content;
        }

        /// <summary>Stable id &gt; 0 (save, network; also the beam endpoint id of buffers and sorters).</summary>
        public int Id { get; }
        public BuildingKind Kind { get; }
        public BuildingEntry Entry { get; }
        public GridAddress Address { get; internal set; }
        /// <summary>Foot height above the site's tangent plane (metres).</summary>
        public float Foot { get; internal set; }
        public float Foundation { get; internal set; }
        /// <summary>Level index (0 = level 1).</summary>
        public int Level { get; internal set; }
        public ulong Baseline { get; internal set; }
        /// <summary>Stored material (buffer store); null for kinds without storage.</summary>
        public HarvestInventory Content { get; }
        public BuildingFlags Flags { get; internal set; }
        /// <summary>Kind-specific value (sorter: coupled reserve port, 0 = not coupled).</summary>
        public int Link { get; internal set; }

        // ------------------------------------------------------------------ runtime only (recomputed after loading)
        /// <summary>Being moved: out of operation until placed again or cancelled.</summary>
        public bool Moving { get; internal set; }
        public SupportState Support { get; internal set; } = SupportState.Carries;
        /// <summary>Share of the baseline probe points that still have ground (0..1).</summary>
        public float SupportShare { get; internal set; } = 1;

        public Vector2Int Cells => Entry.Cells;
        public bool SwitchedOff => (Flags & BuildingFlags.SwitchedOff) != 0;
        /// <summary>Out of operation: moving, switched off or without support.</summary>
        public bool Paused => Moving || SwitchedOff || Support == SupportState.Lost;
        /// <summary>Occupied cells of its site.</summary>
        public RectInt Occupied => SurfaceGrid.Cells(Address, Entry.Cells);
        /// <summary>Cells kept free next to it (workshop exit); width 0 for other kinds.</summary>
        public RectInt Reserved => BuildingCatalog.ReservedCells(Kind, Address);

        public override string ToString() => $"{Entry.Id} #{Id} at {Address}";
    }

    /// <summary>
    /// The standing grid buildings of a world (pure; host state, synchronised to guests). Ids rise and are never reused;
    /// iteration order is ascending id, so every query is deterministic. Material in buildings (buffer stores) is a line of
    /// its own in the material balance (<see cref="Holding(BuildingsSnapshot, MaterialId)"/>).
    /// </summary>
    public sealed class BuildingLedger
    {
        /// <summary>Most buildings on a planet (save validation).</summary>
        public const int MaxBuildings = 256;
        /// <summary>Largest absolute foot height (metres) a save may hold.</summary>
        public const float MaxFoot = 2000;

        private readonly List<Building> buildings = new List<Building>(16);

        public int Count => buildings.Count;
        /// <summary>Building by list position (ascending id).</summary>
        public Building this[int index] => buildings[index];
        public int NextId { get; private set; } = 1;
        /// <summary>Changes with every add, removal, move, upgrade and saved state change (not with content changes).</summary>
        public int Revision { get; private set; }

        /// <summary>Sum of the content revisions: changes whenever any stored material changes (network sync).</summary>
        public int ContentRevision
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < buildings.Count; i++)
                    if (buildings[i].Content != null) sum = unchecked(sum + buildings[i].Content.Revision);
                return sum;
            }
        }

        // ------------------------------------------------------------------ queries

        public bool TryGet(int id, out Building building)
        {
            int index = IndexOf(id);
            building = index >= 0 ? buildings[index] : null;
            return building != null;
        }

        /// <summary>The building with this id, or null.</summary>
        public Building Find(int id)
        {
            int index = IndexOf(id);
            return index >= 0 ? buildings[index] : null;
        }

        public int CountOf(BuildingKind kind)
        {
            int count = 0;
            for (int i = 0; i < buildings.Count; i++) if (buildings[i].Kind == kind) count++;
            return count;
        }

        /// <summary>Highest level of a type, -1 if none stands.</summary>
        public int HighestLevel(BuildingKind kind)
        {
            int level = -1;
            for (int i = 0; i < buildings.Count; i++)
                if (buildings[i].Kind == kind) level = Math.Max(level, buildings[i].Level);
            return level;
        }

        /// <summary>Number of buildings on a build site.</summary>
        public int CountInSite(int site)
        {
            int count = 0;
            for (int i = 0; i < buildings.Count; i++) if (buildings[i].Address.Site == site) count++;
            return count;
        }

        /// <summary>
        /// Fills <paramref name="occupied"/> and <paramref name="reserved"/> (both cleared first; either may be null) with
        /// the cell rectangles of a site (grid display). <paramref name="ignoreId"/> leaves one building out (moving).
        /// </summary>
        public void CellsOf(int site, List<RectInt> occupied, List<RectInt> reserved, int ignoreId = 0)
        {
            occupied?.Clear();
            reserved?.Clear();
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i];
                if (building.Address.Site != site || building.Id == ignoreId) continue;
                occupied?.Add(building.Occupied);
                if (reserved != null && building.Entry.HasReserved) reserved.Add(building.Reserved);
            }
        }

        /// <summary>
        /// The building whose occupied cells (or, with <paramref name="includeReserved"/>, kept-free cells) overlap a
        /// rectangle of a site, ignoring <paramref name="ignoreId"/>; null if none.
        /// </summary>
        public Building Overlapping(int site, RectInt cells, int ignoreId, bool includeReserved)
        {
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i];
                if (building.Address.Site != site || building.Id == ignoreId) continue;
                if (Overlaps(building.Occupied, cells)) return building;
                if (includeReserved && building.Entry.HasReserved && Overlaps(building.Reserved, cells)) return building;
            }
            return null;
        }

        /// <summary>Material held by all buildings (live counterpart of the balance line).</summary>
        public long Holding(MaterialId material)
        {
            if (!HarvestInventory.IsResource(material)) return 0;
            long total = 0;
            for (int i = 0; i < buildings.Count; i++)
                if (buildings[i].Content != null) total += buildings[i].Content.AmountOf(material);
            return total;
        }

        /// <summary>
        /// Finale settlement (Plan §8 F1): moves the stored material of every building whose material is in
        /// <paramref name="program"/> (null: every resource) into <paramref name="into"/> as far as it fits; other
        /// materials stay stored. Returns the moved volume (cm³). The layout (<see cref="Revision"/>) does not change.
        /// </summary>
        public long DrainContents(HarvestInventory into, FreightProgram program)
        {
            if (into == null) return 0;
            long moved = 0;
            for (int i = 0; i < buildings.Count; i++)
            {
                var content = buildings[i].Content;
                if (content == null || content.Amount == 0) continue;
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                {
                    var material = (MaterialId)m;
                    long amount = content.AmountOf(material);
                    if (amount <= 0 || (program != null ? !program.Contains(material) : !HarvestInventory.IsResource(material))) continue;
                    moved += content.TransferTo(into, material, amount);
                }
            }
            return moved;
        }

        /// <summary>Rectangle overlap that treats empty rectangles as overlapping nothing.</summary>
        public static bool Overlaps(RectInt a, RectInt b) =>
            a.width > 0 && a.height > 0 && b.width > 0 && b.height > 0 &&
            a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;

        // ------------------------------------------------------------------ runtime state (public: scene and host)

        /// <summary>Marks a building as being moved (out of operation) or back. Runtime only.</summary>
        public bool SetMoving(int id, bool moving)
        {
            var building = Find(id);
            if (building == null) return false;
            building.Moving = moving;
            return true;
        }

        /// <summary>Switches a building off or on (saved).</summary>
        public bool SetSwitchedOff(int id, bool off)
        {
            var building = Find(id);
            if (building == null) return false;
            var flags = off ? building.Flags | BuildingFlags.SwitchedOff : building.Flags & ~BuildingFlags.SwitchedOff;
            if (flags == building.Flags) return true;
            building.Flags = flags;
            Revision++;
            return true;
        }

        /// <summary>Sets the kind-specific value (sorter: coupled reserve port, 0 = none). Saved.</summary>
        public bool SetLink(int id, int link)
        {
            var building = Find(id);
            if (building == null || link < 0 || (link != 0 && building.Kind != BuildingKind.Sorter)) return false;
            if (building.Link == link) return true;
            building.Link = link;
            Revision++;
            return true;
        }

        // ------------------------------------------------------------------ changes (BuildRules)

        internal Building Add(BuildingKind kind, GridAddress address, float foot, float foundation, ulong baseline)
        {
            var entry = BuildingCatalog.Get(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));
            var content = entry.HasStorage ? new HarvestInventory(entry.StorageVolume(0)) : null;
            var building = new Building(NextId++, kind, content)
            {
                Address = address, Foot = foot, Foundation = foundation, Baseline = baseline
            };
            buildings.Add(building);
            Revision++;
            return building;
        }

        internal bool Remove(int id)
        {
            int index = IndexOf(id);
            if (index < 0) return false;
            buildings.RemoveAt(index);
            Revision++;
            return true;
        }

        internal void Relocate(Building building, GridAddress address, float foot, float foundation, ulong baseline)
        {
            building.Address = address;
            building.Foot = foot;
            building.Foundation = foundation;
            building.Baseline = baseline;
            building.Support = SupportState.Carries;
            building.SupportShare = 1;
            Revision++;
        }

        internal void SetLevel(Building building, int level)
        {
            building.Level = level;
            building.Content?.Expand(building.Entry.StorageVolume(level));
            Revision++;
        }

        internal void SetSupport(Building building, SupportState state, float share)
        {
            building.Support = state;
            building.SupportShare = share;
        }

        // ------------------------------------------------------------------ save and network

        /// <summary>Every building in ascending id order (new arrays).</summary>
        public BuildingsSnapshot Capture()
        {
            var state = new BuildingsSnapshot { nextId = NextId, buildings = new BuildingSnapshot[buildings.Count] };
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i];
                long[] content = null;
                if (building.Content != null)
                {
                    content = new long[HarvestInventory.MaterialSlots];
                    for (int m = 1; m < content.Length; m++) content[m] = building.Content.AmountOf((MaterialId)m);
                }
                state.buildings[i] = new BuildingSnapshot
                {
                    id = building.Id, kind = (int)building.Kind, address = building.Address, foot = building.Foot,
                    foundation = building.Foundation, level = building.Level, baseline = unchecked((long)building.Baseline),
                    content = content, flags = (int)building.Flags, link = building.Link
                };
            }
            return state;
        }

        /// <summary>
        /// Replaces every building with validated data (throws <see cref="ArgumentException"/> otherwise; nothing changes
        /// then). Runtime state starts fresh (supported, not moving) and must be recomputed. <see cref="NextId"/> becomes
        /// the larger of the saved counter and the highest id + 1.
        /// </summary>
        public void Restore(BuildingsSnapshot state, BuildSiteSnapshot[] sites, FreightProgram program)
        {
            if (!Validate(state, sites, program, out string error)) throw new ArgumentException(error, nameof(state));
            buildings.Clear();
            int highest = 0;
            if (state?.buildings != null)
                foreach (var saved in state.buildings)
                {
                    var kind = (BuildingKind)saved.kind;
                    var entry = BuildingCatalog.Get(kind);
                    HarvestInventory content = null;
                    if (entry.HasStorage)
                    {
                        content = new HarvestInventory(entry.StorageVolume(saved.level));
                        if (saved.content != null)
                            for (int m = 1; m < saved.content.Length; m++)
                                if (saved.content[m] > 0) content.TryAdd((MaterialId)m, saved.content[m]);
                    }
                    buildings.Add(new Building(saved.id, kind, content)
                    {
                        Address = saved.address, Foot = saved.foot, Foundation = saved.foundation, Level = saved.level,
                        Baseline = unchecked((ulong)saved.baseline), Flags = (BuildingFlags)saved.flags, Link = saved.link
                    });
                    highest = Math.Max(highest, saved.id);
                }
            buildings.Sort((a, b) => a.Id.CompareTo(b.Id));
            NextId = Math.Max(Math.Max(1, state?.nextId ?? 1), highest + 1);
            Revision++;
        }

        /// <summary>
        /// True when <paramref name="state"/> describes exactly the standing buildings (same ids in the same order, kinds,
        /// addresses, foot heights, foundations, levels, baselines, flags and links); content is not compared. A network
        /// update with the same layout then only needs <see cref="RestoreContent"/>.
        /// </summary>
        public bool SameLayout(BuildingsSnapshot state)
        {
            int count = state?.buildings?.Length ?? 0;
            if (count != buildings.Count) return false;
            for (int i = 0; i < count; i++)
            {
                var saved = state.buildings[i];
                var building = buildings[i];
                if (saved == null || saved.id != building.Id || saved.kind != (int)building.Kind || saved.address != building.Address ||
                    saved.foot != building.Foot || saved.foundation != building.Foundation || saved.level != building.Level ||
                    unchecked((ulong)saved.baseline) != building.Baseline || saved.flags != (int)building.Flags ||
                    saved.link != building.Link)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Replaces only the stored material of validated data with the same layout (<see cref="SameLayout"/>); runtime
        /// state and <see cref="Revision"/> stay. False (nothing changed) when the layout differs. Replicas only: material
        /// is never booked here, the host's state is shown.
        /// </summary>
        public bool RestoreContent(BuildingsSnapshot state)
        {
            if (!SameLayout(state)) return false;
            int count = state?.buildings?.Length ?? 0;
            for (int i = 0; i < count; i++)
            {
                var content = buildings[i].Content;
                if (content == null) continue;
                var saved = state.buildings[i].content;
                bool same = true;
                for (int m = 1; m < HarvestInventory.MaterialSlots && same; m++)
                    same = content.AmountOf((MaterialId)m) == (saved != null && m < saved.Length ? saved[m] : 0);
                if (same) continue;
                content.Empty();
                if (saved != null)
                    for (int m = 1; m < saved.Length && m < HarvestInventory.MaterialSlots; m++)
                        if (saved[m] > 0) content.TryAdd((MaterialId)m, saved[m]);
            }
            return true;
        }

        /// <summary>
        /// Checks loaded or received buildings: at most <see cref="MaxBuildings"/>, no null entries, unique positive ids,
        /// known grid kinds, valid addresses on an existing site and fully inside its circle (kept-free cells too), finite
        /// values, levels in range, known flags, a link only on sorters, no overlapping buildings or buildings in another's
        /// kept-free cells, content only on storage kinds with the slot count, never negative, only materials of the freight
        /// program (null: any resource) and within the level's capacity, and the type limits (their highest value). Null and
        /// empty are valid.
        /// </summary>
        public static bool Validate(BuildingsSnapshot state, BuildSiteSnapshot[] sites, FreightProgram program, out string error)
        {
            error = null;
            if (state?.buildings == null || state.buildings.Length == 0)
            {
                if (state != null && state.nextId < 0) { error = "negative building id counter"; return false; }
                return true;
            }
            var list = state.buildings;
            if (state.nextId < 0) { error = "negative building id counter"; return false; }
            if (list.Length > MaxBuildings) { error = $"too many buildings ({list.Length} > {MaxBuildings})"; return false; }
            for (int i = 0; i < list.Length; i++)
            {
                var b = list[i];
                if (b == null) { error = $"building {i} is missing"; return false; }
                if (b.id <= 0) { error = $"building id {b.id} is not positive"; return false; }
                for (int j = 0; j < i; j++)
                    if (list[j] != null && list[j].id == b.id) { error = $"building id {b.id} is duplicated"; return false; }
                var entry = BuildingCatalog.Get((BuildingKind)b.kind);
                if (entry == null) { error = $"building {b.id} has the unknown kind {b.kind}"; return false; }
                if (!SurfaceGrid.IsValid(b.address)) { error = $"building {b.id} has invalid turns"; return false; }
                if (!TryFindSite(sites, b.address.Site, out var site)) { error = $"building {b.id} names the missing site {b.address.Site}"; return false; }
                if (!SurfaceGrid.Fits(site, b.address, entry.Cells)) { error = $"building {b.id} lies outside its site"; return false; }
                if (entry.HasReserved && !BuildRules.RectFits(site, BuildingCatalog.ReservedCells(entry.Kind, b.address)))
                { error = $"building {b.id} keeps free cells outside its site"; return false; }
                if (!SurfaceGrid.Finite(b.foot) || Math.Abs(b.foot) > MaxFoot || !SurfaceGrid.Finite(b.foundation) ||
                    b.foundation < 0 || b.foundation > MaxFoot)
                { error = $"building {b.id} has invalid heights"; return false; }
                if (b.level < 0 || b.level >= entry.Tiers) { error = $"building {b.id} has the invalid level {b.level}"; return false; }
                if ((b.flags & ~(int)BuildingFlags.SwitchedOff) != 0) { error = $"building {b.id} has unknown flags"; return false; }
                if (b.link < 0 || (b.link != 0 && entry.Kind != BuildingKind.Sorter))
                { error = $"building {b.id} has an invalid link"; return false; }
                if (!ValidContent(b, entry, program, out error)) return false;
            }
            for (int i = 0; i < list.Length; i++)
            for (int j = i + 1; j < list.Length; j++)
            {
                var a = list[i];
                var b = list[j];
                if (a.address.Site != b.address.Site) continue;
                var ea = BuildingCatalog.Get((BuildingKind)a.kind);
                var eb = BuildingCatalog.Get((BuildingKind)b.kind);
                RectInt ra = SurfaceGrid.Cells(a.address, ea.Cells), rb = SurfaceGrid.Cells(b.address, eb.Cells);
                if (Overlaps(ra, rb)) { error = $"buildings {a.id} and {b.id} overlap"; return false; }
                if (ea.HasReserved && Overlaps(BuildingCatalog.ReservedCells(ea.Kind, a.address), rb) ||
                    eb.HasReserved && Overlaps(BuildingCatalog.ReservedCells(eb.Kind, b.address), ra))
                { error = $"buildings {a.id} and {b.id} block a kept-free area"; return false; }
            }
            foreach (var entry in BuildingCatalog.Entries)
            {
                if (!entry.IsGrid) continue;
                int count = 0;
                foreach (var b in list) if (b.kind == (int)entry.Kind) count++;
                int limit = BuildingCatalog.MaxLimit(entry);
                if (count > limit) { error = $"too many buildings of kind {entry.Id} ({count} > {limit})"; return false; }
            }
            return true;
        }

        private static bool ValidContent(BuildingSnapshot b, BuildingEntry entry, FreightProgram program, out string error)
        {
            error = null;
            // JsonUtility turns a null array into an empty one: both mean "nothing stored".
            if (b.content == null || b.content.Length == 0) return true;
            if (!entry.HasStorage)
            {
                for (int m = 0; m < b.content.Length; m++)
                    if (b.content[m] != 0) { error = $"building {b.id} cannot store material"; return false; }
                return true;
            }
            if (b.content.Length != HarvestInventory.MaterialSlots || b.content[0] != 0)
            { error = $"building {b.id} has an invalid content array"; return false; }
            long capacity = entry.StorageVolume(b.level), total = 0;
            for (int m = 1; m < b.content.Length; m++)
            {
                long amount = b.content[m];
                bool allowed = program != null ? program.Contains((MaterialId)m) : HarvestInventory.IsResource((MaterialId)m);
                if (amount < 0 || (amount > 0 && !allowed) || amount > capacity - total)
                { error = $"building {b.id} has an invalid content"; return false; }
                total += amount;
            }
            return true;
        }

        private static bool TryFindSite(BuildSiteSnapshot[] sites, int id, out BuildSite site)
        {
            site = default;
            if (sites == null) return false;
            foreach (var entry in sites)
                if (entry != null && entry.id == id)
                {
                    site = new BuildSite(entry.id, entry.origin, entry.tangent);
                    return true;
                }
            return false;
        }

        /// <summary>Material held by the buildings of a snapshot (material balance).</summary>
        public static long Holding(BuildingsSnapshot state, MaterialId material)
        {
            if (state?.buildings == null || (int)material <= 0) return 0;
            long total = 0;
            foreach (var building in state.buildings)
                if (building?.content != null && (int)material < building.content.Length)
                    total += building.content[(int)material];
            return total;
        }

        private int IndexOf(int id)
        {
            for (int i = 0; i < buildings.Count; i++)
                if (buildings[i].Id == id) return i;
            return -1;
        }
    }
}
