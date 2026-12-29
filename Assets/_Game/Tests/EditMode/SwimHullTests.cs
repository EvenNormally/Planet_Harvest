using System;
using NUnit.Framework;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>#579: the hull of the leviathan touches the ground, glides along it and frees itself; eating, only the head touches.</summary>
    public sealed class SwimHullTests
    {
        private static readonly Vector3 Size = new Vector3(26, 18, 60);

        /// <summary>Feels a flat face: everything beyond <paramref name="at"/> metres along <paramref name="into"/> is rock.</summary>
        private static void Feel(SwimHull hull, Vector3 into, float at, bool eating = false)
        {
            into.Normalize();
            for (int i = 0; i < hull.Count; i++)
            {
                var feeler = hull[i];
                float speed = Vector3.Dot(feeler.Way, into), room = at - Vector3.Dot(feeler.From, into);
                float free = room <= 0 ? 0 : speed > 1e-4f ? room / speed : float.MaxValue;
                hull.Feel(i, free > feeler.Length + 1 ? float.MaxValue : free, eating);
            }
        }

        [Test]
        public void TheSkinIsTheOuterSizeOfTheBody()
        {
            var hull = new SwimHull(Size);
            Vector3 low = Vector3.one * 999, high = -low;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector3 tip = hull[i].From + hull[i].Way * hull[i].Length;
                low = Vector3.Min(low, tip);
                high = Vector3.Max(high, tip);
            }
            Assert.AreEqual(SwimHull.Inset, low.y, .01f, "it rests on the ground without touching it");
            Assert.AreEqual(Size.y - SwimHull.Inset, high.y, .01f);
            Assert.AreEqual(Size.x * .5f - SwimHull.Inset, high.x, .01f);
            Assert.AreEqual(Size.z * .5f, high.z, .01f);
            Assert.AreEqual(-Size.z * .5f, low.z, .01f);
        }

        [Test]
        public void InTheOpenNothingHoldsIt()
        {
            var hull = new SwimHull(Size);
            Feel(hull, Vector3.down, 100);
            var move = new Vector3(.1f, -.2f, .3f);
            Assert.AreEqual(move, hull.Slide(move));
            Assert.AreEqual(5, hull.Turn(5, Vector3.up, out var aside), 1e-4f);
            Assert.AreEqual(Vector3.zero, aside);
            Assert.AreEqual(Vector3.zero, hull.Ease(.1f));
        }

        [Test]
        public void TheGroundStopsItAndItGlidesAlong()
        {
            var hull = new SwimHull(Size);
            // Ground a tenth of a metre under the skin.
            Feel(hull, Vector3.down, -SwimHull.Inset + .1f);
            Vector3 moved = hull.Slide(new Vector3(0, -.5f, .4f));
            Assert.AreEqual(-.1f, moved.y, .01f, "only the free part of the way down");
            Assert.AreEqual(.4f, moved.z, .01f, "ahead is free");
            Assert.AreEqual(.5f, hull.Slide(Vector3.up * .5f).y, 1e-4f, "up is free");
        }

        [Test]
        public void ACliffStopsItAndASlopeLiftsIt()
        {
            var hull = new SwimHull(Size);
            Feel(hull, Vector3.forward, Size.z * .5f);
            Assert.Less(hull.Slide(Vector3.forward * .4f).z, .01f, "a cliff ahead");
            // A slope of 30 degrees rising ahead, touching the round of the head.
            Vector3 into = new Vector3(0, -Mathf.Cos(30 * Mathf.Deg2Rad), Mathf.Sin(30 * Mathf.Deg2Rad));
            float touch = float.MinValue;
            for (int i = 0; i < hull.Count; i++) touch = Mathf.Max(touch, Vector3.Dot(hull[i].From + hull[i].Way * hull[i].Length, into));
            Feel(hull, into, touch);
            Vector3 moved = hull.Slide(Vector3.forward * .4f);
            Assert.Greater(moved.y, .05f, "it lifts");
            Assert.Greater(moved.z, .1f, "and goes on");
            Assert.Less(Vector3.Dot(moved, into), .01f, "not into the slope");
            moved = hull.Slide(Vector3.forward * .4f, true);
            Assert.AreEqual(0, moved.y, 1e-4f, "with the depth held it does not rise");
            Assert.Less(moved.z, .01f, "the slope stops it instead");
        }

        [Test]
        public void GroundInTheBodyIsPushedOutUnlessItIsDeep()
        {
            var hull = new SwimHull(Size);
            Feel(hull, Vector3.down, -SwimHull.Inset - 1);
            Assert.AreEqual(1, hull.Depth, .05f);
            Vector3 push = hull.Ease(.05f);
            Assert.Greater(push.y, .1f, "up and out");
            Assert.LessOrEqual(push.magnitude, SwimHull.EaseSpeed * .05f + 1e-4f, "not with a jump");
            Assert.AreEqual(0, hull.Slide(Vector3.down * .3f).y, .001f, "never deeper");
            // All round in rock: held, not thrown about.
            for (int i = 0; i < hull.Count; i++) hull.Feel(i, 0, false);
            Assert.AreEqual(Vector3.zero, hull.Ease(.05f));
            foreach (var way in new[] { Vector3.forward, Vector3.back, Vector3.up, Vector3.down, Vector3.left, Vector3.right })
                Assert.Less(hull.Slide(way * .3f).magnitude, .02f, "no way through rock: " + way);
        }

        [Test]
        public void EatingOnlyTheHeadTouches()
        {
            var hull = new SwimHull(Size);
            for (int i = 0; i < hull.Count; i++) hull.Feel(i, hull[i].Head ? float.MaxValue : 0, true);
            Assert.AreEqual(.3f, hull.Slide(Vector3.down * .3f).magnitude, 1e-4f, "the body follows through the bites");
            for (int i = 0; i < hull.Count; i++) hull.Feel(i, 0, true);
            Assert.Less(hull.Slide(Vector3.forward * .3f).magnitude, .02f, "what the maw may not eat stops it");
            Assert.IsTrue(Array.Exists(new[] { hull[hull.Count - 1] }, f => f.Head && f.Way.z > .99f), "the last feeler is the tip of the head");
        }

        [Test]
        public void AWallBesideTheHeadHoldsTheTurnAndPushesTheBodyAside()
        {
            var hull = new SwimHull(Size);
            Feel(hull, Vector3.right, Size.x * .5f - SwimHull.Inset);
            Assert.AreEqual(0, hull.Turn(2, Vector3.up, out var aside), .01f, "the head does not swing into the wall");
            Assert.Less(aside.x, -.1f, "the body makes room instead");
        }
    }
}
