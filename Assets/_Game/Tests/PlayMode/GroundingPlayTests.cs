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
            // v5: the base teleporter stands on the deck balcony (walkable collider right under the pad centre).
            var pad = mining.BasePad.transform;
            Assert.AreEqual(mining.Elevator.Rig.Teleporter, pad.parent, "Teleporter an der Basis sitzt im Elevator-Deck");
            Assert.IsTrue(Physics.Raycast(pad.position + pad.up, -pad.up, out var padGround, 2, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && padGround.collider.name.StartsWith("COL_Teleporter"), "Teleporter an der Basis: Balkonboden darunter");
            Assert.Less(padGround.distance, 1.1f, "Standfläche bündig mit dem Pad");
            AssertGrounded(placement, mining.Pump.transform, catalog.Footprint(PlaceableKind.Pump).Size * .5f,
                catalog.Footprint(PlaceableKind.Pump).Sink, "Pumpe");
            // Containers stand on their deck plots (v4, ENTSCHEIDUNGEN.md #71): every plot (also the hidden ones) lies on
            // the deck surface, and each container stands on it.
            var elevator = mining.Elevator;
            Assert.AreEqual(elevator.Freight.Program.Materials.Count, elevator.SlotCount);
            for (int i = 0; i < elevator.SlotCount; i++)
            {
                var slot = elevator.Slot(i);
                Assert.AreEqual(elevator.Rig.DeckHeight, elevator.transform.InverseTransformPoint(slot.position).y, .02f, $"{slot.name} on the deck");
                Assert.IsTrue(Physics.Raycast(slot.position + slot.up * .5f, -slot.up, out var deck, 1, ~(1 << 2), QueryTriggerInteraction.Ignore)
                    && deck.collider.name.StartsWith("COL_Platform"), $"{slot.name}: deck collider below");
                var bin = slot.GetComponentInChildren<EarthCargoBin>(true);
                var box = bin.GetComponent<BoxCollider>();
                float bottom = slot.InverseTransformPoint(bin.transform.TransformPoint(box.center - Vector3.up * box.size.y * .5f)).y;
                Assert.AreEqual(.1f * EarthElevator.ContainerScale, bottom, .15f, $"{bin.name} stands on its plot (body from -0.85, hit box from -0.75)");
            }
        }
    }
}
