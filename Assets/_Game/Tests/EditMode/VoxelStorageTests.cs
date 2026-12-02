using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Chunked storage of mined cells and its compact delta (save v9, join snapshot).</summary>
    public class VoxelStorageTests
    {
        private static EarthPlanetField Field(int radius = 48, float amplitude = 10) => new EarthPlanetField(7219, radius, amplitude);
        private static readonly System.Reflection.MethodInfo RemoveMethod = typeof(VoxelData).GetMethod("TryRemove",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        private static readonly System.Reflection.MethodInfo RestoreMethod = typeof(VoxelData).GetMethod("RestoreCell",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        private static bool Mine(VoxelData data, Vector3Int cell, long[] booked, out MaterialId material)
        {
            var args = new object[] { cell, MaterialId.None };
            bool removed = (bool)RemoveMethod.Invoke(data, args);
            material = (MaterialId)args[1];
            if (removed && booked != null) booked[(int)material]++;
            return removed;
        }

        private static void Restore(VoxelData data, Vector3Int cell) => RestoreMethod.Invoke(data, new object[] { cell });

        [Test]
        public void ChunkClassificationCountsExactlyTheSolidCellsOfTheField()
        {
            var field = Field();
            var data = new VoxelData(field, 16);
            long count = 0;
            int extent = field.Extent;
            for (int x = -extent; x < extent; x++)
            for (int y = -extent; y < extent; y++)
            for (int z = -extent; z < extent; z++)
            {
                var p = new Vector3(x + .5f, y + .5f, z + .5f);
                // The indestructible planet heart is solid but not part of the minable volume (generator 7).
                if (field.Density(p) > 0 && !field.IsHeart(p)) count++;
            }
            Assert.AreEqual(count, data.InitialCount);
            Assert.Less(data.SampledChunks, Mathf.Pow(Mathf.Ceil(2f * extent / 16), 3), "Air and deep rock stay unsampled.");
        }

        [Test]
        public void MiningSamplesOnlyTheTouchedChunkAndKeepsMaterials()
        {
            var field = Field(80, 4);
            var data = new VoxelData(field, 16);
            int sampled = data.SampledChunks;
            // The centre is the indestructible heart (generator 7): solid, but never mined.
            var centre = new Vector3Int(1, 2, 3);
            Assert.AreEqual(MaterialId.PlanetHeart, data.MaterialAt(centre));
            Assert.IsFalse(Mine(data, centre, null, out _), "The planet heart cannot be mined.");
            // A cell in a chunk classified as untouched solid rock: never sampled at start.
            var deep = Vector3Int.zero;
            bool found = false;
            for (int i = 0; i < 512 && !found; i++)
            {
                var origin = new Vector3Int(i % 8 - 4, i / 8 % 8 - 4, i / 64 - 4) * 16;
                if (field.Classify(origin, origin + Vector3Int.one * 16) != ChunkFill.Solid) continue;
                deep = origin + Vector3Int.one * 8;
                found = true;
            }
            Assert.IsTrue(found, "deep solid rock exists");
            var original = data.MaterialAt(deep);
            Assert.AreNotEqual(MaterialId.None, original);
            Assert.AreEqual(sampled, data.SampledChunks, "Reading deep rock does not sample it.");
            Assert.IsTrue(Mine(data, deep, null, out var mined));
            Assert.AreEqual(original, mined);
            Assert.AreEqual(sampled + 1, data.SampledChunks);
            Assert.IsFalse(data.IsSolid(deep));
            Assert.AreEqual(data.InitialCount - 1, data.SolidCount);
            Assert.IsFalse(Mine(data, deep, null, out _), "Mining air yields nothing.");
            Restore(data, deep);
            Assert.IsTrue(data.IsSolid(deep));
            Assert.AreEqual(data.InitialCount, data.SolidCount);
        }

        [Test]
        public void DeltaRoundTripsAcrossChunkBordersAndKeepsTheMaterialBalance()
        {
            var field = Field();
            var source = new VoxelData(field, 16);
            var pack = new long[HarvestInventory.MaterialSlots];
            var wanted = new List<Vector3Int>();
            // A tunnel through several chunk borders (negative and positive coordinates) plus scattered cells.
            for (int x = -20; x <= 20; x++)
            for (int y = 30; y <= 33; y++)
            for (int z = -1; z <= 1; z++) wanted.Add(new Vector3Int(x, y, z));
            var random = new System.Random(5);
            for (int i = 0; i < 400; i++) wanted.Add(new Vector3Int(random.Next(-40, 40), random.Next(-40, 40), random.Next(-40, 40)));
            foreach (var cell in wanted) Mine(source, cell, pack, out _);
            Assert.Greater(source.RemovedCount, 400);

            byte[] delta = source.EncodeRemoved();
            var copy = new VoxelData(field, 16);
            var cells = copy.DecodeRemoved(delta);
            var restored = new long[HarvestInventory.MaterialSlots];
            foreach (var cell in cells) Assert.IsTrue(Mine(copy, cell, restored, out _));
            Assert.AreEqual(source.RemovedCount, copy.RemovedCount);
            CollectionAssert.AreEquivalent(new List<Vector3Int>(source.Removed), new List<Vector3Int>(copy.Removed));
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                Assert.AreEqual(pack[m], restored[m], ((MaterialId)m).ToString());
            CollectionAssert.AreEqual(delta, copy.EncodeRemoved(), "Encoding is deterministic.");
        }

        [Test]
        public void SurfaceVerticesDoNotDependOnWhichChunksAreSampled()
        {
            var field = Field(80, 4);
            var lazy = new VoxelData(field, 16);
            var eager = new VoxelData(field, 16);
            // Sample every chunk of the eager copy by mining and restoring one cell in each.
            int extent = field.Extent;
            for (int x = -extent; x < extent; x += 16)
            for (int y = -extent; y < extent; y += 16)
            for (int z = -extent; z < extent; z += 16)
            {
                var cell = new Vector3Int(x, y, z);
                if (!eager.IsSolid(cell)) continue;
                Mine(eager, cell, null, out _);
                Restore(eager, cell);
            }
            Assert.Greater(eager.SampledChunks, lazy.SampledChunks);
            for (int i = -60; i <= 60; i += 3)
            {
                var corner = new Vector3Int(i, 79 + (i & 3) - 2, 16 * (i / 16));
                Assert.AreEqual(lazy.RoundSurfaceVertex(corner), eager.RoundSurfaceVertex(corner));
                Assert.AreEqual(lazy.SurfaceNormal(corner), eager.SurfaceNormal(corner));
            }
        }

        [Test]
        public void CorruptOrForeignDeltasAreRejected()
        {
            var data = new VoxelData(Field(80, 4), 16);
            Assert.Throws<InvalidDataException>(() => data.DecodeRemoved(new byte[] { 1, 2, 3, 4 }));
            var other = ChunkDeltaCodec.Encode(8, new[] { new Vector3Int(1, 1, 1) });
            Assert.Throws<InvalidDataException>(() => data.DecodeRemoved(other), "Chunk size must match.");
            var far = ChunkDeltaCodec.Encode(16, new[] { new Vector3Int(5000, 0, 0) });
            Assert.Throws<InvalidDataException>(() => data.DecodeRemoved(far), "Cells outside the planet.");
            Assert.AreEqual(0, data.DecodeRemoved(null).Length);
        }

        /// <summary>Two hours of digging: about 400 000 m³ in craters, tunnels and scattered strokes.</summary>
        [Test]
        public void TwoHourSaveDeltaStaysSmall()
        {
            var cells = new HashSet<Vector3Int>();
            var random = new System.Random(11);
            // 60 craters of radius 8, 40 tunnels 3x3x60, 20 000 single strokes of 19 cells.
            for (int c = 0; c < 60; c++)
            {
                var centre = new Vector3Int(random.Next(-110, 110), random.Next(-110, 110), random.Next(-110, 110));
                for (int x = -8; x <= 8; x++) for (int y = -8; y <= 8; y++) for (int z = -8; z <= 8; z++)
                    if (x * x + y * y + z * z <= 64) cells.Add(centre + new Vector3Int(x, y, z));
            }
            for (int t = 0; t < 40; t++)
            {
                var start = new Vector3Int(random.Next(-110, 50), random.Next(-110, 110), random.Next(-110, 110));
                for (int x = 0; x < 60; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                    cells.Add(start + new Vector3Int(x, y, z));
            }
            for (int s = 0; s < 20000; s++)
            {
                var centre = new Vector3Int(random.Next(-115, 115), random.Next(-115, 115), random.Next(-115, 115));
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                    if (x * x + y * y + z * z <= 2) cells.Add(centre + new Vector3Int(x, y, z));
            }
            byte[] delta = ChunkDeltaCodec.Encode(16, cells);
            TestContext.WriteLine($"{cells.Count} cells -> {delta.Length / 1024f:0.0} KB (cell list would be {cells.Count * 12 / 1024f / 1024f:0.0} MB)");
            Assert.Greater(cells.Count, 350000);
            Assert.Less(delta.Length, 2 * 1024 * 1024, "A two-hour world delta stays below 2 MB.");
            Assert.AreEqual(cells.Count, ChunkDeltaCodec.Decode(delta, 16, 140).Length);
        }
    }
}
