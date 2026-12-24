using NUnit.Framework;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public sealed class PoseBufferTests
    {
        [Test]
        public void TheFirstPoseIsShownAtOnce()
        {
            var buffer = new PoseBuffer();
            buffer.Follow(new Vector3(3, 350, 0), Quaternion.Euler(0, 40, 0), 5, out var p, out var r);
            Assert.AreEqual(new Vector3(3, 350, 0), p);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 40, 0), r), .01f);
        }

        [Test]
        public void PosesTenTimesASecondAreShownWithoutSteps()
        {
            // A machine at 10 m/s, its pose every 0.1 s, shown at 60 and at 144 frames a second.
            foreach (float frame in new[] { 1 / 60f, 1 / 144f })
            {
                var buffer = new PoseBuffer();
                Vector3 last = default, known = default;
                float largest = 0, smallest = float.MaxValue, nextPose = 0;
                int frames = Mathf.RoundToInt(3 / frame);
                for (int i = 0; i < frames; i++)
                {
                    float now = 10 + i * frame;
                    if (now - 10 >= nextPose)
                    {
                        known = new Vector3((now - 10) * 10, 350, 0);
                        nextPose += .1f;
                    }
                    buffer.Follow(known, Quaternion.identity, now, out var shown, out _);
                    if (now - 10 > .5f)
                    {
                        float step = (shown - last).magnitude;
                        largest = Mathf.Max(largest, step);
                        smallest = Mathf.Min(smallest, step);
                    }
                    last = shown;
                    Assert.LessOrEqual((shown - known).magnitude, 2f, "never further behind than the travel of its span");
                }
                // Raw poses would stand for five frames and then jump a metre.
                Assert.Less(largest, 10 * frame * 1.6f, $"{1 / frame:0} fps: no jump");
                Assert.Greater(smallest, 10 * frame * .4f, $"{1 / frame:0} fps: no standing between poses");
            }
        }

        [Test]
        public void AStandingPoseIsReachedAndHeld()
        {
            var buffer = new PoseBuffer();
            buffer.Follow(Vector3.zero, Quaternion.identity, 0, out _, out _);
            var target = new Vector3(1, 0, 0);
            buffer.Follow(target, Quaternion.Euler(0, 90, 0), .1f, out var p, out _);
            Assert.AreEqual(0, p.x, 1e-4f, "it starts from where it was shown");
            // One and a half intervals for the way: after half an interval a third of it.
            buffer.Follow(target, Quaternion.Euler(0, 90, 0), .15f, out p, out var r);
            Assert.AreEqual(1 / 3f, p.x, 1e-3f);
            Assert.AreEqual(30, Quaternion.Angle(Quaternion.identity, r), .5f);
            buffer.Follow(target, Quaternion.Euler(0, 90, 0), 2, out p, out _);
            Assert.AreEqual(target, p);
        }

        [Test]
        public void ATeleportAndAResetAreNotEased()
        {
            var buffer = new PoseBuffer();
            buffer.Follow(Vector3.zero, Quaternion.identity, 0, out _, out _);
            var far = new Vector3(0, 0, PoseBuffer.SnapDistance + 1);
            buffer.Follow(far, Quaternion.identity, .1f, out var p, out _);
            Assert.AreEqual(far, p, "further than anyone moves in a tenth of a second: shown at once");

            buffer.Reset();
            buffer.Follow(new Vector3(2, 0, 0), Quaternion.identity, .2f, out p, out _);
            Assert.AreEqual(new Vector3(2, 0, 0), p, "after a change of place");
        }
    }
}
