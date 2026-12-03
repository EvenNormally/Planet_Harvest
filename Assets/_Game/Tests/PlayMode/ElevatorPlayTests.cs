using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Acceptance of the space elevator v3 on the real planet.</summary>
    public class ElevatorPlayTests
    {
        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
        }

        private static float GroundBelow(EarthMining miner, Vector3 world, out Vector3 ground)
        {
            Vector3 up = (world - miner.Planet.transform.position).normalized;
            bool hit = miner.Placement.Ground.Cast(world + up * 8, -up, 60, out float distance, out _);
            ground = world + up * 8 - up * distance;
            Assert.IsTrue(hit, $"Ground below {world}");
            return distance - 8;
        }

        [UnityTest]
        public IEnumerator PlatformClearsTheGroundAndBridgeSupportsStandOnIt()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            Assert.IsNotNull(rig, "Model v4 spawned");
            Assert.AreEqual(17.5f, rig.PlatformRadius, .05f, "35 m platform at scale 1");
            var root = elevator.transform;
            // No hill shows through the deck, and the struts (down to ~12 m below the deck) reach the ground everywhere.
            for (int ring = 0; ring <= 3; ring++)
            for (int i = 0; i < 16; i++)
            {
                float r = rig.PlatformRadius * ring / 3f, angle = i * Mathf.PI / 8;
                Vector3 local = new Vector3(Mathf.Sin(angle) * r, rig.SlabBottom, Mathf.Cos(angle) * r);
                float gap = GroundBelow(miner, root.TransformPoint(local), out _);
                Assert.GreaterOrEqual(gap, -.05f, $"Ground pokes through the slab at r {r:F1}, {i * 22.5f}°");
                Assert.Less(gap, 8, $"Platform hangs too high above the ground at r {r:F1}");
            }
            // Both ramps: foot and supports touch the ground (supports may sink a little into it), slope walkable.
            Assert.AreEqual(2, rig.Ramps.Count);
            foreach (var ramp in rig.Ramps)
            {
                Assert.That(GroundBelow(miner, ramp.Foot, out _), Is.InRange(-.7f, .1f), $"{ramp.Prefix}: foot on (slightly in) the ground");
                foreach (var support in new[] { ramp.Support, ramp.ExtraSupport })
                {
                    // Hidden supports (hinge low over the ground or no ground in reach) carry nothing.
                    if (!support || !support.gameObject.activeSelf) continue;
                    var info = ramp.Support.GetComponent<Art.ModelPart>();
                    Vector3 bottom = support.TransformPoint(Vector3.up * info.Bounds.min.y);
                    float gap = GroundBelow(miner, bottom, out _);
                    Assert.That(gap, Is.InRange(-.6f, .1f), $"{support.name}: bottom {gap:F2} m from the ground");
                }
                Assert.That(ramp.DownPitch, Is.InRange(-5f, 32f), $"{ramp.Prefix} walkable");
            }
        }

        [UnityTest]
        public IEnumerator PlayerReachesThePlatformOverTheBridgeWithoutJumping()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var rig = miner.Elevator.Rig;
            var root = miner.Elevator.transform;
            // Surface profile from the ramp foot to the platform centre: every step stays below a stair step.
            Vector3 foot = rig.BridgeFoot;
            Vector3 target = root.TransformPoint(Vector3.up * rig.DeckHeight + Vector3.forward * (rig.PlatformRadius - 2));
            float previous = float.NaN;
            int samples = 0;
            for (float t = 0; t <= 1.0001f; t += .01f)
            {
                Vector3 p = Vector3.Lerp(foot, target, t);
                Vector3 up = (p - miner.Planet.transform.position).normalized;
                Assert.IsTrue(Physics.Raycast(p + up * 4, -up, out var hit, 10, ~(1 << 2), QueryTriggerInteraction.Ignore), $"Surface at {t:F2}");
                float height = Vector3.Distance(hit.point, miner.Planet.transform.position);
                if (!float.IsNaN(previous)) Assert.Less(Mathf.Abs(height - previous), .35f, $"Step at {t:F2} ({hit.collider.name})");
                previous = height;
                samples++;
            }
            Assert.Greater(samples, 90);
            // And the player capsule really walks up: start at the foot, run towards the tower.
            var body = miner.GetComponent<Rigidbody>();
            Vector3 footUp = (foot - miner.Planet.transform.position).normalized;
            Vector3 heading = Vector3.ProjectOnPlane(target - foot, footUp).normalized;
            body.position = foot + footUp * 1.3f - heading * 1.5f;
            body.rotation = Quaternion.LookRotation(heading, footUp);
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            float deadline = Time.time + 12;
            while (Time.time < deadline)
            {
                Vector3 toTarget = Vector3.ProjectOnPlane(target - body.position, (body.position - miner.Planet.transform.position).normalized);
                if (toTarget.magnitude < 1.5f) break;
                Vector3 up = (body.position - miner.Planet.transform.position).normalized;
                Vector3 push = toTarget.normalized * 4;
                body.linearVelocity = push + up * Vector3.Dot(body.linearVelocity, up);
                yield return new WaitForFixedUpdate();
            }
            Vector3 local = root.InverseTransformPoint(body.position);
            Assert.Greater(local.y, rig.DeckHeight, $"Player on the deck, at {local}");
        }

        [UnityTest]
        public IEnumerator CabinCarriesAFullContainerUpAndComesBack()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var freight = elevator.Freight;
            var rig = elevator.Rig;
            Vector3 rest = rig.Cabin.localPosition;
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Soil, freight.Container(MaterialId.Soil).Capacity / HarvestInventory.CubicMetre);
            freight.Load(miner.Inventory, MaterialId.Soil);
            Assert.AreEqual(MaterialId.Soil, freight.Flying, "A full container leaves at once");
            float highest = 0;
            bool freightShown = false, gateClosed = false;
            float end = Time.time + EarthFreight.LegSeconds * 2 + .5f;
            while (Time.time < end)
            {
                yield return null;
                highest = Mathf.Max(highest, rig.Cabin.localPosition.y - rest.y);
                freightShown |= rig.Cabin.Find("Fracht in der Kabine");
                gateClosed |= Quaternion.Angle(rig.Cabin.Find("SE_Cabin_Gate") ? rig.Cabin.Find("SE_Cabin_Gate").localRotation : Quaternion.identity, Quaternion.identity) < 5
                    && freight.Flying != MaterialId.None;
            }
            Assert.Greater(highest, rig.Travel * .9f, "Cabin climbs the built tower");
            Assert.IsTrue(freightShown, "The load rides in the cabin");
            Assert.IsTrue(gateClosed, "Gate closed while travelling");
            Assert.AreEqual(MaterialId.None, freight.Flying);
            Assert.Less(Mathf.Abs(rig.Cabin.localPosition.y - rest.y), .05f, "Cabin back at the deck");
            Assert.AreEqual(freight.Container(MaterialId.Soil).Capacity, freight.Delivered(MaterialId.Soil));
        }

        [UnityTest]
        public IEnumerator KeepoutStopsMiningAndStaysSmall()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var planet = miner.Planet;
            // A cell right inside the anchor volume, three metres below the original surface.
            Vector3 inside = elevator.transform.TransformPoint(new Vector3(.5f, -3, .5f));
            var cell = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(inside));
            Assert.IsTrue(miner.IsFoundation(cell), "Anchor cell protected");
            Assert.AreNotEqual(MaterialId.None, planet.Data.MaterialAt(cell));
            var removed = new List<Vector3Int>();
            DrillStroke.Cut(planet, miner.Inventory, cell, planet.transform.InverseTransformDirection(-elevator.transform.up),
                DrillProfile.Bowl, 3, miner.IsFoundation, removed);
            foreach (var c in removed) Assert.IsFalse(miner.IsFoundation(c), $"Protected cell {c} mined");
            Assert.AreNotEqual(MaterialId.None, planet.Data.MaterialAt(cell));
            // The protected volume costs well under the 0.5 % the finale may leave behind.
            int count = 0;
            int r = Mathf.CeilToInt(elevator.Rig.KeepoutRadius) + 1;
            Vector3Int centre = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(elevator.transform.position));
            for (int x = -r - 20; x <= r + 20; x++)
            for (int y = -r - 20; y <= r + 20; y++)
            for (int z = -r - 20; z <= r + 20; z++)
            {
                var c = centre + new Vector3Int(x, y, z);
                if (miner.IsFoundation(c) && planet.Data.MaterialAt(c) != MaterialId.None) count++;
            }
            float share = count / (float)planet.Data.InitialCount;
            Assert.Less(share, .004f, $"{count} protected cells = {share:P2} of the planet");
        }

        [UnityTest]
        public IEnumerator TetherNeverTouchesTheStationOrbit()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var rig = miner.Elevator.Rig;
            rig.SetBuilt(SpaceElevatorRig.SegmentCount);
            rig.SetTether(1);
            var root = miner.Elevator.transform;
            Vector3 top = root.TransformPoint(Vector3.up * rig.TetherTop);
            Vector3 bottom = root.position;
            float closest = float.MaxValue;
            for (int i = 0; i < 720; i++)
            {
                Vector3 station = miner.Hub.PoseAt(i / 720f).position;
                Vector3 segment = top - bottom;
                float t = Mathf.Clamp01(Vector3.Dot(station - bottom, segment) / segment.sqrMagnitude);
                closest = Mathf.Min(closest, Vector3.Distance(station, bottom + segment * t));
            }
            // Station deck radius 7.9 m plus dome: keep at least 20 m between the tether tip and the station centre.
            Assert.Greater(closest, 20, $"Closest approach {closest:F1} m (tether tip {Vector3.Distance(top, miner.Planet.transform.position):F1} m from the centre)");
        }
    }
}
