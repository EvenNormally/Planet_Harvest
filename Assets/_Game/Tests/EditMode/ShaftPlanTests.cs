using NUnit.Framework;
using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>#532: pure rules of the shaft the orbital cannon rides down on.</summary>
    public class ShaftPlanTests
    {
        private const float Segment = 8, Top = 1.9f;

        [Test]
        public void TheStackReachesFromTheHubIntoTheHeart()
        {
            // Landing 342 m from the centre, heart 20 m: the heart top lies 322 m below the origin.
            float heartTop = ShaftPlan.HeartTop(new Vector3(0, 342, 0), Vector3.up, 20);
            Assert.AreEqual(-322, heartTop, 1e-3f);
            int count = ShaftPlan.SegmentCount(Top, heartTop, Segment);
            float reach = Top - count * Segment;
            Assert.LessOrEqual(reach, heartTop - ShaftPlan.HeartBite + 1e-3f, "the lowest piece ends inside the heart");
            Assert.Greater(reach + Segment, heartTop - ShaftPlan.HeartBite, "and no piece lies wholly inside it");
            float tail = ShaftPlan.TailCut(Top, heartTop, Segment, count);
            Assert.AreEqual(heartTop - ShaftPlan.HeartBite, reach + tail, 1e-3f, "the heart cuts the lowest piece below its top");
            Assert.That(tail, Is.InRange(0f, Segment));
            // Any direction of the landing gives the same.
            Vector3 up = new Vector3(.3f, -.5f, .8f).normalized;
            Assert.AreEqual(heartTop, ShaftPlan.HeartTop(up * 342, up, 20), 1e-2f);
            Assert.AreEqual(0, ShaftPlan.SegmentCount(Top, 5, Segment), "a heart above the hub leaves no shaft");
            Assert.AreEqual(0, ShaftPlan.SegmentCount(Top, heartTop, 0));
        }

        [Test]
        public void ThePlatformCutsTheShaftWhereItStands()
        {
            const int count = 41;
            Assert.AreEqual(0, ShaftPlan.Head(0, Segment, count));
            Assert.AreEqual(Segment, ShaftPlan.HeadCut(0, Segment, 0), 1e-4f, "at the landing the top piece is whole");
            // 3 m down: the top piece ends 3 m below its top.
            Assert.AreEqual(0, ShaftPlan.Head(3, Segment, count));
            Assert.AreEqual(5, ShaftPlan.HeadCut(3, Segment, 0), 1e-4f);
            // A whole piece and a bit: the first is gone, the second is cut.
            Assert.AreEqual(1, ShaftPlan.Head(8.5f, Segment, count));
            Assert.AreEqual(7.5f, ShaftPlan.HeadCut(8.5f, Segment, 1), 1e-4f);
            Assert.AreEqual(2, ShaftPlan.Head(16, Segment, count), "exactly on a joint the upper piece is gone");
            Assert.AreEqual(Segment, ShaftPlan.HeadCut(16, Segment, 2), 1e-3f);
            // The cut plane never jumps: it sinks with the platform metre for metre.
            float last = float.NaN;
            for (float drop = 0; drop < 40; drop += .37f)
            {
                int head = ShaftPlan.Head(drop, Segment, count);
                float plane = Top - (head + 1) * Segment + ShaftPlan.HeadCut(drop, Segment, head);
                Assert.AreEqual(Top - drop, plane, 1e-3f, $"drop {drop}");
                if (!float.IsNaN(last)) Assert.Less(plane, last);
                last = plane;
            }
            Assert.AreEqual(count, ShaftPlan.Head(1000, Segment, count), "deeper than the shaft: nothing is left");
            Assert.AreEqual(0, ShaftPlan.Head(-3, Segment, count));
            Assert.AreEqual(318.9f, ShaftPlan.Standing(Top, -322, 5), 1e-3f);
            Assert.AreEqual(0, ShaftPlan.Standing(Top, -322, 400));
        }

        [Test]
        public void APinionRollsDownItsRackWithoutSlipping()
        {
            const float radius = .4f;
            foreach (float angle in new[] { 30f, 90f, 150f, 210f, 270f, 330f })
            {
                Vector3 up = Vector3.up;
                Vector3 radial = Quaternion.AngleAxis(angle, up) * Vector3.forward;
                Vector3 axis = ShaftPlan.PinionAxis(up, radial);
                Assert.AreEqual(0, Vector3.Dot(axis, up), 1e-5f, "the axle is level");
                Assert.AreEqual(0, Vector3.Dot(axis, radial), 1e-5f, "and tangent to the shaft");
                // The tooth at the rack (towards the shaft) of a pinion that sank a little stands where it stood.
                const float travel = .01f;
                Vector3 tooth = -radial * radius;
                Vector3 turned = Quaternion.AngleAxis(ShaftPlan.PinionAngle(travel, radius), axis) * tooth;
                Vector3 moved = -up * travel + turned - tooth;
                Assert.Less(moved.magnitude, travel * .05f, $"pinion at {angle}° slips by {moved}");
            }
            Assert.AreEqual(90, ShaftPlan.PinionAngle(.4f * Mathf.PI / 2, .4f), 1e-3f);
            Assert.AreEqual(0, ShaftPlan.PinionAngle(3, 0));
            Assert.That(ShaftPlan.PinionAngle(250, .4f), Is.InRange(0f, 360f), "kept small for any depth");
        }

        [Test]
        public void TheJawsOpenBeforeADescentAndCloseAfterIt()
        {
            float share = 0;
            for (float t = 0; t < ShaftPlan.ReleaseSeconds + .05f; t += .05f) share = ShaftPlan.Release(share, true, .05f);
            Assert.AreEqual(1, share, 1e-4f, "open within the release time");
            Assert.Less(ShaftPlan.ReleaseSeconds, PlatformSettings.Defaults.WarningSeconds, "open before the platform moves");
            share = ShaftPlan.Release(share, false, ShaftPlan.ReleaseSeconds / 2);
            Assert.AreEqual(.5f, share, 1e-4f);
            Assert.AreEqual(0, ShaftPlan.Release(share, false, 10));
            Assert.AreEqual(0, ShaftPlan.Ease(0));
            Assert.AreEqual(1, ShaftPlan.Ease(1));
            Assert.AreEqual(.5f, ShaftPlan.Ease(.5f), 1e-5f);
            Assert.Less(ShaftPlan.Ease(.1f), .1f, "soft start");
            Assert.AreEqual(1, ShaftPlan.Ease(3));
        }
    }
}
