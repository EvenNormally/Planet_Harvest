using NUnit.Framework;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The rules of climbing rock by hand (#570), on every side of the planet.</summary>
    public class WallClimbTests
    {
        private static readonly Vector3[] Ups = { Vector3.up, Vector3.down, Vector3.right, new Vector3(1, -2, .5f).normalized };

        private static Vector3 Toward(Vector3 up) => Vector3.Cross(up, new Vector3(.3f, .1f, 1)).normalized;

        [Test]
        public void AFaceIsClimbedUpwardsAlongTheRadialUp()
        {
            foreach (var up in Ups)
            {
                Vector3 toward = Toward(up);
                foreach (var wish in new[] { toward, Vector3.zero, -toward })
                {
                    Vector3 v = WallClimb.Velocity(up, toward, wish, false);
                    Assert.AreEqual(WallClimb.Rate, Vector3.Dot(v, up), 1e-4f);
                    Assert.Greater(Vector3.Dot(v, toward), 0, "stays at the rock, whatever the input");
                }
            }
        }

        [Test]
        public void UnderAnOverhangGoingOnLeadsOutwards()
        {
            foreach (var up in Ups)
            {
                Vector3 toward = Toward(up);
                Assert.Less(Vector3.Dot(WallClimb.Velocity(up, toward, toward, true), toward), -1, "walking on");
                Assert.Less(Vector3.Dot(WallClimb.Velocity(up, toward, Vector3.zero, true), toward), -1, "no input");
                Vector3 side = Vector3.Cross(up, toward);
                Assert.Greater(Vector3.Dot(WallClimb.Velocity(up, toward, side, true), side), 1, "steers along the ceiling");
            }
        }

        [Test]
        public void OnlySteepRockIsTakenHoldOfAndOnlyOnPurpose()
        {
            Vector3 up = Vector3.right, toward = Vector3.forward;
            Assert.IsTrue(WallClimb.IsFace(-toward, up, false));
            Assert.IsFalse(WallClimb.IsFace((up - toward).normalized, up, false), "a slope is walked");
            Assert.IsTrue(WallClimb.IsFace((up - toward).normalized, up, true), "the rounded edge still carries a climber");
            Assert.IsFalse(WallClimb.IsFace(up, up, true), "level ground ends the climb");
            Assert.IsTrue(WallClimb.Wants(toward, toward));
            Assert.IsFalse(WallClimb.Wants(Vector3.zero, toward));
            Assert.IsFalse(WallClimb.Wants(-toward, toward));
            Assert.IsFalse(WallClimb.MayGrip(6), "a jump is not cut short");
            Assert.IsTrue(WallClimb.MayGrip(-20), "a fall can be caught");
        }

        [Test]
        public void ThrustersStayFaster() => Assert.Less(WallClimb.Rate, MovementBoost.ThrustClimbRate(1));
    }
}
