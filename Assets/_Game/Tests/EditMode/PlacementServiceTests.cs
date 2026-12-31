using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>PlacementService against analytic ground: a 48 m planet with optional slope, step and cave roof.</summary>
    public class PlacementServiceTests
    {
        private const float Radius = 48;

        /// <summary>Solid where |p| is below the surface radius of the direction, plus an optional roof shell.</summary>
        private sealed class AnalyticGround : IPlacementGround
        {
            public Func<Vector3, float> Surface = p => Radius;
            public float RoofInner = float.PositiveInfinity, RoofOuter = float.PositiveInfinity;

            public bool Solid(Vector3 p)
            {
                float r = p.magnitude;
                return r < Surface(p) || (r > RoofInner && r < RoofOuter);
            }

            public bool Cast(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal)
            {
                // Like physics mesh colliders: only outside → inside transitions count as hits.
                bool previous = Solid(origin);
                for (float t = .004f; t <= distance; t += .004f)
                {
                    bool solid = Solid(origin + direction * t);
                    if (solid && !previous)
                    {
                        hitDistance = t;
                        Vector3 p = origin + direction * t;
                        normal = Gradient(p);
                        return true;
                    }
                    previous = solid;
                }
                hitDistance = 0;
                normal = Vector3.zero;
                return false;
            }

            private Vector3 Gradient(Vector3 p)
            {
                const float e = .02f;
                float F(Vector3 q) => q.magnitude - Surface(q);
                return new Vector3(F(p + Vector3.right * e) - F(p - Vector3.right * e),
                    F(p + Vector3.up * e) - F(p - Vector3.up * e), F(p + Vector3.forward * e) - F(p - Vector3.forward * e)).normalized;
            }
        }

        private static PlacementRequest Request(PlacementFootprint footprint, Vector3 target, float yaw = 0, Vector3 normal = default) =>
            new PlacementRequest
            {
                Footprint = footprint, Target = target, HitNormal = normal, PlanetCentre = Vector3.zero,
                ReferenceForward = Vector3.forward, Yaw = yaw
            };

        private static readonly PlacementFootprint Mast = new PlacementFootprint("Mast", FootprintShape.Rectangle, Vector2.one,
            maxSlope: 30, maxFoundation: 1.4f, clearance: 3.2f);
        private static readonly PlacementFootprint Robot = new PlacementFootprint("Roboter", FootprintShape.Rectangle,
            new Vector2(1.4f, 1.6f), maxSlope: 28, maxFoundation: .6f, foundation: false);
        private static readonly PlacementFootprint Elevator = new PlacementFootprint("Elevator", FootprintShape.Circle,
            new Vector2(15.4f, 15.4f), maxSlope: 18, maxFoundation: 8, clearance: 0, sink: .1f);

        [Test]
        public void AirPlacementKeepsTheAimedFootAndStillChecksReachAndSiteRules()
        {
            var ground = new AnalyticGround();
            var air = Request(Mast, Vector3.up * (Radius + 12));
            Assert.IsFalse(PlacementService.Evaluate(air, ground).Valid);
            air.InAir = true;
            var result = PlacementService.Evaluate(air, ground);
            Assert.IsTrue(result.Valid, result.Reason);
            Assert.AreEqual(air.Target, result.Pose.position);
            Assert.AreEqual(0, result.FoundationDepth);
            Assert.AreEqual(0, result.Contacts);
            var protectedSite = PlacementService.Evaluate(air, ground,
                new Func<PlacementResult, PlacementFootprint, PlacementResult>[] { (site, _) => site.Reject("place.protected") });
            Assert.AreEqual("place.protected", protectedSite.Reason);
            air.Viewer = Vector3.up * Radius;
            air.MaxReach = 7;
            Assert.AreEqual("place.reach", PlacementService.Evaluate(air, ground).Reason);
        }

        [Test]
        public void FlatGroundIsValidAndTheFootRestsOnTheSurface()
        {
            var ground = new AnalyticGround();
            var result = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius), ground);
            Assert.IsTrue(result.Valid, result.Reason);
            Assert.Less(result.SlopeDegrees, 1);
            Assert.AreEqual(Radius - Mast.Sink, result.Pose.position.magnitude, .02f);
            Assert.That(Vector3.Angle(result.Up, Vector3.up), Is.LessThan(.1f), "Radial up at the pole");
        }

        [Test]
        public void CurvatureOfTheSmallPlanetNeedsAFoundationUnderTheElevatorRim()
        {
            var ground = new AnalyticGround();
            var result = PlacementService.Evaluate(Request(Elevator, Vector3.up * Radius), ground);
            Assert.IsTrue(result.Valid, result.Reason);
            // A 7.7 m radius on a 48 m sphere drops ~0.62 m towards the rim; the plane fit stays level.
            float drop = Radius - Mathf.Sqrt(Radius * Radius - 7.7f * 7.7f);
            Assert.AreEqual(-drop, result.Lowest, .05f);
            Assert.Less(result.SlopeDegrees, .5f, "Symmetric curvature is not a slope");
            Assert.AreEqual(drop - Elevator.Sink + PlacementService.Skirt, result.FoundationDepth, .06f);
        }

        [Test]
        public void SteepSlopeIsRejectedWithItsAngle()
        {
            // Ground rising 1 m per metre along +x around the pole: 45°.
            var ground = new AnalyticGround { Surface = p => Radius + p.x };
            var result = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius), ground);
            Assert.IsFalse(result.Valid);
            Assert.AreEqual("place.slope", result.Reason);
            Assert.AreEqual(45, (int)result.Argument, 2);
        }

        [Test]
        public void GentleSlopeIsValidAndTheFoundationClosesTheDownhillGap()
        {
            var ground = new AnalyticGround { Surface = p => Radius + .3f * p.x };
            var result = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius), ground);
            Assert.IsTrue(result.Valid, result.Reason);
            Assert.AreEqual(Mathf.Atan(.3f) * Mathf.Rad2Deg, result.SlopeDegrees, 1);
            // Foot on the uphill contact minus sink; foundation reaches below the downhill contact.
            Assert.AreEqual(result.Highest - Mast.Sink - result.Lowest + PlacementService.Skirt, result.FoundationDepth, .01f);
            Assert.Greater(result.FoundationDepth, .3f);
        }

        [Test]
        public void TooTallFoundationAndUnevenGroundAreRejected()
        {
            // A 2 m step through the footprint.
            var ground = new AnalyticGround { Surface = p => p.x > 0 ? Radius + 2 : Radius };
            var mast = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius + Vector3.right * .2f), ground);
            Assert.IsFalse(mast.Valid);
            Assert.That(mast.Reason, Is.EqualTo("place.foundation").Or.EqualTo("place.slope"));
            var gentleStep = new AnalyticGround { Surface = p => p.x > 0 ? Radius + .9f : Radius };
            var robot = PlacementService.Evaluate(Request(Robot, Vector3.up * Radius + Vector3.right * .1f), gentleStep);
            Assert.IsFalse(robot.Valid);
            Assert.That(robot.Reason, Is.EqualTo("place.uneven").Or.EqualTo("place.slope"));
        }

        [Test]
        public void CaveCeilingAndWallsAreRejected()
        {
            var cave = new AnalyticGround { RoofInner = Radius + 2.5f, RoofOuter = Radius + 6 };
            var under = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius), cave);
            Assert.AreEqual("place.ceiling", under.Reason);
            var open = new AnalyticGround();
            var wall = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius, 0, Vector3.right), open);
            Assert.AreEqual("place.wall", wall.Reason);
            var roof = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius, 0, Vector3.down), open);
            Assert.AreEqual("place.ceiling", roof.Reason);
        }

        [Test]
        public void OverhangWithoutGroundIsRejected()
        {
            // Deep shaft under one corner of the footprint: that ray finds no ground.
            var ground = new AnalyticGround { Surface = p => new Vector2(p.x - .5f, p.z - .5f).magnitude < .35f ? 10 : Radius };
            var result = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius), ground);
            Assert.IsFalse(result.Valid);
            Assert.AreEqual("place.overhang", result.Reason);
            // QA-035 F-03: a refused result still names a pose that can be used (a hover vehicle whose rider gets off over
            // a shaft falls back to it); it used to be the origin without a rotation, which no save accepts.
            Assert.Greater(result.Contacts, 0);
            Assert.Less(result.Contacts, result.Samples);
            Assert.AreEqual(Radius, result.Pose.position.magnitude, .01f, "the aimed point");
            var turn = result.Pose.rotation;
            Assert.AreEqual(1, Mathf.Sqrt(turn.x * turn.x + turn.y * turn.y + turn.z * turn.z + turn.w * turn.w), 1e-3f, "a real rotation");
            Assert.Greater(Vector3.Dot(turn * Vector3.up, Vector3.up), .99f, "upright on the planet");
        }

        [Test]
        public void YawTurnsTheFrameAroundTheRadialUpOnTheWholePlanet()
        {
            var ground = new AnalyticGround();
            foreach (var direction in new[] { Vector3.up, new Vector3(1, .4f, -.3f).normalized, new Vector3(-.2f, -1, .5f).normalized })
            {
                var result = PlacementService.Evaluate(Request(Mast, direction * Radius, 45), ground);
                Assert.IsTrue(result.Valid, $"{direction}: {result.Reason}");
                Assert.Less(Vector3.Angle(result.Up, direction), .1f, "Building up is radial");
                var zero = PlacementService.Evaluate(Request(Mast, direction * Radius, 0), ground);
                Assert.AreEqual(45, Vector3.SignedAngle(zero.Pose.rotation * Vector3.forward, result.Pose.rotation * Vector3.forward, direction), .1f);
            }
        }

        [Test]
        public void SameRequestGivesTheSamePoseBitForBit()
        {
            var ground = new AnalyticGround { Surface = p => Radius + .2f * Mathf.Sin(p.x) + .15f * p.z };
            var request = Request(Mast, new Vector3(3, Radius, 2).normalized * Radius, 30);
            // Network and save carry the request through JSON (planet-local target and yaw).
            var copy = JsonUtility.FromJson<Wire>(JsonUtility.ToJson(new Wire { target = request.Target, yaw = request.Yaw }));
            var a = PlacementService.Evaluate(request, ground);
            var b = PlacementService.Evaluate(Request(Mast, copy.target, copy.yaw), ground);
            Assert.IsTrue(a.Valid, a.Reason);
            Assert.AreEqual(a.Pose.position, b.Pose.position);
            Assert.AreEqual(a.Pose.rotation, b.Pose.rotation);
            Assert.AreEqual(a.FoundationDepth, b.FoundationDepth);
        }

        [Serializable] private struct Wire { public Vector3 target; public float yaw; }

        [Test]
        public void CallerRulesRunInOrderAfterTheGroundCheck()
        {
            var ground = new AnalyticGround();
            var calls = new List<string>();
            var rules = new List<Func<PlacementResult, PlacementFootprint, PlacementResult>>
            {
                (r, f) => { calls.Add("zone"); return r; },
                (r, f) => { calls.Add("overlap"); return r.Reject("place.blocked"); },
                (r, f) => { calls.Add("never"); return r; }
            };
            var result = PlacementService.Evaluate(Request(Mast, Vector3.up * Radius), ground, rules);
            Assert.AreEqual("place.blocked", result.Reason);
            CollectionAssert.AreEqual(new[] { "zone", "overlap" }, calls);
            Assert.Greater(result.Pose.position.magnitude, 40, "The pose is still reported for the red preview");
        }

        [Test]
        public void CircleFootprintSamplesCentreAndRingsWithinItsRadius()
        {
            var points = new List<Vector2>();
            Elevator.SamplePoints(points);
            Assert.AreEqual(Vector2.zero, points[0]);
            Assert.Greater(points.Count, 30);
            foreach (var p in points) Assert.LessOrEqual(p.magnitude, Elevator.Radius + 1e-3f);
            Assert.AreEqual(Elevator.Radius, Mathf.Max(points.ConvertAll(p => p.magnitude).ToArray()), 1e-3f);
        }

        [Test]
        public void EveryPlacementReasonIsLocalisedInBothLanguages()
        {
            foreach (var key in new[] { "place.noGround", "place.overhang", "place.wall", "place.ceiling", "place.reach",
                "place.slope", "place.foundation", "place.uneven", "place.protected", "place.water", "place.blocked", "place.player" })
            {
                bool found = false;
                foreach (var entry in UI.Localization.All)
                    if (entry.Key == key) { found = !string.IsNullOrEmpty(entry.Value.de) && !string.IsNullOrEmpty(entry.Value.en); break; }
                Assert.IsTrue(found, key);
            }
        }
    }
}
