using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Space elevator v5: the base teleporter on the deck balcony (ENTSCHEIDUNGEN.md #133). Pad from the model marker,
    /// walkable access from the deck, free cargo plots, travel deck → station → deck and the return point checked with
    /// the real player capsule.
    /// </summary>
    public class TeleporterDeckPlayTests
    {
        [UnityTest]
        public IEnumerator DeckTeleporterIsReachableAndCarriesThePlayerToTheStationAndBack()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.4f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var elevator = mining.Elevator;
            var rig = elevator.Rig;
            var root = elevator.transform;
            Assert.IsTrue(mining.PadOnDeck, "Model v5 with the deck teleporter");
            Assert.AreEqual(rig.Teleporter, mining.BasePad.transform.parent);
            Vector3 padLocal = root.InverseTransformPoint(mining.BasePad.transform.position);
            Assert.AreEqual(rig.DeckHeight, padLocal.y, .1f, "Pad flush with the walking surface");
            Assert.Greater(new Vector2(padLocal.x, padLocal.z).magnitude, elevator.PlatformRadius, "Pad on the balcony beyond the rim");

            // Cargo plots, ramps and the intake stay clear of the balcony; vehicles park on the ground away from it.
            foreach (var plot in rig.Slots)
                Assert.IsFalse(rig.OnBalcony(plot.Local, 1.5f), $"Plot {plot.Index} under the balcony");
            foreach (var ramp in rig.Ramps)
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(padLocal.x, padLocal.z) * Mathf.Rad2Deg, ramp.Yaw)), 45, "Ramp mouth free");
            Assert.IsFalse(elevator.Occupies(mining.ParkingAnchor.position, 0), "Parking area off the deck");
            Assert.Greater(Vector3.Distance(mining.ParkingAnchor.position, mining.BasePad.transform.position), 6, "Vehicles keep the access free");

            // Walk from the outer walkway onto the balcony, stand on the pad, and walk back to the deck.
            Vector3 dir = new Vector3(padLocal.x, 0, padLocal.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float outerWalk = elevator.PlatformRadius - 1.6f;
            var route = new List<Vector3>
            {
                dir * outerWalk + side * 4f,
                dir * outerWalk,
                dir * (elevator.PlatformRadius + 1.2f),
                new Vector3(padLocal.x, 0, padLocal.z),
                dir * outerWalk,
                dir * outerWalk - side * 4f,
            };
            yield return ShippingPlayTests.Walk(mining, route, "balcony", true);

            // Travel up and back down; the return point must hold the real capsule: on the pad, grounded, no overlap.
            var arrival = mining.BasePad.Arrival(root.position - mining.BasePad.transform.position);
            mining.Place(CrewLocation.Planet, arrival.position, arrival.rotation);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(mining.BasePad.Contains(mining.transform.position), "Standing on the deck pad");
            mining.Travel();
            Assert.AreEqual(CrewLocation.Station, mining.Location);
            yield return new WaitForSeconds(.5f);
            var hub = mining.Hub;
            mining.Place(CrewLocation.Station, hub.Pad.Arrival(-hub.transform.forward).position, hub.Pad.Arrival(-hub.transform.forward).rotation);
            mining.Travel();
            Assert.AreEqual(CrewLocation.Planet, mining.Location);
            yield return new WaitForSeconds(1.2f);
            var body = mining.GetComponent<Rigidbody>();
            var player = mining.GetComponent<RadialPlayer>();
            Assert.IsTrue(player.IsGrounded, "Grounded on the balcony after the return");
            Assert.IsTrue(mining.BasePad.Contains(body.position), "Back on the deck pad");
            Vector3 local = root.InverseTransformPoint(body.position);
            Assert.AreEqual(rig.DeckHeight + 1.15f, local.y, .3f, "Capsule centre at standing height above the deck");
            var capsule = mining.GetComponent<CapsuleCollider>();
            Vector3 up = mining.transform.up;
            float half = Mathf.Max(0, capsule.height * .5f - capsule.radius);
            Vector3 centre = mining.transform.TransformPoint(capsule.center);
            var overlaps = Physics.OverlapCapsule(centre - up * (half - .05f), centre + up * half, capsule.radius * .95f, ~(1 << 2),
                QueryTriggerInteraction.Ignore);
            foreach (var hit in overlaps)
                Assert.AreEqual(body, hit.attachedRigidbody, $"Return point overlaps {hit.name}");
            Assert.IsFalse(Physics.Raycast(centre, up, 1.4f, ~(1 << 2), QueryTriggerInteraction.Ignore), "Headroom over the pad");
            Assert.Less(Vector3.Distance(body.position, arrival.position), .6f, "No drift off the pad");
        }
    }
}
