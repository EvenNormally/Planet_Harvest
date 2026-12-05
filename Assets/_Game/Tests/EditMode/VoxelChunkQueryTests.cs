using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Read-only chunk queries of <see cref="VoxelData"/> (island index, support checks).</summary>
    public class VoxelChunkQueryTests
    {
        private static HarvestSession Session() => new HarvestSession(100, HarvestInventory.CubicMetre, 100000);

        [Test]
        public void TestSphereClassifiesChunksFromItsBoundsAndCountsMinedCells()
        {
            var data = new VoxelData(20);
            Assert.AreEqual(8, data.CellsPerChunk);
            Assert.AreEqual(new Vector3Int(-3, -3, -3), data.ChunkKeyMin);
            Assert.AreEqual(new Vector3Int(2, 2, 2), data.ChunkKeyMax);
            Assert.IsTrue(data.IsChunkKeyInRange(Vector3Int.zero));
            Assert.IsFalse(data.IsChunkKeyInRange(new Vector3Int(3, 0, 0)));

            Assert.AreEqual(ChunkFill.Solid, data.ChunkFillOf(Vector3Int.zero));
            Assert.AreEqual(ChunkFill.Air, data.ChunkFillOf(new Vector3Int(2, 2, 2)));
            Assert.AreEqual(ChunkFill.Mixed, data.ChunkFillOf(new Vector3Int(2, 0, 0)));
            Assert.AreEqual(ChunkFill.Air, data.ChunkFillOf(new Vector3Int(9, 0, 0)), "Outside the key range");
            Assert.AreEqual(512, data.KnownSolidCells(Vector3Int.zero));
            Assert.AreEqual(0, data.KnownSolidCells(new Vector3Int(2, 2, 2)));
            Assert.AreEqual(VoxelData.UnknownSolidCells, data.KnownSolidCells(new Vector3Int(2, 0, 0)));
            Assert.IsFalse(data.IsChunkSampled(Vector3Int.zero), "The test sphere has no samples");

            // Every chunk classification agrees with the cells.
            for (int x = -3; x <= 2; x++)
            for (int y = -3; y <= 2; y++)
            for (int z = -3; z <= 2; z++)
            {
                var key = new Vector3Int(x, y, z);
                int solid = 0;
                for (int i = 0; i < 512; i++)
                    if (data.IsSolid(key * 8 + new Vector3Int(i >> 6, (i >> 3) & 7, i & 7))) solid++;
                var fill = data.ChunkFillOf(key);
                if (fill == ChunkFill.Solid) Assert.AreEqual(512, solid, $"{key}");
                if (fill == ChunkFill.Air) Assert.AreEqual(0, solid, $"{key}");
            }

            var cell = new Vector3Int(3, 4, 5);
            var key0 = data.ChunkKey(cell);
            Assert.AreEqual(Vector3Int.zero, key0);
            Assert.AreEqual(new Vector3Int(-1, 0, -2), data.ChunkKey(new Vector3Int(-1, 7, -9)));
            Assert.IsFalse(data.ChunkHasMined(key0));
            // A session's mining buffer holds one cell: a fresh session per cell.
            Assert.IsTrue(Session().TryMine(data, cell));
            Assert.IsTrue(Session().TryMine(data, cell + Vector3Int.one));
            Assert.IsTrue(data.ChunkHasMined(key0));
            Assert.AreEqual(2, data.ChunkMinedCells(key0));
            Assert.AreEqual(510, data.KnownSolidCells(key0));
            Assert.AreEqual(ChunkFill.Solid, data.ChunkFillOf(key0), "Classification describes the untouched chunk");
            Assert.AreEqual(0, data.ChunkMinedCells(new Vector3Int(-1, 0, 0)));
        }

        [Test]
        public void EarthChunkCountsAddUpToThePlanetAndFollowMining()
        {
            // Small procedural world: not baked, so every mixed chunk is sampled at start and every count is known.
            var data = new VoxelData(new EarthPlanetField(7219, 48, 10), 16);
            Assert.AreEqual(16, data.CellsPerChunk);
            Vector3Int low = data.ChunkKeyMin, high = data.ChunkKeyMax;
            Assert.LessOrEqual(low.x * 16, -data.Radius);
            Assert.GreaterOrEqual((high.x + 1) * 16, data.Radius);

            long Sum()
            {
                long total = 0;
                for (int x = low.x; x <= high.x; x++)
                for (int y = low.y; y <= high.y; y++)
                for (int z = low.z; z <= high.z; z++)
                {
                    int known = data.KnownSolidCells(new Vector3Int(x, y, z));
                    Assert.AreNotEqual(VoxelData.UnknownSolidCells, known, "Everything is sampled on this world");
                    total += known;
                }
                return total;
            }

            Assert.AreEqual(data.SolidCount, Sum());
            Assert.AreEqual(ChunkFill.Mixed, data.ChunkFillOf(Vector3Int.zero), "Chunks reaching the heart are mixed");
            Assert.AreEqual(ChunkFill.Air, data.ChunkFillOf(high + Vector3Int.one));
            Assert.AreEqual(0, data.KnownSolidCells(high + Vector3Int.one));

            Assert.IsTrue(data.TryNearestSolidByChunks(new Vector3Int(0, data.Radius, 0), data.Radius, out var surface));
            Vector3Int mined = surface;
            bool done = false;
            // The nearest solid cell may be a material the inventory refuses; walk down until one is mined.
            for (int i = 0; i < 12 && !done; i++, mined += Vector3Int.down) done = Session().TryMine(data, mined);
            Assert.IsTrue(done, "A surface cell could be mined");
            mined -= Vector3Int.down;
            var key = data.ChunkKey(mined);
            Assert.AreEqual(1, data.ChunkMinedCells(key));
            Assert.IsTrue(data.ChunkHasMined(key));
            Assert.IsTrue(data.IsChunkSampled(key));
            Assert.AreEqual(data.SolidCount, Sum());
        }
    }
}
