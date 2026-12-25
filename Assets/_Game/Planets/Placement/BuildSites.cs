using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>Saved form of a build site (planet-local origin and tangent).</summary>
    [Serializable]
    public sealed class BuildSiteSnapshot
    {
        public int id;
        public Vector3 origin;
        public Vector3 tangent;
        /// <summary><see cref="SiteKind"/> as a number; 0 (ground site) in every save before version 35.</summary>
        public int kind;

        internal BuildSite ToSite() => new BuildSite(id, origin, tangent, (SiteKind)kind);
    }

    /// <summary>Outcome of founding a build site.</summary>
    public enum SiteFounding
    {
        Founded,
        /// <summary>The origin lies inside an existing site circle (build there instead).</summary>
        Inside,
        /// <summary>The new circle would overlap an existing one.</summary>
        Overlaps,
        /// <summary>Too many sites of the kind (<see cref="BuildSites.MaxSites"/>, <see cref="BuildSites.MaxFrames"/>).</summary>
        Limit,
        /// <summary>Non-finite input, origin too close to or too far from the centre, or a direction along up.</summary>
        Invalid
    }

    /// <summary>
    /// The build sites of one planet (pure; host state, synchronised to guests). Site 0 is created by the caller at
    /// the elevator and never removed. New sites are founded where the first grid building outside every site goes;
    /// their circles never overlap. Ids rise and are never reused within a session. Iteration order is ascending id, so every
    /// query is deterministic.
    /// <para>Construction frames (<see cref="SiteKind.Frame"/>) live in the same list with the same ids, but follow their own
    /// rules: one is founded at the first part of every construction, wherever that is; it may overlap everything, nothing
    /// pushes it aside, and ground sites are founded as if it were not there.</para>
    /// </summary>
    public sealed class BuildSites
    {
        /// <summary>Most ground sites.</summary>
        public const int MaxSites = 64;
        /// <summary>Most construction frames, counted on their own.</summary>
        public const int MaxFrames = 64;
        /// <summary>A new site whose circle comes this close (metres) to an existing one takes over its direction.</summary>
        public const float AdjacencyGap = 8f;
        /// <summary>Tolerance of the overlap check when validating loaded data (float round trips).</summary>
        public const float ValidationSlack = .5f;
        private const float UnitTolerance = 1e-3f;

        private readonly List<BuildSite> sites = new List<BuildSite>(8);
        private readonly float planetRadius;

        /// <param name="planetRadius">Nominal planet radius (metres); site origins must lie within twice of it.</param>
        public BuildSites(float planetRadius)
        {
            if (!(planetRadius > 0) || float.IsInfinity(planetRadius)) throw new ArgumentOutOfRangeException(nameof(planetRadius));
            this.planetRadius = planetRadius;
        }

        public float PlanetRadius => planetRadius;
        public int Count => sites.Count;
        /// <summary>Site by list position (ascending id).</summary>
        public BuildSite this[int index] => sites[index];
        /// <summary>Id the next founded site gets.</summary>
        public int NextId { get; private set; }
        /// <summary>Increases on every change (network sync, cached shader values).</summary>
        public int Revision { get; private set; }

        public bool TryGet(int id, out BuildSite site)
        {
            int index = IndexOf(id);
            site = index >= 0 ? sites[index] : default;
            return index >= 0;
        }

        public bool Has(int id) => IndexOf(id) >= 0;

        public static int Limit(SiteKind kind) => kind == SiteKind.Frame ? MaxFrames : MaxSites;

        public int CountOf(SiteKind kind)
        {
            int count = 0;
            for (int i = 0; i < sites.Count; i++) if (sites[i].Kind == kind) count++;
            return count;
        }

        /// <summary>
        /// Clears every site and creates site 0 (elevator foot, elevator forward). False if the input cannot form a
        /// site; the collection is then left unchanged.
        /// </summary>
        public bool Reset(Vector3 origin, Vector3 tangent)
        {
            if (!SurfaceGrid.TryCreateSite(0, origin, tangent, out var site) || !InBounds(origin)) return false;
            sites.Clear();
            sites.Add(site);
            NextId = 1;
            Revision++;
            return true;
        }

        /// <summary>
        /// Checks founding a ground site at <paramref name="localOrigin"/> without changing anything (preview). The tangent is
        /// the direction of an adjacent site carried over to the new origin, otherwise <paramref name="direction"/>
        /// projected onto the new tangent plane. <paramref name="site"/> carries <see cref="NextId"/>.
        /// </summary>
        public SiteFounding Plan(Vector3 localOrigin, Vector3 direction, out BuildSite site) =>
            Plan(localOrigin, direction, SiteKind.Ground, out site);

        /// <summary>
        /// Same for either kind. A construction frame keeps exactly the asked origin and direction: no site, ground or
        /// frame, is in its way.
        /// </summary>
        public SiteFounding Plan(Vector3 localOrigin, Vector3 direction, SiteKind kind, out BuildSite site)
        {
            site = default;
            if (CountOf(kind) >= Limit(kind)) return SiteFounding.Limit;
            if (!InBounds(localOrigin) || !SurfaceGrid.TryCreateSite(NextId, localOrigin, direction, kind, out var planned))
                return SiteFounding.Invalid;
            if (kind == SiteKind.Frame)
            {
                site = planned;
                return SiteFounding.Founded;
            }
            for (int i = 0; i < sites.Count; i++)
                if (!sites[i].IsFrame && SurfaceGrid.Contains(sites[i], localOrigin)) return SiteFounding.Inside;
            float radius = planned.Radius;
            int adjacent = -1;
            double nearest = double.MaxValue;
            for (int i = 0; i < sites.Count; i++)
            {
                if (sites[i].IsFrame) continue;
                double separation = Separation(sites[i], planned);
                double touch = (double)sites[i].Radius + radius;
                if (separation < touch) return SiteFounding.Overlaps;
                if (separation <= touch + AdjacencyGap && separation < nearest)
                {
                    nearest = separation;
                    adjacent = i;
                }
            }
            if (adjacent >= 0)
            {
                Vector3 carried = Transport(sites[adjacent], localOrigin);
                if (!SurfaceGrid.TryCreateSite(NextId, localOrigin, carried, out planned)) return SiteFounding.Invalid;
            }
            site = planned;
            return SiteFounding.Founded;
        }

        /// <summary>Founds a ground site (see <c>Plan</c>); on success it is added with <see cref="NextId"/>.</summary>
        public SiteFounding Found(Vector3 localOrigin, Vector3 direction, out BuildSite site) =>
            Found(localOrigin, direction, SiteKind.Ground, out site);

        public SiteFounding Found(Vector3 localOrigin, Vector3 direction, SiteKind kind, out BuildSite site)
        {
            var result = Plan(localOrigin, direction, kind, out site);
            if (result != SiteFounding.Founded) return result;
            sites.Add(site);
            NextId = site.Id + 1;
            Revision++;
            return result;
        }

        /// <summary>Removes a site (never site 0). The caller removes it with its last building or construction part.</summary>
        public bool Remove(int id)
        {
            if (id == 0) return false;
            int index = IndexOf(id);
            if (index < 0) return false;
            sites.RemoveAt(index);
            Revision++;
            return true;
        }

        /// <summary>
        /// Ground site containing a planet-local point: among the sites whose column holds it, the one with the nearest
        /// origin (ties: lower id); -1 outside every ground site. Construction frames are never the answer here.
        /// </summary>
        public int Find(Vector3 localPoint) => Find(localPoint, SiteKind.Ground);

        /// <summary>Same among the sites of a kind.</summary>
        public int Find(Vector3 localPoint, SiteKind kind)
        {
            int best = -1;
            double bestDistance = double.MaxValue;
            D3 p = new D3(localPoint);
            for (int i = 0; i < sites.Count; i++)
            {
                if (sites[i].Kind != kind || !SurfaceGrid.Contains(sites[i], localPoint)) continue;
                D3 offset = p - new D3(sites[i].Origin);
                double distance = D3.Dot(offset, offset);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = sites[i].Id;
                }
            }
            return best;
        }

        /// <summary>True if the address names an existing site and the footprint lies fully inside its circle.</summary>
        public bool Fits(GridAddress address, Vector2Int size) => TryGet(address.Site, out var site) && SurfaceGrid.Fits(site, address, size);

        /// <summary>
        /// Distance used for the overlap rule: the smaller of the two origins' distances in the other site's tangent
        /// plane; infinite for sites on opposite hemispheres.
        /// </summary>
        public static float Separation(in BuildSite a, in BuildSite b)
        {
            var fa = new SiteFrame(a);
            var fb = new SiteFrame(b);
            if (!(D3.Dot(fa.Up, fb.Up) > 0)) return float.PositiveInfinity;
            fa.Plane(b.Origin, out double au, out double av);
            fb.Plane(a.Origin, out double bu, out double bv);
            return (float)Math.Sqrt(Math.Min(au * au + av * av, bu * bu + bv * bv));
        }

        /// <summary>
        /// Tangent of <paramref name="from"/> carried to <paramref name="localOrigin"/> by the rotation that takes the
        /// old up to the new one (parallel transport along the great circle, no trigonometry).
        /// </summary>
        public static Vector3 Transport(in BuildSite from, Vector3 localOrigin)
        {
            var frame = new SiteFrame(from);
            D3 target = new D3(localOrigin);
            double length = target.Length;
            if (!(length > 1e-9)) return frame.Tangent.ToVector3();
            D3 up = target / length;
            double c = D3.Dot(frame.Up, up);
            if (!(c > -.999)) return frame.Tangent.ToVector3();
            D3 w = D3.Cross(frame.Up, up);
            D3 t = frame.Tangent;
            // Rodrigues with w = a × b = axis · sin, c = cos: v' = v c + w × v + w (w · v) / (1 + c).
            D3 rotated = t * c + D3.Cross(w, t) + w * (D3.Dot(w, t) / (1 + c));
            return SiteFrame.Perpendicular(rotated, up).ToVector3();
        }

        // ------------------------------------------------------------------ save and network

        /// <summary>Every site in ascending id order (new array).</summary>
        public BuildSiteSnapshot[] Capture()
        {
            var result = new BuildSiteSnapshot[sites.Count];
            for (int i = 0; i < sites.Count; i++)
                result[i] = new BuildSiteSnapshot
                {
                    id = sites[i].Id, origin = sites[i].Origin, tangent = sites[i].Tangent, kind = (int)sites[i].Kind
                };
            return result;
        }

        /// <summary>
        /// Replaces every site with validated data (throws <see cref="ArgumentException"/> otherwise). The stored floats
        /// are kept exactly, so poses stay bit-identical. <see cref="NextId"/> becomes the larger of
        /// <paramref name="nextId"/> and the highest id + 1.
        /// </summary>
        public void Restore(BuildSiteSnapshot[] entries, int nextId = 0)
        {
            if (!Validate(entries, planetRadius, out string error)) throw new ArgumentException(error, nameof(entries));
            sites.Clear();
            int highest = -1;
            if (entries != null)
                foreach (var entry in entries)
                {
                    sites.Add(entry.ToSite());
                    highest = Math.Max(highest, entry.id);
                }
            sites.Sort((a, b) => a.Id.CompareTo(b.Id));
            NextId = Math.Max(Math.Max(0, nextId), highest + 1);
            Revision++;
        }

        /// <summary>
        /// Checks loaded or received sites: at most <see cref="MaxSites"/> ground sites and <see cref="MaxFrames"/> frames,
        /// no null entries, known kinds, unique non-negative ids, site 0 present as a ground site (unless empty), finite
        /// values, a unit tangent perpendicular to the origin direction, origins between
        /// <see cref="SurfaceGrid.MinOriginDistance"/> and twice the planet radius, no overlapping circles of ground sites.
        /// Null or empty is valid (no sites yet).
        /// </summary>
        public static bool Validate(BuildSiteSnapshot[] entries, float planetRadius, out string error)
        {
            error = null;
            if (entries == null || entries.Length == 0) return true;
            if (entries.Length > MaxSites + MaxFrames)
            { error = $"too many build sites ({entries.Length} > {MaxSites + MaxFrames})"; return false; }
            bool hasZero = false;
            int frames = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry == null) { error = $"build site {i} is missing"; return false; }
                if (entry.id < 0) { error = $"build site id {entry.id} is negative"; return false; }
                for (int j = 0; j < i; j++)
                    if (entries[j] != null && entries[j].id == entry.id) { error = $"build site id {entry.id} is duplicated"; return false; }
                if (entry.kind != (int)SiteKind.Ground && entry.kind != (int)SiteKind.Frame)
                { error = $"build site {entry.id} has the unknown kind {entry.kind}"; return false; }
                if (entry.kind == (int)SiteKind.Frame) frames++;
                if (entry.id == 0)
                {
                    if (entry.kind != (int)SiteKind.Ground) { error = "build site 0 is not a ground site"; return false; }
                    hasZero = true;
                }
                if (!SurfaceGrid.Finite(entry.origin) || !SurfaceGrid.Finite(entry.tangent))
                { error = $"build site {entry.id} has non-finite values"; return false; }
                float distance = entry.origin.magnitude;
                if (distance < SurfaceGrid.MinOriginDistance || distance > 2 * planetRadius)
                { error = $"build site {entry.id} origin lies outside the planet bounds"; return false; }
                if (Mathf.Abs(entry.tangent.magnitude - 1) > UnitTolerance)
                { error = $"build site {entry.id} tangent is not normalised"; return false; }
                if (Mathf.Abs(Vector3.Dot(entry.tangent, entry.origin / distance)) > UnitTolerance)
                { error = $"build site {entry.id} tangent is not perpendicular to up"; return false; }
            }
            if (!hasZero) { error = "build site 0 is missing"; return false; }
            if (frames > MaxFrames) { error = $"too many construction frames ({frames} > {MaxFrames})"; return false; }
            if (entries.Length - frames > MaxSites)
            { error = $"too many build sites ({entries.Length - frames} > {MaxSites})"; return false; }
            for (int i = 0; i < entries.Length; i++)
            for (int j = i + 1; j < entries.Length; j++)
            {
                var a = entries[i].ToSite();
                var b = entries[j].ToSite();
                if (a.IsFrame || b.IsFrame) continue;
                if (Separation(a, b) < a.Radius + b.Radius - ValidationSlack)
                { error = $"build sites {a.Id} and {b.Id} overlap"; return false; }
            }
            return true;
        }

        private bool InBounds(Vector3 localOrigin) => localOrigin.magnitude <= 2 * planetRadius;

        private int IndexOf(int id)
        {
            for (int i = 0; i < sites.Count; i++)
                if (sites[i].Id == id) return i;
            return -1;
        }
    }
}
