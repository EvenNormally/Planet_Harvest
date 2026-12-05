using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Regression tests of the open bugs from Docs/Reports/BUGS_2026-12-02.md (step 8, fixed 05.12.2026).</summary>
    public class BugfixPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        private static IEnumerator LoadEarth()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
        }

        /// <summary>A free spot on the elevator deck (world point on its top surface) between tower and ring.</summary>
        private static Vector3 DeckSpot(EarthMining miner, out Vector3 up)
        {
            var dock = miner.Elevator.transform;
            float radius = miner.Elevator.PlatformRadius;
            for (float r = radius * .45f; r < radius * .9f; r += .5f)
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8;
                Vector3 above = dock.TransformPoint(new Vector3(Mathf.Cos(angle) * r, 30, Mathf.Sin(angle) * r));
                up = (above - miner.Planet.transform.position).normalized;
                if (!Physics.Raycast(above, -up, out var hit, 60, PhysicsLayers.ProjectileMask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.gameObject.layer != 0 || Vector3.Dot(hit.normal, up) < .9f) continue;
                if (!miner.Elevator.OnDeck(hit.point)) continue;
                return hit.point;
            }
            Assert.Fail("No free deck spot");
            up = default;
            return default;
        }

        private static bool Buried(EarthMining miner, Vector3 world)
        {
            var planet = miner.Planet;
            Vector3 local = planet.transform.InverseTransformPoint(world);
            return Player.StuckRule.IsBuried(local, p => planet.Data.IsSolid(Vector3Int.FloorToInt(p / planet.CellSize)));
        }

        /// <summary>B-04: a player put 6 m deep into the rock is freed upwards within two seconds.</summary>
        [UnityTest]
        public IEnumerator B04_APlayerInTheRockIsFreedUpwards()
        {
            yield return LoadEarth();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var player = miner.GetComponent<Player.RadialPlayer>();
            yield return new WaitForSeconds(.5f);
            Vector3 centre = miner.Planet.transform.position;
            Vector3 start = player.transform.position;
            Vector3 up = (start - centre).normalized;
            Vector3 deep = start - up * 6;
            Assert.IsTrue(Buried(miner, deep), "Test setup: 6 m below the spawn is rock");
            player.Teleport(deep, player.transform.rotation, player.Gravity);
            float waited = 0;
            while (Buried(miner, player.transform.position) && waited < 2.5f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(Buried(miner, player.transform.position), "Still buried after 2.5 s");
            float height = Vector3.Dot(player.transform.position - deep, up);
            Assert.That(height, Is.InRange(3f, 9f), "Freed radially up to the surface, not thrown away");
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(Buried(miner, player.transform.position), "Stays free");
        }

        /// <summary>B-04: a player far outside the planet (fallen into the void) returns to the base pad.</summary>
        [UnityTest]
        public IEnumerator B04_APlayerLostInTheVoidReturnsToTheBase()
        {
            yield return LoadEarth();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var player = miner.GetComponent<Player.RadialPlayer>();
            yield return new WaitForSeconds(.5f);
            Vector3 centre = miner.Planet.transform.position;
            Vector3 up = (player.transform.position - centre).normalized;
            float radius = miner.Planet.Data.Radius * miner.Planet.CellSize;
            player.Teleport(centre + up * radius * 3.5f, player.transform.rotation, player.Gravity);
            yield return new WaitForSeconds(1.2f);
            Assert.Less(Vector3.Distance(player.transform.position, miner.BasePad.transform.position), 6f, "Back on the base pad");
        }

        /// <summary>B-11: inside play mode (after the domain reload) no test writes the real autosave.</summary>
        [UnityTest]
        public IEnumerator B11_TestRunsNeverWriteTheRealAutosave()
        {
            yield return LoadEarth();
            Assert.IsTrue(Core.ExpeditionCrew.AutosaveSuspended, "AutosaveSuspension must hold in play mode");
            Assert.IsTrue(string.IsNullOrEmpty(Core.ExpeditionCrew.AutosavePathOverride));
        }

        /// <summary>B-11: completing a contract writes an autosave (solo) through the atomic save path; it loads again.</summary>
        [UnityTest]
        public IEnumerator B11_ACompletedContractAutosavesAndTheFileLoads()
        {
            yield return LoadEarth();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json.gz");
            Core.ExpeditionCrew.AutosavePathOverride = path;
            Core.ExpeditionCrew.AutosaveSuspended = false;
            try
            {
                yield return null;
                Assert.IsFalse(System.IO.File.Exists(path));
                var freight = miner.Elevator.Freight;
                foreach (var (type, volume) in new[] { (MaterialId.Soil, 20L), (MaterialId.Stone, 12L), (MaterialId.Stone, 12L) })
                {
                    EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, type, volume);
                    freight.Load(miner.Inventory, type);
                    if (freight.Container(type).Amount > 0) freight.Ship(type);
                    freight.Advance(EarthFreight.LegSeconds * 2);
                }
                Assert.AreEqual(1, freight.CompletedContracts);
                float waited = 0;
                while (!System.IO.File.Exists(path) && waited < 3)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
                Assert.IsTrue(System.IO.File.Exists(path), "No autosave after the contract");
                Assert.AreEqual(UI.Localization.Text("crew.autosaved"), miner.Crew.Status);
                Core.ExpeditionCrew.AutosaveSuspended = true;
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(1, miner.Elevator.Freight.CompletedContracts);
            }
            finally
            {
                Core.ExpeditionCrew.AutosaveSuspended = true;
                Core.ExpeditionCrew.AutosavePathOverride = null;
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
            }
        }

        /// <summary>
        /// B-12: saving while a stick burns keeps it in the stock; loading ends every charge and excavation of the old
        /// world, nothing explodes into the loaded one, and the next save passes the material balance.
        /// </summary>
        [UnityTest]
        public IEnumerator B12_LoadingStopsChargesAndBlastsAndKeepsTheBalance()
        {
            yield return LoadEarth();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var stock = miner.Equipment.Consumables;
            stock.Restore(new[] { 5, 0 });
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json.gz");
            string after = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json.gz");
            try
            {
                var view = miner.GetComponentInChildren<Camera>().transform;
                view.rotation = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(view.forward, miner.transform.up) - miner.transform.up * .3f, miner.transform.up);
                miner.ThrowConsumable(Player.ConsumableKind.Dynamite);
                Assert.AreEqual(1, DynamiteCharge.ActiveCount, "Thrown");
                Assert.AreEqual(4, stock.Count(Player.ConsumableKind.Dynamite));
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);

                // Let the stick explode and the blast run, then load in the middle of it.
                float waited = 0;
                while (DynamiteCharge.ActiveCount > 0 && miner.Excavations.Active == 0 && waited < 6)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(0, DynamiteCharge.ActiveCount, "No charge of the old world survives the load");
                Assert.AreEqual(0, miner.Excavations.Active, "No blast of the old world keeps digging");
                Assert.AreEqual(5, stock.Count(Player.ConsumableKind.Dynamite), "The burning stick was saved in the stock");
                yield return new WaitForSeconds(4);
                Assert.AreEqual(0, DynamiteCharge.ActiveCount);
                miner.Crew.Save(after);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status, "Material balance after the load");
            }
            finally
            {
                foreach (var file in new[] { path, after })
                {
                    System.IO.File.Delete(file);
                    System.IO.File.Delete(file + ".bak");
                }
            }
        }

        /// <summary>B-20 (a): a charge thrown onto the elevator deck sticks to the deck instead of falling through it.</summary>
        [UnityTest]
        public IEnumerator B20_DynamiteSticksToTheDeck()
        {
            yield return LoadEarth();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var deck = DeckSpot(miner, out var up);
            var charge = DynamiteCharge.Launch(miner, deck + up * 2, -up * 4, 1, new HarvestInventory(50 * Unit));
            Assert.IsNotNull(charge);
            float waited = 0;
            while (!charge.Stuck && waited < 2)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(charge.Stuck, "The charge never landed.");
            Assert.Less(Vector3.Distance(charge.transform.position, deck), .3f,
                $"Stuck {Vector3.Dot(deck - charge.transform.position, up):F2} m below the deck surface.");
        }
    }
}
