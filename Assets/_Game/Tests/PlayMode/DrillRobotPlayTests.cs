using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    public class DrillRobotPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>
        /// Fulfils the first <paramref name="contracts"/> contracts through the real mining ledger (real terrain, so the
        /// save balance holds), in pack-sized portions. The precision robot is sold from the third contract on.
        /// </summary>
        internal static void FulfilContracts(EarthMining miner, int contracts)
        {
            var freight = miner.Elevator.Freight;
            var program = freight.Program;
            for (int c = 0; c < contracts && c < program.Contracts.Count; c++)
                foreach (var need in program.Contracts[c].Requirements)
                    for (int guard = 0; guard < 64; guard++)
                    {
                        long missing = need.Volume - freight.Contracts.Progress(need.Material);
                        if (missing <= 0 || freight.CompletedContracts > c) break;
                        long portion = Math.Min((missing + Unit - 1) / Unit, miner.Inventory.Free / Unit);
                        Assert.Greater(portion, 0, "The pack has room for the contract material.");
                        EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, need.Material, portion);
                        while (miner.Inventory.AmountOf(need.Material) > 0)
                        {
                            freight.Load(miner.Inventory, need.Material);
                            freight.Ship(need.Material);
                            freight.Advance(EarthFreight.LegSeconds * 2);
                        }
                    }
            Assert.GreaterOrEqual(freight.CompletedContracts, contracts);
        }

        /// <summary>The planned order of a fleet in the zone under a ground point (what the build mode sends).</summary>
        internal static RobotOrder OrderAt(MiningRobotFleet fleet, VoxelPlanet moon, Vector3 ground)
        {
            var zone = ZoneSnap.Under(fleet.Grid, fleet.Spec, moon.transform.InverseTransformPoint(ground), fleet.PlannedSide);
            return fleet.Planned(in zone);
        }

        /// <summary>Ground on the far side of the planet, away from the base (loads the streamed terrain there first).</summary>
        internal static RaycastHit FarGround(VoxelPlanet moon)
        {
            Vector3 down = moon.transform.TransformDirection(-moon.Earth.SpawnDirection);
            moon.EnsureLoadedAround(moon.transform.position + down * moon.Earth.Radius, 24);
            Assert.IsTrue(Physics.Raycast(moon.transform.position + down * (moon.Earth.Extent + 10), -down, out var ground, moon.Earth.Extent));
            return ground;
        }

        /// <summary>Runs the host's side of a guest's robot message (the packet type is internal to the game).</summary>
        private static void GuestIntent(EarthMining miner, string kind, int index, Vector3 eye, int zone, int depth, int filter,
            Vector3 target = default, Vector3 normal = default)
        {
            var type = typeof(Core.ExpeditionCrew).Assembly.GetType("PlanetHarvest.Core.CrewPacket", true);
            object packet = Activator.CreateInstance(type, true);
            void Set(string field, object value) => type.GetField(field).SetValue(packet, value);
            Set("kind", kind);
            Set("choice", index);
            Set("contact", new Vector3Int(0, (int)RobotFleet.Precision, 0));
            Set("position", eye);
            Set("eye", eye);
            Set("zone", zone);
            Set("depth", depth);
            Set("filter", filter);
            Set("target", miner.Planet.transform.InverseTransformPoint(target));
            Set("normal", miner.Planet.transform.InverseTransformDirection(normal));
            // Since the four-seat crew (#221) the host handles an intent for a crew member: the first seat stands in.
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var members = (Array)typeof(Core.ExpeditionCrew).GetField("members", hidden).GetValue(miner.Crew);
            object member = null;
            foreach (var entry in members) if (entry != null) { member = entry; break; }
            Assert.IsNotNull(member, "a crew seat for the intent");
            typeof(Core.ExpeditionCrew).GetMethod("HandleRobotIntent", hidden).Invoke(miner.Crew, new[] { member, packet });
        }

        [UnityTest]
        public IEnumerator AGuestMovesARobotToAZoneFarFromItsOldStand()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var fleet = miner.Precision;
            var moon = miner.Planet;
            FulfilContracts(miner, fleet.Spec.UnlockAfterContracts);
            var ground = FarGround(moon);
            Assert.IsTrue(fleet.TryPlace(OrderAt(fleet, moon, ground.point), ground.point, out var reason, 0, ground.normal), reason);
            var robot = fleet.Robot(0);

            // A size no robot has (a broken message) is refused and does not break the connection.
            var before = robot.Zone;
            GuestIntent(miner, "robot_config", 0, ground.point + ground.normal * 2, 0, 16, 0);
            Assert.AreEqual(before, robot.Zone);

            Vector3 centre = moon.transform.position, up = (ground.point - centre).normalized;
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            bool moved = false;
            for (int turn = 0; turn < 8 && !moved; turn++)
            {
                Vector3 far = ground.point + Quaternion.AngleAxis(turn * 45, up) * side * 24;
                moon.EnsureLoadedAround(far, 24);
                Vector3 down = (centre - far).normalized;
                if (!Physics.Raycast(far - down * 40, down, out var hit, 100)) continue;
                var order = OrderAt(fleet, moon, hit.point);
                Vector3 eye = hit.point - down * 2;
                if (!fleet.PlanMove(0, in order, hit.point, 0, hit.normal, eye, EarthMining.BuildReach).Valid) continue;
                Assert.Greater(Vector3.Distance(eye, moon.transform.TransformPoint(robot.Stand)), 16);
                GuestIntent(miner, "robot_move", 0, eye, order.Zone.Packed, order.Depth, order.Filter, hit.point, hit.normal);
                Assert.AreEqual(order.Zone, robot.Zone, "the host carries out what the preview allowed");
                moved = true;
            }
            Assert.IsTrue(moved, "a free place 24 m away");
        }

        [UnityTest]
        public IEnumerator RobotDigsOnlyItsZoneRespectsTheBaseAndSurvivesSaveLoad()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var freight = miner.Elevator.Freight;
            var fleet = miner.Precision;
            var moon = miner.Planet;
            // The robot is sold from the third contract on (Plan 3.4).
            FulfilContracts(miner, fleet.Spec.UnlockAfterContracts);
            Assert.IsTrue(fleet.Unlocked);
            Vector3 atBase = miner.Elevator.transform.position + miner.Elevator.transform.forward * 3;
            Assert.IsFalse(fleet.TryPlace(OrderAt(fleet, moon, atBase), atBase, out var reason));
            CollectionAssert.Contains(new[] { UI.Localization.Text("place.protected"), UI.Localization.Text("place.robotBase"),
                UI.Localization.Text("place.blocked") }, reason, "Base zone refuses the robot");

            var ground = FarGround(moon);
            long credits = freight.Credits;
            var before = moon.Data.Removed.ToHashSet();
            var order = OrderAt(fleet, moon, ground.point);
            Assert.IsTrue(fleet.TryPlace(in order, ground.point, out reason, 0, ground.normal), reason);
            Assert.AreEqual(credits - fleet.Spec.Price, freight.Credits);
            Assert.IsFalse(fleet.TryPlace(in order, ground.point, out _, 0, ground.normal), "one robot without a depot");
            var robot = fleet.Robot(0);
            Assert.AreEqual(RobotState.Working, robot.State, "a placed robot starts at once");
            for (float end = Time.time + 15; Time.time < end && robot.Hopper.Amount < 10 * Unit;) yield return null;
            Assert.Greater(robot.Strokes, 0, "The robot cut terrain.");
            var dug = moon.Data.Removed.Where(cell => !before.Contains(cell)).ToArray();
            Assert.GreaterOrEqual(dug.Length, 10);
            foreach (var cell in dug) Assert.IsTrue(fleet.Grid.Contains(in order.Zone, cell), $"{cell} outside the zone");
            Assert.AreEqual(dug.Length * Unit, robot.Hopper.Amount, "Every robot cell is booked in its hopper.");

            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                var saved = robot.Capture();
                long load = robot.Hopper.Amount;
                yield return new WaitForSeconds(2);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(1, fleet.Count);
                robot = fleet.Robot(0);
                Assert.AreEqual((saved.Zone, saved.shell, saved.piece, saved.floor, saved.state),
                    (robot.Zone, robot.Shell, robot.CurrentPiece, robot.Floor, robot.State));
                Assert.AreEqual(load, robot.Hopper.Amount);

                // Its window stops it, hands over the load, and it can be removed for its price.
                var device = DeviceTarget.Robot(RobotFleet.Precision, robot.Id);
                if (robot.State == RobotState.Working) miner.SwitchDevice(device);
                Assert.AreNotEqual(RobotState.Working, robot.State);
                long held = robot.Hopper.Amount, pack = miner.Inventory.Amount;
                miner.TakeFromDevice(device);
                Assert.Greater(miner.Inventory.Amount, pack, "the box goes into the backpack");
                Assert.AreEqual(held + pack, miner.Inventory.Amount + robot.Hopper.Amount, "nothing lost");
                credits = freight.Credits;
                Assert.IsTrue(fleet.TryRemove(0, new HarvestInventory(1000 * Unit)));
                Assert.AreEqual(0, fleet.Count);
                Assert.AreEqual(credits + fleet.Spec.Price, freight.Credits);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
