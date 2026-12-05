using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>B-13: the residue scanner never points at cells that cannot be mined (heart, keep-out, pad foundation).</summary>
    public class ResidueScannerProtectionTests
    {
        [Test]
        public void TheShellSearchSkipsProtectedCellsAndFindsTheNextMinableOne()
        {
            var terrain = new VoxelData(6);
            var origin = new Vector3Int(0, 9, 0);
            Assert.IsTrue(ResidueScanner.TryFindNearest(terrain, origin, 10, out var open, out _));
            // Protect a column around the nearest find, like the elevator keep-out over the base.
            System.Predicate<Vector3Int> keepout = c => Mathf.Abs(c.x - open.x) <= 1 && Mathf.Abs(c.z - open.z) <= 1;
            Assert.IsTrue(ResidueScanner.TryFindNearest(terrain, origin, 10, out var cell, out var material, keepout));
            Assert.IsFalse(keepout(cell), $"Points at protected cell {cell}");
            Assert.AreNotEqual(MaterialId.None, material);
            Assert.Greater((cell - origin).sqrMagnitude, (open - origin).sqrMagnitude, "The next cell outside the protection");
        }

        [Test]
        public void TheChunkSearchOfTheLargePlanetSkipsProtectedCellsToo()
        {
            var data = new VoxelData(new EarthPlanetField(7219, 48, 10), 16);
            var origin = new Vector3Int(0, data.Radius + 4, 0);
            Assert.IsTrue(ResidueScanner.TryFindNearest(data, origin, data.Radius, out var open, out _));
            System.Predicate<Vector3Int> pad = c => Mathf.Abs(c.x - open.x) <= 2 && Mathf.Abs(c.z - open.z) <= 2 && c.y > open.y - 6;
            Assert.IsTrue(ResidueScanner.TryFindNearest(data, origin, data.Radius, out var cell, out var material, pad));
            Assert.IsFalse(pad(cell), $"Points at protected cell {cell}");
            Assert.AreNotEqual(MaterialId.PlanetHeart, material);
        }

        [Test]
        public void TheFilteredSearchReadsProtectedCellsAsAir()
        {
            var terrain = new VoxelData(6);
            var origin = new Vector3Int(0, 9, 0);
            Assert.IsTrue(ResidueScanner.TryFindNearest(terrain, origin, 10, out var open, out var material));
            var plain = new VoxelOreSource(terrain);
            var gated = new VoxelOreSource(terrain, c => c == open);
            Assert.AreEqual(material, plain.MaterialAt(open));
            Assert.AreEqual(MaterialId.None, gated.MaterialAt(open));
            var search = new ResidueSearch();
            search.Begin(origin, 10, MaterialId.None, 1, false);
            while (search.Step(gated, 4096)) { }
            Assert.Greater(search.Count, 0);
            Assert.AreNotEqual(open, search.Cell(0), "The stage 1 search never marks a protected cell");
        }
    }
}
