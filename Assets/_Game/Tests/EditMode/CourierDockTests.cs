using NUnit.Framework;
using PlanetHarvest.Buildings;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>A drone on the deck (#639): held, coupled, filled or emptied before one's eyes, let go.</summary>
    public sealed class CourierDockTests
    {
        [Test]
        public void TheCrateFillsAtTheSenderAndEmptiesAtTheReceiverWhileTheArmIsCoupled()
        {
            foreach (var phase in new[] { CourierPhase.Loading, CourierPhase.Unloading })
            {
                bool loading = phase == CourierPhase.Loading;
                float before = loading ? 0 : 1;
                bool flowed = false;
                for (int i = 0; i <= 200; i++)
                {
                    var pose = CourierDock.At(phase, i / 200f);
                    Assert.That(pose.Fill, Is.InRange(0f, 1f));
                    if (loading) Assert.GreaterOrEqual(pose.Fill, before - 1e-5f, "it only fills");
                    else Assert.LessOrEqual(pose.Fill, before + 1e-5f, "it only empties");
                    if (Mathf.Abs(pose.Fill - before) > 1e-5f || pose.Flow)
                    {
                        Assert.AreEqual(1, pose.Arm, 1e-3f, "nothing moves unless the arm is coupled");
                        Assert.AreEqual(1, pose.Clamp, 1e-3f, "and the drone is held");
                    }
                    flowed |= pose.Flow;
                    before = pose.Fill;
                }
                Assert.IsTrue(flowed);
                Assert.AreEqual(loading ? 1 : 0, before, 1e-4f, "done when the drone leaves");
            }
        }

        [Test]
        public void TheDeckIsAtRestBeforeAndAfter()
        {
            foreach (var phase in new[] { CourierPhase.Loading, CourierPhase.Unloading })
            foreach (float progress in new[] { 0f, 1f })
            {
                var pose = CourierDock.At(phase, progress);
                Assert.AreEqual(0, pose.Clamp, 1e-4f, "clamps open so the drone can land and leave");
                Assert.AreEqual(0, pose.Arm, 1e-4f, "arm parked clear of the drone");
                Assert.IsFalse(pose.Flow);
            }
            foreach (var phase in new[] { CourierPhase.Loading, CourierPhase.Unloading })
            {
                Assert.AreEqual(0, CourierDock.At(phase, 0).Hop, 1e-4f, "it comes down first: from its perch or from its flight");
                Assert.AreEqual(1, CourierDock.At(phase, CourierDock.Landed).Hop, 1e-4f, "and stands on the deck before it is held");
                Assert.AreEqual(0, CourierDock.At(phase, CourierDock.Freed).Rise, 1e-4f, "on the deck until the clamps are open");
                Assert.AreEqual(1, CourierDock.At(phase, 1).Rise, 1e-4f, "off the deck when the flight begins");
            }
            Assert.AreEqual(1, CourierDock.At(CourierPhase.Out, .5f).Fill, "full on the way out");
            Assert.AreEqual(0, CourierDock.At(CourierPhase.Back, .5f).Fill, "empty on the way home");
        }

        [Test]
        public void TheStepsTakeLongEnoughToWatch()
        {
            float filling = (CourierDock.Moved - CourierDock.Coupled) * CourierRules.DockSeconds;
            Assert.GreaterOrEqual(filling, 1.5f, "seconds the crate takes to fill");
            Assert.GreaterOrEqual((CourierDock.Coupled - CourierDock.Held) * CourierRules.DockSeconds, .5f, "seconds the arm swings in");
            Assert.GreaterOrEqual((1 - CourierDock.Freed) * CourierRules.DockSeconds, .45f, "seconds to lift off");
        }

        [Test]
        public void TheDroneBrakesOverTheDeckSetsDownWhileDockedAndLeavesWithoutALeap()
        {
            // Down: the flight ends in the picture where the time on the deck begins.
            float before = CourierDock.Approach(2 * CourierDock.Hover);
            Assert.AreEqual(2 * CourierDock.Hover, before, 1e-4f, "above the braking height the flight is the flight");
            for (float metres = 2 * CourierDock.Hover; metres >= 0; metres -= .05f)
            {
                float shown = CourierDock.Approach(metres);
                Assert.GreaterOrEqual(shown, CourierDock.Hover - 1e-4f, "never below where it sets down from");
                Assert.LessOrEqual(shown, before + 1e-4f, "it only comes down");
                Assert.LessOrEqual(before - shown, .05f + 1e-4f, "never faster than the flight at " + metres);
                before = shown;
            }
            Assert.AreEqual(CourierDock.Touch(CourierDock.At(CourierPhase.Unloading, 0).Hop), CourierDock.Approach(0), 1e-4f,
                "no step between flight and deck");
            Assert.AreEqual(0, CourierDock.Touch(1), "on the deck");
            float seconds = CourierDock.Landed * CourierRules.DockSeconds;
            Assert.GreaterOrEqual(seconds, .9f, "seconds to set down");
            Assert.LessOrEqual(1.5f * CourierDock.Hover / seconds, 8, "metres a second at the fastest on the way down");

            // Up: it has lifted while docked, the flight catches up.
            Assert.AreEqual(CourierDock.Lift, CourierDock.Leave(0), 1e-4f, "no step between deck and flight");
            before = CourierDock.Leave(0);
            for (float metres = .05f; metres <= 10; metres += .05f)
            {
                float shown = CourierDock.Leave(metres);
                Assert.GreaterOrEqual(shown, before - 1e-4f, "it only rises");
                Assert.GreaterOrEqual(shown, metres - 1e-4f);
                Assert.LessOrEqual(shown - before, .05f + 1e-4f, "never faster than the flight");
                before = shown;
            }
            Assert.AreEqual(10, CourierDock.Leave(10), 1e-4f);
        }
    }
}
