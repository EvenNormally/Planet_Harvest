using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Address of a grid building: build site, lowest cell (min corner) of the occupied rectangle and quarter turns.
    /// Together with the building's size in cells it defines the pose bit for bit (save, network, re-open).
    /// </summary>
    [Serializable]
    public struct GridAddress : IEquatable<GridAddress>
    {
        public int Site;
        /// <summary>Lowest cell (x along the site bitangent, y along the site tangent) of the occupied rectangle.</summary>
        public Vector2Int Cell;
        /// <summary>Clockwise quarter turns around the site up, 0..3 (0 = building forward along the site tangent).</summary>
        public int Turns;

        public GridAddress(int site, Vector2Int cell, int turns)
        {
            Site = site;
            Cell = cell;
            Turns = turns & 3;
        }

        public bool Equals(GridAddress other) => Site == other.Site && Cell == other.Cell && Turns == other.Turns;
        public override bool Equals(object obj) => obj is GridAddress other && Equals(other);
        public override int GetHashCode() => ((Site * 397) ^ Cell.GetHashCode()) * 31 + Turns;
        public static bool operator ==(GridAddress a, GridAddress b) => a.Equals(b);
        public static bool operator !=(GridAddress a, GridAddress b) => !a.Equals(b);
        public override string ToString() => $"site {Site} cell ({Cell.x}, {Cell.y}) turns {Turns}";
    }

    /// <summary>What a build site is for. The numbers are save and network format: only ever add at the end.</summary>
    public enum SiteKind
    {
        /// <summary>Grid of the buildings on the ground: wide, never overlapping another ground site.</summary>
        Ground = 0,
        /// <summary>
        /// Frame of one construction of the players: founded at its first part, so that part stands level at its own place
        /// and every part joined to it lies in the same plane. May overlap ground sites and other frames.
        /// </summary>
        Frame = 1
    }

    /// <summary>
    /// One build site: planet-local origin and tangent. Up is the origin direction (radial at the origin), the tangent
    /// is the cell +y axis and the bitangent (up × tangent, Unity convention) the cell +x axis. Immutable; the stored
    /// floats are what saves and the network carry.
    /// </summary>
    public readonly struct BuildSite
    {
        public readonly int Id;
        /// <summary>Planet-local origin (a cell corner of the grid).</summary>
        public readonly Vector3 Origin;
        /// <summary>Planet-local unit tangent, perpendicular to <see cref="Up"/>.</summary>
        public readonly Vector3 Tangent;
        /// <summary>Ground site or frame of one construction.</summary>
        public readonly SiteKind Kind;

        public BuildSite(int id, Vector3 origin, Vector3 tangent) : this(id, origin, tangent, SiteKind.Ground) { }

        public BuildSite(int id, Vector3 origin, Vector3 tangent, SiteKind kind)
        {
            Id = id;
            Origin = origin;
            Tangent = tangent;
            Kind = kind;
        }

        /// <summary>True for the frame of one construction.</summary>
        public bool IsFrame => Kind == SiteKind.Frame;

        public Vector3 Up => new SiteFrame(this).Up.ToVector3();
        /// <summary>Cell +x axis (planet-local).</summary>
        public Vector3 Bitangent => new SiteFrame(this).Right.ToVector3();
        /// <summary>Radius of the site circle in its tangent plane (metres).</summary>
        public float Radius => (float)new SiteFrame(this).Radius;

        public override string ToString() => $"{(IsFrame ? "frame" : "site")} {Id} at {Origin} tangent {Tangent}";
    }

    /// <summary>Values for the grid lines in the terrain shader (world space, no raycasts needed).</summary>
    public struct GridShaderFrame
    {
        public Vector3 Origin, Tangent, Bitangent, Up;
        public float CellSize, Radius;
        /// <summary>False for the frame of a construction: it has a grid, but no circle to show as a build site.</summary>
        public bool ShowRim;
    }

    /// <summary>Double precision vector for the grid maths (deterministic IEEE operations only, no trigonometry).</summary>
    internal readonly struct D3
    {
        public readonly double X, Y, Z;

        public D3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public D3(Vector3 v) : this(v.x, v.y, v.z) { }

        public static D3 operator +(D3 a, D3 b) => new D3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static D3 operator -(D3 a, D3 b) => new D3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static D3 operator -(D3 a) => new D3(-a.X, -a.Y, -a.Z);
        public static D3 operator *(D3 a, double s) => new D3(a.X * s, a.Y * s, a.Z * s);
        public static D3 operator /(D3 a, double s) => new D3(a.X / s, a.Y / s, a.Z / s);
        public static double Dot(D3 a, D3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        /// <summary>Same formula as <see cref="Vector3.Cross"/>.</summary>
        public static D3 Cross(D3 a, D3 b) => new D3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public double Length => Math.Sqrt(Dot(this, this));
        public Vector3 ToVector3() => new Vector3((float)X, (float)Y, (float)Z);
    }

    /// <summary>Orthonormal frame of a site in double precision, always derived the same way from the stored floats.</summary>
    internal readonly struct SiteFrame
    {
        public readonly D3 Origin, Up, Tangent, Right;
        public readonly double Radius, Distance;

        public SiteFrame(in BuildSite site)
        {
            Origin = new D3(site.Origin);
            Distance = Origin.Length;
            Up = Distance > 1e-9 ? Origin / Distance : new D3(0, 1, 0);
            Tangent = Perpendicular(new D3(site.Tangent), Up);
            Right = D3.Cross(Up, Tangent);
            Radius = SurfaceGrid.RadiusAt(Distance, site.Kind);
        }

        /// <summary>Unit part of <paramref name="direction"/> perpendicular to <paramref name="up"/> (fixed fallback).</summary>
        public static D3 Perpendicular(D3 direction, D3 up)
        {
            D3 t = direction - up * D3.Dot(direction, up);
            double length = t.Length;
            if (length > 1e-9) return t / length;
            D3 reference = Math.Abs(up.Y) < .9 ? new D3(0, 1, 0) : new D3(1, 0, 0);
            t = reference - up * D3.Dot(reference, up);
            return t / t.Length;
        }

        public void Plane(Vector3 localPoint, out double u, out double v)
        {
            D3 offset = new D3(localPoint) - Origin;
            u = D3.Dot(offset, Right);
            v = D3.Dot(offset, Tangent);
        }

        public D3 Point(double u, double v, double height) => Origin + Right * u + Tangent * v + Up * height;
    }

    /// <summary>
    /// Surface grid of the build sites (plan §3.2). Pure and deterministic: every result depends only on the site
    /// floats and the integer address, computed in double precision without trigonometry, so host, guest, save and
    /// re-open get the same pose. Cell coordinates are the orthographic projection onto the tangent plane of the site
    /// origin, so the cell under a point does not depend on its height (pit floor and rim share one grid).
    /// <para>Grid buildings have a size in cells (x = width along their local right, y = depth along their forward)
    /// and stand with the middle of their operating side (front edge) on the aimed point; the footprint grows away from
    /// it (along −forward), the building faces the player.</para>
    /// <para>Usage: Snap → GroundLine → ground ray by the caller → <see cref="Aim"/> fills the
    /// <see cref="PlacementRequest"/> (Target = the ground hit, which PlacementService.Evaluate treats as the
    /// footprint centre).</para>
    /// </summary>
    public static class SurfaceGrid
    {
        public const float CellSize = 2f;
        public const float MaxRadius = 64f;
        /// <summary>
        /// Radius of a construction frame. On its decks gravity pulls along the site up (<c>Construction.DeckField</c>), so a
        /// deck may be as wide as a base; on the 340 m planet its rim stands 6 m above the ground.
        /// </summary>
        public const float FrameRadius = 64f;
        /// <summary>
        /// Frame radius at most this share of the distance from the planet centre: the deck up and the radial up part by
        /// at most 26.6°, and three modules a side still fit on the planet heart (20 m).
        /// </summary>
        public const float FrameRadiusFactor = .5f;
        /// <summary>Radius of a ground site at most this share of the origin's distance from the planet centre (curvature ≤ 1.8 %).</summary>
        public const float RadiusFactor = .19f;
        /// <summary>Step of the sub-grid free devices (masts, robots, delivery sites) snap to.</summary>
        public const float FreeStep = 1f;
        /// <summary>Smallest distance of a site origin from the planet centre (defines its up).</summary>
        public const float MinOriginDistance = 1f;

        /// <summary>Site radius for an origin at <paramref name="distanceFromCentre"/>: min(64 m, 0.19 × distance).</summary>
        public static float RadiusFor(float distanceFromCentre) => RadiusFor(distanceFromCentre, SiteKind.Ground);

        /// <summary>Radius of a site of a kind: at most 64 m and 0.19 (ground) or 0.5 (frame) × distance.</summary>
        public static float RadiusFor(float distanceFromCentre, SiteKind kind) =>
            (float)RadiusAt(Math.Max(0, (double)distanceFromCentre), kind);

        /// <summary>The one place the radius of a site comes from.</summary>
        internal static double RadiusAt(double distance, SiteKind kind) =>
            kind == SiteKind.Frame ? Math.Min(FrameRadius, (double)FrameRadiusFactor * distance)
                : Math.Min(MaxRadius, (double)RadiusFactor * distance);

        /// <summary>
        /// Site with the tangent = <paramref name="direction"/> projected onto the tangent plane of the origin and
        /// normalised; false for non-finite input, an origin too close to the centre or a direction along up.
        /// </summary>
        public static bool TryCreateSite(int id, Vector3 origin, Vector3 direction, out BuildSite site) =>
            TryCreateSite(id, origin, direction, SiteKind.Ground, out site);

        public static bool TryCreateSite(int id, Vector3 origin, Vector3 direction, SiteKind kind, out BuildSite site)
        {
            site = default;
            if (!Finite(origin) || !Finite(direction)) return false;
            D3 o = new D3(origin);
            double distance = o.Length;
            if (!(distance >= MinOriginDistance)) return false;
            D3 up = o / distance;
            D3 d = new D3(direction);
            d -= up * D3.Dot(d, up);
            double length = d.Length;
            if (!(length > 1e-6)) return false;
            site = new BuildSite(id, origin, (d / length).ToVector3(), kind);
            return true;
        }

        // ------------------------------------------------------------------ cells and plane coordinates

        /// <summary>Plane coordinates (metres; x along the bitangent, y along the tangent) of a planet-local point.</summary>
        public static Vector2 PlanePoint(in BuildSite site, Vector3 localPoint)
        {
            new SiteFrame(site).Plane(localPoint, out double u, out double v);
            return new Vector2((float)u, (float)v);
        }

        /// <summary>Height of a planet-local point above the tangent plane of the site origin (along the site up).</summary>
        public static float HeightAbovePlane(in BuildSite site, Vector3 localPoint)
        {
            var frame = new SiteFrame(site);
            return (float)D3.Dot(new D3(localPoint) - frame.Origin, frame.Up);
        }

        /// <summary>Cell under a planet-local point; independent of the point's height along the site up.</summary>
        public static Vector2Int CellOf(in BuildSite site, Vector3 localPoint)
        {
            new SiteFrame(site).Plane(localPoint, out double u, out double v);
            return new Vector2Int(FloorToInt(u / CellSize), FloorToInt(v / CellSize));
        }

        /// <summary>Planet-local point at plane coordinates (metres) and a height above the tangent plane.</summary>
        public static Vector3 PointOnPlane(in BuildSite site, Vector2 plane, float height = 0) =>
            new SiteFrame(site).Point(plane.x, plane.y, height).ToVector3();

        /// <summary>
        /// True if a planet-local point lies in the site's column: its projection is inside the circle and it is on
        /// the site's side of the planet. Points of several columns belong to the site with the nearest origin
        /// (<see cref="BuildSites.Find(Vector3)"/>).
        /// </summary>
        public static bool Contains(in BuildSite site, Vector3 localPoint)
        {
            var frame = new SiteFrame(site);
            D3 p = new D3(localPoint);
            if (!(D3.Dot(p, frame.Up) > 0)) return false;
            frame.Plane(localPoint, out double u, out double v);
            return u * u + v * v <= frame.Radius * frame.Radius;
        }

        /// <summary>Distance of a point's projection from the site origin in the tangent plane (metres).</summary>
        public static float PlaneDistance(in BuildSite site, Vector3 localPoint)
        {
            new SiteFrame(site).Plane(localPoint, out double u, out double v);
            return (float)Math.Sqrt(u * u + v * v);
        }

        // ------------------------------------------------------------------ grid buildings

        /// <summary>Occupied cells along the grid axes for a size (x width, y depth) and quarter turns.</summary>
        public static Vector2Int Extent(Vector2Int size, int turns)
        {
            size = Positive(size);
            return (turns & 1) == 0 ? size : new Vector2Int(size.y, size.x);
        }

        /// <summary>Building forward as a grid axis (x bitangent, y tangent): 0 → +y, 1 → +x, 2 → −y, 3 → −x.</summary>
        public static Vector2Int ForwardAxis(int turns) => (turns & 3) switch
        {
            0 => new Vector2Int(0, 1),
            1 => new Vector2Int(1, 0),
            2 => new Vector2Int(0, -1),
            _ => new Vector2Int(-1, 0)
        };

        /// <summary>Building right (local +x) as a grid axis: forward turned clockwise by a quarter.</summary>
        public static Vector2Int RightAxis(int turns) => (turns & 3) switch
        {
            0 => new Vector2Int(1, 0),
            1 => new Vector2Int(0, -1),
            2 => new Vector2Int(-1, 0),
            _ => new Vector2Int(0, 1)
        };

        /// <summary>
        /// Quarter turns whose forward is closest to −<paramref name="localViewDirection"/> (projected): the building
        /// faces the viewer. Ties prefer the tangent axis; a vertical view gives 0.
        /// </summary>
        public static int TurnsFacing(in BuildSite site, Vector3 localViewDirection)
        {
            var frame = new SiteFrame(site);
            D3 d = new D3(localViewDirection);
            double x = -D3.Dot(d, frame.Right), y = -D3.Dot(d, frame.Tangent);
            // A view (almost) along up has no usable horizontal part: rounding noise must not pick a side.
            if (x * x + y * y <= 1e-10 * D3.Dot(d, d)) return 0;
            if (Math.Abs(y) >= Math.Abs(x)) return y >= 0 ? 0 : 2;
            return x > 0 ? 1 : 3;
        }

        /// <summary>
        /// Snapped address whose front-edge middle lies closest to <paramref name="localTarget"/> (per axis at most half
        /// a cell away). The footprint grows away from the target along −forward.
        /// </summary>
        public static GridAddress Snap(in BuildSite site, Vector3 localTarget, int turns, Vector2Int size)
        {
            turns &= 3;
            size = Positive(size);
            new SiteFrame(site).Plane(localTarget, out double u, out double v);
            Vector2Int extent = Extent(size, turns), forward = ForwardAxis(turns);
            double half = size.y * .5;
            double ax = u / CellSize - extent.x * .5 - forward.x * half;
            double ay = v / CellSize - extent.y * .5 - forward.y * half;
            return new GridAddress(site.Id, new Vector2Int(RoundToInt(ax), RoundToInt(ay)), turns);
        }

        /// <summary>
        /// Snap facing the viewer: turns from <see cref="TurnsFacing"/> plus <paramref name="extraTurns"/> (R/Q).
        /// </summary>
        public static GridAddress Snap(in BuildSite site, Vector3 localTarget, Vector3 localViewDirection, int extraTurns,
            Vector2Int size) => Snap(site, localTarget, (TurnsFacing(site, localViewDirection) + extraTurns) & 3, size);

        /// <summary>Occupied cells as a rectangle (position = <see cref="GridAddress.Cell"/>).</summary>
        public static RectInt Cells(GridAddress address, Vector2Int size) => new RectInt(address.Cell, Extent(size, address.Turns));

        /// <summary>Fills <paramref name="cells"/> (cleared first) with every occupied cell, row by row.</summary>
        public static void Cells(GridAddress address, Vector2Int size, List<Vector2Int> cells)
        {
            cells.Clear();
            Vector2Int extent = Extent(size, address.Turns);
            for (int y = 0; y < extent.y; y++)
            for (int x = 0; x < extent.x; x++)
                cells.Add(new Vector2Int(address.Cell.x + x, address.Cell.y + y));
        }

        /// <summary>Footprint centre in plane coordinates (metres); whole numbers for the 2 m grid.</summary>
        public static Vector2 CentrePlane(GridAddress address, Vector2Int size)
        {
            Vector2Int extent = Extent(size, address.Turns);
            return new Vector2((float)((address.Cell.x + extent.x * .5) * CellSize),
                (float)((address.Cell.y + extent.y * .5) * CellSize));
        }

        /// <summary>Middle of the front edge (operating side) in plane coordinates (metres).</summary>
        public static Vector2 FrontPlane(GridAddress address, Vector2Int size)
        {
            size = Positive(size);
            Vector2Int extent = Extent(size, address.Turns), forward = ForwardAxis(address.Turns);
            double half = size.y * .5;
            return new Vector2((float)((address.Cell.x + extent.x * .5 + forward.x * half) * CellSize),
                (float)((address.Cell.y + extent.y * .5 + forward.y * half) * CellSize));
        }

        /// <summary>Footprint centre (planet-local) at <paramref name="height"/> above the site's tangent plane.</summary>
        public static Vector3 Centre(in BuildSite site, GridAddress address, Vector2Int size, float height = 0)
        {
            Vector2 plane = CentrePlane(address, size);
            return new SiteFrame(site).Point(plane.x, plane.y, height).ToVector3();
        }

        /// <summary>Front-edge middle (planet-local) at <paramref name="height"/> above the site's tangent plane.</summary>
        public static Vector3 FrontCentre(in BuildSite site, GridAddress address, Vector2Int size, float height = 0)
        {
            Vector2 plane = FrontPlane(address, size);
            return new SiteFrame(site).Point(plane.x, plane.y, height).ToVector3();
        }

        /// <summary>Building forward (planet-local unit vector in the site's tangent plane).</summary>
        public static Vector3 Forward(in BuildSite site, int turns)
        {
            var frame = new SiteFrame(site);
            Vector2Int axis = ForwardAxis(turns);
            return (frame.Right * axis.x + frame.Tangent * axis.y).ToVector3();
        }

        /// <summary>Building right (planet-local unit vector in the site's tangent plane).</summary>
        public static Vector3 Right(in BuildSite site, int turns)
        {
            var frame = new SiteFrame(site);
            Vector2Int axis = RightAxis(turns);
            return (frame.Right * axis.x + frame.Tangent * axis.y).ToVector3();
        }

        /// <summary>
        /// Line along which the caller searches the ground for an address (planet-local): starts
        /// <paramref name="above"/> metres above the tangent plane over the footprint centre and points along −site up,
        /// so every point on it lies in the same cells.
        /// </summary>
        public static void GroundLine(in BuildSite site, GridAddress address, Vector2Int size, float above,
            out Vector3 origin, out Vector3 direction)
        {
            var frame = new SiteFrame(site);
            Vector2 plane = CentrePlane(address, size);
            origin = frame.Point(plane.x, plane.y, above).ToVector3();
            direction = (-frame.Up).ToVector3();
        }

        /// <summary>World-space version of the planet-local ground line.</summary>
        public static void GroundLine(in BuildSite site, GridAddress address, Vector2Int size, float above,
            Matrix4x4 planetToWorld, out Vector3 worldOrigin, out Vector3 worldDirection)
        {
            GroundLine(site, address, size, above, out Vector3 origin, out Vector3 direction);
            worldOrigin = planetToWorld.MultiplyPoint3x4(origin);
            worldDirection = planetToWorld.MultiplyVector(direction).normalized;
        }

        /// <summary>
        /// Fills a placement request for a grid building: Target = the ground hit found along the ground line
        /// (world), ReferenceForward = building forward in world space, Yaw = 0. Footprint,
        /// planet centre, viewer and reach stay as set by the caller.
        /// </summary>
        public static void Aim(ref PlacementRequest request, in BuildSite site, int turns, Vector3 worldTarget,
            Matrix4x4 planetToWorld)
        {
            request.Target = worldTarget;
            request.ReferenceForward = planetToWorld.MultiplyVector(Forward(site, turns)).normalized;
            request.Yaw = 0;
        }

        /// <summary>
        /// True if the address belongs to the site, has valid turns and the whole footprint lies inside the circle.
        /// </summary>
        public static bool Fits(in BuildSite site, GridAddress address, Vector2Int size)
        {
            if (address.Site != site.Id || (uint)address.Turns > 3) return false;
            var frame = new SiteFrame(site);
            Vector2Int extent = Extent(size, address.Turns);
            double x0 = (double)address.Cell.x * CellSize, x1 = ((double)address.Cell.x + extent.x) * CellSize;
            double y0 = (double)address.Cell.y * CellSize, y1 = ((double)address.Cell.y + extent.y) * CellSize;
            double fx = Math.Max(x0 * x0, x1 * x1), fy = Math.Max(y0 * y0, y1 * y1);
            return fx + fy <= frame.Radius * frame.Radius;
        }

        /// <summary>True for an address with turns 0..3 (network and save input check).</summary>
        public static bool IsValid(GridAddress address) => (uint)address.Turns <= 3;

        // ------------------------------------------------------------------ free devices and display

        /// <summary>
        /// Snaps a planet-local point to the 1 m sub-grid of the site (plane coordinates rounded to whole metres),
        /// keeping its height above the tangent plane. The caller casts the ground from there along −site up.
        /// </summary>
        public static Vector3 SnapFree(in BuildSite site, Vector3 localPoint) => SnapFree(site, localPoint, out _);

        public static Vector3 SnapFree(in BuildSite site, Vector3 localPoint, out Vector2Int metres)
        {
            var frame = new SiteFrame(site);
            frame.Plane(localPoint, out double u, out double v);
            double height = D3.Dot(new D3(localPoint) - frame.Origin, frame.Up);
            metres = new Vector2Int(RoundToInt(u / FreeStep), RoundToInt(v / FreeStep));
            return frame.Point(metres.x * (double)FreeStep, metres.y * (double)FreeStep, height).ToVector3();
        }

        /// <summary>Grid values for the terrain shader in world space (no shader yet).</summary>
        public static GridShaderFrame ShaderFrame(in BuildSite site, Matrix4x4 planetToWorld)
        {
            var frame = new SiteFrame(site);
            return new GridShaderFrame
            {
                Origin = planetToWorld.MultiplyPoint3x4(site.Origin),
                Tangent = planetToWorld.MultiplyVector(frame.Tangent.ToVector3()).normalized,
                Bitangent = planetToWorld.MultiplyVector(frame.Right.ToVector3()).normalized,
                Up = planetToWorld.MultiplyVector(frame.Up.ToVector3()).normalized,
                CellSize = CellSize,
                Radius = (float)frame.Radius,
                ShowRim = !site.IsFrame
            };
        }

        // ------------------------------------------------------------------ helpers

        internal static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        internal static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        private static Vector2Int Positive(Vector2Int size) => new Vector2Int(Math.Max(1, size.x), Math.Max(1, size.y));

        private static int FloorToInt(double value) => ClampToInt(Math.Floor(value));
        private static int RoundToInt(double value) => ClampToInt(Math.Floor(value + .5));

        private static int ClampToInt(double value)
        {
            if (double.IsNaN(value)) return 0;
            const double limit = 1 << 30;
            return (int)Math.Max(-limit, Math.Min(limit, value));
        }
    }
}
