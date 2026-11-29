using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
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
        internal static void AssertGrounded(PlanetPlacement placement, Transform frame, Vector2 half, float sink, string label)
        {
            float foundation = 0;
            foreach (Transform child in frame)
                if (child.name.StartsWith("Fundament"))
                    foundation = Mathf.Max(foundation, child.localScale.y);
            int contacts = 0;
            var pose = new Pose(frame.position, frame.rotation);
            for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 2; j++)
            {
                float x = Mathf.Lerp(-half.x, half.x, i / 4f), z = Mathf.Lerp(-half.y, half.y, j / 2f);
                if (!PlacementService.GroundHeight(placement.Ground, pose, x, z, out float ground)) continue;
                contacts++;
                Assert.LessOrEqual(ground, sink + Tolerance, $"{label}: ground at ({x:F1}, {z:F1}) buries it");
                if (ground < -Tolerance)
                    Assert.GreaterOrEqual(foundation, -ground, $"{label}: gap of {-ground:F2} m at ({x:F1}, {z:F1}) without foundation");
            }
            Assert.Greater(contacts, 8, $"{label}: footprint over terrain");
        }

        [UnityTest]
        public IEnumerator PadPumpAndContainersStandOnTheirGround()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var placement = mining.Placement;
            var catalog = placement.Catalog;
            AssertGrounded(placement, mining.BasePad.transform, catalog.Footprint(PlaceableKind.TeleportPad).Size * .5f,
                catalog.Footprint(PlaceableKind.TeleportPad).Sink, "Teleporter an der Basis");
            AssertGrounded(placement, mining.Pump.transform, catalog.Footprint(PlaceableKind.Pump).Size * .5f,
                catalog.Footprint(PlaceableKind.Pump).Sink, "Pumpe");
            var elevator = mining.Elevator;
            foreach (var bin in elevator.GetComponentsInChildren<EarthCargoBin>())
            {
                if (!bin.gameObject.activeInHierarchy) continue;
                Vector3 local = elevator.transform.InverseTransformPoint(bin.transform.position);
                // On the platform, or in the container yard on the landing pad beyond it.
                float onDeck = new Vector2(local.x, local.z).magnitude;
                float onPad = Vector2.Distance(new Vector2(local.x, local.z), new Vector2(elevator.Rig.JetpackDock.x, elevator.Rig.JetpackDock.z));
                Assert.IsTrue(onDeck < elevator.PlatformRadius || onPad < 2.6f, $"{bin.name} on the platform or the pad ({onDeck:F1}/{onPad:F1} m)");
                // The container bottom rests on the deck.
                var box = bin.GetComponent<BoxCollider>();
                float bottom = elevator.transform.InverseTransformPoint(bin.transform.TransformPoint(box.center - Vector3.up * box.size.y * .5f)).y;
                Assert.AreEqual(elevator.Rig.DeckHeight, bottom, .25f, $"{bin.name} stands on the deck");
            }
        }
    }
}
