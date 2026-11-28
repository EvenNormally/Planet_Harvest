using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Fast solidity path and smooth surface normals used by the chunk mesher.</summary>
    public class TerrainMeshingTests
    {
        private static readonly MethodInfo Remove = typeof(VoxelData).GetMethod("TryRemove", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo Restore = typeof(VoxelData).GetMethod("RestoreCell", BindingFlags.NonPublic | BindingFlags.Instance);

        [Test]
        public void FastSolidityMatchesFieldAndFollowsRemoveAndRestore()
        {
            var field = new EarthPlanetField(7219);
            var data = new VoxelData(field, 16);
            for (int x = -field.Extent; x < field.Extent; x += 3)
            for (int y = -field.Extent; y < field.Extent; y += 3)
            for (int z = -field.Extent; z < field.Extent; z += 3)
            {
                var cell = new Vector3Int(x, y, z);
                var expected = field.MaterialAt((Vector3)cell + Vector3.one * .5f);
                Assert.AreEqual(expected, data.MaterialAt(cell), cell.ToString());
                Assert.AreEqual(expected != MaterialId.None, data.IsSolid(cell), cell.ToString());
            }

            Vector3Int probe = SolidCellBelowSpawn(field, data);
            var original = data.MaterialAt(probe);
            object[] args = { probe, MaterialId.None };
            Assert.IsTrue((bool)Remove.Invoke(data, args));
            Assert.AreEqual(original, (MaterialId)args[1]);
            Assert.IsFalse(data.IsSolid(probe));
            Assert.AreEqual(MaterialId.None, data.MaterialAt(probe));
            Assert.IsFalse((bool)Remove.Invoke(data, new object[] { probe, MaterialId.None }), "Removed twice");

            Restore.Invoke(data, new object[] { probe });
            Assert.IsTrue(data.IsSolid(probe));
            Assert.AreEqual(original, data.MaterialAt(probe));
            Assert.AreEqual(data.InitialCount, data.SolidCount);
        }

        [Test]
        public void SurfaceNormalsPointOutwardOnUntouchedGroundAndIntoAFreshHole()
        {
            var field = new EarthPlanetField(7219);
            var data = new VoxelData(field, 16);
            Vector3 down = -field.SpawnDirection;
            Vector3Int cell = SolidCellBelowSpawn(field, data);
            Vector3Int corner = cell + Vector3Int.one;
            // Walk up to the first corner that touches air: that is the visible surface.
            for (int i = 0; i < 6 && data.IsSolid(corner); i++) corner += Vector3Int.RoundToInt(-down);
            Vector3 normal = data.SurfaceNormal(corner);
            Assert.AreEqual(1f, normal.magnitude, 1e-3f);
            Assert.Greater(Vector3.Dot(normal, ((Vector3)corner).normalized), .5f, "Ground normal faces the sky");

            // Removing the cell under a corner tilts that corner's normal towards the hole.
            Vector3 before = data.SurfaceNormal(cell + Vector3Int.one);
            Remove.Invoke(data, new object[] { cell, MaterialId.None });
            Vector3 after = data.SurfaceNormal(cell + Vector3Int.one);
            Vector3 towardsHole = ((Vector3)cell + Vector3.one * .5f - (cell + Vector3Int.one)).normalized;
            Assert.Greater(Vector3.Dot(after, towardsHole), Vector3.Dot(before, towardsHole));
        }

        private static Vector3Int SolidCellBelowSpawn(EarthPlanetField field, VoxelData data)
        {
            Vector3 up = field.SpawnDirection;
            for (float r = field.Extent; r > 0; r -= .5f)
            {
                var cell = Vector3Int.FloorToInt(up * r);
                if (data.IsSolid(cell)) return cell;
            }
            Assert.Fail("No ground below the spawn");
            return default;
        }
    }
}
