using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Read-only view of a chunked voxel world for the <see cref="IslandIndex"/>. Every query is cheap and never samples
    /// a chunk: bulk copies answer false where the data is unknown without sampling, and the index then stays conservative
    /// (connected). <see cref="VoxelIslandGrid"/> adapts <see cref="VoxelData"/>; tests may provide their own grids.
    /// Bit layout of a chunk: local index ((x × size) + y) × size + z; of a face: u × size + v (<see cref="VoxelData.FaceCell"/>).
    /// </summary>
    public interface IIslandGrid
    {
        int CellsPerChunk { get; }
        Vector3Int ChunkKeyMin { get; }
        Vector3Int ChunkKeyMax { get; }
        /// <summary>Classification of the untouched chunk (mining is not reflected).</summary>
        ChunkFill ChunkFillOf(Vector3Int key);
        bool ChunkHasMined(Vector3Int key);
        /// <summary>Solid minable cells now, or a negative value when unknown without sampling.</summary>
        int KnownSolidCells(Vector3Int key);
        /// <summary>True if a cell of the chunk can belong to the indestructible heart.</summary>
        bool ChunkMayHoldHeart(Vector3Int key);
        /// <summary>Solidity of every chunk cell; false (bits undefined) when unknown without sampling.</summary>
        bool TryCopySolidBits(Vector3Int key, ulong[] bits);
        /// <summary>Solidity of one face layer (faces 0 +x, 1 −x, 2 +y, 3 −y, 4 +z, 5 −z); false when unknown.</summary>
        bool TryCopySolidFace(Vector3Int key, int face, ulong[] bits);
        bool IsSolid(Vector3Int cell);
        bool IsHeart(Vector3Int cell);
        MaterialId MaterialAt(Vector3Int cell);
    }

    /// <summary>
    /// Cells that hold everything connected to them in place (besides the planet heart): e.g. the elevator pillars. The
    /// box test runs once per chunk and may be conservative (true too often); the cell test decides.
    /// </summary>
    public interface IIslandAnchors
    {
        /// <summary>True if any cell between the inclusive bounds may be an anchor.</summary>
        bool MayAnchor(Vector3Int minCell, Vector3Int maxCell);
        bool IsAnchor(Vector3Int cell);
    }

    /// <summary><see cref="IIslandGrid"/> over <see cref="VoxelData"/> (earth planets and the analytic test sphere).</summary>
    public sealed class VoxelIslandGrid : IIslandGrid
    {
        private readonly VoxelData data;

        public VoxelIslandGrid(VoxelData data) => this.data = data ?? throw new ArgumentNullException(nameof(data));

        public VoxelData Data => data;
        public int CellsPerChunk => data.CellsPerChunk;
        public Vector3Int ChunkKeyMin => data.ChunkKeyMin;
        public Vector3Int ChunkKeyMax => data.ChunkKeyMax;
        public ChunkFill ChunkFillOf(Vector3Int key) => data.ChunkFillOf(key);
        public bool ChunkHasMined(Vector3Int key) => data.ChunkHasMined(key);
        public int KnownSolidCells(Vector3Int key) => data.KnownSolidCells(key);
        public bool ChunkMayHoldHeart(Vector3Int key) => data.ChunkMayHoldHeart(key);
        public bool TryCopySolidBits(Vector3Int key, ulong[] bits) => data.TryCopySolidBits(key, bits);
        public bool TryCopySolidFace(Vector3Int key, int face, ulong[] bits) => data.TryCopySolidFace(key, face, bits);
        public bool IsSolid(Vector3Int cell) => data.IsSolid(cell);
        public bool IsHeart(Vector3Int cell) => data.IsHeart(cell);
        public MaterialId MaterialAt(Vector3Int cell) => data.MaterialAt(cell);
    }

    /// <summary>
    /// Anchors inside one box of cells (inclusive bounds, planet-local), optionally narrowed by a cell predicate (e.g. the
    /// elevator protection). Without a predicate every cell of the box is an anchor.
    /// </summary>
    public sealed class BoxAnchors : IIslandAnchors
    {
        private readonly Vector3Int min, max;
        private readonly Predicate<Vector3Int> cell;

        public BoxAnchors(Vector3Int min, Vector3Int max, Predicate<Vector3Int> cell = null)
        {
            this.min = Vector3Int.Min(min, max);
            this.max = Vector3Int.Max(min, max);
            this.cell = cell;
        }

        public bool MayAnchor(Vector3Int minCell, Vector3Int maxCell) =>
            minCell.x <= max.x && maxCell.x >= min.x && minCell.y <= max.y && maxCell.y >= min.y &&
            minCell.z <= max.z && maxCell.z >= min.z;

        public bool IsAnchor(Vector3Int c) =>
            c.x >= min.x && c.y >= min.y && c.z >= min.z && c.x <= max.x && c.y <= max.y && c.z <= max.z &&
            (cell == null || cell(c));
    }
}
