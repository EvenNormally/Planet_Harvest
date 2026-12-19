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

        /// <summary>
        /// Trees and rocks scattered before a building do not grow through its floor or stand in its gate, and come
        /// back when it is dismantled.
        /// </summary>
        [UnityTest]
        public IEnumerator BuildingsHideTheDecorationTheyStandOnAndReturnItWhenRemoved()
        {
            var game = new GameDriver();
            try
            {
                yield return game.Load();
                var miner = game.Miner;
                var developer = miner.GetComponent<Core.DeveloperMode>();
                Assert.IsTrue(developer.ApplyPreset("mid"));
                Assert.IsTrue(developer.SetCredits(1000000));
                yield return null;
                var decoration = Object.FindFirstObjectByType<PlanetDecoration>();
                var planet = miner.Planet.transform;
                // Aim the hall at props near the base until one site takes it.
                Vector3 baseAt = miner.Elevator.transform.position;
                var candidates = decoration.GetComponentsInChildren<MeshRenderer>(false)
                    .Select(r => r.gameObject)
                    .Where(p => (p.transform.position - baseAt).sqrMagnitude < 90 * 90)
                    .OrderBy(p => (p.transform.position - baseAt).sqrMagnitude).ToList();
                Assert.Greater(candidates.Count, 0, "decoration stands near the base");
                string last = "";
                foreach (var target in candidates.Take(40))
                {
                    if (!target.activeSelf) continue;
                    Vector3 n = planet.InverseTransformPoint(target.transform.position).normalized;
                    if (!miner.Placement.Surface(n, out Vector3 ground, out _)) continue;
                    Vector3 up = planet.TransformDirection(n);
                    Vector3 view = Vector3.ProjectOnPlane(planet.forward, up).normalized;
                    miner.Place(Station.CrewLocation.Planet, ground + up * 1.2f - view * 6, Quaternion.LookRotation(view, up));
                    yield return null;
                    var standing = decoration.GetComponentsInChildren<MeshRenderer>(false)
                        .Where(r => (r.transform.position - ground).sqrMagnitude < 20 * 20).Select(r => r.gameObject).ToList();
                    var query = new Buildings.BuildQuery
                    {
                        Kind = Buildings.BuildingKind.Workshop,
                        Aim = planet.InverseTransformPoint(ground),
                        View = planet.InverseTransformDirection(view),
                    };
                    if (!miner.Buildings.TryPlace(in query, out var check)) { last = check.Reason; continue; }
                    yield return new WaitForSeconds(.3f);
                    var hall = GameDriver.Require("Gebäude:workshop").transform.Find("Modell");
                    var inside = standing.Where(p => Inside(hall, p.transform.position)).ToList();
                    int id = miner.Buildings.Ledger[miner.Buildings.Ledger.Count - 1].Id;
                    if (inside.Count == 0)
                    {
                        last = "no prop under the hall";
                        Assert.IsTrue(miner.Buildings.TryRemove(id), miner.BuildMessage);
                        yield return null;
                        continue;
                    }
                    foreach (var prop in inside)
                        Assert.IsFalse(prop.activeSelf, $"{prop.name} at {hall.InverseTransformPoint(prop.transform.position)} grows through the hall");

                    Assert.IsTrue(miner.Buildings.TryRemove(id), miner.BuildMessage);
                    yield return new WaitForSeconds(.3f);
                    foreach (var prop in inside)
                        Assert.IsTrue(prop.activeSelf, $"{prop.name} returns when the hall is dismantled");
                    yield break;
                }
                Assert.Fail($"no workshop site with decoration found near the base: {last}");
            }
            finally
            {
                game.Dispose();
            }
        }

        /// <summary>Within the hall's floor (model space, a little inside the walls).</summary>
        private static bool Inside(Transform hall, Vector3 world)
        {
            Vector3 local = hall.InverseTransformPoint(world);
            return Mathf.Abs(local.x) < 6.5f && Mathf.Abs(local.z) < 5.5f && local.y > -1 && local.y < 5;
        }
    }
}
