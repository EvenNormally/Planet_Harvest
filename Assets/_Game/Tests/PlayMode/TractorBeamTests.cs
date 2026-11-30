using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    public class TractorBeamTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>
        /// Aimed ground point near an offset beside the elevator (local) where the given kind may stand by the ground
        /// rules alone (chain rules are what the test checks).
        /// </summary>
        private static Vector3 Ground(EarthMining miner, Vector3 offset, Planets.Placement.PlaceableKind kind = Planets.Placement.PlaceableKind.TractorMast)
        {
            var dock = miner.Elevator.transform;
            var placement = miner.Placement;
            for (float ring = 0; ring <= 3; ring += .75f)
            for (int i = 0; i < (ring == 0 ? 1 : 8); i++)
            {
                float angle = i * Mathf.PI / 4;
                Vector3 probe = dock.position + dock.TransformDirection(offset + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring);
                Vector3 up = (probe - miner.Planet.transform.position).normalized;
                if (!Physics.Raycast(probe + up * 12, -up, out var hit, 30, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore))
                    continue;
                if (placement.Evaluate(placement.Request(kind, hit.point, 0, hit.normal)).Valid) return hit.point;
            }
            Assert.Fail($"No valid {kind} site near {offset}");
            return default;
        }

        private static void AimBuildPreview(EarthMining miner, Vector3 eye, Vector3 direction, out Vector3 target, out Vector3 normal)
        {
            var view = miner.GetComponentInChildren<Camera>().transform;
            var previous = new Pose(view.position, view.rotation);
            try
            {
                view.SetPositionAndRotation(eye, Quaternion.LookRotation(direction, miner.Elevator.transform.forward));
                miner.Planner.Toggle(BuildChoice.Beam);
                miner.Planner.Refresh();
                if (!miner.Planner.HasTarget && Physics.Raycast(eye, direction, out var obstacle, EarthMining.BuildReach, ~(1 << 2)))
                    Assert.Fail($"Aim hit {obstacle.collider.name} at {obstacle.distance:F1} m.");
                Assert.IsTrue(miner.Planner.HasTarget);
                Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
                target = miner.Planner.Target;
                normal = miner.Planner.TargetNormal;
            }
            finally
            {
                miner.Planner.Cancel();
                view.SetPositionAndRotation(previous.position, previous.rotation);
            }
        }

        // Earn the unlock and credits with real terrain so the save balance holds.
        private static void UnlockBeams(EarthMining miner)
        {
            var freight = miner.Elevator.Freight;
            foreach (var (type, volume) in new[] { (MaterialId.Soil, 20L), (MaterialId.Stone, 12L), (MaterialId.Stone, 12L) })
            {
                EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, type, volume);
                freight.Load(miner.Inventory, type);
                if (freight.Container(type).Amount > 0) freight.Ship(type);
                freight.Advance(EarthFreight.LegSeconds * 2);
            }
            Assert.AreEqual(1, freight.CompletedContracts);
        }

        [UnityTest]
        public IEnumerator AirPlacedMastLandsAndFallsAgainWhenItsGroundIsMined()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var hopper = Ground(miner, new Vector3(17, 0, 4), Planets.Placement.PlaceableKind.BeamHopper);
            Assert.IsFalse(beams.Plan(hopper, inAir: true).Valid);
            UnlockBeams(miner);
            Assert.IsTrue(beams.TryBuild(hopper, freight, out var reason), reason);
            var ground = Ground(miner, new Vector3(20, 0, 4));
            var up = (ground - miner.Planet.transform.position).normalized;
            var eye = ground + up * 1.6f;
            AimBuildPreview(miner, eye, up, out var air, out var airNormal);
            Assert.AreEqual(Vector3.zero, airNormal, "Aiming into free space previews an airborne mast.");
            Assert.IsTrue(beams.TryBuild(air, freight, out reason, viewer: eye, reach: EarthMining.BuildReach, inAir: true), reason);
            Assert.Less(Vector3.Distance(air, beams.LastFoot), .01f);
            yield return new WaitForSeconds(1.2f);
            var landed = beams.LastFoot;
            Assert.That(Vector3.Dot(landed - ground, up), Is.InRange(-.4f, .6f));
            yield return new WaitForSeconds(.3f);
            Assert.Less(Vector3.Distance(landed, beams.LastFoot), .02f);
            var centre = Vector3Int.FloorToInt(miner.Placement.ToLocal(landed - up));
            var pack = new HarvestInventory(200 * Unit);
            using (miner.Planet.Batch())
            {
                for (int x = -2; x <= 2; x++)
                for (int y = -2; y <= 2; y++)
                for (int z = -2; z <= 2; z++)
                {
                    var cell = centre + new Vector3Int(x, y, z);
                    if (!miner.IsFoundation(cell)) miner.Planet.TryMine(pack, cell, out _);
                }
            }
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(Vector3.Dot(landed - beams.LastFoot, up), 1f);
            var saved = beams.Capture();
            Assert.AreEqual(1, saved.chain.segments);
            Assert.Less(Vector3.Distance(miner.Placement.ToWorld(saved.nodes[1]), beams.LastFoot), .01f);
        }

        [UnityTest]
        public IEnumerator MastChainCarriesMinedStoneIntoTheElevatorAndSurvivesSaveLoad()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var freight = miner.Elevator.Freight;
            var beams = miner.Beams;
            Assert.IsFalse(beams.TryBuild(Ground(miner, new Vector3(17, 0, 4), Planets.Placement.PlaceableKind.BeamHopper), freight, out var locked));
            Assert.AreEqual(UI.Localization.Text("place.locked"), locked);

            UnlockBeams(miner);
            long credits = freight.Credits;
            Assert.IsTrue(beams.TryBuild(Ground(miner, new Vector3(17, 0, 4), Planets.Placement.PlaceableKind.BeamHopper), freight, out var reason), reason);
            Assert.IsFalse(beams.TryBuild(Ground(miner, new Vector3(17, 0, -22)), freight, out reason), "Out of range.");
            var dockUp = miner.Elevator.transform.up;
            var lane = Vector3.ProjectOnPlane(beams.IntakePoint - miner.Elevator.transform.position, dockUp).normalized;
            var eye = beams.IntakePoint + dockUp * 1.8f + lane * 2;
            AimBuildPreview(miner, eye, beams.IntakePoint - eye, out var site, out var normal);
            Assert.IsTrue(beams.TryBuild(site, freight, out reason, normal: normal, viewer: eye, reach: EarthMining.BuildReach), reason);
            Assert.AreEqual(credits - beams.Settings.HopperPrice - beams.Settings.MastPrice, freight.Credits);
            Assert.IsTrue(beams.Connected, "The mast next to the elevator links to the intake.");
            yield return null;
            Assert.IsNotNull(Object.FindFirstObjectByType<BeamHopper>());

            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 5);
            Assert.AreEqual(5 * Unit, beams.LoadHopper(miner.Inventory));
            yield return new WaitForSeconds(beams.Settings.StepSeconds * 3.2f);
            Assert.Greater(beams.Chain.LumpCount, 0, "Lumps float in the beam.");
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual("Expedition gespeichert", miner.Crew.Status);
                var saved = beams.Capture();
                long savedBin = freight.Container(MaterialId.Stone).Amount;
                yield return new WaitForSeconds(beams.Settings.StepSeconds * 12);
                Assert.AreEqual(5 * Unit, freight.Container(MaterialId.Stone).Amount, "All five lumps reached the stone container.");
                Assert.AreEqual(0, beams.Chain.LumpCount);

                miner.Crew.Load(path);
                Assert.AreEqual("Expedition geladen", miner.Crew.Status);
                Assert.AreEqual(1, beams.MastCount);
                Assert.AreEqual(BeamChain.Holding(saved.chain, MaterialId.Stone), beams.Chain.Lane.Amount + beams.Chain.Hopper.Amount);
                Assert.AreEqual(savedBin, freight.Container(MaterialId.Stone).Amount);
                yield return new WaitForSeconds(beams.Settings.StepSeconds * 12);
                Assert.AreEqual(5 * Unit, freight.Container(MaterialId.Stone).Amount, "After loading, delivery completes exactly once.");

                long before = freight.Credits;
                Assert.IsTrue(beams.TryRemoveLast(freight));
                Assert.AreEqual(before + beams.Settings.MastPrice, freight.Credits);
                Assert.IsFalse(beams.Connected);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
