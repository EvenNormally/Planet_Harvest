using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The shared placement system on the real planet: slopes, tunnels, walls, overlap and guest determinism.</summary>
    public class PlacementPlayTests
    {
        private const float Tolerance = .08f;

        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            yield return null;
        }

        /// <summary>Every footprint corner and edge point lies between the foundation bottom and the sink line.</summary>
        private static void AssertGrounded(PlanetPlacement placement, PlacementResult result, PlacementFootprint footprint, string label)
        {
            float half = footprint.Size.x * .5f, halfZ = footprint.Size.y * .5f;
            for (int i = 0; i <= 2; i++)
            for (int j = 0; j <= 2; j++)
            {
                float x = Mathf.Lerp(-half, half, i / 2f), z = Mathf.Lerp(-halfZ, halfZ, j / 2f);
                Assert.IsTrue(PlacementService.GroundHeight(placement.Ground, result.Pose, x, z, out float ground), $"{label}: ground at ({x}, {z})");
                Assert.LessOrEqual(ground, footprint.Sink + Tolerance, $"{label}: buried at ({x:F1}, {z:F1})");
                if (ground < -Tolerance)
                    Assert.GreaterOrEqual(result.FoundationDepth, -ground, $"{label}: gap {-ground:F2} m at ({x:F1}, {z:F1}) without foundation");
            }
        }

        [UnityTest]
        public IEnumerator MastsOnSlopesTouchTheGroundUphillAndDownhill()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var placement = miner.Placement;
            var footprint = placement.Catalog.Footprint(PlaceableKind.TractorMast);
            int sloped = 0, valid = 0;
            var reasons = new Dictionary<string, int>();
            // Scan the hills around the landing site; every valid site must be grounded at all corners.
            for (int i = 0; i < 160 && (sloped < 6 || valid < 24); i++)
            {
                float y = .2f + .8f * i / 160f;
                float ring = Mathf.Sqrt(1 - y * y);
                float angle = i * 2.399963f;
                var direction = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
                if (!placement.Surface(direction, out var point, out var normal)) continue;
                for (int yaw = 0; yaw < 360; yaw += 90)
                {
                    var result = placement.Evaluate(placement.Request(PlaceableKind.TractorMast, point, yaw, normal));
                    if (!result.Valid)
                    {
                        reasons[result.Reason] = reasons.TryGetValue(result.Reason, out int n) ? n + 1 : 1;
                        continue;
                    }
                    valid++;
                    AssertGrounded(placement, result, footprint, $"Mast {i}/{yaw}°");
                    if (result.SlopeDegrees > 6) sloped++;
                }
            }
            string histogram = string.Join(", ", System.Linq.Enumerable.Select(reasons, r => $"{r.Key}={r.Value}"));
            Assert.Greater(valid, 20, $"Enough valid sites on the planet (rejected: {histogram})");
            Assert.Greater(sloped, 2, "Sloped sites were among them");
        }

        [UnityTest]
        public IEnumerator TunnelCaveCeilingAndWallsAreRejected()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var placement = miner.Placement;
            var planet = miner.Planet.transform;
            Vector3 centre = planet.TransformPoint(miner.Planet.Earth.CrystalCave);
            Vector3 down = planet.TransformDirection(-miner.Planet.Earth.CrystalUp);
            // Streamed world: the crystal cave is far from the base; load it like a player arriving there would.
            miner.Planet.EnsureLoadedAround(centre, 24);
            // Floor of the crystal cave, away from the open shaft: a roof is above it.
            Vector3 side = Vector3.Cross(down, Vector3.right).normalized;
            Vector3 aim = (down + side * .7f).normalized;
            Assert.IsTrue(Physics.Raycast(centre, aim, out var floor, 12, GroundLayer.GroundMask), "Cave floor");
            var underground = placement.Evaluate(placement.Request(PlaceableKind.TractorMast, floor.point, 0, floor.normal));
            Assert.IsFalse(underground.Valid);
            Assert.That(underground.Reason, Is.EqualTo("place.ceiling").Or.EqualTo("place.wall"));
            // Wall of the cave: horizontal aim from the centre.
            Assert.IsTrue(Physics.Raycast(centre, side, out var wall, 12, GroundLayer.GroundMask), "Cave wall");
            var onWall = placement.Evaluate(placement.Request(PlaceableKind.BeamHopper, wall.point, 0, wall.normal));
            Assert.IsFalse(onWall.Valid);
            Assert.That(onWall.Reason, Is.EqualTo("place.wall").Or.EqualTo("place.ceiling"));
        }

        [UnityTest]
        public IEnumerator BuildingsDoNotOverlapAndBaseZonesStayFree()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var placement = miner.Placement;
            var site = FindOpenSite(placement, PlaceableKind.BeamHopper, miner);
            Assert.IsTrue(site.Valid, site.Reason);
            // A solid stand-in for a placed hopper (same collider the beam network adds).
            var block = new GameObject("Testtrichter");
            block.transform.SetPositionAndRotation(site.Pose.position, site.Pose.rotation);
            var box = block.AddComponent<BoxCollider>();
            box.center = Vector3.up * .6f;
            box.size = new Vector3(1.7f, 1.2f, 1.7f);
            Physics.SyncTransforms();
            Vector3 aim = site.Pose.position + site.Up * .2f;
            Assert.IsTrue(placement.Surface(miner.Planet.transform.InverseTransformDirection(aim - miner.Planet.transform.position), out var point, out var normal));
            var robot = placement.Evaluate(placement.Request(PlaceableKind.DrillRobot, point, 0, normal));
            Assert.IsFalse(robot.Valid, "Robot on top of the hopper");
            Assert.AreEqual("place.blocked", robot.Reason);
            Object.Destroy(block);
            // The elevator and the pad are protected (v5: the pad is on the deck balcony, which is kept free).
            Vector3 pad = miner.BasePad.transform.position;
            Assert.IsTrue(miner.PadOnDeck, "The base pad is the deck teleporter");
            Assert.IsTrue(miner.Elevator.Occupies(pad), "The teleporter balcony is part of the elevator zone");
            var atPad = placement.Evaluate(placement.Request(PlaceableKind.TractorMast, pad, 0));
            Assert.IsFalse(atPad.Valid, "No mast on the teleporter balcony");
            Vector3 lift = miner.Elevator.transform.position;
            var atLift = placement.Evaluate(placement.Request(PlaceableKind.TractorMast, lift, 0));
            Assert.IsFalse(atLift.Valid, "No mast inside the elevator");
        }

        [UnityTest]
        public IEnumerator GuestRequestGivesTheSamePoseAsTheHost()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var placement = miner.Placement;
            var site = FindOpenSite(placement, PlaceableKind.DrillRobot, miner);
            Assert.IsTrue(site.Contacts > 0);
            var planet = miner.Planet.transform;
            Vector3 target = site.Pose.position + site.Up * placement.Catalog.Footprint(PlaceableKind.DrillRobot).Sink;
            Vector3 normal = site.Up;
            const float yaw = 45;
            // Guest preview.
            var fleet = miner.Precision;
            var order = DrillRobotPlayTests.OrderAt(fleet, miner.Planet, target);
            var guest = fleet.Plan(in order, target, yaw, normal);
            // Wire format of RequestPlacement: planet-local target and normal through JSON.
            var wire = JsonUtility.FromJson<Wire>(JsonUtility.ToJson(new Wire
            {
                target = planet.InverseTransformPoint(target), normal = planet.InverseTransformDirection(normal), yaw = yaw,
                zone = order.Zone.Packed, depth = order.Depth, filter = order.Filter
            }));
            var received = new Machines.RobotOrder(Machines.RobotZone.Unpack(wire.zone), wire.depth, wire.filter);
            var host = fleet.Plan(in received, planet.TransformPoint(wire.target), wire.yaw, planet.TransformDirection(wire.normal));
            Assert.AreEqual(guest.Valid, host.Valid);
            Assert.AreEqual(guest.Reason, host.Reason);
            Assert.Less(Vector3.Distance(guest.Pose.position, host.Pose.position), 1e-3f);
            Assert.Less(Quaternion.Angle(guest.Pose.rotation, host.Pose.rotation), .01f);
        }

        [UnityTest]
        public IEnumerator NoRobotIsPlacedBesideTheBridge()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var rig = miner.Elevator.Rig;
            Vector3 foot = rig.BridgeFoot;
            Vector3 up = (foot - miner.Planet.transform.position).normalized;
            Vector3 along = Vector3.ProjectOnPlane(foot - miner.Elevator.transform.position, up).normalized;
            Vector3 side = Vector3.Cross(up, along);
            // Beside the ramp foot: free ground, but within the distance robots keep from the elevator.
            foreach (float offset in new[] { 4f, -4f })
            {
                Vector3 probe = foot + side * offset + along * 1.5f;
                Assert.IsTrue(miner.Placement.Surface(miner.Planet.transform.InverseTransformDirection(probe - miner.Planet.transform.position),
                    out var point, out var normal));
                var fleet = miner.Precision;
                var plan = fleet.Plan(DrillRobotPlayTests.OrderAt(fleet, miner.Planet, point), point, 0, normal);
                Assert.IsFalse(plan.Valid, $"Robot beside the bridge at {offset} m");
            }
        }

        [System.Serializable] private struct Wire { public Vector3 target, normal; public float yaw; public int zone, depth, filter; }

        /// <summary>First valid site of a kind on the hills beside the base (outside the protected zones).</summary>
        private static PlacementResult FindOpenSite(PlanetPlacement placement, PlaceableKind kind, EarthMining miner)
        {
            var best = PlacementResult.Invalid("place.noGround");
            Vector3 baseUp = miner.Planet.transform.InverseTransformDirection(miner.Elevator.transform.up);
            for (int i = 0; i < 64; i++)
            {
                float angle = i * 2.399963f, distance = 22 + i * .4f;
                Vector3 tangent = Vector3.Cross(baseUp, Vector3.right).normalized;
                Vector3 bitangent = Vector3.Cross(baseUp, tangent);
                Vector3 direction = (baseUp * 48 + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * distance).normalized;
                if (!placement.Surface(direction, out var point, out var normal)) continue;
                var result = placement.Evaluate(placement.Request(kind, point, 0, normal));
                if (result.Valid) return result;
                if (best.Contacts == 0) best = result;
            }
            return best;
        }
    }
}
