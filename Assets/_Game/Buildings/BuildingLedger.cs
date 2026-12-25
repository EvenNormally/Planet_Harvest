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
        SwitchedOff = 1,
        /// <summary>
        /// Version 19: a workshop saved with the old 4 × 5 footprint (<see cref="BuildingCatalog.LegacyWorkshopCells"/>).
        /// While set, its cells and kept-free exit use the old geometry; only allowed on workshops. A step after loading
        /// converts it to the new hall (or removes it with a full refund) and clears the flag.
        /// </summary>
        LegacyWorkshop = 2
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
        /// <summary>
        /// Version 19 (optional): stands on a construction deck (floor or platform) of its site instead of the terrain;
        /// false in older saves.
        /// </summary>
        public bool onDeck;
        /// <summary>Version 19 (optional): level of the deck top it stands on (<see cref="Construction.ConstructionCatalog"/> range); 0 when not on a deck.</summary>
        public int deckLevel;
        /// <summary>
        /// Version 24 (optional): sorter rules (<see cref="SorterRules.ConfigLength"/> numbers, older saves have fewer),
        /// drone sender settings (<see cref="CourierRules"/>), from version 28 storage rules (<see cref="StorageRules"/>);
        /// empty or null for every other kind and in older saves (the sorter then sends everything to outlet A).
        /// </summary>
        public int[] config;
    }

    /// <summary>All grid buildings of a world.</summary>
    [Serializable]
    public sealed class BuildingsSnapshot
    {
        /// <summary>Id the next building gets (ids rise and are never reused).</summary>
        public int nextId;
        public BuildingSnapshot[] buildings;
        /// <summary>Courier drones away from their senders (version 24, #240); their loads are a balance line.</summary>
        public CourierSnapshot[] couriers;
        /// <summary>Collection drones away from their stations (version 29, #306); their loads are a balance line.</summary>
        public CollectorSnapshot[] collectors;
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
        /// <summary>Kind-specific value of saves before version 24 (sorter: coupled reserve port); kept, no longer used.</summary>
        public int Link { get; internal set; }
        /// <summary>Settings of sorters, drone senders and stores (<see cref="BuildingLedger.ValidConfig"/>, saved); null = the default.</summary>
        public int[] Config { get; internal set; }
        /// <summary>Runtime state of the inlets and outlets (limits per minute, priorities, measured rates; not saved).</summary>
        internal readonly PortFlow Inflow = new PortFlow(StorageRules.MaxPorts), Outflow = new PortFlow(StorageRules.MaxPorts);
        private SorterSplit split;
        private InletSplit inlets;
        /// <summary>Sorter: runtime share of its outlets (not saved).</summary>
        public SorterSplit Split => split ??= new SorterSplit();
        /// <summary>Merger: runtime share of its inlets (not saved).</summary>
        internal InletSplit Inlets => inlets ??= new InletSplit();

        /// <summary>New rules: what the outlets or inlets handed out under the old ones no longer counts.</summary>
        internal void ForgetSplit()
        {
            split = null;
            inlets = null;
        }
        /// <summary>Stands on a construction deck of its site (saved, version 19).</summary>
        public bool OnDeck { get; internal set; }
        /// <summary>Drone sender: time of the next interval start (runtime, not saved).</summary>
        internal float CourierTimer;
        /// <summary>Level of the deck top it stands on; 0 when not on a deck (saved, version 19).</summary>
        public int DeckLevel { get; internal set; }

        // ------------------------------------------------------------------ runtime only (recomputed after loading)
        /// <summary>Being moved: out of operation until placed again or cancelled.</summary>
        public bool Moving { get; internal set; }
        public SupportState Support { get; internal set; } = SupportState.Carries;
        /// <summary>Share of the baseline probe points that still have ground (0..1).</summary>
        public float SupportShare { get; internal set; } = 1;

        /// <summary>Footprint in cells: the catalogue size, or the old size of a legacy workshop (<see cref="Legacy"/>).</summary>
        public Vector2Int Cells => BuildingCatalog.CellsOf(Kind, Flags);
        public bool SwitchedOff => (Flags & BuildingFlags.SwitchedOff) != 0;
        /// <summary>A workshop that still has the footprint of a save before version 19 (<see cref="BuildingFlags.LegacyWorkshop"/>).</summary>
        public bool Legacy => BuildingCatalog.IsLegacyWorkshop(Kind, Flags);
        /// <summary>Out of operation: moving, switched off or without support.</summary>
        public bool Paused => Moving || SwitchedOff || Support == SupportState.Lost;
        /// <summary>Occupied cells of its site.</summary>
        public RectInt Occupied => SurfaceGrid.Cells(Address, Cells);
        /// <summary>Cells kept free next to it (workshop exit); width 0 for other kinds.</summary>
        public RectInt Reserved => BuildingCatalog.ReservedCells(Kind, Address, Flags);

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
        /// <summary>Every <see cref="BuildingFlags"/> bit a save may hold.</summary>
        private const int KnownFlags = (int)(BuildingFlags.SwitchedOff | BuildingFlags.LegacyWorkshop);

        private readonly List<Building> buildings = new List<Building>(16);

        public int Count => buildings.Count;
        /// <summary>Building by list position (ascending id).</summary>
        public Building this[int index] => buildings[index];
        public int NextId { get; private set; } = 1;
        /// <summary>Changes with every add, removal, move, upgrade and saved state change (not with content changes).</summary>
        public int Revision { get; private set; }

        private readonly List<Courier> couriers = new List<Courier>();
        private int courierRevision;

        /// <summary>Courier drones away from their senders (#240).</summary>
        public IReadOnlyList<Courier> Couriers => couriers;
        internal List<Courier> CourierList => couriers;

        /// <summary>A courier started, changed phase, moved its load or came home (network sync).</summary>
        internal void CourierChanged() => courierRevision++;

        private readonly List<Collector> collectors = new List<Collector>();

        /// <summary>Collection drones away from their stations (#306).</summary>
        public IReadOnlyList<Collector> Collectors => collectors;
        internal List<Collector> CollectorList => collectors;

        /// <summary>A collection drone started, changed phase, moved its load or landed (network sync).</summary>
        internal void CollectorChanged() => courierRevision++;

        /// <summary>Sum of the content revisions: changes whenever any stored material changes (network sync).</summary>
        public int ContentRevision
        {
            get
            {
                int sum = courierRevision;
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

        /// <summary>
        /// The building of ANOTHER site than <paramref name="ownSite"/> whose body a planet-local box overlaps, or null
        /// (<see cref="FrameBoxes"/>). <paramref name="ignoreId"/> = the building being moved. No allocation.
        /// </summary>
        public Building OverlappingAcross(in FrameBox box, int ownSite, BuildSites sites, int ignoreId = 0)
        {
            if (sites == null) return null;
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i];
                if (building.Id == ignoreId || building.Address.Site == ownSite) continue;
                if (sites.TryGet(building.Address.Site, out var site) && FrameBoxes.Overlap(box, BuildVolumes.Box(site, building)))
                    return building;
            }
            return null;
        }

        /// <summary>
        /// Volumetric form of <see cref="Overlapping(int, RectInt, int, bool)"/>: the building whose volume (occupied cells ×
        /// [foot, foot + body height], <c>BuildVolumes.Interval</c>) overlaps
        /// <paramref name="cells"/> × [<paramref name="bottom"/>, <paramref name="top"/>] (open intervals), or, with
        /// <paramref name="includeReserved"/>, whose kept-free cells overlap the rectangle at any height (a full column);
        /// ignoring <paramref name="ignoreId"/>. Null if none. Buildings on the same cells in different storeys do not
        /// overlap.
        /// </summary>
        public Building Overlapping(int site, RectInt cells, float bottom, float top, int ignoreId, bool includeReserved)
        {
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i];
                if (building.Address.Site != site || building.Id == ignoreId) continue;
                BuildVolumes.Interval(building, out float b0, out float b1);
                if (BuildVolumes.Overlap(building.Occupied, b0, b1, cells, bottom, top)) return building;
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
            for (int i = 0; i < couriers.Count; i++) total += couriers[i].Cargo.AmountOf(material);
            for (int i = 0; i < collectors.Count; i++) total += collectors[i].Cargo.AmountOf(material);
            return total;
        }

        /// <summary>
        /// Finale settlement (Plan §8 F1): moves the stored material of every building and the loads of the courier drones
        /// under way, as far as the material is in <paramref name="program"/> (null: every resource) and fits into
        /// <paramref name="into"/>; other materials stay where they are. Emptied couriers fly on and land without a load.
        /// Returns the moved volume (cm³). The layout (<see cref="Revision"/>) does not change.
        /// </summary>
        public long DrainContents(HarvestInventory into, FreightProgram program)
        {
            if (into == null) return 0;
            long moved = 0;
            for (int i = 0; i < buildings.Count; i++) moved += Drain(buildings[i].Content, into, program);
            long flying = 0;
            for (int i = 0; i < couriers.Count; i++) flying += Drain(couriers[i].Cargo, into, program);
            for (int i = 0; i < collectors.Count; i++) flying += Drain(collectors[i].Cargo, into, program);
            if (flying > 0) CourierChanged();
            return moved + flying;
        }

        private static long Drain(HarvestInventory content, HarvestInventory into, FreightProgram program)
        {
            if (content == null || content.Amount == 0) return 0;
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long amount = content.AmountOf(material);
                if (amount <= 0 || (program != null ? !program.Contains(material) : !HarvestInventory.IsResource(material))) continue;
                moved += content.TransferTo(into, material, amount);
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

        /// <summary>New settings (host; checked for the kind). Saved; false for kinds without settings or invalid ones.</summary>
        public bool SetConfig(int id, int[] config)
        {
            var building = Find(id);
            if (building == null || !ValidConfig(building.Kind, config)) return false;
            if (SameConfig(building.Kind, building.Config, config)) return true;
            building.Config = Kept(building.Kind, config);
            building.ForgetSplit();
            Revision++;
            return true;
        }

        /// <summary>The copy a building keeps: sorter rules of older saves get today's length.</summary>
        private static int[] Kept(BuildingKind kind, int[] config) => kind == BuildingKind.Sorter ? SorterRules.Lift(config) : (int[])config.Clone();

        /// <summary>Settings a kind keeps: sorter (#238, #299) and merger rules (#299), drone sender settings (#240), storage rules (#297).</summary>
        public static bool ValidConfig(BuildingKind kind, int[] config) =>
            kind == BuildingKind.Sorter ? SorterRules.Valid(config) : kind == BuildingKind.Merger ? MergerRules.Valid(config) : StorageRules.IsStore(kind) ? StorageRules.Valid(kind, config)
                : kind == BuildingKind.CargoDock ? DockRules.Valid(config) : kind == BuildingKind.CollectorStation ? CollectorRules.Valid(config)
                : kind == BuildingKind.DroneSender && CourierRules.Valid(config);

        private static int[] ConfigOrDefault(BuildingKind kind, int[] config) =>
            kind == BuildingKind.Sorter ? SorterRules.OrDefault(config) : kind == BuildingKind.Merger ? MergerRules.OrDefault(config)
                : kind == BuildingKind.DroneSender ? CourierRules.OrDefault(config)
                : kind == BuildingKind.CargoDock ? DockRules.OrDefault(config)
                : kind == BuildingKind.CollectorStation ? CollectorRules.OrDefault(config)
                : StorageRules.IsStore(kind) ? StorageRules.OrDefault(config) : Array.Empty<int>();

        private static bool SameConfig(BuildingKind kind, int[] a, int[] b)
        {
            a = ConfigOrDefault(kind, a);
            b = ConfigOrDefault(kind, b);
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ------------------------------------------------------------------ changes (BuildRules)

        internal Building Add(BuildingKind kind, GridAddress address, float foot, float foundation, ulong baseline) =>
            Add(kind, address, foot, foundation, baseline, false, 0);

        /// <summary>New building, standing on a construction deck at <paramref name="deckLevel"/> when <paramref name="onDeck"/>.</summary>
        internal Building Add(BuildingKind kind, GridAddress address, float foot, float foundation, ulong baseline, bool onDeck,
            int deckLevel)
        {
            var entry = BuildingCatalog.Get(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));
            var content = NewContent(entry, 0);
            var building = new Building(NextId++, kind, content)
            {
                Address = address, Foot = foot, Foundation = foundation, Baseline = baseline, OnDeck = onDeck,
                DeckLevel = onDeck ? deckLevel : 0
            };
            buildings.Add(building);
            Revision++;
            return building;
        }

        /// <summary>Empty content of an entry at a level: null without storage, water only for pumps and ball tanks.</summary>
        private static HarvestInventory NewContent(BuildingEntry entry, int level)
        {
            if (!entry.HasStorage) return null;
            return PumpRules.HoldsWater(entry.Kind) ? new HarvestInventory(entry.StorageVolume(level), MaterialId.Water)
                : new HarvestInventory(entry.StorageVolume(level));
        }

        internal bool Remove(int id)
        {
            int index = IndexOf(id);
            if (index < 0) return false;
            // A sender with drones away stays (BuildRules refuses); drones of a receiver fly home with their load.
            if (buildings[index].Kind == BuildingKind.DroneSender && CourierRules.Away(couriers, id) > 0) return false;
            if (buildings[index].Kind == BuildingKind.CollectorStation && CollectorRules.Away(collectors, id) > 0) return false;
            buildings.RemoveAt(index);
            Revision++;
            return true;
        }

        /// <summary>New place of a building; deck state and the legacy flag stay as they are.</summary>
        internal void Relocate(Building building, GridAddress address, float foot, float foundation, ulong baseline) =>
            Relocate(building, address, foot, foundation, baseline, building.OnDeck, building.DeckLevel, false);

        /// <summary>
        /// New place of a building including its deck state (<paramref name="onDeck"/>, <paramref name="deckLevel"/>; 0 when
        /// not on a deck). <paramref name="clearLegacy"/> also drops <see cref="BuildingFlags.LegacyWorkshop"/>: the address
        /// then counts with the catalogue footprint (the conversion of a version-18 workshop, or moving it). One revision.
        /// </summary>
        internal void Relocate(Building building, GridAddress address, float foot, float foundation, ulong baseline, bool onDeck,
            int deckLevel, bool clearLegacy)
        {
            building.Address = address;
            building.Foot = foot;
            building.Foundation = foundation;
            building.Baseline = baseline;
            building.OnDeck = onDeck;
            building.DeckLevel = onDeck ? deckLevel : 0;
            if (clearLegacy) building.Flags &= ~BuildingFlags.LegacyWorkshop;
            building.Support = SupportState.Carries;
            building.SupportShare = 1;
            Revision++;
        }

        /// <summary>
        /// Drops <see cref="BuildingFlags.LegacyWorkshop"/> of a building in place (it then counts with the catalogue
        /// footprint at the same address). False for unknown buildings and buildings without the flag.
        /// </summary>
        public bool ClearLegacy(Building building)
        {
            if (building == null || Find(building.Id) != building || (building.Flags & BuildingFlags.LegacyWorkshop) == 0) return false;
            building.Flags &= ~BuildingFlags.LegacyWorkshop;
            Revision++;
            return true;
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
                    content = content, flags = (int)building.Flags, link = building.Link, onDeck = building.OnDeck,
                    deckLevel = building.DeckLevel, config = building.Config != null ? (int[])building.Config.Clone() : null
                };
            }
            state.couriers = CaptureCouriers();
            state.collectors = CaptureCollectors();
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
                    HarvestInventory content = NewContent(entry, saved.level);
                    if (content != null)
                    {
                        if (saved.content != null)
                            for (int m = 1; m < saved.content.Length; m++)
                                if (saved.content[m] > 0) content.TryAdd((MaterialId)m, saved.content[m]);
                    }
                    buildings.Add(new Building(saved.id, kind, content)
                    {
                        Address = saved.address, Foot = saved.foot, Foundation = saved.foundation, Level = saved.level,
                        Baseline = unchecked((ulong)saved.baseline), Flags = (BuildingFlags)saved.flags, Link = saved.link,
                        OnDeck = saved.onDeck, DeckLevel = saved.deckLevel,
                        Config = ValidConfig(kind, saved.config) ? Kept(kind, saved.config) : null
                    });
                    highest = Math.Max(highest, saved.id);
                }
            buildings.Sort((a, b) => a.Id.CompareTo(b.Id));
            RestoreCouriers(state?.couriers);
            RestoreCollectors(state?.collectors);
            NextId = Math.Max(Math.Max(1, state?.nextId ?? 1), highest + 1);
            Revision++;
        }

        /// <summary>
        /// True when <paramref name="state"/> describes exactly the standing buildings (same ids in the same order, kinds,
        /// addresses, foot heights, foundations, levels, baselines, flags, links and deck state); content is not compared. A network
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
                    saved.link != building.Link || saved.onDeck != building.OnDeck || saved.deckLevel != building.DeckLevel ||
                    !SameConfig(building.Kind, saved.config, building.Config))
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
            RestoreCouriers(state?.couriers);
            RestoreCollectors(state?.collectors);
            return true;
        }

        /// <summary>
        /// Checks loaded or received buildings: at most <see cref="MaxBuildings"/>, no null entries, unique positive ids,
        /// known grid kinds, valid addresses on an existing site and fully inside its circle (kept-free cells too), finite
        /// values, levels in range, known flags (<see cref="BuildingFlags.LegacyWorkshop"/> only on workshops; their cells and
        /// exit then use the old geometry), a link only on sorters, a deck level in the module range only on buildings on a
        /// deck, no overlapping building volumes (the same cells in different storeys are fine, see
        /// <see cref="BuildVolumes"/>) and no building in another's kept-free cells at any height, content only on storage
        /// kinds with the slot count, never negative, only materials of the freight program (null: any resource; pumps and
        /// ball tanks: water only) and within
        /// the level's capacity, and the type limits (their highest value). Null and empty are valid. Whether a deck carries
        /// a building is checked against the modules by <c>ExpeditionSnapshot.ValidateBuildState</c>.
        /// </summary>
        public static bool Validate(BuildingsSnapshot state, BuildSiteSnapshot[] sites, FreightProgram program, out string error)
        {
            error = null;
            if (state?.buildings == null || state.buildings.Length == 0)
            {
                if (state != null && state.nextId < 0) { error = "negative building id counter"; return false; }
                if (state?.couriers != null && state.couriers.Length > 0) { error = "courier drones without a sender"; return false; }
                if (state?.collectors != null && state.collectors.Length > 0) { error = "collection drones without a station"; return false; }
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
                if ((b.flags & ~KnownFlags) != 0) { error = $"building {b.id} has unknown flags"; return false; }
                if ((b.flags & (int)BuildingFlags.LegacyWorkshop) != 0 && entry.Kind != BuildingKind.Workshop)
                { error = $"building {b.id} carries the legacy workshop flag but is no workshop"; return false; }
                if (!TryFindSite(sites, b.address.Site, out var site)) { error = $"building {b.id} names the missing site {b.address.Site}"; return false; }
                if (!SurfaceGrid.Fits(site, b.address, BuildingCatalog.CellsOf(entry.Kind, (BuildingFlags)b.flags)))
                { error = $"building {b.id} lies outside its site"; return false; }
                if (entry.HasReserved && !BuildRules.RectFits(site, ReservedCells(b)))
                { error = $"building {b.id} keeps free cells outside its site"; return false; }
                if (!SurfaceGrid.Finite(b.foot) || Math.Abs(b.foot) > MaxFoot || !SurfaceGrid.Finite(b.foundation) ||
                    b.foundation < 0 || b.foundation > MaxFoot)
                { error = $"building {b.id} has invalid heights"; return false; }
                if (b.level < 0 || b.level >= entry.Tiers) { error = $"building {b.id} has the invalid level {b.level}"; return false; }
                if (b.link < 0 || (b.link != 0 && entry.Kind != BuildingKind.Sorter))
                { error = $"building {b.id} has an invalid link"; return false; }
                if (b.config != null && b.config.Length > 0 && !ValidConfig(entry.Kind, b.config))
                { error = $"building {b.id} has invalid settings"; return false; }
                if (b.onDeck ? b.deckLevel < Construction.ConstructionCatalog.MinLevel || b.deckLevel > Construction.ConstructionCatalog.MaxLevel
                        : b.deckLevel != 0)
                { error = $"building {b.id} has the invalid deck level {b.deckLevel}"; return false; }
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
                RectInt ra = OccupiedCells(a), rb = OccupiedCells(b);
                // Volumes: the same cells are fine in different storeys (a building on a deck above another one).
                BuildVolumes.Interval(ea.Kind, a.foot, out float a0, out float a1);
                BuildVolumes.Interval(eb.Kind, b.foot, out float b0, out float b1);
                if (BuildVolumes.Overlap(ra, a0, a1, rb, b0, b1)) { error = $"buildings {a.id} and {b.id} overlap"; return false; }
                // Kept-free areas are a full column: nothing stands in them at any height.
                if (ea.HasReserved && Overlaps(ReservedCells(a), rb) || eb.HasReserved && Overlaps(ReservedCells(b), ra))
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
            return ValidCouriers(state.couriers, list, program, out error) && ValidCollectors(state.collectors, list, program, out error);
        }

        // ------------------------------------------------------------------ collection drones (#306)

        private CollectorSnapshot[] CaptureCollectors()
        {
            if (collectors.Count == 0) return Array.Empty<CollectorSnapshot>();
            var saved = new CollectorSnapshot[collectors.Count];
            for (int i = 0; i < collectors.Count; i++)
            {
                var c = collectors[i];
                var cargo = new long[HarvestInventory.MaterialSlots];
                for (int m = 1; m < cargo.Length; m++) cargo[m] = c.Cargo.AmountOf((MaterialId)m);
                saved[i] = new CollectorSnapshot { station = c.Station, drone = c.Drone, phase = (int)c.Phase, crate = c.Crate, progress = c.Progress, cargo = cargo };
            }
            return saved;
        }

        /// <summary>Replaces the drones with validated data; one that keeps station, drone, phase and box keeps its flight.</summary>
        private void RestoreCollectors(CollectorSnapshot[] saved)
        {
            int count = saved?.Length ?? 0;
            bool same = count == collectors.Count;
            for (int i = 0; same && i < count; i++)
                same = collectors[i].Station == saved[i].station && collectors[i].Drone == saved[i].drone && (int)collectors[i].Phase == saved[i].phase &&
                    collectors[i].Crate == saved[i].crate;
            Collector[] kept = same && count > 0 ? collectors.ToArray() : null;
            collectors.Clear();
            for (int i = 0; i < count; i++)
            {
                var s = saved[i];
                var station = Find(s.station);
                var c = new Collector(s.station, s.drone, s.crate, CollectorRules.Capacity(station?.Level ?? 0)) { Phase = (CollectorPhase)s.phase, Progress = s.progress };
                if (kept != null)
                {
                    c.Distance = kept[i].Distance;
                    c.Target = kept[i].Target;
                    c.Origin = kept[i].Origin;
                }
                if (s.cargo != null)
                    for (int m = 1; m < s.cargo.Length && m < HarvestInventory.MaterialSlots; m++)
                        if (s.cargo[m] > 0) c.Cargo.TryAdd((MaterialId)m, s.cargo[m]);
                collectors.Add(c);
            }
            courierRevision++;
        }

        private static bool ValidCollectors(CollectorSnapshot[] saved, BuildingSnapshot[] list, FreightProgram program, out string error)
        {
            error = null;
            if (saved == null) return true;
            if (saved.Length > CollectorRules.LateLimit * CollectorRules.DronesOf(int.MaxValue)) { error = "too many collection drones"; return false; }
            for (int i = 0; i < saved.Length; i++)
            {
                var c = saved[i];
                if (c == null) { error = $"collector {i} is missing"; return false; }
                BuildingSnapshot station = null;
                foreach (var b in list) if (b != null && b.id == c.station && b.kind == (int)BuildingKind.CollectorStation) station = b;
                if (station == null) { error = $"collector {i} has no station"; return false; }
                if (c.phase < 0 || c.phase > (int)CollectorPhase.Unloading || !(c.progress >= 0 && c.progress <= 1) || c.crate < 0 ||
                    c.drone < 0 || c.drone >= CollectorRules.DronesOf(station.level) ||
                    (c.crate == 0) != (c.phase == (int)CollectorPhase.Back || c.phase == (int)CollectorPhase.Unloading))
                { error = $"collector {i} has an invalid flight"; return false; }
                for (int j = 0; j < i; j++)
                    if (saved[j] != null && saved[j].station == c.station && saved[j].drone == c.drone) { error = $"collector {i} is duplicated"; return false; }
                if (c.cargo == null || c.cargo.Length == 0) continue;
                if (c.cargo.Length != HarvestInventory.MaterialSlots || c.cargo[0] != 0) { error = $"collector {i} has an invalid load"; return false; }
                long total = 0;
                for (int m = 1; m < c.cargo.Length; m++)
                {
                    bool allowed = program != null ? program.Contains((MaterialId)m) : HarvestInventory.IsResource((MaterialId)m);
                    if (c.cargo[m] < 0 || (c.cargo[m] > 0 && !allowed) || c.cargo[m] > CollectorRules.Capacity(station.level) - total)
                    { error = $"collector {i} has an invalid load"; return false; }
                    total += c.cargo[m];
                }
            }
            return true;
        }

        // ------------------------------------------------------------------ courier drones (#240)

        private CourierSnapshot[] CaptureCouriers()
        {
            if (couriers.Count == 0) return Array.Empty<CourierSnapshot>();
            var saved = new CourierSnapshot[couriers.Count];
            for (int i = 0; i < couriers.Count; i++)
            {
                var c = couriers[i];
                var cargo = new long[HarvestInventory.MaterialSlots];
                for (int m = 1; m < cargo.Length; m++) cargo[m] = c.Cargo.AmountOf((MaterialId)m);
                // A receiver removed this frame: the rules send the drone home on their next step. Until then the state
                // is written as that outcome, so a save or a guest update in between stays valid.
                bool lost = c.Receiver > 0 && (IndexOf(c.Receiver) is int r && (r < 0 || buildings[r].Kind != BuildingKind.DroneReceiver));
                saved[i] = new CourierSnapshot
                {
                    sender = c.Sender, receiver = lost ? 0 : c.Receiver, drone = c.Drone,
                    phase = lost ? (int)CourierPhase.Back : (int)c.Phase, progress = lost ? 0 : c.Progress, cargo = cargo
                };
            }
            return saved;
        }

        /// <summary>Replaces the couriers with validated data; a courier that keeps sender, drone and phase keeps its flight length.</summary>
        private void RestoreCouriers(CourierSnapshot[] saved)
        {
            int count = saved?.Length ?? 0;
            bool same = count == couriers.Count;
            for (int i = 0; same && i < count; i++)
                same = couriers[i].Sender == saved[i].sender && couriers[i].Drone == saved[i].drone && (int)couriers[i].Phase == saved[i].phase &&
                    couriers[i].Receiver == saved[i].receiver;
            var lengths = same ? new float[count] : null;
            for (int i = 0; same && i < count; i++) lengths[i] = couriers[i].Distance;
            couriers.Clear();
            for (int i = 0; i < count; i++)
            {
                var s = saved[i];
                var sender = Find(s.sender);
                var courier = new Courier(s.sender, s.receiver, s.drone, CourierRules.Capacity(sender?.Level ?? 0))
                {
                    Phase = (CourierPhase)s.phase, Progress = s.progress, Distance = same ? lengths[i] : 0
                };
                if (s.cargo != null)
                    for (int m = 1; m < s.cargo.Length && m < HarvestInventory.MaterialSlots; m++)
                        if (s.cargo[m] > 0) courier.Cargo.TryAdd((MaterialId)m, s.cargo[m]);
                couriers.Add(courier);
            }
            courierRevision++;
        }

        private static bool ValidCouriers(CourierSnapshot[] saved, BuildingSnapshot[] list, FreightProgram program, out string error)
        {
            error = null;
            if (saved == null) return true;
            if (saved.Length > CourierRules.SenderLimit * CourierRules.DronesOf(int.MaxValue)) { error = "too many courier drones"; return false; }
            for (int i = 0; i < saved.Length; i++)
            {
                var c = saved[i];
                if (c == null) { error = $"courier {i} is missing"; return false; }
                BuildingSnapshot sender = null;
                foreach (var b in list) if (b != null && b.id == c.sender && b.kind == (int)BuildingKind.DroneSender) sender = b;
                if (sender == null) { error = $"courier {i} has no sender"; return false; }
                bool receiver = c.receiver == 0;
                foreach (var b in list) if (b != null && b.id == c.receiver && b.kind == (int)BuildingKind.DroneReceiver) receiver = true;
                if (!receiver || (c.receiver == 0 && c.phase != (int)CourierPhase.Back)) { error = $"courier {i} has an invalid receiver"; return false; }
                if (c.phase < 0 || c.phase > (int)CourierPhase.Back || !(c.progress >= 0 && c.progress <= 1) ||
                    c.drone < 0 || c.drone >= CourierRules.DronesOf(sender.level))
                { error = $"courier {i} has an invalid flight"; return false; }
                for (int j = 0; j < i; j++)
                    if (saved[j] != null && saved[j].sender == c.sender && saved[j].drone == c.drone) { error = $"courier {i} is duplicated"; return false; }
                if (c.cargo == null || c.cargo.Length == 0) continue;
                if (c.cargo.Length != HarvestInventory.MaterialSlots || c.cargo[0] != 0) { error = $"courier {i} has an invalid load"; return false; }
                long total = 0;
                for (int m = 1; m < c.cargo.Length; m++)
                {
                    bool allowed = program != null ? program.Contains((MaterialId)m) : HarvestInventory.IsResource((MaterialId)m);
                    if (c.cargo[m] < 0 || (c.cargo[m] > 0 && !allowed) || c.cargo[m] > CourierRules.Capacity(sender.level) - total)
                    { error = $"courier {i} has an invalid load"; return false; }
                    total += c.cargo[m];
                }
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
                if (PumpRules.HoldsWater(entry.Kind)) allowed &= (MaterialId)m == MaterialId.Water;
                if (amount < 0 || (amount > 0 && !allowed) || amount > capacity - total)
                { error = $"building {b.id} has an invalid content"; return false; }
                total += amount;
            }
            return true;
        }

        /// <summary>Occupied cells of a saved building of a known kind (legacy workshops with their old footprint).</summary>
        public static RectInt OccupiedCells(BuildingSnapshot b)
        {
            if (b == null) return default;
            return SurfaceGrid.Cells(b.address, BuildingCatalog.CellsOf((BuildingKind)b.kind, (BuildingFlags)b.flags));
        }

        /// <summary>Kept-free cells of a saved building (legacy workshops with their old exit); width 0 when it has none.</summary>
        public static RectInt ReservedCells(BuildingSnapshot b)
        {
            if (b == null) return default;
            return BuildingCatalog.ReservedCells((BuildingKind)b.kind, b.address, (BuildingFlags)b.flags);
        }

        private static bool TryFindSite(BuildSiteSnapshot[] sites, int id, out BuildSite site)
        {
            site = default;
            if (sites == null) return false;
            foreach (var entry in sites)
                if (entry != null && entry.id == id)
                {
                    site = entry.ToSite();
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
            if (state.couriers != null)
                foreach (var courier in state.couriers)
                    if (courier?.cargo != null && (int)material < courier.cargo.Length) total += courier.cargo[(int)material];
            if (state.collectors != null)
                foreach (var collector in state.collectors)
                    if (collector?.cargo != null && (int)material < collector.cargo.Length) total += collector.cargo[(int)material];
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
