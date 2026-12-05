using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Test world for islands: the analytic test sphere (radius 20, 8³ chunks, no heart) with the eight centre cells as
    /// anchor. Islands are cut free by mining their face shell: every cell that shares a face with the block, while the
    /// edge and corner cells around it stay (they only touch the block along edges and corners).
    /// </summary>
    internal static class IslandWorld
    {
        public const long Unit = HarvestInventory.CubicMetre;
        public const int Radius = 20;
        public static readonly Vector3Int AnchorMin = new Vector3Int(-1, -1, -1);
        public static readonly Vector3Int AnchorMax = Vector3Int.zero;

        public static VoxelData Sphere() => new VoxelData(Radius);

        public static IslandIndex Index(VoxelData data, long maxBytes = IslandIndex.DefaultMaxBytes) =>
            new IslandIndex(new VoxelIslandGrid(data), new BoxAnchors(AnchorMin, AnchorMax), maxBytes);

        /// <summary>Mines one cell like a player (booked into a throw-away session) and reports it to the index.</summary>
        public static bool Mine(VoxelData data, IslandIndex index, Vector3Int cell, float time)
        {
            bool mined = new HarvestSession(100, Unit, 100000).TryMine(data, cell);
            if (mined) index?.NoteMined(cell, time);
            return mined;
        }

        /// <summary>Mines every cell sharing a face with the block min..max (except <paramref name="keep"/>); returns the count.</summary>
        public static int CarveShell(VoxelData data, IslandIndex index, Vector3Int min, Vector3Int max, float time,
            Vector3Int? keep = null)
        {
            int count = 0;
            for (int x = min.x - 1; x <= max.x + 1; x++)
            for (int y = min.y - 1; y <= max.y + 1; y++)
            for (int z = min.z - 1; z <= max.z + 1; z++)
            {
                int outside = (x < min.x || x > max.x ? 1 : 0) + (y < min.y || y > max.y ? 1 : 0) + (z < min.z || z > max.z ? 1 : 0);
                if (outside != 1) continue;
                var cell = new Vector3Int(x, y, z);
                if (keep.HasValue && keep.Value == cell) continue;
                Assert.IsTrue(Mine(data, index, cell, time), $"shell cell {cell} must be solid");
                count++;
            }
            return count;
        }

        /// <summary>Steps until no pass is due.</summary>
        public static void Settle(IslandIndex index, float now, int budget = 1000000)
        {
            int guard = 0;
            do index.Step(budget, now);
            while (index.Busy && ++guard < 10000000);
            Assert.IsFalse(index.Busy, "the index must settle");
        }

        /// <summary>Steps in small slices until exactly one more pass completed.</summary>
        public static void Pass(IslandIndex index, float now)
        {
            int generation = index.Generation, guard = 0;
            while (index.Generation == generation && ++guard < 1000000) index.Step(64, now);
            Assert.AreEqual(generation + 1, index.Generation, "one pass per call");
        }

        public static int SolidIn(VoxelData data, Vector3Int min, Vector3Int max)
        {
            int count = 0;
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
                if (data.IsSolid(new Vector3Int(x, y, z))) count++;
            return count;
        }

        public static IslandInfo Only(IslandIndex index)
        {
            Assert.AreEqual(1, index.Islands.Count, "exactly one island");
            return index.Islands[0];
        }
    }

    public class IslandIndexTests
    {
        [Test]
        public void UntouchedPlanetHasNoIslands()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            IslandWorld.Settle(index, 10);
            Assert.AreEqual(0, index.Islands.Count);
            Assert.AreEqual(0, index.SplitChunks, "untouched chunks stay single nodes");
            Assert.GreaterOrEqual(index.Generation, 1);
            Assert.IsFalse(index.Incomplete);
        }

        [Test]
        public void BridgeOverOneFaceIsNoIslandUntilItIsMined()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            var min = new Vector3Int(10, 2, 2);
            var max = new Vector3Int(11, 3, 3);
            var bridge = new Vector3Int(12, 2, 2);
            IslandWorld.CarveShell(data, index, min, max, 0, bridge);
            IslandWorld.Settle(index, 10);
            Assert.AreEqual(0, index.Islands.Count, "one shared face keeps the block connected");

            Assert.IsTrue(IslandWorld.Mine(data, index, bridge, 20));
            IslandWorld.Settle(index, 30);
            var island = IslandWorld.Only(index);
            Assert.AreEqual(8, island.Cells);
            Assert.AreEqual(min, island.Min);
            Assert.AreEqual(max, island.Max);
            Assert.IsTrue(index.IsReleased(island.Id));
            Assert.IsTrue(index.IslandAt(new Vector3Int(11, 3, 3), out int id));
            Assert.AreEqual(island.Id, id);
            Assert.IsFalse(index.IslandAt(new Vector3Int(13, 2, 2), out _), "the terrain around is no island");
        }

        [Test]
        public void EdgeAndCornerContactDoNotConnect()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            var cell = new Vector3Int(10, 10, 2);
            Assert.AreEqual(6, IslandWorld.CarveShell(data, index, cell, cell, 0));
            Assert.IsTrue(data.IsSolid(cell + new Vector3Int(1, 1, 0)), "edge neighbour stays");
            Assert.IsTrue(data.IsSolid(cell + new Vector3Int(1, 1, 1)), "corner neighbour stays");
            IslandWorld.Settle(index, 10);
            var island = IslandWorld.Only(index);
            Assert.AreEqual(1, island.Cells);
            Assert.AreEqual(cell, island.Start);
        }

        [Test]
        public void CaveCeilingStaysConnected()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            for (int x = 2; x <= 12; x++)
            for (int y = 2; y <= 4; y++)
            for (int z = 2; z <= 12; z++)
                Assert.IsTrue(IslandWorld.Mine(data, index, new Vector3Int(x, y, z), 0));
            IslandWorld.Settle(index, 10);
            Assert.AreEqual(0, index.Islands.Count, "the ceiling hangs on the cave walls");
            Assert.IsFalse(index.IslandAt(new Vector3Int(7, 5, 7), out _));
            Assert.Greater(index.SplitChunks, 0);
        }

        [Test]
        public void IslandAcrossChunkBordersIsOneIsland()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            var min = new Vector3Int(6, 6, 6);
            var max = new Vector3Int(9, 9, 9);
            IslandWorld.CarveShell(data, index, min, max, 0);
            IslandWorld.Settle(index, 10);
            var island = IslandWorld.Only(index);
            Assert.AreEqual(64, island.Cells, "eight chunk parts of 8 cells");
            Assert.AreEqual(min, island.Min);
            Assert.AreEqual(max, island.Max);
            Assert.IsFalse(island.Approximate);
            Assert.IsTrue(island.HullContains(island.Start));
            Assert.AreEqual(MaterialId.Stone, island.Material);
            Assert.AreEqual(8f, island.Centroid.x, 1e-3f);
            Assert.IsTrue(index.IslandAt(min, out int a));
            Assert.IsTrue(index.IslandAt(max, out int b));
            Assert.AreEqual(island.Id, a);
            Assert.AreEqual(island.Id, b);
        }

        [Test]
        public void UntouchedChunkIsOneNodeAndCanBecomeAnIsland()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            // Chunk (-2, 0, 0) holds cells x −16..−9, y 0..7, z 0..7 and is solid rock; its face layers lie in the neighbours.
            var min = new Vector3Int(-16, 0, 0);
            var max = new Vector3Int(-9, 7, 7);
            Assert.AreEqual(384, IslandWorld.CarveShell(data, index, min, max, 0));
            Assert.IsFalse(data.ChunkHasMined(new Vector3Int(-2, 0, 0)), "the chunk itself stays untouched");
            IslandWorld.Settle(index, 10);
            var island = IslandWorld.Only(index);
            Assert.AreEqual(512, island.Cells);
            Assert.AreEqual(min, island.Min);
            Assert.AreEqual(max, island.Max);
            Assert.IsFalse(island.Approximate);
            Assert.IsTrue(index.IsReleased(island.Id));
            Assert.IsTrue(index.IslandAt(new Vector3Int(-12, 3, 3), out int id));
            Assert.AreEqual(island.Id, id);
        }

        [Test]
        public void HalvedIslandKeepsItsIdOnTheLargerPart()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            var min = new Vector3Int(2, 4, 4);
            var max = new Vector3Int(12, 5, 5);
            IslandWorld.CarveShell(data, index, min, max, 0);
            IslandWorld.Settle(index, 10);
            var whole = IslandWorld.Only(index);
            Assert.AreEqual(44, whole.Cells);
            Assert.IsTrue(index.IsReleased(whole.Id));

            for (int y = 4; y <= 5; y++)
            for (int z = 4; z <= 5; z++)
                Assert.IsTrue(IslandWorld.Mine(data, index, new Vector3Int(5, y, z), 20));
            IslandWorld.Settle(index, 30);
            Assert.AreEqual(2, index.Islands.Count);
            Assert.IsTrue(index.TryGet(whole.Id, out var large), "the old id lives on");
            Assert.AreEqual(28, large.Cells, "x 6..12 is the larger part");
            Assert.AreEqual(new Vector3Int(6, 4, 4), large.Min);
            Assert.IsTrue(index.IsReleased(whole.Id), "a released island stays released");
            Assert.IsTrue(index.IslandAt(new Vector3Int(3, 4, 4), out int small));
            Assert.AreNotEqual(whole.Id, small);
            Assert.IsTrue(index.TryGet(small, out var part));
            Assert.AreEqual(12, part.Cells);
        }

        [Test]
        public void ReleaseNeedsTwoPassesAndThreeQuietSeconds()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            IslandWorld.CarveShell(data, index, new Vector3Int(10, 2, 2), new Vector3Int(11, 3, 3), 0);

            IslandWorld.Pass(index, .5f);
            var island = IslandWorld.Only(index);
            Assert.AreEqual(1, index.Confirmations(island.Id));
            Assert.AreEqual(0, index.Released.Count, "one pass is not enough");

            IslandWorld.Pass(index, 1f);
            Assert.AreEqual(2, index.Confirmations(island.Id));
            Assert.AreEqual(0, index.Released.Count, "two passes, but mined one second ago");
            Assert.IsFalse(index.Busy);

            index.Step(64, 2.9f);
            Assert.AreEqual(0, index.Released.Count);
            index.Step(64, 3.1f);
            Assert.AreEqual(1, index.Released.Count);
            Assert.AreEqual(island.Id, index.Released[0].Id);
        }

        [Test]
        public void MiningNearAnIslandDelaysItsRelease()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            IslandWorld.CarveShell(data, index, new Vector3Int(10, 2, 2), new Vector3Int(11, 3, 3), 0);
            IslandWorld.Settle(index, 1);
            Assert.AreEqual(0, index.Released.Count);
            // A cell of the same chunk is mined again: the quiet time starts over.
            Assert.IsTrue(IslandWorld.Mine(data, index, new Vector3Int(14, 6, 6), 2.5f));
            IslandWorld.Settle(index, 4);
            Assert.AreEqual(0, index.Released.Count);
            IslandWorld.Settle(index, 5.6f);
            Assert.AreEqual(1, index.Released.Count);
        }

        [Test]
        public void TinyBudgetGivesTheSameResultAsOneRun()
        {
            var data = IslandWorld.Sphere();
            IslandWorld.CarveShell(data, null, new Vector3Int(6, 6, 6), new Vector3Int(9, 9, 9), 0);
            IslandWorld.CarveShell(data, null, new Vector3Int(2, -6, 2), new Vector3Int(12, -5, 3), 0);
            IslandWorld.CarveShell(data, null, new Vector3Int(-16, 0, 0), new Vector3Int(-9, 7, 7), 0);
            var whole = IslandWorld.Index(data);
            var sliced = IslandWorld.Index(data);
            IslandWorld.Settle(whole, 10);
            IslandWorld.Settle(sliced, 10, 1);
            Assert.AreEqual(3, whole.Islands.Count);
            Assert.AreEqual(whole.Generation, sliced.Generation);
            Assert.AreEqual(whole.Islands.Count, sliced.Islands.Count);
            Assert.AreEqual(whole.Released.Count, sliced.Released.Count);
            for (int i = 0; i < whole.Islands.Count; i++)
            {
                var expected = whole.Islands[i];
                Assert.IsTrue(sliced.IslandAt(expected.Start, out int id), $"island at {expected.Start}");
                Assert.IsTrue(sliced.TryGet(id, out var actual));
                Assert.AreEqual(expected.Cells, actual.Cells);
                Assert.AreEqual(expected.Min, actual.Min);
                Assert.AreEqual(expected.Max, actual.Max);
                Assert.AreEqual(expected.Start, actual.Start);
            }
        }

        [Test]
        public void MemoryCeilingReportsIncompleteAndReleasesNothing()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data, 1);
            IslandWorld.CarveShell(data, index, new Vector3Int(6, 6, 6), new Vector3Int(9, 9, 9), 0);
            IslandWorld.Settle(index, 10);
            Assert.IsTrue(index.Incomplete);
            Assert.AreEqual(0, index.Released.Count);
            Assert.AreEqual(0, index.Components);
            Assert.AreEqual(0, index.Islands.Count, "chunks that did not fit count as connected");
        }

        [Test]
        public void RebuildFindsTheSameIslandsAgain()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            IslandWorld.CarveShell(data, index, new Vector3Int(6, 6, 6), new Vector3Int(9, 9, 9), 0);
            IslandWorld.Settle(index, 10);
            int generation = index.Generation;
            index.RebuildAll();
            Assert.AreEqual(0, index.Islands.Count, "published islands are dropped at once");
            IslandWorld.Settle(index, 20);
            Assert.Greater(index.Generation, generation);
            Assert.AreEqual(64, IslandWorld.Only(index).Cells);
            Assert.AreEqual(1, index.Released.Count);
        }

        [Test]
        public void CellWalkerHandsOutEveryIslandCellOnce()
        {
            var data = IslandWorld.Sphere();
            var index = IslandWorld.Index(data);
            IslandWorld.CarveShell(data, index, new Vector3Int(6, 6, 6), new Vector3Int(9, 9, 9), 0);
            IslandWorld.Settle(index, 10);
            var island = IslandWorld.Only(index);
            var walker = new IslandCellWalker();
            walker.Begin(new VoxelIslandGrid(data), index, island);
            var cells = new List<Vector3Int>();
            while (walker.Next(cells, 5) > 0) { }
            Assert.IsTrue(walker.Done);
            Assert.IsFalse(walker.Overrun);
            Assert.AreEqual(64, cells.Count);
            Assert.AreEqual(64, new HashSet<Vector3Int>(cells).Count, "no cell twice");
            foreach (var cell in cells) Assert.IsTrue(island.HullContains(cell));
        }

        [Test]
        public void SolidBitsMatchCellQueries()
        {
            var data = IslandWorld.Sphere();
            IslandWorld.CarveShell(data, null, new Vector3Int(6, 6, 6), new Vector3Int(9, 9, 9), 0);
            var bits = new ulong[data.SolidWordsPerChunk];
            var face = new ulong[data.FaceWordsPerChunk];
            int size = data.CellsPerChunk;
            foreach (var key in new[] { new Vector3Int(0, 0, 0), new Vector3Int(1, 1, 1), new Vector3Int(2, 0, 0), new Vector3Int(-3, -3, -3) })
            {
                Assert.IsTrue(data.TryCopySolidBits(key, bits));
                for (int i = 0; i < size * size * size; i++)
                {
                    var cell = key * size + new Vector3Int(i / (size * size), i / size % size, i % size);
                    Assert.AreEqual(data.IsSolid(cell), (bits[i >> 6] & (1UL << (i & 63))) != 0, $"{key} cell {cell}");
                }
                for (int f = 0; f < 6; f++)
                {
                    Assert.IsTrue(data.TryCopySolidFace(key, f, face));
                    for (int u = 0; u < size; u++)
                    for (int v = 0; v < size; v++)
                    {
                        int local = VoxelData.FaceCell(f, u, v, size);
                        int bit = u * size + v;
                        Assert.AreEqual((bits[local >> 6] & (1UL << (local & 63))) != 0, (face[bit >> 6] & (1UL << (bit & 63))) != 0);
                    }
                }
            }
        }
    }
}
