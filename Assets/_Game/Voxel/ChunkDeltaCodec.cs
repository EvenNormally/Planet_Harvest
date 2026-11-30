using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Compact chunk deltas of mined cells (save version 9, join snapshot): per chunk its key and the run lengths of
    /// its removal bitset (alternating untouched/mined, starting with untouched), all as variable-length integers and
    /// deflated. A 16³ chunk that was dug out in one go costs a handful of bytes instead of 4096 cell coordinates.
    /// Layout: 'P','H', format 1, chunk size, chunk count, then per chunk zig-zag x, y, z and the runs.
    /// </summary>
    public static class ChunkDeltaCodec
    {
        private const byte Format = 1;

        public static byte[] Encode(int chunkSize, IEnumerable<Vector3Int> cells)
        {
            int volume = chunkSize * chunkSize * chunkSize;
            var chunks = new SortedDictionary<Vector3Int, bool[]>(KeyOrder.Instance);
            foreach (var cell in cells)
            {
                var key = VoxelData.ChunkOf(cell, chunkSize);
                if (!chunks.TryGetValue(key, out var bits)) chunks[key] = bits = new bool[volume];
                Vector3Int local = cell - key * chunkSize;
                bits[(local.x * chunkSize + local.y) * chunkSize + local.z] = true;
            }
            using var raw = new MemoryStream();
            raw.WriteByte((byte)'P');
            raw.WriteByte((byte)'H');
            raw.WriteByte(Format);
            WriteVarint(raw, (uint)chunkSize);
            WriteVarint(raw, (uint)chunks.Count);
            foreach (var pair in chunks)
            {
                WriteVarint(raw, ZigZag(pair.Key.x));
                WriteVarint(raw, ZigZag(pair.Key.y));
                WriteVarint(raw, ZigZag(pair.Key.z));
                bool state = false;
                int run = 0;
                foreach (bool bit in pair.Value)
                {
                    if (bit == state) { run++; continue; }
                    WriteVarint(raw, (uint)run);
                    state = bit;
                    run = 1;
                }
                WriteVarint(raw, (uint)run);
            }
            using var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, System.IO.Compression.CompressionLevel.Optimal, true))
                raw.WriteTo(deflate);
            return packed.ToArray();
        }

        /// <summary>
        /// Splits the mined cells into several deltas of at most <paramref name="chunksPerPart"/> whole chunks each
        /// (join snapshot: the world arrives chunk group by chunk group, never as one cell list).
        /// </summary>
        public static List<byte[]> EncodeParts(int chunkSize, IEnumerable<Vector3Int> cells, int chunksPerPart)
        {
            var groups = new SortedDictionary<Vector3Int, List<Vector3Int>>(KeyOrder.Instance);
            foreach (var cell in cells)
            {
                var key = VoxelData.ChunkOf(cell, chunkSize);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Vector3Int>();
                list.Add(cell);
            }
            var parts = new List<byte[]>();
            var batch = new List<Vector3Int>();
            int chunks = 0;
            foreach (var group in groups.Values)
            {
                batch.AddRange(group);
                if (++chunks < chunksPerPart) continue;
                parts.Add(Encode(chunkSize, batch));
                batch.Clear();
                chunks = 0;
            }
            if (chunks > 0 || parts.Count == 0) parts.Add(Encode(chunkSize, batch));
            return parts;
        }

        /// <summary>Decodes a delta; every cell must lie within ±<paramref name="limit"/> on each axis.</summary>
        public static Vector3Int[] Decode(byte[] delta, int chunkSize, int limit)
        {
            if (delta == null || delta.Length == 0) return Array.Empty<Vector3Int>();
            byte[] raw;
            try
            {
                using var input = new MemoryStream(delta);
                using var deflate = new DeflateStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();
                deflate.CopyTo(output);
                raw = output.ToArray();
            }
            catch (InvalidDataException) { throw new InvalidDataException("Ungültige Terraindaten."); }
            int position = 0;
            if (raw.Length < 3 || raw[0] != 'P' || raw[1] != 'H' || raw[2] != Format) throw new InvalidDataException("Ungültige Terraindaten.");
            position = 3;
            if (ReadVarint(raw, ref position) != chunkSize) throw new InvalidDataException("Chunkgröße passt nicht.");
            uint count = ReadVarint(raw, ref position);
            int volume = chunkSize * chunkSize * chunkSize;
            int maxChunks = (2 * limit / chunkSize + 2) * (2 * limit / chunkSize + 2) * (2 * limit / chunkSize + 2);
            if (count > maxChunks) throw new InvalidDataException("Ungültige Terraindaten.");
            var cells = new List<Vector3Int>();
            var seen = new HashSet<Vector3Int>();
            for (uint c = 0; c < count; c++)
            {
                var key = new Vector3Int(UnZigZag(ReadVarint(raw, ref position)), UnZigZag(ReadVarint(raw, ref position)),
                    UnZigZag(ReadVarint(raw, ref position)));
                if (!seen.Add(key)) throw new InvalidDataException("Doppelter Chunk.");
                int index = 0;
                bool state = false;
                while (index < volume)
                {
                    uint run = ReadVarint(raw, ref position);
                    if (run > volume - index) throw new InvalidDataException("Ungültige Terraindaten.");
                    if (state)
                        for (int i = index; i < index + run; i++)
                        {
                            var cell = key * chunkSize + new Vector3Int(i / (chunkSize * chunkSize), i / chunkSize % chunkSize, i % chunkSize);
                            if (Math.Abs(cell.x) > limit || Math.Abs(cell.y) > limit || Math.Abs(cell.z) > limit)
                                throw new InvalidDataException("Ungültige Terrainänderung.");
                            cells.Add(cell);
                        }
                    index += (int)run;
                    state = !state;
                }
            }
            if (position != raw.Length) throw new InvalidDataException("Ungültige Terraindaten.");
            return cells.ToArray();
        }

        private static uint ZigZag(int value) => (uint)((value << 1) ^ (value >> 31));
        private static int UnZigZag(uint value) => (int)(value >> 1) ^ -(int)(value & 1);

        private static void WriteVarint(Stream stream, uint value)
        {
            while (value >= 0x80)
            {
                stream.WriteByte((byte)(value | 0x80));
                value >>= 7;
            }
            stream.WriteByte((byte)value);
        }

        private static uint ReadVarint(byte[] data, ref int position)
        {
            uint value = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                if (position >= data.Length) throw new InvalidDataException("Ungültige Terraindaten.");
                byte b = data[position++];
                value |= (uint)(b & 0x7f) << shift;
                if ((b & 0x80) == 0) return value;
            }
            throw new InvalidDataException("Ungültige Terraindaten.");
        }

        private sealed class KeyOrder : IComparer<Vector3Int>
        {
            public static readonly KeyOrder Instance = new KeyOrder();
            public int Compare(Vector3Int a, Vector3Int b) =>
                a.x != b.x ? a.x.CompareTo(b.x) : a.y != b.y ? a.y.CompareTo(b.y) : a.z.CompareTo(b.z);
        }
    }
}
