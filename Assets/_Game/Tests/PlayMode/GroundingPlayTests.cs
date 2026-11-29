using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Buildings rest on the ground: nothing hangs in the air, nothing is buried deeper than the sink.</summary>
    public class GroundingPlayTests
    {
        private const float Tolerance = .08f;

        /// <summary>
        /// Every probed point of the footprint must lie between the foundation bottom and the sink line:
        /// ground above y = Sink would bury the building, ground below y = 0 needs a foundation reaching it.
        /// </summary>
        private static void AssertGrounded(VoxelPlanet planet, Transform frame, Vector2 min, Vector2 max, string label)
        {
            float foundation = 0;
            foreach (Transform child in frame)
                if (child.name.StartsWith("Fundament"))
                    foundation = Mathf.Max(foundation, child.localScale.y);
            int contacts = 0;
            for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 2; j++)
            {
                float x = Mathf.Lerp(min.x, max.x, i / 4f), z = Mathf.Lerp(min.y, max.y, j / 2f);
                if (!Grounding.GroundHeight(planet, frame, x, z, out float ground)) continue;
                contacts++;
                Assert.LessOrEqual(ground, Grounding.Sink + Tolerance, $"{label}: ground at ({x:F1}, {z:F1}) buries the base");
                if (ground < -Tolerance)
                    Assert.GreaterOrEqual(foundation, -ground, $"{label}: gap of {-ground:F2} m at ({x:F1}, {z:F1}) without foundation");
            }
            Assert.Greater(contacts, 8, $"{label}: footprint over terrain");
        }

        [UnityTest]
        public IEnumerator ElevatorContainersAndStationsTouchTheGround()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var planet = mining.Planet;
            var elevator = mining.Elevator;
            AssertGrounded(planet, elevator.transform, EarthElevator.StationMin, EarthElevator.StationMax, "Basisstation");
            AssertGrounded(planet, elevator.transform, elevator.DeckMin, elevator.DeckMax, "Erzrampe");
            foreach (var bin in elevator.GetComponentsInChildren<EarthCargoBin>())
            {
                if (!bin.gameObject.activeInHierarchy) continue;
                Vector3 local = elevator.transform.InverseTransformPoint(bin.transform.position);
                Assert.IsTrue(elevator.InFootprint(local, 0) || elevator.InFootprint(local + Vector3.right * .6f, 0),
                    $"{bin.name} stands on the deck");
            }
            AssertGrounded(planet, mining.BasePad.transform, new Vector2(-1.45f, -1.45f), new Vector2(1.45f, 1.45f), "Teleporter an der Basis");
            AssertGrounded(planet, mining.Pump.transform, new Vector2(-1.1f, -1.1f), new Vector2(1.1f, 1.1f), "Pumpe");
        }
    }
}
