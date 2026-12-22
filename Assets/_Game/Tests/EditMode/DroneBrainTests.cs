using NUnit.Framework;
using PlanetHarvest.Drones;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Drone motion (radial, great circle, no world Y), approach checks, waits and the per-drone state machine.</summary>
    public class DroneBrainTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private static readonly Vector3Int Min = new Vector3Int(6, 6, 6), Max = new Vector3Int(9, 9, 9);

        /// <summary>Every sight line is blocked.</summary>
        private sealed class WalledWorld : IDroneWorld
        {
            public int Checks;
            public float HighestTerrain(Vector3 from, Vector3 to) => 20f;

            public bool LineClear(Vector3 from, Vector3 to)
            {
                Checks++;
                return false;
            }
        }

        /// <summary>Blocks only the straight descent from above.</summary>
        private sealed class RoofWorld : IDroneWorld
        {
            public float HighestTerrain(Vector3 from, Vector3 to) => 20f;

            public bool LineClear(Vector3 from, Vector3 to)
            {
                Vector3 direction = (from - to).normalized;
                return Vector3.Dot(direction, to.normalized) < .999f;
            }
        }

        [Test]
        public void ClimbIsRadial()
        {
            var position = new Vector3(3, 4, 12);
            Vector3 up = position.normalized;
            for (int i = 0; i < 100 && !DroneFlight.Climb(ref position, 30, 1); i++)
                Assert.Greater(Vector3.Dot(position.normalized, up), .99999f);
            Assert.AreEqual(30f, position.magnitude, 1e-3f);
            Assert.Greater(Vector3.Dot(position.normalized, up), .99999f);
        }

        [Test]
        public void CruiseFollowsTheGreatCircleAtConstantRadius()
        {
            // A route in the x/y plane: world Y is just another axis, the drone stays in the plane through the centre.
            var position = new Vector3(25, 0, 0);
            var goal = new Vector3(0, -40, 0);
            bool above = false;
            float travelled = 0;
            for (int i = 0; i < 200 && !above; i++)
            {
                var before = position;
                above = DroneFlight.Cruise(ref position, goal, 25, 1);
                travelled += (position - before).magnitude;
                Assert.AreEqual(25f, position.magnitude, 1e-3f);
                Assert.AreEqual(0f, position.z, 1e-4f);
            }
            Assert.IsTrue(above);
            Assert.Less((position - new Vector3(0, -25, 0)).magnitude, .06f);
            Assert.AreEqual(Mathf.PI * 25 / 2, travelled, .5f, "quarter circle, not a chord");
        }

        [Test]
        public void CruiseArrivesFromJustOffTheGoal()
        {
            // 3 mrad off at 26.7 m (8 cm): Vector3.RotateTowards counts this as "same direction" and never moved on.
            var goal = new Vector3(6, 0, 26);
            float radius = goal.magnitude;
            var position = Quaternion.AngleAxis(.003f * Mathf.Rad2Deg, Vector3.up) * goal;
            Assert.Greater((position - goal).magnitude, DroneSettings.Arrival);
            Assert.IsTrue(DroneFlight.Cruise(ref position, goal, radius, 1));
            Assert.Less((position - goal).magnitude, 1e-3f);

            var opposite = new Vector3(0, 0, -radius);
            Assert.IsFalse(DroneFlight.Cruise(ref opposite, new Vector3(0, 0, radius), radius, 1));
            Assert.AreEqual(radius, opposite.magnitude, 1e-3f);
            Assert.Less(opposite.z, -radius + .1f, "antipodal goal: the drone starts moving along some great circle");
            Assert.Greater(new Vector2(opposite.x, opposite.y).magnitude, .5f);
        }

        [Test]
        public void CruiseAltitudeIsTenMetresAboveTheHighestTerrain()
        {
            Assert.AreEqual(40f, DroneFlight.CruiseRadius(30, Vector3.right * 22, Vector3.up * 22), 1e-5f);
            Assert.AreEqual(35f, DroneFlight.CruiseRadius(20, Vector3.right * 35, Vector3.up * 22), 1e-5f,
                "never below the start");
            Assert.AreEqual(DroneSettings.CruiseClearance, 10f);
        }

        [Test]
        public void ApproachesStartFromAboveAndNeverDependOnWorldAxes()
        {
            var hover = new Vector3(0, 0, -23);
            var home = new Vector3(20, 0, -10);
            Vector3 up = hover.normalized;
            Assert.Greater(Vector3.Dot(DroneFlight.ApproachDirection(hover, home, 0), up), .9999f, "first: straight from above");
            for (int i = 0; i < DroneSettings.ApproachDirections; i++)
            {
                Vector3 direction = DroneFlight.ApproachDirection(hover, home, i);
                Assert.AreEqual(1f, direction.magnitude, 1e-4f);
                Assert.Greater(Vector3.Dot(direction, up), .2f, $"direction {i} leaves upwards");
                for (int j = 0; j < i; j++)
                    Assert.Less(Vector3.Dot(direction, DroneFlight.ApproachDirection(hover, home, j)), .999f, "six different directions");
            }
            Vector3 point = DroneFlight.ApproachPoint(hover, up, 33);
            Assert.AreEqual(33f, point.magnitude, 1e-3f, "the vertical approach starts at cruise height");
        }

        [Test]
        public void ChooseApproachSkipsBlockedDirections()
        {
            var hover = new Vector3(0, 23, 0);
            Assert.AreEqual(0, DroneFlight.ChooseApproach(null, hover, Vector3.right * 25, 33, out _));
            Assert.AreEqual(1, DroneFlight.ChooseApproach(new RoofWorld(), hover, Vector3.right * 25, 33, out var approach));
            Assert.Less(Vector3.Dot((approach - hover).normalized, hover.normalized), .99f);
            var walls = new WalledWorld();
            Assert.AreEqual(-1, DroneFlight.ChooseApproach(walls, hover, Vector3.right * 25, 33, out _));
            Assert.AreEqual(DroneSettings.ApproachDirections, walls.Checks, "one check per direction (the first leg already fails)");
        }

        [Test]
        public void UnreachableWaitDoublesUpToTenMinutes()
        {
            Assert.AreEqual(60f, DroneSettings.UnreachableWait(1));
            Assert.AreEqual(120f, DroneSettings.UnreachableWait(2));
            Assert.AreEqual(240f, DroneSettings.UnreachableWait(3));
            Assert.AreEqual(480f, DroneSettings.UnreachableWait(4));
            Assert.AreEqual(600f, DroneSettings.UnreachableWait(5));
            Assert.AreEqual(600f, DroneSettings.UnreachableWait(40));
        }

        [Test]
        public void ReservationSlotsAndRates()
        {
            Assert.AreEqual(1, DroneSettings.Slots(0));
            Assert.AreEqual(1, DroneSettings.Slots(1));
            Assert.AreEqual(1, DroneSettings.Slots(500));
            Assert.AreEqual(2, DroneSettings.Slots(501));
            Assert.AreEqual(3, DroneSettings.Slots(1001));
            Assert.AreEqual(3 * Unit / 4, DroneSettings.TransferPerTick(0), "twice the cutting pace, per 0.25-s tick");
            Assert.AreEqual(3, DroneSettings.Hardness(0));
            Assert.AreEqual(6, DroneSettings.DronesPerHangar(2));
            Assert.IsTrue(float.IsPositiveInfinity(DroneSettings.SearchRadius(2)));
            Assert.AreEqual("drone.state.backlog", DroneSettings.StateKey(DroneState.Backlog));
        }

        [Test]
        public void BlockedDescentLocksTheTargetAndDoublesTheWait()
        {
            var world = new WalledWorld();
            var rig = new DroneRig(null, world);
            var island = rig.Island(Min, Max);
            DroneLock entry = default;
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet.TryGetLock(DroneTargetKind.Island, island.Id, out entry), 30));
            Assert.AreEqual(DroneLockReason.Unreachable, entry.Reason);
            Assert.AreEqual(1, entry.Failures);
            Assert.AreEqual(60f, rig.Fleet.LockRemaining(DroneTargetKind.Island, island.Id, rig.Now), .3f);
            Assert.AreEqual(0, rig.DroneCells, "no descent, no cut");
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Idle && rig.Fleet[1].State == DroneState.Idle, 30));
            Assert.IsTrue(rig.Fleet.IsLocked(DroneTargetKind.Island, island.Id, rig.Now, 0));

            Assert.IsTrue(rig.RunUntil(() => rig.Fleet.TryGetLock(DroneTargetKind.Island, island.Id, out entry) && entry.Failures == 2, 90));
            Assert.AreEqual(120f, rig.Fleet.LockRemaining(DroneTargetKind.Island, island.Id, rig.Now), .3f, "second failure: twice the wait");
            Assert.AreEqual(0, rig.DroneCells);
            Assert.AreEqual("drone.lock.unreachable", DroneSettings.LockKey(entry.Reason));
        }

        [Test]
        public void AFullBufferWithoutAnIntakeMeansBacklogWithoutCutting()
        {
            var rig = new DroneRig();
            rig.ConnectIntake(false);
            rig.Island(Min, Max);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Backlog, 200), "the buffer runs full");
            Assert.AreEqual(30, rig.DroneCells, "level 1 buffer: 30 m³");
            Assert.AreEqual(30 * Unit, rig.Fleet[0].Buffer.Amount);
            Assert.IsTrue(rig.Fleet[0].Job.Paused);
            int removed = rig.Data.RemovedCount;
            for (int i = 0; i < 200; i++) rig.Tick(.1f);
            Assert.AreEqual(DroneState.Backlog, rig.Fleet[0].State);
            Assert.AreEqual(30, rig.DroneCells, "no cutting while the buffer is full");
            Assert.AreEqual(removed, rig.Data.RemovedCount);
            Assert.AreEqual(rig.DroneCells * Unit, rig.DroneBooked);

            rig.ConnectIntake(true);
            Assert.IsTrue(rig.RunUntil(() => rig.DroneCells > 30, 60), "the buffer empties into the cannon: the cut goes on");
            Assert.AreEqual(rig.DroneCells * Unit, rig.DroneBooked);
        }
    }
}
