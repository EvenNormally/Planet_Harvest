using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    public class DecorationPlayTests
    {
        [UnityTest]
        public IEnumerator DecorationCoversThePlanetAndDisappearsWithItsGround()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var decoration = Object.FindFirstObjectByType<PlanetDecoration>();
            Assert.NotNull(decoration);
            Assert.Greater(decoration.Count, 150, "Blender props are scattered over the surface");
            var planet = Object.FindFirstObjectByType<VoxelPlanet>();
            foreach (var renderer in decoration.GetComponentsInChildren<MeshRenderer>())
                Assert.IsNull(renderer.GetComponent<Collider>(), "Decoration must not block mining or movement");

            var cell = decoration.Cells.First(c => planet.Data.IsSolid(c));
            int standing = decoration.VisibleOn(cell);
            Assert.Greater(standing, 0);
            var pack = new HarvestInventory(10 * HarvestInventory.CubicMetre);
            Assert.IsTrue(planet.TryMine(pack, cell, out _));
            Assert.AreEqual(0, decoration.VisibleOn(cell), "Props vanish with the cell they stand on");
        }
    }
}
