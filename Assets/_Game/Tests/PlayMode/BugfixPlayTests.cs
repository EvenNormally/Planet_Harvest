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
