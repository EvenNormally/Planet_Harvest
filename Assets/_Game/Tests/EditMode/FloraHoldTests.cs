using NUnit.Framework;
using PlanetHarvest.Planets.Flora;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>How long the sorted vegetation may be drawn again: nothing may be missing at the edge of the picture.</summary>
    public class FloraHoldTests
    {
        [Test]
        public void SmallMovesKeepTheSortingAndBiggerOnesDoNot()
        {
            var eye = new Vector3(3, 340, -12);
            Assert.IsTrue(FloraHold.EyeHolds(eye, eye));
            Assert.IsTrue(FloraHold.EyeHolds(eye, eye + Vector3.right * (FloraHold.EyeSlack * .9f)));
            Assert.IsFalse(FloraHold.EyeHolds(eye, eye + Vector3.right * (FloraHold.EyeSlack * 1.2f)));
            var turn = Quaternion.Euler(12, 80, 3);
            Assert.IsTrue(FloraHold.TurnHolds(turn, turn));
            Assert.IsTrue(FloraHold.TurnHolds(turn, turn * Quaternion.AngleAxis(FloraHold.TurnSlack * .9f, Vector3.up)));
            Assert.IsFalse(FloraHold.TurnHolds(turn, turn * Quaternion.AngleAxis(FloraHold.TurnSlack * 1.2f, Vector3.up)));
        }

        [Test]
        public void TheSlackIsSmallerThanTheMetreBetweenFadeAndLimit() =>
            Assert.Less(FloraHold.EyeSlack * 2, FloraSight.EndMargin * FloraSight.ThinFrom, "the plants with the nearest own limit have the smallest margin");

        /// <summary>
        /// Every point inside a side plane now was taken in when the plants were sorted, however eye and view moved in between
        /// (as long as both rules hold).
        /// </summary>
        [Test]
        public void WhatIsSeenNowWasTakenInWhenSorted()
        {
            var random = new System.Random(7);
            float Next(float range) => (float)(random.NextDouble() * 2 - 1) * range;
            Vector3 Direction() => new Vector3(Next(1), Next(1), Next(1) + 1e-3f).normalized;
            int close = 0;
            for (int i = 0; i < 20000; i++)
            {
                // The planes may be those of an eye beside the one the sectors were sorted for.
                Vector3 sortedEye = Direction() * 340, planeEye = sortedEye + Direction() * FloraHold.EyeSlack, eye = sortedEye + Direction() * FloraHold.EyeSlack;
                Vector3 inward = Direction(), turned = Quaternion.AngleAxis(FloraHold.TurnSlack, Direction()) * inward;
                Vector3 point = sortedEye + Direction() * ((float)random.NextDouble() * FloraRange.Of(FloraReach.High).Trees);
                if (Vector3.Dot(turned, point - eye) < 0) continue;
                float then = Vector3.Dot(inward, point - planeEye), slack = FloraHold.EdgeSlack((point - sortedEye).magnitude);
                Assert.GreaterOrEqual(then, -slack - 1e-3f, $"case {i}");
                if (then < 0) close++;
            }
            Assert.Greater(close, 20, "the edge itself was tried");
        }
    }
}
