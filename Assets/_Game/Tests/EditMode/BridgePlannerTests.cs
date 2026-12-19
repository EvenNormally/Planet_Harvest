using System;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Bug 1 of the alien order (Docs/Reports/BUGS_2026-12-02.md, B-01): the elevator bridge glitched into the ground
    /// when the platform sank. The planner is pure; the terrain here is a sphere around the planet centre (radial height),
    /// optionally with a pit under the platform, a trench, a hole or a rock pillar.
    /// </summary>
    public class BridgePlannerTests
    {
        // The v4 model at scale 1: straight pivot 21.3 m from the tower at deck height 3, 8 m straight, 11 m ramp.
        private const float Radius = 340, Deck = 3;
        private static readonly BridgeGeometry Geometry =
            new BridgeGeometry(new Vector3(0, Deck, 21.3f), 8, new Vector3(0, -3.6f, 10.4f), Radius, .4f);
        private static readonly Vector3 Centre = new Vector3(0, -Radius, 0);

        /// <summary>Radial height of a frame point above a terrain whose surface height (frame y) depends on z.</summary>
        private static Func<Vector3, float?> Terrain(Func<float, float?> surface) => p =>
        {
            float? ground = surface(p.z);
            if (ground == null) return null;
            return Vector3.Distance(p, Centre) - (Radius + ground.Value);
        };

        /// <summary>The platform sank <paramref name="drop"/> m into a pit of radius 19 m (floor under the slab).</summary>
        private static Func<Vector3, float?> Pit(float drop) => Terrain(z => z < 19 ? .2f : drop);

        /// <summary>First ground from the sky along a line, marched through a radial height function (planet centre given).</summary>
        private static Func<Vector3, Vector3, Vector3?> Sky(Func<Vector3, float?> terrain, Vector3 centre, float top) => (through, down) =>
        {
            Vector3 o = through - centre;
            float b = Vector3.Dot(o, down), disc = b * b - o.sqrMagnitude + top * top;
            if (disc <= 0) return null;
            for (float t = -b - Mathf.Sqrt(disc); t < -b + Mathf.Sqrt(disc); t += .05f)
                if (terrain(through + down * t) is float h && h <= 0) return through + down * t;
            return null;
        };
        private static Func<Vector3, Vector3, Vector3?> Sky(Func<Vector3, float?> terrain) => Sky(terrain, Centre, Radius + 60);

        private static float Height(Func<Vector3, float?> terrain, Vector3 p) => terrain(p) ?? float.PositiveInfinity;

        private static void AssertWalkable(BridgeLayout layout, Func<Vector3, float?> terrain, string context)
        {
            Assert.AreEqual(BridgeFit.Laid, layout.Fit, context);
            Assert.That(Height(terrain, layout.Foot) + Geometry.Lip, Is.InRange(-BridgePlanner.FootTolerance, BridgePlanner.FootTolerance),
                $"{context}: foot rests on the ground");
            Assert.That(Mathf.Abs(layout.StraightPitch), Is.LessThanOrEqualTo(BridgePlanner.MaxStraightPitch + 1e-4f), context);
            Assert.That(Mathf.Abs(layout.RampPitch - layout.StraightPitch), Is.LessThanOrEqualTo(BridgePlanner.MaxBend + 1e-4f), context);
            // No module runs into the ground (centre line, the foot zone may touch it).
            for (float t = 0; t <= 1; t += .05f)
                Assert.Greater(Height(terrain, Vector3.Lerp(Geometry.Hinge, layout.SecondHinge, t)), -BridgePlanner.StraightBuried,
                    $"{context}: straight above the ground at {t:F2}");
        }

        [Test]
        public void OnFlatGroundTheFootRestsOnItAndTheRampIsWalkable()
        {
            var flat = Terrain(_ => 0);
            var layout = BridgePlanner.Plan(Geometry, flat);
            AssertWalkable(layout, flat, "landing");
            Assert.That(layout.RampPitch * Mathf.Rad2Deg, Is.InRange(-5f, 32f), "same range as the landing acceptance");
            Assert.Greater(layout.SecondHingeHeight ?? -1, .3f, "the main support stands under the second hinge");
        }

        [TestCase(1f)]
        [TestCase(2f)]
        [TestCase(3f)]
        public void WhenTheGroundRisesTheRampClimbsInsteadOfDivingIn(float rise)
        {
            // Old behaviour: from about 3.3 m the probe started inside the rock, found nothing, and the solver pitched the
            // ramp about 39° (0.68 rad) down into the ground. Now buried points count as buried.
            var raised = Terrain(_ => rise);
            var layout = BridgePlanner.Plan(Geometry, raised);
            AssertWalkable(layout, raised, $"ground +{rise} m");
            Assert.Less(layout.RampPitch, .25f, "the ramp tilts up, not down");
        }

        [Test]
        public void WhenTheFirstHingeIsInTheGroundTheBridgeIsNotLaid()
        {
            var layout = BridgePlanner.Plan(Geometry, Terrain(_ => 6));
            Assert.AreNotEqual(BridgeFit.Laid, layout.Fit);
            Assert.Less(layout.FirstHingeHeight ?? 0, -BridgePlanner.StraightBuried);
        }

        [Test]
        public void ASmallDropIntoAPitIsBridgedAndADeepOneRetractsTheBridge()
        {
            var shallow = Pit(1.5f);
            AssertWalkable(BridgePlanner.Plan(Geometry, shallow), shallow, "pit 1.5 m");
            // The first hinge (21.3 m) sits in the rim beyond the pit edge (19 m) once the rim is above the deck.
            var deep = BridgePlanner.Plan(Geometry, Pit(6));
            Assert.AreNotEqual(BridgeFit.Laid, deep.Fit);
            Assert.Less(deep.FirstHingeHeight ?? 0, 0, "the hinge is buried in the rim");
        }

        [Test]
        public void AHoleUnderTheFootIsReportedAsGroundTooLow()
        {
            var hole = Terrain(z => z > 26 ? (float?)null : 0);
            Assert.AreEqual(BridgeFit.GroundTooLow, BridgePlanner.Plan(Geometry, hole).Fit);
        }

        [Test]
        public void ARockPillarUnderTheRampObstructsIt()
        {
            var pillar = Terrain(z => z > 30 && z < 33 ? 2.8f : 0);
            Assert.AreEqual(BridgeFit.Obstructed, BridgePlanner.Plan(Geometry, pillar).Fit);
        }

        [Test]
        public void AFootBeforeTheEndWallOfATrenchIsADeadEnd()
        {
            // #255: under a sunk platform the stairs corridor is dug out; its end wall stands just beyond the foot.
            Assert.AreEqual(BridgeFit.DeadEnd, BridgePlanner.Plan(Geometry, Terrain(z => z < 41 ? 0 : 10)).Fit);
            Assert.AreEqual(BridgeFit.Laid, BridgePlanner.Plan(Geometry, Terrain(z => z < 41 ? 0 : 1)).Fit, "a small step is walkable");
            Assert.AreEqual(BridgeFit.Laid, BridgePlanner.Plan(Geometry, Terrain(z => 0)).Fit, "open ground");
        }

        [Test]
        public void TheSameTerrainGivesTheSameLayout()
        {
            var terrain = Pit(2);
            var a = BridgePlanner.Plan(Geometry, terrain);
            var b = BridgePlanner.Plan(Geometry, terrain);
            Assert.AreEqual(a.Fit, b.Fit);
            Assert.AreEqual(a.StraightPitch, b.StraightPitch);
            Assert.AreEqual(a.RampPitch, b.RampPitch);
            Assert.AreEqual(a.Foot, b.Foot);
        }

        [Test]
        public void TheLiftLandsOnTheRimOfThePitNotOnItsFloor()
        {
            var landing = BridgePlanner.FindLanding(Geometry, Deck, 1.5f, Sky(Pit(6)));
            Assert.IsNotNull(landing);
            float height = Vector3.Distance(landing.Value, Centre) - Radius;
            Assert.AreEqual(6, height, .3f, "on the rim");
            Assert.Less(landing.Value.z, Geometry.Hinge.z + 3, "right beside the platform");
        }

        [Test]
        public void BeyondATrenchTheLiftLandsOnLevelGroundPastThePlannedFoot()
        {
            // No drop, but a 6 m deep trench from 24 to 36 m around the ramp.
            var trench = Terrain(z => z > 24 && z < 36 ? -6 : 0);
            var landing = BridgePlanner.FindLanding(Geometry, Deck, 1.5f, Sky(trench));
            Assert.IsNotNull(landing);
            Assert.GreaterOrEqual(landing.Value.z, 36);
            Assert.AreEqual(0, Vector3.Distance(landing.Value, Centre) - Radius, .3f);
            Assert.IsNull(BridgePlanner.FindLanding(Geometry, Deck, 1.5f, Sky(Terrain(_ => null))), "nothing to land on");
        }

        [Test]
        public void OnTheHeartTheLiftLandsBesideTheDeck()
        {
            // The slab rests on the 20-m heart and everything else is gone.
            const float radius = 19.65f, heart = 20;
            var g = new BridgeGeometry(Geometry.Hinge, Geometry.StraightLength, Geometry.RampVector, radius, Geometry.Lip);
            var centre = new Vector3(0, -radius, 0);
            var landing = BridgePlanner.FindLanding(g, Deck, 1.5f, Sky(p => Vector3.Distance(p, centre) - heart, centre, 400));
            Assert.IsNotNull(landing);
            Assert.AreEqual(heart, Vector3.Distance(landing.Value, centre), .05f, "on the heart");
            // The ride goes straight up from there: the radial must pass the deck plane beyond the first hinge.
            Vector3 up = (landing.Value - centre).normalized;
            float atDeck = up.y > .05f ? up.z / up.y * (radius + Deck) : float.PositiveInfinity;
            Assert.Greater(atDeck, g.Hinge.z, "clear of the platform");
            Vector3 body = landing.Value + up * 1.15f, deckEnd = new Vector3(0, Deck, 16), axis = Vector3.up;
            deckEnd += (deckEnd - centre).normalized * 1.15f;
            float length = GravLiftPath.Length(body, deckEnd, centre, default, axis);
            for (float d = 0; d <= length; d += .25f)
            {
                Vector3 p = GravLiftPath.At(body, deckEnd, centre, d, out _, default, axis);
                // Slab of the platform: 17.5 m radius, from 0.4 m up to the deck; the rider needs a metre around.
                bool inSlab = p.z < 18.5f && p.y > -.8f && p.y < Deck + .5f;
                Assert.IsFalse(inSlab, $"the ride never passes through the deck ({p})");
            }
            // Core shell left standing beside the platform: the lift takes that rim first.
            var rim = BridgePlanner.FindLanding(g, Deck, 1.5f, Sky(p =>
                Vector3.Distance(p, centre) - (Mathf.Atan2(p.z, p.y + radius) > 50 * Mathf.Deg2Rad ? 40 : heart), centre, 400));
            Assert.AreEqual(40, Vector3.Distance(rim.Value, centre), .1f, "on the rim");
        }

        [Test]
        public void FromADeepShaftTheLiftReachesTheRimAndStaysInsideTheShaft()
        {
            // 20-m shaft along the tower axis from the surface (340 m) down to the platform 60 m above the centre.
            const float radius = 60, surface = 340, shaft = 20;
            var g = new BridgeGeometry(Geometry.Hinge, Geometry.StraightLength, Geometry.RampVector, radius, Geometry.Lip);
            var centre = new Vector3(0, -radius, 0);
            Func<Vector3, float?> planet = p => p.y > 0 && Mathf.Abs(p.z) < shaft ? 5 : Vector3.Distance(p, centre) - surface;
            var landing = BridgePlanner.FindLanding(g, Deck, 1.5f, Sky(planet, centre, 400));
            Assert.IsNotNull(landing);
            Assert.AreEqual(surface, Vector3.Distance(landing.Value, centre), .1f, "on the planet surface, not in the rock");
            Assert.Less(landing.Value.z, g.Hinge.z + 3, "right beside the shaft");
            Vector3 up = (landing.Value - centre).normalized, body = landing.Value + up * 1.15f;
            var deckEnd = new Vector3(0, Deck + 1.15f, 16);
            float length = GravLiftPath.Length(deckEnd, body, centre, Vector3.up);
            for (float d = 0; d <= length; d += .5f)
            {
                Vector3 p = GravLiftPath.At(deckEnd, body, centre, d, out _, Vector3.up);
                Assert.Greater(planet(p).Value, .5f, $"the ride never touches rock ({p})");
            }
            Assert.LessOrEqual(length / GravLiftPath.SpeedFor(length), GravLiftPath.LongestRide + .01f, "long rides go faster");
            Assert.AreEqual(GravLiftPath.Speed, GravLiftPath.SpeedFor(30), "short ones keep their pace");
        }

        [Test]
        public void TheLiftRidesAboveBothEndsAndEndsExactlyThere()
        {
            Vector3 from = new Vector3(0, Deck + 1.1f, 18), to = new Vector3(0, 7.1f, 23);
            float length = GravLiftPath.Length(from, to, Centre);
            float lower = Mathf.Min(Vector3.Distance(from, Centre), Vector3.Distance(to, Centre));
            float higher = Mathf.Max(Vector3.Distance(from, Centre), Vector3.Distance(to, Centre));
            for (float d = 0; d < length - 1e-3f; d += .25f)
            {
                var p = GravLiftPath.At(from, to, Centre, d, out bool done);
                Assert.IsFalse(done, $"not done at {d:F2} of {length:F2}");
                Assert.GreaterOrEqual(Vector3.Distance(p, Centre), lower - 1e-3f, "never below the lower end");
            }
            var middle = GravLiftPath.At(from, to, Centre, length * .5f, out _);
            Assert.AreEqual(higher + GravLiftPath.Clearance, Vector3.Distance(middle, Centre), .05f, "crosses above the higher end");
            Assert.AreEqual(to, GravLiftPath.At(from, to, Centre, length + 1, out bool finished));
            Assert.IsTrue(finished);
            Assert.AreEqual(from, GravLiftPath.At(from, to, Centre, 0, out _));
        }
    }
}
