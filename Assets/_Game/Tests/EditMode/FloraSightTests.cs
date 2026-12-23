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

        /// <summary>
        /// The thinning starts beyond the middle level of detail and the slack of the sorting, so it only ever meets far meshes.
        /// </summary>
        [Test]
        public void ThinningStartsBeyondTheMiddleLevel()
        {
            Assert.Greater(FloraSight.TreeLeast * FloraSight.ThinFrom, FloraRenderer.TreeMiddle + FloraHold.EyeSlack);
            Assert.Greater(FloraSight.UnderLeast * FloraSight.ThinFrom, FloraRenderer.UnderMiddle + FloraHold.EyeSlack);
        }

        /// <summary>
        /// Nothing is ever missing or smaller: wherever the eye went since the sorting, one of the arrays that hold the plant draws
        /// it whole, and no level that would show anything was left out.
        /// </summary>
        [Test]
        public void OneLevelIsAlwaysWholeAlsoWhenTheEyeMoved()
        {
            foreach (bool tree in new[] { true, false }) CheckHandOver(tree, 0, FloraSight.SeenLevels, 120);
            // Shadows end without a next level: whole up to the band before their end.
            CheckHandOver(true, FloraSight.SeenLevels, 2, FloraSight.ShadowFar - FloraSight.ShadowFarBand - FloraHold.EyeSlack);
        }

        private static void CheckHandOver(bool tree, int first, int count, float farthest)
        {
            var distances = new System.Collections.Generic.List<float>();
            for (float distance = 0; distance < farthest; distance += .037f) distances.Add(distance);
            for (int level = first; level < first + count; level++)
            {
                Vector4 lod = FloraSight.Lod(tree, level);
                Vector2 limits = FloraSight.LodReach(tree, level, FloraHold.EyeSlack);
                foreach (float edge in new[] { lod.x, lod.y, lod.z, lod.w, limits.x, float.IsInfinity(limits.y) ? 0 : limits.y })
                    foreach (float moved in new[] { -FloraHold.EyeSlack, 0, FloraHold.EyeSlack })
                        if (edge + moved >= 0 && edge + moved < farthest) distances.Add(edge + moved);
            }
            foreach (float distance in distances)
            foreach (float moved in new[] { -FloraHold.EyeSlack, 0, FloraHold.EyeSlack })
            {
                int whole = 0, held = 0;
                for (int level = first; level < first + count; level++)
                {
                    Vector4 lod = FloraSight.Lod(tree, level);
                    Vector2 reach = FloraSight.LodReach(tree, level, FloraHold.EyeSlack);
                    float size = FloraSight.LodSize(lod, distance + moved);
                    Assert.That(size, Is.InRange(0f, 1f));
                    if (distance >= reach.x && distance < reach.y)
                    {
                        held++;
                        if (size == 1) whole++;
                    }
                    // A change at once (no band) is made by the arrays alone: the shader would draw that level anywhere.
                    else if (distance < reach.x ? lod.y > 0 : lod.w > 0)
                        Assert.AreEqual(0, size, 1e-4f, $"level {level} is missing at {distance} m, eye {moved} m");
                }
                Assert.AreEqual(1, whole, $"tree {tree}, levels from {first}, {distance} m, eye {moved} m: one whole copy");
                Assert.LessOrEqual(held, 2, $"{distance} m: never in three arrays");
            }
        }

        [Test]
        public void ALevelGrowsAndShrinksSteadilyAndIsGoneOutsideItsRange()
        {
            foreach (bool tree in new[] { true, false })
            for (int level = 0; level < (tree ? FloraSight.DetailLevels : FloraSight.SeenLevels); level++)
            {
                Vector4 lod = FloraSight.Lod(tree, level);
                string which = $"tree {tree}, level {level}";
                float before = lod.y > 0 ? 0 : 1;
                for (float distance = 0; distance <= 120; distance += .02f)
                {
                    float size = FloraSight.LodSize(lod, distance);
                    bool growing = lod.w <= 0 || distance < lod.z;
                    if (growing) Assert.GreaterOrEqual(size, before, $"{which} grows at {distance} m");
                    else Assert.LessOrEqual(size, before, $"{which} shrinks at {distance} m");
                    // A band of no width (trees) is a change at once; only real bands must be free of jumps.
                    bool atOnce = growing ? lod.y > 0 && lod.y <= lod.x : lod.w <= lod.z;
                    if (!atOnce) Assert.Less(Mathf.Abs(size - before), FloraSight.LodLeast + .05f, $"{which}: no jump at {distance} m");
                    before = size;
                }
                if (lod.y > 0)
                {
                    Assert.LessOrEqual(lod.x, lod.y, which);
                    Assert.AreEqual(0, FloraSight.LodSize(lod, 0), which);
                    if (lod.x < lod.y) Assert.AreEqual(0, FloraSight.LodSize(lod, lod.x), which);
                    Assert.AreEqual(1, FloraSight.LodSize(lod, lod.y), which);
                }
                else Assert.AreEqual(1, FloraSight.LodSize(lod, 0), which);
                if (lod.w > 0)
                {
                    Assert.Less(lod.y, lod.z, which + ": whole in between");
                    Assert.LessOrEqual(lod.z, lod.w, which);
                    Assert.AreEqual(0, FloraSight.LodSize(lod, lod.w), 1e-6f, which);
                    Assert.AreEqual(0, FloraSight.LodSize(lod, 200), 1e-6f, which);
                }
                else Assert.AreEqual(1, FloraSight.LodSize(lod, 300), which);
            }
        }

        /// <summary>Falling plants use the same shader with _Lod = 0 and must be whole at any distance.</summary>
        [Test]
        public void WithoutBandsAPlantIsWhole()
        {
            foreach (bool tree in new[] { true, false })
                Assert.AreEqual(Vector4.zero, FloraRenderer.Properties(tree).GetVector("_Lod"));
            foreach (float distance in new[] { 0f, 10, 35, 80, 300 }) Assert.AreEqual(1, FloraSight.LodSize(Vector4.zero, distance));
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
