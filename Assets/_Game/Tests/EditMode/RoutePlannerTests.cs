using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Route planning (plan chapter 6): places between the player's points, on a sphere, with one clear reason.</summary>
    public class RoutePlannerTests
    {
        private const float Radius = 340, Range = 12, Spacing = 2;
        private readonly List<RouteNode> nodes = new List<RouteNode>();

        /// <summary>A point some metres from the pole, x to the right and z ahead.</summary>
        private static Vector3 At(float x, float z) => Quaternion.Euler(z / Radius * Mathf.Rad2Deg, 0, -x / Radius * Mathf.Rad2Deg) * Vector3.up * Radius;

        private static RouteNode Flat(Vector3 local) => new RouteNode { Foot = local.normalized * Radius };

        private static RouteNode Refuse(Vector3 local, System.Predicate<Vector3> where, string reason, object argument = null)
        {
            var node = Flat(local);
            if (where(node.Foot)) { node.Reason = reason; node.Argument = argument; }
            return node;
        }

        private void LinksHold(Vector3 start, float first)
        {
            Vector3 at = start;
            float reach = first;
            foreach (var node in nodes)
            {
                Assert.That(Vector3.Distance(at, node.Foot), Is.InRange(Spacing, reach + 1e-3f));
                at = node.Foot;
                reach = Range;
            }
        }

        [Test]
        public void MastsStandEvenlyWithinRangeAndEndAtTheLastPoint()
        {
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new[] { At(0, 60) }, Range, Range, Spacing, Flat, nodes));
            LinksHold(At(0, 0), Range);
            Assert.Less(Vector3.Distance(At(0, 60), nodes[nodes.Count - 1].Foot), .01f);
            Assert.That(nodes.Count, Is.InRange(6, 7));
            Assert.IsTrue(nodes[nodes.Count - 1].Fixed);
            Assert.IsFalse(nodes[0].Fixed);
        }

        [Test]
        public void EveryWaypointBecomesAMastAndAShorterFirstRangeHolds()
        {
            var points = new[] { At(0, 20), At(25, 20), At(25, 50) };
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), points, 8, Range, Spacing, Flat, nodes));
            LinksHold(At(0, 0), 8);
            foreach (var point in points) Assert.IsTrue(nodes.Exists(n => n.Fixed && Vector3.Distance(n.Foot, point) < .01f));
        }

        [Test]
        public void ItStepsAsideWhereTheGroundRefuses()
        {
            RouteNode Blocked(Vector3 local) => Refuse(local, f => Mathf.Abs(f.x) < 1 && f.z > 5 && f.z < 25, "place.steep");
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new[] { At(0, 40) }, Range, Range, Spacing, Blocked, nodes));
            LinksHold(At(0, 0), Range);
            Assert.IsTrue(nodes.Exists(n => Mathf.Abs(n.Foot.x) > 1), "a mast stands beside the way");
        }

        [Test]
        public void ItCountsTheHeightOfAHillIntoTheRange()
        {
            RouteNode Hill(Vector3 local) => new RouteNode
                { Foot = local.normalized * (Radius + Mathf.Max(0, 14 - Mathf.Abs(local.normalized.z * Radius - 25))) };
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new[] { At(0, 50) }, Range, Range, Spacing, Hill, nodes));
            LinksHold(At(0, 0), Range);
        }

        [Test]
        public void AnUnsolvablePlaceIsNamedOnceWithItsReason()
        {
            RouteNode Lake(Vector3 local) => Refuse(local, f => f.z > 15 && f.z < 60, "place.water", 7);
            Assert.IsFalse(RoutePlanner.Plan(At(0, 0), new[] { At(0, 80) }, Range, Range, Spacing, Lake, nodes));
            Assert.AreEqual(1, nodes.FindAll(n => n.Reason != null).Count);
            var last = nodes[nodes.Count - 1];
            Assert.AreEqual("place.water", last.Reason);
            Assert.AreEqual(7, last.Argument);
            Assert.Greater(nodes.Count, 1, "the masts before it stay planned");
        }

        [Test]
        public void PointsOnTopOfEachOtherAndEndlessRoutesAreRefused()
        {
            Assert.IsFalse(RoutePlanner.Plan(At(0, 0), new[] { At(0, 1) }, Range, Range, Spacing, Flat, nodes));
            Assert.AreEqual("place.tooClose", nodes[0].Reason);
            Assert.IsFalse(RoutePlanner.Plan(At(0, 0), new[] { -At(0, 0) + Vector3.right }, 4, 4, Spacing, Flat, nodes));
            Assert.AreEqual("place.maxMasts", nodes[nodes.Count - 1].Reason);
            Assert.LessOrEqual(nodes.Count, RoutePlanner.MaxNodes);
            Assert.IsFalse(RoutePlanner.Plan(At(0, 0), new Vector3[0], Range, Range, Spacing, Flat, nodes), "nothing planned");
        }

        [Test]
        public void TheSameInputGivesTheSameRoute()
        {
            var points = new[] { At(3, 31), At(40, 44) };
            RoutePlanner.Plan(At(0, 0), points, Range, Range, Spacing, Flat, nodes);
            var again = new List<RouteNode>();
            RoutePlanner.Plan(At(0, 0), points, Range, Range, Spacing, Flat, again);
            CollectionAssert.AreEqual(nodes.ConvertAll(n => n.Foot), again.ConvertAll(n => n.Foot));
        }

        [Test]
        public void ARouteToAMastLeavesTheLastBeamToIt()
        {
            var end = new RouteEnd { Kind = RouteEndKind.Mast, At = At(0, 50) };
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new Vector3[0], Range, Range, Spacing, Flat, nodes, end));
            LinksHold(At(0, 0), Range);
            Assert.That(Vector3.Distance(nodes[nodes.Count - 1].Foot, end.At), Is.InRange(Spacing, Range));
        }

        [Test]
        public void ARouteToADeviceEndsWithAMastInReachOfTheInlet([Values(3f, 8f, 60f)] float metres)
        {
            var end = new RouteEnd { Kind = RouteEndKind.Device, At = At(0, metres) * (1 + 2 / Radius), Range = 10, Emitter = 3.2f };
            RouteNode House(Vector3 local) => Refuse(local, f => Vector3.Distance(f, At(0, metres)) < 2, "place.overlap");
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new Vector3[0], Range, Range, Spacing, House, nodes, end));
            LinksHold(At(0, 0), Range);
            Assert.GreaterOrEqual(nodes.Count, 1);
            Assert.LessOrEqual(end.Distance(nodes[nodes.Count - 1].Foot), 10);
        }

        [Test]
        public void ARouteThatBringsItsFirstMastNeedsNoSecondOne()
        {
            var end = new RouteEnd { Kind = RouteEndKind.Device, At = At(0, 6) * (1 + 2 / Radius), Range = 10, Emitter = 3.2f, FromStart = true };
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new Vector3[0], Range, Range, Spacing, Flat, nodes, end));
            Assert.AreEqual(0, nodes.Count, "the first mast hands over itself");
            end.FromStart = false;
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new Vector3[0], Range, Range, Spacing, Flat, nodes, end));
            Assert.GreaterOrEqual(nodes.Count, 1, "a standing node at the start needs a mast behind it");
            end = new RouteEnd { Kind = RouteEndKind.Device, At = At(0, 40), Range = 10, Emitter = 3.2f, FromStart = true };
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new Vector3[0], Range, Range, Spacing, Flat, nodes, end));
            Assert.GreaterOrEqual(nodes.Count, 1);
            Assert.LessOrEqual(end.Distance(nodes[nodes.Count - 1].Foot), 10);
            Assert.IsTrue(RoutePlanner.Plan(At(0, 0), new Vector3[0], Range, Range, Spacing, Flat, nodes, new RouteEnd { FromStart = true }), "one free mast");
            Assert.AreEqual(0, nodes.Count);
        }
    }
}
