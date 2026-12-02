using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>Kind of a water body of a baked world: the sea never changes, lakes can be pumped.</summary>
    public enum WaterKind : byte { Sea, Lake }

    /// <summary>What an oriented box of the baked world does to the density field.</summary>
    public enum BoxKind : byte { Solid, Air }

    /// <summary>Material pattern of a solid box (the workshop's sediment plug).</summary>
    public enum BoxMaterial : byte { Field, Sediment }

    /// <summary>
    /// The baked base world (ENTSCHEIDUNGEN.md #95): one fixed, versioned planet for every player. Built once by the
    /// editor command "Planet Harvest/Welt/Küstenplanet neu backen" from <see cref="CoastWorldGenerator"/>, shipped as a
    /// TextAsset and only read at run time. The surface is a cube-sphere height map (equi-angular faces, shared edge
    /// samples, bilinear), plus biome and water-body maps, carved caves, oriented boxes (sediment plug, rooms),
    /// explicit ore veins, named sites, structure placements and the walking route around the planet. The SHA-256 of the
    /// payload is the base version stored in saves: a different base is never applied to an old save.
    /// </summary>
    public sealed class BakedWorld
    {
        public const int FormatVersion = 1;
        private const uint Magic = 0x42574850; // "PHWB"
        /// <summary>Height samples are stored as (offset - HeightFloor) * HeightScale in an unsigned short.</summary>
        public const float HeightFloor = -96, HeightScale = 256;

        public struct WaterBody
        {
            public string Name;
            public WaterKind Kind;
            /// <summary>Water line as radius from the planet centre (metres).</summary>
            public float Level;
            /// <summary>Lowest bed radius (pumped lakes sink towards it).</summary>
            public float Bed;
            /// <summary>Rough centre direction and extent (metres along the surface) for teleports and tests.</summary>
            public Vector3 Centre;
            public float Extent;
        }

        public struct Carve
        {
            public Vector3 A, B;
            public float Radius;
            public byte Kind;
        }

        public struct Box
        {
            public Vector3 Centre;
            public Quaternion Rotation;
            public Vector3 Half;
            public BoxKind Kind;
            public BoxMaterial Material;
        }

        public struct Vein
        {
            public Vector3 A, B;
            public float Radius;
            public MaterialId Material;
        }

        public struct Site
        {
            public string Name;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        public struct Structure
        {
            public string Model;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Scale;
            /// <summary>Group (city) the structure belongs to, for diagnostics and streaming.</summary>
            public string Group;
        }

        public string Name = "kueste";
        public int GeneratorVersion;
        public int Seed;
        public int Radius;
        /// <summary>Cells per face edge; every face has (FaceSize + 1)² samples.</summary>
        public int FaceSize;
        public ushort[] Heights;
        public byte[] Biomes;
        /// <summary>0 = no water body, otherwise index + 1 into <see cref="Water"/> (the basin a point drains into).</summary>
        public byte[] WaterMap;
        public readonly List<WaterBody> Water = new List<WaterBody>();
        public readonly List<Carve> Carves = new List<Carve>();
        public readonly List<Box> Boxes = new List<Box>();
        public readonly List<Vein> Veins = new List<Vein>();
        public readonly List<Site> Sites = new List<Site>();
        public readonly List<Structure> Structures = new List<Structure>();
        /// <summary>Walking route around the planet (planet-local unit directions, closed loop).</summary>
        public readonly List<Vector3> Route = new List<Vector3>();
        /// <summary>Solid cells of the untouched planet (counted by the bake with the run-time grid code).</summary>
        public long SolidCells;
        /// <summary>Hex SHA-256 of the payload; set by <see cref="Read"/> and <see cref="Write"/>.</summary>
        public string Hash { get; private set; } = "";
        /// <summary>Base version for saves and the network: name, generator and the first 12 hash digits.</summary>
        public string BaseVersion => $"{Name}-g{GeneratorVersion}-{(Hash.Length >= 12 ? Hash.Substring(0, 12) : Hash)}";

        private float[] tileMin, tileMax;
        private int tiles;
        private const int TileSamples = 16;

        public int SamplesPerFace => (FaceSize + 1) * (FaceSize + 1);

        // ------------------------------------------------------------------ cube-sphere mapping

        private static readonly Vector3[] FaceN =
            { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] FaceU =
            { Vector3.forward, Vector3.back, Vector3.right, Vector3.right, Vector3.left, Vector3.right };
        private static readonly Vector3[] FaceV =
            { Vector3.up, Vector3.up, Vector3.forward, Vector3.back, Vector3.up, Vector3.up };

        /// <summary>Direction of a sample (face, column, row) with equi-angular spacing; edge samples coincide.</summary>
        public static Vector3 SampleDirection(int face, int i, int j, int faceSize)
        {
            float gu = 2f * i / faceSize - 1, gv = 2f * j / faceSize - 1;
            float u = Mathf.Tan(gu * Mathf.PI / 4), v = Mathf.Tan(gv * Mathf.PI / 4);
            return (FaceN[face] + FaceU[face] * u + FaceV[face] * v).normalized;
        }

        /// <summary>Face and continuous sample coordinates (0..FaceSize) of a direction.</summary>
        public static void Project(Vector3 n, int faceSize, out int face, out float x, out float y)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) face = n.x >= 0 ? 0 : 1;
            else if (ay >= az) face = n.y >= 0 ? 2 : 3;
            else face = n.z >= 0 ? 4 : 5;
            float d = Vector3.Dot(n, FaceN[face]);
            float u = Vector3.Dot(n, FaceU[face]) / d, v = Vector3.Dot(n, FaceV[face]) / d;
            x = (Mathf.Atan(u) * 4 / Mathf.PI + 1) * .5f * faceSize;
            y = (Mathf.Atan(v) * 4 / Mathf.PI + 1) * .5f * faceSize;
            x = Mathf.Clamp(x, 0, faceSize);
            y = Mathf.Clamp(y, 0, faceSize);
        }

        public int Index(int face, int i, int j) => face * SamplesPerFace + j * (FaceSize + 1) + i;

        public float HeightOf(int index) => Heights[index] / HeightScale + HeightFloor;

        public static ushort EncodeHeight(float offset) =>
            (ushort)Mathf.Clamp(Mathf.RoundToInt((offset - HeightFloor) * HeightScale), 0, ushort.MaxValue);

        /// <summary>Surface height above <see cref="Radius"/> (bilinear, continuous across face edges).</summary>
        public float Height(Vector3 n)
        {
            Project(n, FaceSize, out int face, out float x, out float y);
            int i = Mathf.Min((int)x, FaceSize - 1), j = Mathf.Min((int)y, FaceSize - 1);
            float fx = x - i, fy = y - j;
            int row = FaceSize + 1, b = face * SamplesPerFace + j * row + i;
            float h00 = Heights[b], h10 = Heights[b + 1], h01 = Heights[b + row], h11 = Heights[b + row + 1];
            float h = (h00 * (1 - fx) + h10 * fx) * (1 - fy) + (h01 * (1 - fx) + h11 * fx) * fy;
            return h / HeightScale + HeightFloor;
        }

        private int Nearest(Vector3 n)
        {
            Project(n, FaceSize, out int face, out float x, out float y);
            return Index(face, Mathf.RoundToInt(x), Mathf.RoundToInt(y));
        }

        public byte BiomeAt(Vector3 n) => Biomes[Nearest(n)];

        /// <summary>Water body index of a direction (the basin it drains into), or -1.</summary>
        public int WaterAt(Vector3 n) => WaterMap[Nearest(n)] - 1;

        // ------------------------------------------------------------------ conservative bounds (chunk classification)

        private void BuildTiles()
        {
            tiles = (FaceSize + TileSamples - 1) / TileSamples;
            var rawMin = new float[6 * tiles * tiles];
            var rawMax = new float[rawMin.Length];
            for (int f = 0; f < 6; f++)
            for (int ty = 0; ty < tiles; ty++)
            for (int tx = 0; tx < tiles; tx++)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int j = ty * TileSamples; j <= Mathf.Min(FaceSize, (ty + 1) * TileSamples); j++)
                for (int i = tx * TileSamples; i <= Mathf.Min(FaceSize, (tx + 1) * TileSamples); i++)
                {
                    float h = HeightOf(Index(f, i, j));
                    if (h < lo) lo = h;
                    if (h > hi) hi = h;
                }
                rawMin[(f * tiles + ty) * tiles + tx] = lo;
                rawMax[(f * tiles + ty) * tiles + tx] = hi;
            }
            // Dilate by two tiles inside the face; face-edge tiles also take the global extremes of the edge row
            // through the edge samples they share with the neighbouring face.
            tileMin = new float[rawMin.Length];
            tileMax = new float[rawMax.Length];
            for (int f = 0; f < 6; f++)
            for (int ty = 0; ty < tiles; ty++)
            for (int tx = 0; tx < tiles; tx++)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = Mathf.Clamp(tx + dx, 0, tiles - 1), y = Mathf.Clamp(ty + dy, 0, tiles - 1);
                    lo = Mathf.Min(lo, rawMin[(f * tiles + y) * tiles + x]);
                    hi = Mathf.Max(hi, rawMax[(f * tiles + y) * tiles + x]);
                }
                tileMin[(f * tiles + ty) * tiles + tx] = lo;
                tileMax[(f * tiles + ty) * tiles + tx] = hi;
            }
            GlobalMin = float.MaxValue;
            GlobalMax = float.MinValue;
            foreach (var h in rawMin) GlobalMin = Mathf.Min(GlobalMin, h);
            foreach (var h in rawMax) GlobalMax = Mathf.Max(GlobalMax, h);
        }

        public float GlobalMin { get; private set; }
        public float GlobalMax { get; private set; }

        /// <summary>
        /// Lowest and highest surface height (above <see cref="Radius"/>) that any direction through the given box can
        /// have. Conservative: samples the eight corners and the centre and widens by the dilated tile bounds; boxes that
        /// straddle a cube edge fall back to the global range.
        /// </summary>
        public void HeightRange(Vector3 min, Vector3 max, out float low, out float high)
        {
            if (tileMin == null) BuildTiles();
            low = float.MaxValue;
            high = float.MinValue;
            int firstFace = -1;
            for (int c = 0; c < 9; c++)
            {
                Vector3 p = c == 8 ? (min + max) * .5f
                    : new Vector3((c & 1) == 0 ? min.x : max.x, (c & 2) == 0 ? min.y : max.y, (c & 4) == 0 ? min.z : max.z);
                if (p.sqrMagnitude < 1e-6f) { low = GlobalMin; high = GlobalMax; return; }
                Project(p.normalized, FaceSize, out int face, out float x, out float y);
                if (firstFace < 0) firstFace = face;
                else if (face != firstFace) { low = GlobalMin; high = GlobalMax; return; }
                int t = (face * tiles + Mathf.Min(tiles - 1, (int)(y / TileSamples))) * tiles + Mathf.Min(tiles - 1, (int)(x / TileSamples));
                low = Mathf.Min(low, tileMin[t]);
                high = Mathf.Max(high, tileMax[t]);
            }
        }

        public bool TryGetSite(string name, out Site site)
        {
            foreach (var s in Sites)
                if (s.Name == name) { site = s; return true; }
            site = default;
            return false;
        }

        public int WaterIndex(string name)
        {
            for (int i = 0; i < Water.Count; i++) if (Water[i].Name == name) return i;
            return -1;
        }

        // ------------------------------------------------------------------ serialisation

        public byte[] Write()
        {
            byte[] payload = Payload();
            Hash = Hex(SHA256.Create().ComputeHash(payload));
            using var output = new MemoryStream();
            using (var writer = new BinaryWriter(output, Encoding.UTF8, true))
            {
                writer.Write(Magic);
                writer.Write(FormatVersion);
                writer.Write(payload.Length);
            }
            using (var zip = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true))
                zip.Write(payload, 0, payload.Length);
            return output.ToArray();
        }

        private byte[] Payload()
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream, Encoding.UTF8);
            w.Write(Name);
            w.Write(GeneratorVersion);
            w.Write(Seed);
            w.Write(Radius);
            w.Write(FaceSize);
            w.Write(SolidCells);
            int samples = 6 * SamplesPerFace;
            if (Heights.Length != samples || Biomes.Length != samples || WaterMap.Length != samples)
                throw new InvalidDataException("Baked world maps have the wrong size.");
            var heightBytes = new byte[samples * 2];
            Buffer.BlockCopy(Heights, 0, heightBytes, 0, heightBytes.Length);
            w.Write(heightBytes);
            w.Write(Biomes);
            w.Write(WaterMap);
            w.Write(Water.Count);
            foreach (var b in Water)
            {
                w.Write(b.Name); w.Write((byte)b.Kind); w.Write(b.Level); w.Write(b.Bed); WriteV(w, b.Centre); w.Write(b.Extent);
            }
            w.Write(Carves.Count);
            foreach (var c in Carves) { WriteV(w, c.A); WriteV(w, c.B); w.Write(c.Radius); w.Write(c.Kind); }
            w.Write(Boxes.Count);
            foreach (var b in Boxes)
            {
                WriteV(w, b.Centre); WriteQ(w, b.Rotation); WriteV(w, b.Half); w.Write((byte)b.Kind); w.Write((byte)b.Material);
            }
            w.Write(Veins.Count);
            foreach (var v in Veins) { WriteV(w, v.A); WriteV(w, v.B); w.Write(v.Radius); w.Write((byte)v.Material); }
            w.Write(Sites.Count);
            foreach (var s in Sites) { w.Write(s.Name); WriteV(w, s.Position); WriteQ(w, s.Rotation); }
            w.Write(Structures.Count);
            foreach (var s in Structures)
            {
                w.Write(s.Model); WriteV(w, s.Position); WriteQ(w, s.Rotation); w.Write(s.Scale); w.Write(s.Group ?? "");
            }
            w.Write(Route.Count);
            foreach (var p in Route) WriteV(w, p);
            w.Flush();
            return stream.ToArray();
        }

        public static BakedWorld Read(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 12) throw new InvalidDataException("Baked world is empty.");
            using var input = new MemoryStream(bytes);
            int length;
            using (var header = new BinaryReader(input, Encoding.UTF8, true))
            {
                if (header.ReadUInt32() != Magic) throw new InvalidDataException("Not a baked Planet Harvest world.");
                int format = header.ReadInt32();
                if (format != FormatVersion) throw new InvalidDataException($"Baked world format {format} is not supported.");
                length = header.ReadInt32();
                if (length <= 0 || length > 256 << 20) throw new InvalidDataException("Baked world size is invalid.");
            }
            var payload = new byte[length];
            using (var zip = new DeflateStream(input, CompressionMode.Decompress))
            {
                int read = 0;
                while (read < length)
                {
                    int n = zip.Read(payload, read, length - read);
                    if (n <= 0) throw new InvalidDataException("Baked world is truncated.");
                    read += n;
                }
            }
            var world = new BakedWorld();
            using (var r = new BinaryReader(new MemoryStream(payload), Encoding.UTF8))
            {
                world.Name = r.ReadString();
                world.GeneratorVersion = r.ReadInt32();
                world.Seed = r.ReadInt32();
                world.Radius = r.ReadInt32();
                world.FaceSize = r.ReadInt32();
                world.SolidCells = r.ReadInt64();
                if (world.Radius < 26 || world.Radius > 1000 || world.FaceSize < 16 || world.FaceSize > 4096)
                    throw new InvalidDataException("Baked world header is invalid.");
                int samples = 6 * world.SamplesPerFace;
                world.Heights = new ushort[samples];
                Buffer.BlockCopy(r.ReadBytes(samples * 2), 0, world.Heights, 0, samples * 2);
                world.Biomes = r.ReadBytes(samples);
                world.WaterMap = r.ReadBytes(samples);
                int count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                    world.Water.Add(new WaterBody
                    {
                        Name = r.ReadString(), Kind = (WaterKind)r.ReadByte(), Level = r.ReadSingle(), Bed = r.ReadSingle(),
                        Centre = ReadV(r), Extent = r.ReadSingle()
                    });
                count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                    world.Carves.Add(new Carve { A = ReadV(r), B = ReadV(r), Radius = r.ReadSingle(), Kind = r.ReadByte() });
                count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                    world.Boxes.Add(new Box
                    {
                        Centre = ReadV(r), Rotation = ReadQ(r), Half = ReadV(r), Kind = (BoxKind)r.ReadByte(), Material = (BoxMaterial)r.ReadByte()
                    });
                count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                    world.Veins.Add(new Vein { A = ReadV(r), B = ReadV(r), Radius = r.ReadSingle(), Material = (MaterialId)r.ReadByte() });
                count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                    world.Sites.Add(new Site { Name = r.ReadString(), Position = ReadV(r), Rotation = ReadQ(r) });
                count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                    world.Structures.Add(new Structure
                    {
                        Model = r.ReadString(), Position = ReadV(r), Rotation = ReadQ(r), Scale = r.ReadSingle(), Group = r.ReadString()
                    });
                count = r.ReadInt32();
                for (int i = 0; i < count; i++) world.Route.Add(ReadV(r));
            }
            world.Hash = Hex(SHA256.Create().ComputeHash(payload));
            return world;
        }

        private static void WriteV(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        private static void WriteQ(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        private static Vector3 ReadV(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static Quaternion ReadQ(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        private static string Hex(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) text.Append(b.ToString("x2"));
            return text.ToString();
        }
    }
}
