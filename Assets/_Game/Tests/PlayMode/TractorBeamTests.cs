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

        private static void AimBuildPreview(EarthMining miner, BeamLine line, Vector3 eye, Vector3 direction, out Vector3 target, out Vector3 normal) =>
            AimBuildPreview(miner, line, eye, direction, out target, out normal, out _);

        /// <summary>The mast tool goes on with <paramref name="line"/> and previews its next mast; putting it away closes the chain.</summary>
        private static void AimBuildPreview(EarthMining miner, BeamLine line, Vector3 eye, Vector3 direction, out Vector3 target, out Vector3 normal, out int port)
        {
            var view = miner.GetComponentInChildren<Camera>().transform;
            var previous = new Pose(view.position, view.rotation);
            try
            {
                view.SetPositionAndRotation(eye, Quaternion.LookRotation(direction, miner.Elevator.transform.forward));
                // Planner: the tool continues a chosen chain: its next mast in the air, or in front of an aimed port.
                miner.Planner.Toggle(BuildChoice.Beam);
                Assert.IsTrue(miner.Planner.ContinueChain(line), miner.BuildMessage);
                miner.Planner.Refresh();
                if (!miner.Planner.HasTarget && Physics.Raycast(eye, direction, out var obstacle, EarthMining.BuildReach, ~(1 << 2)))
                    Assert.Fail($"Aim hit {obstacle.collider.name} at {obstacle.distance:F1} m.");
                Assert.IsTrue(miner.Planner.HasTarget);
                Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
                target = miner.Planner.Target;
                normal = miner.Planner.TargetNormal;
                port = miner.Planner.AimedPort;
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
            CannonDriver.Harvest(miner);
            // Stone beyond the stage is sold on the spot and pays for the first masts.
            CannonDriver.Sell(miner, MaterialId.Stone, 12);
            CannonDriver.Settle(freight);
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
            var hopper = Ground(miner, new Vector3(26, 0, -8), Planets.Placement.PlaceableKind.BeamHopper);
            Assert.IsFalse(beams.Plan(hopper, inAir: true).Valid);
            UnlockBeams(miner);
            Assert.IsTrue(beams.TryBuild(hopper, freight, out var reason), reason);
            var line = beams.Active;
            var ground = Ground(miner, new Vector3(30, 0, -8));
            var up = (ground - miner.Planet.transform.position).normalized;
            var eye = ground + up * 1.6f;
            AimBuildPreview(miner, line, eye, up, out var air, out var airNormal);
            Assert.AreEqual(Vector3.zero, airNormal, "Aiming into free space previews an airborne mast.");
            // The preview was put away, which ends the chain: it is chosen again for its next mast.
            Assert.IsTrue(beams.TrySelect(line), "The unfinished chain can be chosen again");
            Assert.IsTrue(beams.TryBuild(air, freight, out reason, viewer: eye, reach: EarthMining.BuildReach, inAir: true, part: BeamPart.Mast), reason);
            Assert.AreSame(line, beams.Active, "The mast extends the chain");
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
            Assert.AreEqual(1, saved.lines.Length);
            Assert.AreEqual(1, saved.lines[0].chain.segments);
            Assert.Less(Vector3.Distance(miner.Placement.ToWorld(saved.lines[0].nodes[1]), beams.LastFoot), .01f);
        }

        /// <summary>Elevator-local point <paramref name="distance"/> metres beyond a port, straight away from the tower.</summary>
        private static Vector3 BeyondPort(EarthMining miner, int port, float distance)
        {
            var dock = miner.Elevator.transform;
            Vector3 local = dock.InverseTransformPoint(miner.Beams.PortPoint(port));
            Vector3 flat = new Vector3(local.x, 0, local.z);
            return flat + flat.normalized * distance;
        }

        /// <summary>
        /// Builds a chain like a player: hopper about 30 m out, masts every 7 m towards the port, then the last mast by
        /// aiming at the port (the preview snaps onto a free site in front of it). Returns the chain.
        /// </summary>
        private static BeamLine BuildChainToPort(EarthMining miner, int port)
        {
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            Assert.IsNull(beams.Active, "A new chain starts with a hopper");
            Assert.IsTrue(beams.TryBuild(Ground(miner, BeyondPort(miner, port, 30), Planets.Placement.PlaceableKind.BeamHopper), freight, out var reason), reason);
            var line = beams.Active;
            foreach (float distance in new[] { 23f, 16.5f, 10f })
                Assert.IsTrue(beams.TryBuild(Ground(miner, BeyondPort(miner, port, distance)), freight, out reason), $"Mast at {distance} m: {reason}");
            Assert.AreEqual(0, line.Port, "Nothing links by itself");
            Assert.AreEqual("build.portDistance", beams.TargetProblem(line, port, 0, out _), "Not yet in port range");
            Vector3 foot = beams.LastFoot;
            Vector3 up = (foot - miner.Planet.transform.position).normalized;
            Vector3 eye = foot + up * 1.8f;
            Physics.Raycast(eye, beams.PortPoint(port) - eye, out var first, 30, ~(1 << 2), QueryTriggerInteraction.Ignore);
            AimBuildPreview(miner, line, eye, beams.PortPoint(port) - eye, out var site, out var normal, out int aimed);
            Assert.AreEqual(port, aimed, $"The preview names the aimed port (ray hit {(first.collider ? first.collider.name : "nothing")} at {first.distance:F1} m)");
            Assert.AreEqual(0, line.Port, "The preview links nothing");
            // The preview was put away, which ends the chain: it is chosen again for its last mast.
            Assert.IsTrue(beams.TrySelect(line), "The unfinished chain can be chosen again");
            Assert.IsTrue(beams.TryBuild(site, freight, out reason, normal: normal, viewer: eye, reach: EarthMining.BuildReach, aimedPort: port,
                part: BeamPart.Mast), reason);
            Assert.AreEqual(port, line.Port, "Linked to the aimed port");
            Assert.IsTrue(beams.IsConnected(line));
            Assert.IsNull(beams.Active, "The next build starts a new chain");
            return line;
        }

        [UnityTest]
        public IEnumerator TwoChainsFeedTheStoneAndIronPortsAndSurviveSaveLoad()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var freight = miner.Elevator.Freight;
            var beams = miner.Beams;
            Assert.IsFalse(beams.TryBuild(Ground(miner, new Vector3(32, 0, -20), Planets.Placement.PlaceableKind.BeamHopper), freight, out var locked));
            Assert.AreEqual(UI.Localization.Text("place.locked"), locked);
            UnlockBeams(miner);
            // Credits for two chains (test shortcut; the balance check ignores credits).
            typeof(EarthFreight).GetMethod("Refund", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(freight, new object[] { 1000 });
            var program = freight.Program;
            int stonePort = program.IndexOf(MaterialId.Stone) + 1, ironPort = program.IndexOf(MaterialId.IronOre) + 1;
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre), "The second contract unlocks iron");
            yield return null; // the iron port appears with the unlock
            var stone = BuildChainToPort(miner, stonePort);
            var iron = BuildChainToPort(miner, ironPort);
            Assert.AreEqual(2, beams.Lines.Count);
            Assert.AreEqual("build.portFull", beams.PortProblem(null, stonePort), "One chain per port at the first logistics tier");
            yield return null;

            // The hopper filter follows the port: iron is refused at the stone hopper and the other way round.
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 5);
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.IronOre, 2);
            Assert.AreEqual(5 * Unit, beams.LoadHopper(miner.Inventory, stone), "Only stone enters the stone hopper");
            Assert.AreEqual(2 * Unit, miner.Inventory.AmountOf(MaterialId.IronOre), "Iron stays in the backpack");
            Assert.AreEqual(2 * Unit, beams.LoadHopper(miner.Inventory, iron));
            Assert.AreEqual(0, miner.Inventory.Amount);
            long stoneBefore = CannonDriver.Arrived(freight, MaterialId.Stone), ironBefore = CannonDriver.Arrived(freight, MaterialId.IronOre);
            long stoneWaiting = freight.StageLoad(MaterialId.Stone), ironWaiting = freight.StageLoad(MaterialId.IronOre);
            yield return new WaitForSeconds(beams.Settings.StepSeconds * 3.2f);
            Assert.Greater(stone.Chain.LumpCount + iron.Chain.LumpCount, 0, "Lumps float in the beams.");
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                yield return new WaitForSeconds(beams.Settings.StepSeconds * 30);
                Assert.AreEqual(2 * Unit, CannonDriver.Arrived(freight, MaterialId.IronOre) - ironBefore, "Both iron lumps reached the cannon");
                Assert.AreEqual(5 * Unit, CannonDriver.Arrived(freight, MaterialId.Stone) - stoneBefore, "All five stone lumps reached the cannon");
                // The second stage (iron 4, stone 12) keeps both in its containers: nothing is sold past it.
                Assert.AreEqual(2 * Unit, freight.StageLoad(MaterialId.IronOre) - ironWaiting, "Beam ports fill the stage container");
                Assert.AreEqual(5 * Unit, freight.StageLoad(MaterialId.Stone) - stoneWaiting, "Beam ports fill the stage container");

                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(2, beams.Lines.Count);
                Assert.AreEqual(stonePort, beams.Lines[0].Port);
                Assert.AreEqual(ironPort, beams.Lines[1].Port);
                Assert.IsTrue(beams.IsConnected(beams.Lines[0]) && beams.IsConnected(beams.Lines[1]));
                yield return new WaitForSeconds(beams.Settings.StepSeconds * 30);
                Assert.AreEqual(0, beams.Lines[0].Chain.LumpCount + beams.Lines[1].Chain.LumpCount, "Delivery completes exactly once after loading");

                // Removing the last mast of the newest chain disconnects it; it becomes the chain under construction.
                long before = freight.Credits;
                Assert.IsTrue(beams.TryRemoveLast(freight));
                Assert.AreEqual(before + beams.Settings.MastPrice, freight.Credits);
                Assert.AreSame(beams.Lines[1], beams.Active);
                Assert.IsFalse(beams.IsConnected(beams.Lines[1]));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
