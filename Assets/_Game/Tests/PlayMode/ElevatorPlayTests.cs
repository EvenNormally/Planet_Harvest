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
    /// <summary>Acceptance of the orbital cannon (platform, barrel, loader, shot) on the real planet.</summary>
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
        public IEnumerator TheLoaderCarriesAFullContainerIntoTheBarrelAndComesBack()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var freight = elevator.Freight;
            var rig = elevator.Rig;
            long soil = freight.StageCapacity(MaterialId.Soil);
            Vector3 rest = rig.Cabin.localPosition;
            float bay = elevator.transform.InverseTransformPoint(elevator.Capsule(MaterialId.Soil).transform.position).y;
            CannonDriver.Sell(miner, MaterialId.Soil, soil / HarvestInventory.CubicMetre);
            Assert.AreEqual(MaterialId.Soil, freight.Flying, "The loader fetches a full container at once");
            Assert.AreEqual(soil, freight.CabinLoad);
            float highest = 0, highestCapsule = 0;
            float end = Time.time + EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds + 2;
            while (Time.time < end && freight.Flying != MaterialId.None)
            {
                yield return null;
                highest = Mathf.Max(highest, rig.Cabin.localPosition.y - rest.y);
                var capsule = elevator.Capsule(MaterialId.Soil);
                if (!capsule) continue;
                highestCapsule = Mathf.Max(highestCapsule, elevator.transform.InverseTransformPoint(capsule.transform.position).y - bay);
                Assert.AreEqual(0, freight.Delivered(MaterialId.Soil), "On the arm nothing is delivered");
            }
            Assert.AreEqual(MaterialId.None, freight.Flying, "The loader is free again");
            yield return null;
            Assert.Greater(highest, rig.Travel * .9f, "The carriage climbs the built barrel");
            Assert.Greater(highestCapsule, rig.Travel * .9f, "and the container with it");
            Assert.Less(Mathf.Abs(rig.Cabin.localPosition.y - rest.y), .05f, "Carriage back at the rail foot");
            Assert.IsNull(elevator.Capsule(MaterialId.Soil), "The container disappeared into the barrel");
            Assert.IsNotNull(elevator.Capsule(MaterialId.Stone), "The other one still waits in its bay");
            Assert.AreEqual(soil, freight.Chambered(MaterialId.Soil));
            Assert.AreEqual(0, freight.Delivered(MaterialId.Soil), "Only the shot delivers");
            Assert.AreEqual(0, freight.Credits, "and pays");
            Assert.AreEqual(FireCheck.Loading, freight.CheckFire(), "Stone is still missing");
        }

        [UnityTest]
        public IEnumerator TheShotCompletesTheStageAndTheNextContainersStandInTheirBays()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var freight = elevator.Freight;
            var rig = elevator.Rig;
            CannonDriver.Harvest(miner);
            Assert.IsFalse(miner.RequestFire(), "The loader has not brought anything up yet");
            Assert.IsFalse(freight.ShotFlying);
            float muzzle = rig.CrownTop;
            // Two trips of the loader (the result only; TheLoaderCarries… watches one).
            for (int second = 0; second < 60 && freight.CheckFire() != FireCheck.Ready; second++) freight.Advance(1);
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire());
            Assert.AreEqual(0, elevator.Blast.Shots);
            Assert.IsTrue(miner.RequestFire());
            Assert.IsFalse(miner.RequestFire(), "One shot per stage");
            yield return null;
            yield return null;
            Assert.AreEqual(1, elevator.Blast.Shots, "The firing sequence is seen");
            Assert.AreEqual(FiringPhase.Lock, elevator.Firing.Phase, "First the breech locks");
            Assert.IsFalse(elevator.Blast.ShellVisible, "The shot has not left the barrel yet");
            Assert.IsTrue(freight.Igniting);
            int blasts = 0;
            elevator.ShotFired += () => blasts++;
            CannonDriver.SkipIgnition(freight);
            for (float limit = Time.time + 3; Time.time < limit && !elevator.Firing.Fired;) yield return null;
            Assert.AreEqual(1, blasts, "One bang");
            Assert.IsTrue(elevator.Blast.ShellVisible, "The shell climbs into the sky");
            Assert.AreEqual(0, freight.CompletedContracts, "The stage counts when the shot arrives");
            float end = Time.time + EarthFreight.FlightSeconds + 1;
            while (Time.time < end && freight.ShotFlying) yield return null;
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(1, freight.Arrivals);
            yield return null;
            yield return null;
            Assert.AreEqual(1, elevator.Blast.Shots);
            Assert.AreEqual(1, blasts);
            Assert.AreEqual(FiringPhase.Afterglow, elevator.Firing.Phase, "The barrel still glows");
            Assert.IsFalse(elevator.Blast.ShellVisible);
            Assert.AreEqual(rig.SegmentHeight, rig.CrownTop - muzzle, .05f, "The barrel grows by one segment per stage");
            AssertStageStandsInTheBays(elevator);
        }

        /// <summary>
        /// Every material has its container on its own pedestal of the ring, always the same: open and as large as the
        /// requirement for what the stage asks, sealed for everything else.
        /// </summary>
        internal static void AssertStageStandsInTheBays(EarthElevator elevator)
        {
            var materials = elevator.Freight.Program.Materials;
            Assert.AreEqual(materials.Count, elevator.BayCount);
            for (int bay = 0; bay < materials.Count; bay++)
            {
                var spec = materials[bay];
                long required = elevator.Freight.StageRequired(spec.Id);
                var capsule = elevator.Container(spec.Id);
                Assert.IsTrue(capsule, $"{spec.Id} has a container");
                Assert.IsTrue(capsule.gameObject.activeInHierarchy, $"{spec.Id}: the ring is always complete");
                Assert.AreEqual(required > 0, capsule.InStage, $"{spec.Id}: open only for the running stage");
                Assert.AreEqual(required > 0, (bool)elevator.Capsule(spec.Id), spec.Id.ToString());
                Assert.AreEqual(required > 0, capsule.GetComponent<Collider>().enabled, $"{spec.Id}: only an open container is one to load");
                Assert.Less(Vector3.Distance(capsule.transform.position, elevator.Bay(bay).position), .05f, $"{spec.Id} stands in bay {bay}");
                float height = elevator.transform.InverseTransformPoint(capsule.transform.position).y - elevator.Rig.DeckHeight;
                Assert.That(height, Is.InRange(-.05f, .6f), $"{spec.Id} stands on the deck");
                Assert.AreEqual(required > 0 ? StageCapsule.ScaleFor(required) : 1, capsule.transform.localScale.y, .001f, $"{spec.Id} is as large as the stage asks");
            }
        }

        /// <summary>#531: nothing under the cannon is protected, also not the ground round its core anchor.</summary>
        [UnityTest]
        public IEnumerator TheGroundUnderTheTowerIsMinedLikeAnyOther()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var planet = miner.Planet;
            // A cell right under the tower axis, three metres below the original surface.
            Vector3 inside = elevator.transform.TransformPoint(new Vector3(.5f, -3, .5f));
            var cell = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(inside));
            Assert.IsFalse(miner.IsFoundation(cell), "The ground under the tower is not protected");
            Assert.AreNotEqual(MaterialId.None, planet.Data.MaterialAt(cell));
            var removed = new List<Vector3Int>();
            DrillStroke.Cut(planet, miner.Inventory, cell, planet.transform.InverseTransformDirection(-elevator.transform.up),
                DrillProfile.Bowl, 3, miner.IsFoundation, removed);
            // The bowl lies ahead of the contact along the stroke: it cuts under the tower, where it was refused before.
            Assert.Greater(removed.Count, 0, "A stroke under the tower cuts");
            foreach (var c in removed)
            {
                Vector3 at = elevator.transform.InverseTransformPoint(planet.transform.TransformPoint((Vector3)c + Vector3.one * .5f));
                Assert.Less(new Vector2(at.x, at.z).magnitude, elevator.PlatformRadius, $"cell {c} lies under the platform");
            }

            // The whole column round the core anchor, from the slab down: every cell is open to mining, and an
            // excavation through the miner's own gate leaves nothing standing there.
            var rig = elevator.Rig;
            float radius = rig.KeepoutRadius + 1, depth = 12;
            var low = Vector3Int.one * int.MaxValue;
            var high = Vector3Int.one * int.MinValue;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? -radius : radius, (corner & 2) == 0 ? rig.SlabBottom - depth : rig.SlabBottom + 1,
                    (corner & 4) == 0 ? -radius : radius);
                var c = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(elevator.transform.TransformPoint(local)));
                low = Vector3Int.Min(low, c);
                high = Vector3Int.Max(high, c);
            }
            var pack = new HarvestInventory(400000 * GameDriver.Unit);
            int stood = 0, left = 0;
            var column = new List<Vector3Int>();
            for (int x = low.x; x <= high.x; x++)
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
            {
                var c = new Vector3Int(x, y, z);
                Vector3 local = elevator.transform.InverseTransformPoint(planet.transform.TransformPoint((Vector3)c + Vector3.one * .5f));
                if (new Vector2(local.x, local.z).magnitude > radius || local.y > rig.SlabBottom + 1 || local.y < rig.SlabBottom - depth) continue;
                Assert.IsFalse(miner.IsFoundation(c), $"cell {c} under the tower is protected");
                if (!planet.Data.IsSolid(c) || planet.Data.IsHeart(c)) continue;
                stood++;
                column.Add(c);
            }
            Assert.Greater(stood, 200, "ground stood under the tower");
            var gate = CellGate.Unrestricted(miner.IsFoundation);
            using (planet.Batch())
                foreach (var c in column)
                    if (gate.Check(planet.Data, c) == Access.Allowed) planet.TryMine(pack, c, out _);
            foreach (var c in column) if (planet.Data.IsSolid(c)) left++;
            Assert.AreEqual(0, left, "nothing is left standing under the tower");
            if (miner.PadOnDeck) Assert.AreEqual(0, miner.ProtectedSolidCells, "with the teleporter on the deck nothing on the planet is protected");

            // What stands there now is the cannon's own core anchor: solid for bodies, open to the aim of tools.
            var shaft = rig.Model.Find(EarthElevator.AnchorColliderName);
            Assert.NotNull(shaft, "the core anchor has a body");
            Assert.AreEqual(Planets.Placement.PhysicsLayers.Structure, shaft.gameObject.layer);
            Vector3 beside = elevator.transform.TransformPoint(new Vector3(rig.KeepoutRadius + 4, rig.SlabBottom - 3, 0));
            Vector3 axis = elevator.transform.TransformPoint(new Vector3(0, rig.SlabBottom - 3, 0));
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(beside, (axis - beside).normalized, out var hit, 20, 1 << shaft.gameObject.layer) &&
                hit.collider.transform == shaft, "a body runs into the anchor");
            Assert.IsFalse(Physics.Raycast(beside, (axis - beside).normalized, out hit, rig.KeepoutRadius + 3.5f,
                Planets.Placement.PhysicsLayers.InteractionMask) && hit.collider.transform == shaft, "tools aim through it");
        }

        [UnityTest]
        public IEnumerator TheFullBarrelNeverReachesTheStationOrbit()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            Assert.AreEqual(EarthElevator.InitialSegments, rig.BuiltSegments);
            for (int count = EarthElevator.InitialSegments + 1; count <= SpaceElevatorRig.SegmentCount; count++)
            {
                float before = rig.CrownTop;
                rig.SetBuilt(count);
                Assert.AreEqual(rig.SegmentHeight, rig.CrownTop - before, .05f, $"Segment {count} raises the muzzle");
            }
            Vector3 top = elevator.MuzzlePoint;
            Vector3 bottom = elevator.transform.position;
            float closest = float.MaxValue;
            for (int i = 0; i < 720; i++)
            {
                Vector3 station = miner.Hub.PoseAt(i / 720f).position;
                Vector3 segment = top - bottom;
                float t = Mathf.Clamp01(Vector3.Dot(station - bottom, segment) / segment.sqrMagnitude);
                closest = Mathf.Min(closest, Vector3.Distance(station, bottom + segment * t));
            }
            // Station deck radius 7.9 m plus dome: keep at least 20 m between the muzzle and the station centre.
            Assert.Greater(closest, 20, $"Closest approach {closest:F1} m (muzzle {Vector3.Distance(top, miner.Planet.transform.position):F1} m from the centre)");
        }
    }
}
