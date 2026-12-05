using NUnit.Framework;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>B-04: the rule that frees a player buried in solid voxels.</summary>
    public class StuckRuleTests
    {
        private const float Planet = 100, Heart = 10;

        // A ball planet: solid up to radius 100 (metres from the centre), air above.
        private static bool Ball(Vector3 p) => p.magnitude <= Planet;

        [Test]
        public void APlayerOnTheSurfaceIsFree()
        {
            int buried = 0;
            var centre = new Vector3(0, Planet + 1.2f, 0);
            Assert.AreEqual(StuckRule.Verdict.Free, StuckRule.Check(centre, Planet, Heart, Ball, ref buried, out _));
            Assert.AreEqual(0, buried);
        }

        [Test]
        public void ABuriedPlayerWaitsOneCheckThenClimbsRadiallyToTheSurface()
        {
            int buried = 0;
            var centre = new Vector3(30, 0, 40).normalized * (Planet - 6);
            Assert.AreEqual(StuckRule.Verdict.Buried, StuckRule.Check(centre, Planet, Heart, Ball, ref buried, out _));
            Assert.AreEqual(1, buried);
            Assert.AreEqual(StuckRule.Verdict.Climb, StuckRule.Check(centre, Planet, Heart, Ball, ref buried, out var free));
            Assert.AreEqual(0, buried);
            Assert.Greater(free.magnitude, Planet, "Body centre above the rock");
            Assert.Less(free.magnitude, Planet + 1.5f, "On the surface, not thrown into the sky");
            Assert.Greater(Vector3.Dot(free.normalized, centre.normalized), .9999f, "Radially up (gravity is radial, never world y)");
        }

        [Test]
        public void AHeadInTheRockAloneIsNoReasonToMove()
        {
            int buried = 0;
            // Low ceiling: everything solid above 101.5 m except the body centre.
            bool Ceiling(Vector3 p) => p.magnitude <= Planet || p.magnitude > 101.6f;
            var centre = new Vector3(0, 0, Planet + 1.1f);
            Assert.AreEqual(StuckRule.Verdict.Free, StuckRule.Check(centre, Planet, Heart, Ceiling, ref buried, out _));
            Assert.AreEqual(StuckRule.Verdict.Free, StuckRule.Check(centre, Planet, Heart, Ceiling, ref buried, out _));
        }

        [Test]
        public void AFreeCheckResetsTheCount()
        {
            int buried = 0;
            var deep = new Vector3(0, Planet - 5, 0);
            StuckRule.Check(deep, Planet, Heart, Ball, ref buried, out _);
            StuckRule.Check(new Vector3(0, Planet + 1.2f, 0), Planet, Heart, Ball, ref buried, out _);
            Assert.AreEqual(StuckRule.Verdict.Buried, StuckRule.Check(deep, Planet, Heart, Ball, ref buried, out _));
        }

        [Test]
        public void TooDeepForTheClimbReturnsToTheBase()
        {
            int buried = 0;
            var deep = new Vector3(0, 0, Planet - StuckRule.MaxClimb - 5);
            StuckRule.Check(deep, Planet, Heart, Ball, ref buried, out _);
            Assert.AreEqual(StuckRule.Verdict.ReturnToBase, StuckRule.Check(deep, Planet, Heart, Ball, ref buried, out _));
        }

        [Test]
        public void InsideTheHeartOrLostInSpaceReturnsToTheBase()
        {
            int buried = 0;
            StuckRule.Check(new Vector3(0, 2, 0), Planet, Heart, Ball, ref buried, out _);
            Assert.AreEqual(StuckRule.Verdict.ReturnToBase, StuckRule.Check(new Vector3(0, 2, 0), Planet, Heart, Ball, ref buried, out _));
            buried = 0;
            Assert.AreEqual(StuckRule.Verdict.ReturnToBase,
                StuckRule.Check(new Vector3(0, Planet * 3.5f, 0), Planet, Heart, Ball, ref buried, out _), "Fallen into the void");
            Assert.AreEqual(StuckRule.Verdict.ReturnToBase,
                StuckRule.Check(new Vector3(float.NaN, 0, 0), Planet, Heart, Ball, ref buried, out _));
        }

        [Test]
        public void AClimbStopsBelowAnOverhangInTheFirstCave()
        {
            // Rock up to 100 m with a cave between 90 and 93 m: the player buried at 85 m climbs into the cave.
            bool Cave(Vector3 p) => p.magnitude <= Planet && !(p.magnitude > 90 && p.magnitude < 93);
            Assert.IsTrue(StuckRule.TryClimb(new Vector3(0, 85, 0), Cave, out var free));
            Assert.That(free.magnitude, Is.InRange(90f, 93f));
        }
    }
}
