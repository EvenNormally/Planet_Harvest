using NUnit.Framework;
using PlanetHarvest.Planets.Flora;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// How far plants are drawn: the limits are fixed by the setting, every plant ends at a limit of its own, levels of
    /// detail change at once, and what the renderer leaves out has already shrunk to nothing in the shader.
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
        public void EveryRangeIsWiderThanTheOneBeforeAndTheSmallestIsTheBaseOfTheRenderer()
        {
            Assert.AreEqual(3, FloraRange.Count);
            var low = FloraRange.Of(FloraReach.Low);
            Assert.AreEqual(FloraRenderer.TreeFar, low.Trees, "the base of the renderer");
            Assert.AreEqual(FloraRenderer.UnderFar, low.Under);
            for (int i = 1; i < FloraRange.Count; i++)
            {
                var before = FloraRange.Of((FloraReach)(i - 1));
                var range = FloraRange.Of((FloraReach)i);
                Assert.Greater(range.Trees, before.Trees);
                Assert.Greater(range.Under, before.Under);
                Assert.Greater(range.Props, before.Props);
                Assert.Greater(range.Trees, range.Under, "trees show farther than bushes");
            }
            Assert.AreEqual(FloraRange.Of(FloraReach.High).Trees, FloraRange.Of((FloraReach)99).Trees, "an unknown value is the nearest known one");
        }

        /// <summary>
        /// From the middle range on, the first plants end about where the ground of the small planet hides them from somebody
        /// on foot anyway: trees and bushes grow behind the horizon instead of inside the picture.
        /// </summary>
        [Test]
        public void FromTheMiddleRangeOnThinningStartsAtTheHorizonOfAWalker()
        {
            float treeTops = FloraSight.Horizon(Radius, OnFoot) + FloraSight.Horizon(Radius, FloraSight.TreeHeight);
            float bushTops = FloraSight.Horizon(Radius, OnFoot) + FloraSight.Horizon(Radius, 1);
            for (int i = (int)FloraReach.Medium; i < FloraRange.Count; i++)
            {
                var range = FloraRange.Of((FloraReach)i);
                Assert.GreaterOrEqual(range.Trees * FloraSight.ThinFrom, treeTops - 2, $"trees at {(FloraReach)i}");
                Assert.GreaterOrEqual(range.Under * FloraSight.ThinFrom, bushTops - 2, $"undergrowth at {(FloraReach)i}");
            }
        }

        [Test]
        public void PlantsGrowOverATenthOfTheirLimit()
        {
            for (int i = 0; i < FloraRange.Count; i++)
            {
                var range = FloraRange.Of((FloraReach)i);
                Vector4 fade = FloraSight.Fade(range.Trees, range.TreeBand);
                Assert.AreEqual(range.Trees * FloraRange.BandShare, fade.y - fade.x, 1e-3f);
                Assert.GreaterOrEqual(range.TreeBand, 15.99f, "slow enough for a fast ride");
                Assert.GreaterOrEqual(range.UnderBand, 6.99f);
            }
        }

        [Test]
        public void TheSettingSaysWhatStaysInMemory()
        {
            var range = FloraRange.Of(FloraReach.Medium);
            Assert.AreEqual(0, range.Kept(FloraPreload.Off));
            Assert.AreEqual(range.Trees * FloraRange.AroundFactor, range.Kept(FloraPreload.Around));
            Assert.IsTrue(float.IsPositiveInfinity(range.Kept(FloraPreload.Planet)));
            Assert.AreEqual(FloraRange.KeepSeconds, FloraRange.KeptFor(FloraPreload.Off));
            Assert.AreEqual(FloraRange.AroundSeconds, FloraRange.KeptFor(FloraPreload.Around));
            Assert.IsTrue(float.IsPositiveInfinity(FloraRange.KeptFor(FloraPreload.Planet)));
            Assert.AreEqual(FloraPreload.Planet, FloraQuality.Sanitize((FloraPreload)7));
            Assert.AreEqual(FloraReach.Low, FloraQuality.Sanitize((FloraReach)(-2)));
        }

        /// <summary>No level hands over by size any more (#463): nothing grows out of the ground for a change of level.</summary>
        [Test]
        public void NoLevelOfTheSeenPlantsHasABand()
        {
            foreach (bool tree in new[] { true, false })
            for (int level = 0; level < FloraSight.SeenLevels; level++)
            {
                Assert.AreEqual(Vector4.zero, FloraSight.Lod(tree, level), $"tree {tree}, level {level}");
                Vector2 reach = FloraSight.LodReach(tree, level, FloraHold.EyeSlack);
                if (level > 0) Assert.AreEqual(FloraSight.LodReach(tree, level - 1, FloraHold.EyeSlack).y, reach.x, "the levels meet exactly");
            }
        }

        /// <summary>
        /// The thinning starts beyond the middle level of detail and the slack of the sorting, so it only ever meets far meshes.
        /// </summary>
        [Test]
        public void ThinningStartsBeyondTheMiddleLevel()
        {
            var least = FloraRange.Of(FloraReach.Low);
            Assert.Greater(least.Trees * FloraSight.ThinFrom, FloraRenderer.TreeMiddle + FloraHold.EyeSlack);
            Assert.Greater(least.Under * FloraSight.ThinFrom, FloraRenderer.UnderMiddle + FloraHold.EyeSlack);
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
                float limit = Mathf.Lerp(FloraRange.Of(FloraReach.Low).Under, FloraRange.Of(FloraReach.High).Trees, (float)random.NextDouble());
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
        public void TheSameLimitChangesNothingAndShotsSwitchAtOnce()
        {
            var limit = new FloraLimit(220);
            limit.Want(220, false);
            Assert.AreEqual(220, limit.Wanted);
            Assert.AreEqual(220, limit.Shown);
            limit.Want(160, false);
            Assert.AreEqual(160, limit.Wanted, "a smaller setting");
            Assert.AreEqual(220, limit.Sorted, "kept while the plants shrink");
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
