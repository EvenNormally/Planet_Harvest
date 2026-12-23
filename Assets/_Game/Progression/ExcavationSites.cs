using System;
using System.Collections.Generic;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// One solid body of a ruin's masonry in model coordinates (oriented box, taken from the collision proxies of the
    /// model). Cells that lie completely inside such bodies are no part of the dig: nobody can see them.
    /// </summary>
    public readonly struct MasonryBox
    {
        public readonly Vector3 Centre, Half;
        private readonly Quaternion rotation, inverse;

        public MasonryBox(Vector3 centre, Quaternion rotation, Vector3 half)
        {
            Centre = centre;
            Half = half;
            this.rotation = rotation;
            inverse = Quaternion.Inverse(rotation);
        }

        public MasonryBox(Vector3 centre, Vector3 half) : this(centre, Quaternion.identity, half) { }

        /// <summary>The same body in a model scaled by <paramref name="scale"/>.</summary>
        public MasonryBox Scaled(float scale) => new MasonryBox(Centre * scale, rotation, Half * scale);

        public bool Contains(Vector3 point)
        {
            Vector3 p = inverse * (point - Centre);
            return Mathf.Abs(p.x) <= Half.x && Mathf.Abs(p.y) <= Half.y && Mathf.Abs(p.z) <= Half.z;
        }
    }

    /// <summary>
    /// The buried ruins of the coast civilisation as excavation sites (pure rules, no scene objects). A site is a structure
    /// of the baked world whose model is marked as one (<see cref="StructureSpec.IsSite"/>); its id is the index in
    /// <see cref="BakedWorld.Structures"/>. The dig of a site is the set of originally solid cells in the hull of the model
    /// (footprint plus <see cref="Margin"/>, from <see cref="Below"/> under the ground line to <see cref="Above"/> over the
    /// top) that do not lie completely inside its masonry. It is dug free once <see cref="ClearedShare"/> of them are gone,
    /// no matter by whom: tools, robots, vehicles and blasts all report through the same cell events.
    /// <para>The cells of a site are listed only when somebody comes near or a cell around it changes, a slice per
    /// <see cref="Step"/>. Afterwards an event costs one dictionary lookup and one bit test, without allocating. Only the
    /// finished sites are saved; the progress of the others follows from the ground.</para>
    /// </summary>
    public sealed class ExcavationSites
    {
        /// <summary>Share of the dig that must be gone.</summary>
        public const float ClearedShare = .92f;
        /// <summary>Hull around the model (m): beside the footprint, under the ground line, over the top.</summary>
        public const float Margin = 1, Below = 1, Above = 1;
        /// <summary>Planet-local distance (m) from the edge of the hull at which <see cref="Approach"/> lists a site's cells.</summary>
        public const float NearDistance = 60;
        /// <summary>Sites a group needs to count as a city (with a bonus once all of them are free).</summary>
        public const int CitySites = 4;
        /// <summary>Models that stand alone in the wild; a group of them is no city.</summary>
        public const string WildPrefix = "Wild_";
        /// <summary>Cells looked at, and cells asked for their ground, in one default <see cref="Step"/>.</summary>
        public const int StepCells = 4096, StepQueries = 384;
        private const int KeyShift = 4;

        private enum Listing : byte { None, Waiting, Ready }

        private sealed class Site
        {
            public int Id, Group;
            public string Model;
            public Vector3 Origin, HullCentre, HullHalf;
            public Quaternion Inverse;
            public float Reach, Scale;
            /// <summary>Cell box around the turned hull, and which of its cells belong to the dig (x major).</summary>
            public Vector3Int Min, Size;
            public ulong[] Dig;
            public int Cursor, Total, Gone;
            public Listing State;
            public bool Done;
            /// <summary>Masonry in site metres; null until the cells are listed.</summary>
            public MasonryBox[] Masonry;
            /// <summary>No collision proxies known: everything in the footprint outside these rooms counts as wall.</summary>
            public Bounds[] Rooms;
            public StructureSpec Spec;

            public int Cells => Size.x * Size.y * Size.z;

            public bool Index(Vector3Int cell, out int index)
            {
                int x = cell.x - Min.x, y = cell.y - Min.y, z = cell.z - Min.z;
                index = (x * Size.y + y) * Size.z + z;
                return x >= 0 && y >= 0 && z >= 0 && x < Size.x && y < Size.y && z < Size.z;
            }

            public Vector3Int Cell(int index)
            {
                int z = index % Size.z;
                index /= Size.z;
                return new Vector3Int(Min.x + index / Size.y, Min.y + index % Size.y, Min.z + z);
            }

            /// <summary>Planet-local point in site metres (model axes, origin on the ground line).</summary>
            public Vector3 ToSite(Vector3 local) => Inverse * (local - Origin);

            public bool InHull(Vector3 site)
            {
                Vector3 p = site - HullCentre;
                return Mathf.Abs(p.x) <= HullHalf.x && Mathf.Abs(p.y) <= HullHalf.y && Mathf.Abs(p.z) <= HullHalf.z;
            }

            public bool Cleared => State == Listing.Ready && Total > 0 && Gone >= ClearedShare * Total;
        }

        private readonly List<Site> sites = new List<Site>();
        private readonly Dictionary<int, Site> byId = new Dictionary<int, Site>();
        private readonly Dictionary<Vector3Int, Site[]> byChunk = new Dictionary<Vector3Int, Site[]>();
        private readonly List<string> groups = new List<string>();
        private readonly List<bool> cities = new List<bool>();
        private readonly Queue<Site> waiting;
        private readonly Func<Vector3Int, bool> originalSolid, removed;
        private readonly Func<string, MasonryBox[]> masonryOf;
        private bool check;

        /// <summary>Changes with the list of finished sites (network, map).</summary>
        public int Revision { get; private set; }
        /// <summary>Changes with every counted cell and every listed site (display).</summary>
        public int ProgressRevision { get; private set; }
        /// <summary>Number of sites; <see cref="IdAt"/> gives their ids.</summary>
        public int Count => sites.Count;
        public int DoneCount { get; private set; }

        /// <param name="structures">Structures of the baked world; null = a world without ruins.</param>
        /// <param name="originalSolid">A minable cell of the untouched planet (<c>VoxelData.IsOriginalSolid</c>).</param>
        /// <param name="removed">A cell that was mined (<c>VoxelData.IsRemoved</c>).</param>
        /// <param name="masonryOf">
        /// Solid bodies of a model in model coordinates; null or empty = unknown, then the footprint outside the rooms of
        /// the specification counts as wall.
        /// </param>
        public ExcavationSites(IReadOnlyList<BakedWorld.Structure> structures, Func<Vector3Int, bool> originalSolid,
            Func<Vector3Int, bool> removed, Func<string, MasonryBox[]> masonryOf = null)
        {
            this.originalSolid = originalSolid;
            this.removed = removed;
            this.masonryOf = masonryOf;
            for (int i = 0; structures != null && i < structures.Count; i++)
                if (StructureSpecs.TryGet(structures[i].Model, out var spec) && spec.IsSite) Add(i, structures[i], spec);
            waiting = new Queue<Site>(sites.Count + 1);
            Group();
            MapChunks();
        }

        private void Add(int id, in BakedWorld.Structure structure, in StructureSpec spec)
        {
            float scale = structure.Scale > 0 ? structure.Scale : 1;
            float low = -Below, high = spec.Height * scale + Above;
            var site = new Site
            {
                Id = id, Model = structure.Model, Spec = spec, Scale = scale, Origin = structure.Position,
                Inverse = Quaternion.Inverse(structure.Rotation),
                HullCentre = new Vector3(0, (low + high) * .5f, 0),
                HullHalf = new Vector3(spec.HalfX * scale + Margin, (high - low) * .5f, spec.HalfZ * scale + Margin)
            };
            site.Reach = site.HullHalf.magnitude;
            Vector3 centre = structure.Position + structure.Rotation * site.HullCentre;
            Vector3 x = structure.Rotation * new Vector3(site.HullHalf.x, 0, 0), y = structure.Rotation * new Vector3(0, site.HullHalf.y, 0),
                z = structure.Rotation * new Vector3(0, 0, site.HullHalf.z);
            var extent = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            site.Min = Vector3Int.FloorToInt(centre - extent);
            site.Size = Vector3Int.FloorToInt(centre + extent) - site.Min + Vector3Int.one;
            site.Group = groups.IndexOf(structure.Group ?? string.Empty);
            if (site.Group < 0)
            {
                site.Group = groups.Count;
                groups.Add(structure.Group ?? string.Empty);
            }
            sites.Add(site);
            byId.Add(id, site);
        }

        private void Group()
        {
            for (int g = 0; g < groups.Count; g++)
            {
                int members = 0, wild = 0;
                foreach (var site in sites)
                {
                    if (site.Group != g) continue;
                    members++;
                    if (site.Model.StartsWith(WildPrefix, StringComparison.Ordinal)) wild++;
                }
                cities.Add(members >= CitySites && wild * 2 < members);
            }
        }

        private void MapChunks()
        {
            var lists = new Dictionary<Vector3Int, List<Site>>();
            foreach (var site in sites)
            {
                Vector3Int low = Key(site.Min), high = Key(site.Min + site.Size - Vector3Int.one);
                for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                for (int z = low.z; z <= high.z; z++)
                {
                    var key = new Vector3Int(x, y, z);
                    if (!lists.TryGetValue(key, out var list)) lists.Add(key, list = new List<Site>());
                    list.Add(site);
                }
            }
            foreach (var pair in lists) byChunk.Add(pair.Key, pair.Value.ToArray());
        }

        private static Vector3Int Key(Vector3Int cell) => new Vector3Int(cell.x >> KeyShift, cell.y >> KeyShift, cell.z >> KeyShift);

        // ------------------------------------------------------------------ queries

        /// <summary>Id of the site at place <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        public int IdAt(int index) => sites[index].Id;
        public bool IsSite(int id) => byId.ContainsKey(id);
        public bool IsDone(int id) => byId.TryGetValue(id, out var site) && site.Done;
        /// <summary>The cells of the site are counted, so <see cref="Progress"/> is known.</summary>
        public bool IsKnown(int id) => byId.TryGetValue(id, out var site) && (site.Done || site.State == Listing.Ready);
        public string ModelOf(int id) => byId.TryGetValue(id, out var site) ? site.Model : null;
        /// <summary>Origin of the ruin on its ground line (planet-local).</summary>
        public Vector3 PlaceOf(int id) => byId.TryGetValue(id, out var site) ? site.Origin : default;
        /// <summary>Cells of the dig (m³) once they are counted.</summary>
        public int Volume(int id) => byId.TryGetValue(id, out var site) ? site.Total : 0;

        /// <summary>Dug share 0 … 1 (1 for a finished site, 0 while the cells are not counted yet).</summary>
        public float Progress(int id)
        {
            if (!byId.TryGetValue(id, out var site)) return 0;
            if (site.Done) return 1;
            return site.State == Listing.Ready && site.Total > 0 ? (float)site.Gone / site.Total : 0;
        }

        /// <summary>Name of the group (city) of a site as the baked world stores it.</summary>
        public string GroupOf(int id) => byId.TryGetValue(id, out var site) ? groups[site.Group] : null;
        public int GroupCount => groups.Count;
        public string GroupName(int group) => group >= 0 && group < groups.Count ? groups[group] : null;
        public bool IsCity(int group) => group >= 0 && group < cities.Count && cities[group];

        /// <summary>Finished and all sites of a group.</summary>
        public void GroupState(string group, out int done, out int all)
        {
            done = all = 0;
            int index = groups.IndexOf(group);
            foreach (var site in sites)
            {
                if (site.Group != index) continue;
                all++;
                if (site.Done) done++;
            }
        }

        /// <summary>
        /// The city that finishing <paramref name="id"/> completed: every site of its group is done and the group is a
        /// city; −1 otherwise. A site without a single cell to dig does not hold the city up.
        /// </summary>
        public int CityCompletedBy(int id)
        {
            if (!byId.TryGetValue(id, out var last) || !last.Done || !cities[last.Group]) return -1;
            foreach (var site in sites)
                if (site.Group == last.Group && !site.Done && !(site.State == Listing.Ready && site.Total == 0)) return -1;
            return last.Group;
        }

        /// <summary>Site whose hull holds a planet-local point (an open one before a finished one, then the nearest), or −1.</summary>
        public int SiteAt(Vector3 local)
        {
            if (!byChunk.TryGetValue(Key(Vector3Int.FloorToInt(local)), out var near)) return -1;
            Site found = null;
            float best = float.MaxValue;
            foreach (var site in near)
            {
                if (!site.InHull(site.ToSite(local))) continue;
                float distance = (local - site.Origin).sqrMagnitude + (site.Done ? 1e6f : 0);
                if (distance >= best) continue;
                best = distance;
                found = site;
            }
            return found != null ? found.Id : -1;
        }

        // ------------------------------------------------------------------ counting

        /// <summary>A player stands at this planet-local point: the sites around it get their cells listed.</summary>
        public void Approach(Vector3 local)
        {
            foreach (var site in sites)
            {
                if (site.Done || site.State != Listing.None) continue;
                float near = NearDistance + site.Reach;
                if ((site.Origin - local).sqrMagnitude <= near * near) Enqueue(site);
            }
        }

        private void Enqueue(Site site)
        {
            site.State = Listing.Waiting;
            waiting.Enqueue(site);
        }

        /// <summary>
        /// Lists the cells of the sites waiting for it, at most <paramref name="cells"/> cells and
        /// <paramref name="queries"/> questions to the ground per call. Returns true while there is more to do.
        /// </summary>
        public bool Step(int cells = StepCells, int queries = StepQueries)
        {
            while (waiting.Count > 0)
            {
                var site = waiting.Peek();
                if (site.Done) { waiting.Dequeue(); site.State = Listing.None; continue; }
                if (site.Dig == null)
                {
                    site.Dig = new ulong[(site.Cells + 63) / 64];
                    Prepare(site);
                }
                int end = site.Cells;
                for (; site.Cursor < end; site.Cursor++)
                {
                    if (cells-- <= 0 || queries <= 0) return true;
                    Vector3Int cell = site.Cell(site.Cursor);
                    Vector3 centre = site.ToSite((Vector3)cell + new Vector3(.5f, .5f, .5f));
                    if (!site.InHull(centre) || InMasonry(site, centre)) continue;
                    queries--;
                    if (!originalSolid(cell)) continue;
                    site.Dig[site.Cursor >> 6] |= 1UL << (site.Cursor & 63);
                    site.Total++;
                    if (removed(cell)) site.Gone++;
                }
                waiting.Dequeue();
                site.State = Listing.Ready;
                ProgressRevision++;
                check = true;
            }
            return false;
        }

        /// <summary>Lists everything that waits, at once (tests, loading screens).</summary>
        public void Complete()
        {
            while (Step(int.MaxValue, int.MaxValue)) { }
        }

        /// <summary>The foundation and the known bodies of the model in site metres.</summary>
        private void Prepare(Site site)
        {
            var spec = site.Spec;
            float s = site.Scale, deep = Mathf.Max(spec.Foundation * s, Below + 1);
            var known = masonryOf?.Invoke(site.Model);
            int count = known?.Length ?? 0;
            var boxes = new MasonryBox[count + 1];
            boxes[0] = new MasonryBox(new Vector3(0, -deep * .5f, 0), new Vector3(spec.HalfX * s, deep * .5f, spec.HalfZ * s));
            for (int i = 0; i < count; i++) boxes[i + 1] = known[i].Scaled(s);
            site.Masonry = boxes;
            site.Rooms = count == 0 && spec.Interior != null && spec.Interior.Length > 0 ? spec.Interior : null;
        }

        /// <summary>The whole cell around this centre lies in the masonry (its eight corners are in one of the bodies each).</summary>
        private static bool InMasonry(Site site, Vector3 centre)
        {
            bool block = site.Rooms != null;
            if (block)
                foreach (var room in site.Rooms)
                    if (room.Contains(centre / site.Scale)) { block = false; break; }
            Vector3 x = site.Inverse * new Vector3(.5f, 0, 0), y = site.Inverse * new Vector3(0, .5f, 0), z = site.Inverse * new Vector3(0, 0, .5f);
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = centre + ((c & 1) == 0 ? x : -x) + ((c & 2) == 0 ? y : -y) + ((c & 4) == 0 ? z : -z);
                bool inside = block && corner.y >= 0 && corner.y <= site.Spec.Height * site.Scale &&
                    Mathf.Abs(corner.x) <= site.Spec.HalfX * site.Scale && Mathf.Abs(corner.z) <= site.Spec.HalfZ * site.Scale;
                for (int i = 0; !inside && i < site.Masonry.Length; i++) inside = site.Masonry[i].Contains(corner);
                if (!inside) return false;
            }
            return true;
        }

        /// <summary>A cell was mined (<paramref name="gone"/>) or put back; the state must have changed. No allocation.</summary>
        public void OnCell(Vector3Int cell, bool gone)
        {
            if (!byChunk.TryGetValue(Key(cell), out var near)) return;
            foreach (var site in near)
            {
                if (site.Done || !site.Index(cell, out int index)) continue;
                // Not listed yet: that happens now, and counts this cell as it is then.
                if (site.State == Listing.None) { Enqueue(site); continue; }
                if (site.Dig == null || (site.Dig[index >> 6] & (1UL << (index & 63))) == 0) continue;
                site.Gone += gone ? 1 : -1;
                ProgressRevision++;
                check = true;
            }
        }

        /// <summary>
        /// Counts every site again from the ground (after a load). Sites that were listed wait for their next
        /// <see cref="Step"/>; the others stay unlisted.
        /// </summary>
        public void Recount()
        {
            waiting.Clear();
            foreach (var site in sites)
            {
                bool listed = site.State != Listing.None;
                site.State = Listing.None;
                site.Cursor = site.Total = site.Gone = 0;
                site.Dig = null;
                if (listed && !site.Done) Enqueue(site);
            }
            ProgressRevision++;
        }

        // ------------------------------------------------------------------ finishing

        /// <summary>Host and solo: the next site that is dug free but not finished yet.</summary>
        public bool TryNextCleared(out int id)
        {
            id = -1;
            if (!check) return false;
            foreach (var site in sites)
                if (!site.Done && site.Cleared) { id = site.Id; return true; }
            check = false;
            return false;
        }

        /// <summary>Finishes a site for good; false when it is none or was finished before.</summary>
        public bool MarkDone(int id)
        {
            if (!byId.TryGetValue(id, out var site) || site.Done) return false;
            site.Done = true;
            DoneCount++;
            Revision++;
            ProgressRevision++;
            return true;
        }

        /// <summary>Ids of the finished sites, ascending (save and network).</summary>
        public int[] Capture()
        {
            if (DoneCount == 0) return Array.Empty<int>();
            var ids = new int[DoneCount];
            int at = 0;
            foreach (var site in sites) if (site.Done) ids[at++] = site.Id;
            return ids;
        }

        /// <summary>Takes over a checked list of finished sites (load, join, update of the host); ids of no site are ignored.</summary>
        public void Restore(int[] done)
        {
            int before = DoneCount;
            bool changed = false;
            DoneCount = 0;
            foreach (var site in sites)
            {
                bool now = done != null && Array.IndexOf(done, site.Id) >= 0;
                if (now) DoneCount++;
                changed |= now != site.Done;
                if (site.Done && !now) check = true;
                site.Done = now;
            }
            if (!changed && before == DoneCount) return;
            Revision++;
            ProgressRevision++;
        }

        /// <summary>
        /// Checks a saved or received list against the structures of the world: null when it is valid, else the reason
        /// (an id outside the list, twice the same id).
        /// </summary>
        public static string Check(int[] done, IReadOnlyList<BakedWorld.Structure> structures)
        {
            if (done == null || done.Length == 0) return null;
            int count = structures?.Count ?? 0;
            if (done.Length > count) return "more sites than structures";
            var seen = new HashSet<int>();
            foreach (int id in done)
            {
                if (id < 0 || id >= count) return $"site {id} does not exist";
                if (!seen.Add(id)) return $"site {id} is listed twice";
            }
            return null;
        }
    }
}
