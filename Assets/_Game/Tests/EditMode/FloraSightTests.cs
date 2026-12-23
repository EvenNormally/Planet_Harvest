using NUnit.Framework;
using PlanetHarvest.Planets.Flora;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// How far plants are drawn: the limits follow the horizon of the small planet, every plant ends at a limit of its own,
    /// and what the renderer leaves out has already shrunk to nothing in the shader.
    /// </summary>
    public class FloraSightTests
    {
        private const float Radius = 340, OnFoot = 1.7f;

        [Test]
        public void TheHorizonIsTheTangentOfTheSphere()
        {
            float height = 12, distance = FloraSight.Horizon(Radius, height);
            Assert.AreEqual((Radius + height) * (Radius + height), Radius * Radius + distance * distance, 1, "right angle at the horizon");
            Assert.AreEqual(45.3f, FloraSight.Horizon(Radius, 3), .1f);
            Assert.AreEqual(0, FloraSight.Horizon(Radius, 0));
            Assert.AreEqual(0, FloraSight.Horizon(Radius, -5));
            Assert.AreEqual(0, FloraSight.Horizon(0, 5));
        }

        [Test]
        public void OnFootTreesStayAtTheirBaseAndUndergrowthReachesItsCap()
        {
            Assert.AreEqual(FloraSight.TreeLeast, FloraSight.Trees(Radius, OnFoot));
            Assert.AreEqual(FloraSight.UnderMost, FloraSight.Undergrowth(Radius, OnFoot));
            Assert.AreEqual(FloraRenderer.TreeFar, FloraSight.TreeLeast, "the base of the renderer");
            Assert.AreEqual(FloraRenderer.UnderFar, FloraSight.UnderLeast);
        }

        [Test]
        public void FromAboveTreesShowFartherButNeverBeyondTheMost()
        {
            float hill = FloraSight.Trees(Radius, 10 + OnFoot), vehicle = FloraSight.Trees(Radius, 40);
            Assert.Greater(hill, FloraSight.TreeLeast);
            Assert.Greater(vehicle, hill);
            Assert.LessOrEqual(vehicle, FloraSight.TreeMost);
            Assert.AreEqual(FloraSight.TreeMost, FloraSight.Trees(Radius, 500));
            Assert.AreEqual(FloraSight.UnderMost, FloraSight.Undergrowth(Radius, 500));
            Assert.AreEqual(FloraSight.PropMost, FloraSight.Props(Radius, 500));
        }

        [Test]
        public void LimitsAreStepsThatOnlyGrowWithTheEye()
        {
            float trees = 0, under = 0, props = 0;
            for (float eye = 0; eye <= 120; eye += .37f)
            {
                float t = FloraSight.Trees(Radius, eye), u = FloraSight.Undergrowth(Radius, eye), p = FloraSight.Props(Radius, eye);
                foreach (float limit in new[] { t, u, p })
                    Assert.AreEqual(0, Mathf.Abs(limit / FloraSight.Step - Mathf.Round(limit / FloraSight.Step)), 1e-4f, $"{limit} m at {eye} m");
                Assert.GreaterOrEqual(t, trees);
                Assert.GreaterOrEqual(u, under);
                Assert.GreaterOrEqual(p, props);
                Assert.That(t, Is.InRange(FloraSight.TreeLeast, FloraSight.TreeMost));
                Assert.That(u, Is.InRange(FloraSight.UnderLeast, FloraSight.UnderMost));
                (trees, under, props) = (t, u, p);
            }
        }

        [Test]
        public void TheEyeHeightIsTheLargerOneAndNeverNegative()
        {
            Assert.AreEqual(12, FloraSight.EyeHeight(352, 350, 340), 1e-3f, "on a hill the mean sphere counts");
            Assert.AreEqual(2, FloraSight.EyeHeight(332, 330, 340), 1e-3f, "in a hollow the ground counts");
            Assert.AreEqual(0, FloraSight.EyeHeight(320, 330, 340), "underground");
        }

        /// <summary>The thinning starts beyond the middle level of detail, so it only ever meets the far meshes.</summary>
        [Test]
        public void ThinningStartsBeyondTheMiddleLevel()
        {
            Assert.Greater(FloraSight.TreeLeast * FloraSight.ThinFrom, FloraRenderer.TreeMiddle);
            Assert.Greater(FloraSight.UnderLeast * FloraSight.ThinFrom, FloraRenderer.UnderMiddle);
        }

        [Test]
        public void OwnLimitsSpreadEvenlyAndBiggerPlantsStayLonger()
        {
            var random = new System.Random(11);
            const int count = 20000, parts = 10;
            var found = new int[parts];
            for (int i = 0; i < count; i++)
            {
                var foot = new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f).normalized * Radius;
                float small = FloraSight.Keep(foot.x, foot.y, foot.z, .85f), big = FloraSight.Keep(foot.x, foot.y, foot.z, 1.18f);
                Assert.AreEqual(small + .25f, big, 1e-4f);
                Assert.That(small, Is.InRange(0f, 1f));
                Assert.That(big, Is.InRange(0f, 1f));
                Assert.That(FloraSight.Share(foot.x, foot.y, foot.z, 1), Is.InRange(FloraSight.ThinFrom, 1f));
                found[Mathf.Min(parts - 1, (int)(small / .75f * parts))]++;
            }
            for (int k = 0; k < parts; k++) Assert.That(found[k], Is.InRange(count / parts * .85f, count / parts * 1.15f), $"part {k}");
        }

        /// <summary>
        /// The arrays leave out a plant beyond its own share of the sorted limit. The shader (Flora.hlsl: end = y (1 - z (1 - keep)))
        /// must have shrunk it to nothing by then, also when the eye has come nearer since the sorting.
        /// </summary>
        [Test]
        public void WhatIsLeftOutHasAlreadyShrunkToNothing()
        {
            var random = new System.Random(3);
            for (int i = 0; i < 2000; i++)
            {
                float limit = Mathf.Lerp(FloraSight.UnderLeast, FloraSight.TreeMost, (float)random.NextDouble());
                float x = (float)random.NextDouble() * Radius, size = Mathf.Lerp(.6f, 1.6f, (float)random.NextDouble());
                Vector4 fade = FloraSight.Fade(limit, 6);
                float end = fade.y * (1 - fade.z * (1 - FloraSight.Keep(x, 0, 0, size)));
                Assert.Less(end + FloraHold.EyeSlack, limit * FloraSight.Share(x, 0, 0, size));
                Assert.AreEqual(6, fade.y - fade.x, 1e-3f, "band");
            }
        }

        [Test]
        public void ALimitGlidesAndIsNeverShownBeyondWhatIsSorted()
        {
            var limit = new FloraLimit(160);
            limit.Want(280, false);
            Assert.AreEqual(280, limit.Sorted, "sorted at once");
            Assert.AreEqual(160, limit.Shown, "shown later");
            float before = limit.Shown;
            for (int i = 0; i < 600 && limit.Shown < 280; i++)
            {
                limit.Glide(1 / 60f);
                Assert.Greater(limit.Shown, before);
                Assert.Less(limit.Shown - before, 4, "no jump");
                Assert.LessOrEqual(limit.Shown, limit.Sorted);
                before = limit.Shown;
            }
            Assert.AreEqual(280, limit.Shown, "arrives within ten seconds");
            limit.Want(160, false);
            Assert.AreEqual(280, limit.Sorted, "kept while the plants shrink");
            for (int i = 0; i < 600; i++)
            {
                limit.Glide(1 / 60f);
                Assert.LessOrEqual(limit.Shown, limit.Sorted);
            }
            Assert.AreEqual(160, limit.Shown);
            Assert.AreEqual(160, limit.Sorted);
        }

        [Test]
        public void ASingleStepDownIsIgnoredAndShotsSwitchAtOnce()
        {
            var limit = new FloraLimit(200);
            limit.Want(200 - FloraSight.Step, false);
            Assert.AreEqual(200, limit.Wanted);
            limit.Want(200 - 2 * FloraSight.Step, false);
            Assert.AreEqual(190, limit.Wanted);
            limit.Want(195, false);
            Assert.AreEqual(195, limit.Wanted, "up at once");
            limit.Want(300, true);
            Assert.AreEqual(300, limit.Shown);
            Assert.AreEqual(300, limit.Sorted);
        }

        /// <summary>Falling plants are drawn one by one up to 90 m from the camera and must be whole there.</summary>
        [Test]
        public void ASingleFallingPlantIsNeverThinnedOut()
        {
            Vector4 fade = FloraRenderer.Properties(true).GetVector("_Fade");
            Assert.AreEqual(0, fade.z, "no thinning");
            Assert.Greater(fade.x, 100);
            Assert.Greater(fade.y, fade.x);
        }
    }
}
