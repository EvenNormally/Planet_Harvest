using System;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Address of a robot zone: a square tile of <see cref="Side"/> × <see cref="Side"/> grid fields on one cube face and
    /// depth band of a <see cref="ZoneGrid"/>. Tiles are aligned to multiples of their side, so two tiles of any size are
    /// either apart or one holds the other. Plain numbers (save and network data); the default value is no zone.
    /// </summary>
    public readonly struct RobotZone : IEquatable<RobotZone>
    {
        /// <summary>Cube face 0–5 (+x, −x, +y, −y, +z, −z).</summary>
        public readonly int Face;
        /// <summary>Depth band, 0 = directly above the core shell.</summary>
        public readonly int Band;
        /// <summary>Fields along one edge of the tile.</summary>
        public readonly int Side;
        /// <summary>Tile index along the two face axes (first field = index · side).</summary>
        public readonly int U, V;

        public RobotZone(int face, int band, int side, int u, int v)
        {
            Face = face;
            Band = band;
            Side = side;
            U = u;
            V = v;
        }

        public bool Valid => Side > 0;

        /// <summary>The address in one number (network intents); <see cref="Unpack"/> reads it. Check the result with <see cref="ZoneGrid.IsValid"/>.</summary>
        public int Packed => Face | Band << 3 | Side << 6 | U << 11 | V << 21;

        public static RobotZone Unpack(int packed) =>
            new RobotZone(packed & 7, packed >> 3 & 7, packed >> 6 & 31, packed >> 11 & 1023, packed >> 21 & 1023);

        /// <summary>
        /// True if the two zones share ground when looked at from above. Zones of different bands are compared by the
        /// coarser fields of the deeper band (each field there lies under 2 × 2 fields of the band above).
        /// </summary>
        public bool SharesColumn(in RobotZone other)
        {
            if (!Valid || !other.Valid || Face != other.Face) return false;
            int band = Math.Min(Band, other.Band), own = Band - band, its = other.Band - band;
            return Meets(U * Side >> own, (U + 1) * Side - 1 >> own, other.U * other.Side >> its, (other.U + 1) * other.Side - 1 >> its) &&
                Meets(V * Side >> own, (V + 1) * Side - 1 >> own, other.V * other.Side >> its, (other.V + 1) * other.Side - 1 >> its);
        }

        /// <summary>True if the two zones share a cell: same band and overlapping tiles.</summary>
        public bool Overlaps(in RobotZone other) => Band == other.Band && SharesColumn(in other);

        private static bool Meets(int a0, int a1, int b0, int b1) => a0 <= b1 && b0 <= a1;

        public bool Equals(RobotZone other) =>
            Face == other.Face && Band == other.Band && Side == other.Side && U == other.U && V == other.V;

        public override bool Equals(object obj) => obj is RobotZone other && Equals(other);
        public override int GetHashCode() => ((((Face * 31 + Band) * 31 + Side) * 1031) + U) * 1031 + V;
        public static bool operator ==(RobotZone a, RobotZone b) => a.Equals(b);
        public static bool operator !=(RobotZone a, RobotZone b) => !a.Equals(b);
        public override string ToString() => Valid ? $"F{Face} B{Band} {U}/{V} ×{Side}" : "–";
    }

    /// <summary>
    /// Planet-fixed grid of the robot zones (pure, ENTSCHEIDUNGEN.md #201): a cube projected onto the sphere with equal
    /// angles per field, in depth bands whose radii double. Every band upwards has twice as many fields per face edge, so
    /// the columns follow gravity towards the centre without ever getting narrow: where a column would fall below half its
    /// width, 2 × 2 fields continue as one. On the 340 m planet (core shell at 61 m) the bands are 61–122 m (32 fields per
    /// face edge), 122–244 m (64) and above 244 m (128); a field is 2.1–6 m wide everywhere.
    /// Every voxel cell belongs to exactly one field: the face is the dominant axis of its centre (ties x, y, z), the
    /// field a half-open interval of a table that is built without trigonometry, so host and guest get the same bits.
    /// </summary>
    public sealed class ZoneGrid
    {
        /// <summary>Most fields per face edge the table serves.</summary>
        private const int TableCells = 1024;
        /// <summary>Widest field at the bottom of a band (m); the fields per face edge of the lowest band follow from it.</summary>
        private const double WidestField = 3.2;
        /// <summary>tan of the field borders, −1 … 1; coarser bands use every 2nd, 4th … entry.</summary>
        private static readonly double[] Borders = BuildBorders();

        private readonly int lowestCells;

        /// <summary>Radius of the core shell (m): no zones below it.</summary>
        public float CoreRadius { get; }

        public ZoneGrid(float coreRadius)
        {
            if (!(coreRadius >= 1)) throw new ArgumentOutOfRangeException(nameof(coreRadius));
            CoreRadius = coreRadius;
            lowestCells = 2;
            while (lowestCells < TableCells && coreRadius * Math.PI * .5 / lowestCells > WidestField) lowestCells *= 2;
        }

        private static double[] BuildBorders()
        {
            // Halving the angle between two unit vectors: normalise their sum. Only additions and square roots.
            int half = TableCells / 2;
            var x = new double[half + 1];
            var y = new double[half + 1];
            x[0] = 1;
            x[half] = y[half] = Math.Sqrt(.5);
            for (int step = half; step > 1; step /= 2)
                for (int i = step / 2; i < half; i += step)
                {
                    double sx = x[i - step / 2] + x[i + step / 2], sy = y[i - step / 2] + y[i + step / 2];
                    double length = Math.Sqrt(sx * sx + sy * sy);
                    x[i] = sx / length;
                    y[i] = sy / length;
                }
            var borders = new double[TableCells + 1];
            for (int i = 0; i <= half; i++)
            {
                double value = i == half ? 1 : y[i] / x[i];
                borders[half + i] = value;
                borders[half - i] = -value;
            }
            return borders;
        }

        // ------------------------------------------------------------------ bands and fields

        /// <summary>Fields per face edge of a band.</summary>
        public int Fields(int band) => Math.Min(lowestCells << Mathf.Clamp(band, 0, 12), TableCells);

        /// <summary>Lower and upper radius of a band (m).</summary>
        public float Bottom(int band) => CoreRadius * (1 << band);
        public float Top(int band) => CoreRadius * (1 << (band + 1));

        /// <summary>Band of a radius (m); −1 inside the core shell.</summary>
        public int BandAt(double radius)
        {
            if (!(radius >= CoreRadius)) return -1;
            int band = 0;
            while (band < 12 && radius >= Top(band)) band++;
            return band;
        }

        /// <summary>Tan of the border before field <paramref name="index"/> of a band (0 … <see cref="Fields"/>).</summary>
        internal double Border(int band, int index) => Borders[index * (TableCells / Fields(band))];

        /// <summary>Largest tile side a band can hold (small test planets only: 340 m planets take every catalog size).</summary>
        private int Fit(int band, int side) => Math.Min(side, Fields(band));

        /// <summary>Dominant axis of a point: 0–5; ties go to x, then y.</summary>
        private static int FaceOf(double x, double y, double z)
        {
            double ax = Math.Abs(x), ay = Math.Abs(y), az = Math.Abs(z);
            if (ax >= ay && ax >= az) return x >= 0 ? 0 : 1;
            if (ay >= az) return y >= 0 ? 2 : 3;
            return z >= 0 ? 4 : 5;
        }

        /// <summary>Splits a point into its part along a face normal and along the two face axes (cyclic order).</summary>
        internal static void Split(int face, double x, double y, double z, out double major, out double u, out double v)
        {
            switch (face >> 1)
            {
                case 0: major = x; u = y; v = z; break;
                case 1: major = y; u = z; v = x; break;
                default: major = z; u = x; v = y; break;
            }
            if ((face & 1) != 0) major = -major;
        }

        private static Vector3 Join(int face, double major, double u, double v)
        {
            if ((face & 1) != 0) major = -major;
            switch (face >> 1)
            {
                case 0: return new Vector3((float)major, (float)u, (float)v);
                case 1: return new Vector3((float)v, (float)major, (float)u);
                default: return new Vector3((float)u, (float)v, (float)major);
            }
        }

        /// <summary>Field whose half-open interval holds <paramref name="minor"/> / <paramref name="major"/>.</summary>
        private int FieldOf(int band, double minor, double major)
        {
            int cells = Fields(band), stride = TableCells / cells, low = 0, high = cells - 1;
            while (low < high)
            {
                int middle = (low + high + 1) >> 1;
                if (minor >= Borders[middle * stride] * major) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        // ------------------------------------------------------------------ zones

        /// <summary>Zone of a side length that holds a planet-local point (m); no zone inside the core shell.</summary>
        public RobotZone ZoneAt(Vector3 local, int side)
        {
            double x = local.x, y = local.y, z = local.z;
            return ZoneAt(x, y, z, Math.Sqrt(x * x + y * y + z * z), side);
        }

        /// <summary>Zone of a side length that holds a cell (by its centre).</summary>
        public RobotZone ZoneAt(Vector3Int cell, int side)
        {
            // Odd whole numbers: the centre in half metres, exact.
            double x = 2 * cell.x + 1, y = 2 * cell.y + 1, z = 2 * cell.z + 1;
            return ZoneAt(x, y, z, Math.Sqrt(x * x + y * y + z * z) * .5, side);
        }

        private RobotZone ZoneAt(double x, double y, double z, double radius, int side)
        {
            int band = BandAt(radius);
            return band < 0 || side < 1 ? default : ZoneIn(band, x, y, z, side);
        }

        /// <summary>Zone of a side length under a direction in a given band.</summary>
        public RobotZone ZoneIn(int band, Vector3 direction, int side) => ZoneIn(band, direction.x, direction.y, direction.z, side);

        private RobotZone ZoneIn(int band, double x, double y, double z, int side)
        {
            int face = FaceOf(x, y, z);
            Split(face, x, y, z, out double major, out double u, out double v);
            side = Fit(band, side);
            return new RobotZone(face, band, side, FieldOf(band, u, major) / side, FieldOf(band, v, major) / side);
        }

        /// <summary>True for an address this grid can hold (save and network data).</summary>
        public bool IsValid(in RobotZone zone)
        {
            if ((uint)zone.Face > 5 || (uint)zone.Band > 12 || zone.Side < 1) return false;
            int cells = Fields(zone.Band);
            return zone.Side <= cells && cells % zone.Side == 0 && (uint)zone.U < (uint)(cells / zone.Side) &&
                (uint)zone.V < (uint)(cells / zone.Side);
        }

        /// <summary>The zone of the same side that continues a column in the band below; no zone above the core shell.</summary>
        public RobotZone Below(in RobotZone zone)
        {
            if (!zone.Valid || zone.Band == 0) return default;
            int side = Fit(zone.Band - 1, zone.Side);
            return new RobotZone(zone.Face, zone.Band - 1, side, (zone.U * zone.Side >> 1) / side, (zone.V * zone.Side >> 1) / side);
        }

        /// <summary>Whether a cell lies in the zone (band and tile).</summary>
        public bool Contains(in RobotZone zone, Vector3Int cell) => zone.Valid && ZoneAt(cell, zone.Side) == zone;

        /// <summary>
        /// Planet-local unit direction of a point of the zone's tile; 0/0 and 1/1 are opposite corners. Values outside
        /// 0 … 1 continue the grid, also across the edge of the cube face (angles per field stay equal there).
        /// </summary>
        public Vector3 Direction(in RobotZone zone, float u, float v)
        {
            double cells = Fields(zone.Band);
            return Join(zone.Face, 1, Tan((zone.U + u) * zone.Side / cells), Tan((zone.V + v) * zone.Side / cells)).normalized;
        }

        private static double Tan(double share) => Math.Tan(Math.PI * .25 * (2 * share - 1));

        /// <summary>
        /// The point of the zone's tile nearest to a planet-local point, kept <paramref name="margin"/> (share of the tile,
        /// up to 0.5) away from its edges, at the radius of that point. The middle for points on the far side of the planet.
        /// </summary>
        public Vector3 Inside(in RobotZone zone, Vector3 local, float margin)
        {
            Split(zone.Face, local.x, local.y, local.z, out double major, out double u, out double v);
            if (!(major > 0)) return Centre(in zone) * local.magnitude;
            double a = Share(zone.Band, zone.Side, zone.U, u / major), b = Share(zone.Band, zone.Side, zone.V, v / major);
            return a >= margin && a <= 1 - margin && b >= margin && b <= 1 - margin ? local
                : Direction(in zone, (float)Clamp(a, margin, 1 - margin), (float)Clamp(b, margin, 1 - margin)) * local.magnitude;
        }

        /// <summary>Position along a face axis as share of a tile (0 … 1 inside it).</summary>
        private double Share(int band, int side, int tile, double tan) =>
            (Math.Atan(tan) * 2 / Math.PI + .5) * Fields(band) / side - tile;

        /// <summary>Planet-local direction through the middle of the zone.</summary>
        public Vector3 Centre(in RobotZone zone) => Direction(in zone, .5f, .5f);

        /// <summary>The zone of the same size whose middle lies next to this one (±1 along the face axes), also over cube edges.</summary>
        public RobotZone Neighbour(in RobotZone zone, int u, int v) =>
            zone.Valid ? ZoneIn(zone.Band, Direction(in zone, .5f + u, .5f + v), zone.Side) : default;

        /// <summary>Width of the zone (m) at a radius: the shorter of its two middle lines.</summary>
        public float Width(in RobotZone zone, float radius)
        {
            float a = Vector3.Angle(Direction(in zone, 0, .5f), Direction(in zone, 1, .5f));
            float b = Vector3.Angle(Direction(in zone, .5f, 0), Direction(in zone, .5f, 1));
            return Mathf.Min(a, b) * Mathf.Deg2Rad * radius;
        }

        /// <summary>
        /// Sideways distance (m) from a planet-local point to the column of the zone, measured along the sphere through
        /// the point: height does not count, so a robot deep in its shaft still reaches a taker at the rim. 0 above or
        /// below the zone, infinity on the far side of the planet.
        /// </summary>
        public float Distance(in RobotZone zone, Vector3 local)
        {
            if (!zone.Valid) return float.PositiveInfinity;
            Split(zone.Face, local.x, local.y, local.z, out double major, out double u, out double v);
            if (!(major > 0)) return float.PositiveInfinity;
            double nearU = Clamp(u / major, Edge(zone.Band, zone.U, zone.Side), Edge(zone.Band, zone.U + 1, zone.Side));
            double nearV = Clamp(v / major, Edge(zone.Band, zone.V, zone.Side), Edge(zone.Band, zone.V + 1, zone.Side));
            Vector3 near = Join(zone.Face, 1, nearU, nearV).normalized;
            return Mathf.Atan2(Vector3.Cross(near, local).magnitude, Vector3.Dot(near, local)) * local.magnitude;
        }

        private double Edge(int band, int tile, int side) => Border(band, tile * side);

        private static double Clamp(double value, double low, double high) => value < low ? low : value > high ? high : value;

        /// <summary>The whole tile of a zone between two radii (m), clipped to its band.</summary>
        public ZoneBlock Block(in RobotZone zone, float bottom, float top) =>
            new ZoneBlock(this, in zone, zone.U * zone.Side, zone.V * zone.Side, zone.Side, zone.Side, bottom, top);
    }

    /// <summary>
    /// A block of grid fields between two radii, clipped to the band of its zone: the unit the robots cut. Cells belong to
    /// it by their centre with the same half-open borders as <see cref="ZoneGrid.ZoneAt(Vector3Int, int)"/>, so the blocks
    /// of a zone share no cell and leave none out.
    /// </summary>
    public readonly struct ZoneBlock
    {
        private readonly int face;
        private readonly double u0, u1, v0, v1, r0, r1;

        /// <summary>Inclusive bounds of every cell that can belong to the block.</summary>
        public readonly Vector3Int Min, Max;

        internal ZoneBlock(ZoneGrid grid, in RobotZone zone, int fieldU, int fieldV, int countU, int countV, float bottom, float top)
        {
            face = zone.Face;
            double low = Math.Max(bottom, grid.Bottom(zone.Band)), high = Math.Min(top, grid.Top(zone.Band));
            int cells = grid.Fields(zone.Band);
            u0 = grid.Border(zone.Band, fieldU);
            u1 = grid.Border(zone.Band, fieldU + countU);
            v0 = grid.Border(zone.Band, fieldV);
            v1 = grid.Border(zone.Band, fieldV + countV);
            Bounds(face, u0, u1, v0, v1, low, high, out Min, out Max);
            // Radii in half metres squared, like the cell centres; the face test decides alone at the outer borders.
            r0 = 4 * low * low;
            r1 = 4 * high * high;
            if (fieldU == 0) u0 = double.NegativeInfinity;
            if (fieldV == 0) v0 = double.NegativeInfinity;
            if (fieldU + countU == cells) u1 = double.PositiveInfinity;
            if (fieldV + countV == cells) v1 = double.PositiveInfinity;
        }

        /// <summary>
        /// Exact box of the block: along the face normal a direction reaches farthest where it is nearest to the normal,
        /// along a face axis at that axis' own border, so borders and the point nearest to the normal cover every extreme.
        /// </summary>
        private static void Bounds(int face, double u0, double u1, double v0, double v1, double low, double high,
            out Vector3Int min, out Vector3Int max)
        {
            double nearU = u0 > 0 ? u0 : u1 < 0 ? u1 : 0, nearV = v0 > 0 ? v0 : v1 < 0 ? v1 : 0;
            double m0 = double.MaxValue, m1 = double.MinValue, a0 = m0, a1 = m1, b0 = m0, b1 = m1;
            for (int i = 0; i < 9; i++)
            {
                double u = i % 3 == 0 ? u0 : i % 3 == 1 ? u1 : nearU, v = i / 3 == 0 ? v0 : i / 3 == 1 ? v1 : nearV;
                double scale = 1 / Math.Sqrt(1 + u * u + v * v);
                for (int k = 0; k < 2; k++)
                {
                    double r = (k == 0 ? low : high) * scale;
                    m0 = Math.Min(m0, r);
                    m1 = Math.Max(m1, r);
                    a0 = Math.Min(a0, r * u);
                    a1 = Math.Max(a1, r * u);
                    b0 = Math.Min(b0, r * v);
                    b1 = Math.Max(b1, r * v);
                }
            }
            if ((face & 1) != 0) (m0, m1) = (-m1, -m0);
            var lo = face >> 1 == 0 ? new double3(m0, a0, b0) : face >> 1 == 1 ? new double3(b0, m0, a0) : new double3(a0, b0, m0);
            var hi = face >> 1 == 0 ? new double3(m1, a1, b1) : face >> 1 == 1 ? new double3(b1, m1, a1) : new double3(a1, b1, m1);
            // A cell's centre is cell + 0.5; a hair of room for rounding.
            min = new Vector3Int((int)Math.Floor(lo.X - .501), (int)Math.Floor(lo.Y - .501), (int)Math.Floor(lo.Z - .501));
            max = new Vector3Int((int)Math.Ceiling(hi.X - .499), (int)Math.Ceiling(hi.Y - .499), (int)Math.Ceiling(hi.Z - .499));
        }

        private readonly struct double3
        {
            public readonly double X, Y, Z;

            public double3(double x, double y, double z)
            {
                X = x;
                Y = y;
                Z = z;
            }
        }

        /// <summary>True if nothing of the block lies in its band.</summary>
        public bool Empty => !(r1 > r0);

        /// <summary>Whether the centre of a cell lies in the block. No allocation, no square root.</summary>
        public bool Contains(int x, int y, int z)
        {
            int cx = 2 * x + 1, cy = 2 * y + 1, cz = 2 * z + 1;
            double square = (double)cx * cx + (double)cy * cy + (double)cz * cz;
            if (square < r0 || square >= r1) return false;
            int ax = Math.Abs(cx), ay = Math.Abs(cy), az = Math.Abs(cz);
            int own = ax >= ay && ax >= az ? (cx > 0 ? 0 : 1) : ay >= az ? (cy > 0 ? 2 : 3) : cz > 0 ? 4 : 5;
            if (own != face) return false;
            int major, u, v;
            switch (face >> 1)
            {
                case 0: major = ax; u = cy; v = cz; break;
                case 1: major = ay; u = cz; v = cx; break;
                default: major = az; u = cx; v = cy; break;
            }
            return u >= u0 * major && u < u1 * major && v >= v0 * major && v < v1 * major;
        }

        public bool Contains(Vector3Int cell) => Contains(cell.x, cell.y, cell.z);
    }
}
