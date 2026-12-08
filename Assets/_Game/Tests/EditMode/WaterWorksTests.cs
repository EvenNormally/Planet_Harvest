using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Reservoirs per water body, the volume-to-level curves of the shipped world and the swell.</summary>
    public class WaterWorksTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private static EarthPlanetField Field => ShippedWorld.Field;
        private static WaterBasins basins;
        private static WaterBasins Basins => basins ??= new WaterBasins(Field);

        // ------------------------------------------------------------------ reservoirs

        [Test]
        public void EveryBodyIsFiniteAndDrawingConservesWater()
        {
            var works = new WaterWorks(new[] { 5 * Unit, 3 * Unit, 100 * Unit });
            Assert.AreEqual(3, works.Count);
            Assert.AreEqual(1, works.Fill(2), 1e-12);
            var tank = new HarvestInventory(50 * Unit, MaterialId.Water);
            long taken = works.Draw(2, 40 * Unit);
            Assert.IsTrue(tank.TryAdd(MaterialId.Water, taken));
            Assert.AreEqual(60 * Unit, works.Remaining(2));
            Assert.AreEqual(.6, works.Fill(2), 1e-12);
            Assert.AreEqual(5 * Unit, works.Draw(0, 9 * Unit), "only what the lake holds");
            Assert.AreEqual(0, works.Draw(0, Unit), "an empty body gives nothing");
            Assert.AreEqual(0, works.Fill(0), 1e-12);
            Assert.AreEqual(3 * Unit, works.Remaining(1), "the other bodies keep their water");
            Assert.AreEqual(0, works.Draw(7, Unit), "unknown body");
            Assert.AreEqual(0, works.Draw(-1, Unit), "no body");
            Assert.AreEqual(0, works.Draw(1, -Unit), "nothing flows back");
            Assert.AreEqual(45 * Unit, works.TotalDrawn);
            long rest = works.Remaining(0) + works.Remaining(1) + works.Remaining(2);
            Assert.AreEqual(108 * Unit, rest + works.TotalDrawn, "nothing is created or lost");
        }

        [Test]
        public void SnapshotRoundtripAndValidation()
        {
            var capacities = new[] { 400 * Unit, 250 * Unit, 240000 * Unit };
            var works = new WaterWorks(capacities);
            works.Draw(0, 12 * Unit + 345);
            works.Draw(2, 9000 * Unit);
            var state = JsonUtility.FromJson<WaterWorksSnapshot>(JsonUtility.ToJson(works.Capture()));
            WaterWorks.Validate(state, capacities);
            Assert.AreEqual(works.TotalDrawn, WaterWorks.Drawn(state));
            var copy = new WaterWorks(capacities);
            int before = copy.Revision;
            copy.Restore(state);
            Assert.AreNotEqual(before, copy.Revision);
            for (int i = 0; i < 3; i++) Assert.AreEqual(works.Remaining(i), copy.Remaining(i));
            copy.Restore(null);
            Assert.AreEqual(0, copy.TotalDrawn, "no state = untouched water");
            // Saves of a world with fewer bodies keep working; the missing ones are full.
            copy.Restore(new WaterWorksSnapshot { drawn = new[] { 7 * Unit } });
            Assert.AreEqual(7 * Unit, copy.TotalDrawn);
            WaterWorks.Validate(null, capacities);
            Assert.AreEqual(0, WaterWorks.Drawn(null));
            state.drawn[1] = 251 * Unit;
            Assert.Throws<InvalidDataException>(() => WaterWorks.Validate(state, capacities), "more than the body holds");
            state.drawn[1] = -1;
            Assert.Throws<InvalidDataException>(() => WaterWorks.Validate(state, capacities), "negative");
            Assert.Throws<InvalidDataException>(() => WaterWorks.Validate(new WaterWorksSnapshot { drawn = new long[4] }, capacities),
                "a body the world does not have");
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterWorks(new[] { 0L }));
        }

        [Test]
        public void TheShippedSettingsGiveEveryBodyItsNominalVolume()
        {
#if UNITY_EDITOR
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<WaterSettings>("Assets/_Game/ScriptableObjects/WaterAndPump.asset");
            Assert.IsNotNull(settings);
            var capacities = settings.Capacities(Field);
            Assert.AreEqual(Field.Lakes.Count, capacities.Length);
            Assert.AreEqual(settings.LakeCubicMetres * Unit, capacities[0], "mountain lake");
            Assert.AreEqual(settings.SeaCubicMetres * Unit, capacities[Field.SeaIndex], "sea");
            for (int i = 1; i < capacities.Length; i++)
                if (i != Field.SeaIndex) Assert.AreEqual(settings.OtherLakeCubicMetres * Unit, capacities[i], Field.Lakes[i].Name);
            Assert.Greater(capacities[Field.SeaIndex], 100 * capacities[0], "the sea is the long project");
#endif
        }

        // ------------------------------------------------------------------ volume-to-level curves

        [Test]
        public void LevelsRunFromTheFullLineToTheBedAndAreMonotonic()
        {
            Assert.AreEqual(Field.Lakes.Count, Basins.Count);
            for (int body = 0; body < Basins.Count; body++)
            {
                string name = Field.Lakes[body].Name;
                Assert.AreEqual(Field.LevelOf(body), Basins.Top(body), 1e-3f, name);
                Assert.Less(Basins.Bed(body), Basins.Top(body) - .4f, name + " has depth");
                Assert.AreEqual(Basins.Top(body), Basins.Level(body, 1), 1e-3f, name + " full");
                Assert.AreEqual(Basins.Bed(body), Basins.Level(body, 0), 1e-3f, name + " empty");
                float last = Basins.Level(body, 0);
                for (int i = 1; i <= 200; i++)
                {
                    float fill = i / 200f;
                    float level = Basins.Level(body, fill);
                    Assert.GreaterOrEqual(level, last, $"{name}: level rises with the fill ({fill})");
                    Assert.AreEqual(fill, Basins.FillAt(body, level), 2e-3f, $"{name}: inverse at {fill}");
                    last = level;
                }
                TestContext.WriteLine($"{name}: top {Basins.Top(body) - Field.Radius:F1} m, bed {Basins.Bed(body) - Field.Radius:F1} m, " +
                    $"level at 75/50/25 % = {Basins.Level(body, .75f) - Field.Radius:F2} / {Basins.Level(body, .5f) - Field.Radius:F2} / " +
                    $"{Basins.Level(body, .25f) - Field.Radius:F2} m");
            }
        }

        [Test]
        public void TheSeaSinksSlowlyAtFirstAndFasterTowardsItsBed()
        {
            int sea = Field.SeaIndex;
            float depth = Basins.Top(sea) - Basins.Bed(sea);
            Assert.Greater(depth, 15, "a deep sea");
            float half = Basins.Top(sea) - Basins.Level(sea, .5f);
            Assert.Less(half, depth * .5f, "with half the water gone the level has dropped by less than half the depth");
            Assert.Greater(half, .5f, "but visibly");
            float firstQuarter = Basins.Top(sea) - Basins.Level(sea, .75f);
            float lastQuarter = Basins.Level(sea, .25f) - Basins.Bed(sea);
            Assert.Less(firstQuarter, lastQuarter, "the wide shallows hold the level, the narrow deep lets it fall");
        }

        [Test]
        public void ProceduralFieldsUseABowl()
        {
            var field = new EarthPlanetField(7, 60);
            var bowl = new WaterBasins(field);
            Assert.AreEqual(field.Lakes.Count, bowl.Count);
            float top = bowl.Top(0), bed = bowl.Bed(0);
            Assert.AreEqual(field.LevelOf(0), top, 1e-3f);
            Assert.Less(bed, top);
            Assert.AreEqual(bed + (top - bed) * .5f, bowl.Level(0, .25f), .02f, "level follows the square root of the fill");
            Assert.AreEqual(.25f, bowl.FillAt(0, bed + (top - bed) * .5f), .01f);
        }

        // ------------------------------------------------------------------ current levels

        /// <summary>A direction of the sea whose original ground lies between two depths below the full level.</summary>
        private static Vector3 SeaSpot(float minDepth, float maxDepth)
        {
            int sea = Field.SeaIndex;
            for (int i = 0; i < 20000; i++)
            {
                Vector3 d = ShippedWorld.Fibonacci(i, 20000);
                if (Field.WaterBodyAt(d) != sea) continue;
                float depth = Field.LevelOf(sea) - Field.SurfaceRadius(d);
                if (depth > minDepth && depth < maxDepth) return d;
            }
            Assert.Fail($"no sea ground between {minDepth} and {maxDepth} m");
            return default;
        }

        [Test]
        public void RuleLevelsFollowTheFillAtOnceAndShownLevelsSmoothly()
        {
            var levels = new WaterLevels(Field);
            int sea = Field.SeaIndex;
            Assert.AreEqual(Field.Lakes.Count, levels.Count);
            Assert.AreEqual(1, levels.Scale(sea), 1e-6f);
            Assert.IsFalse(levels.Step(1), "nothing to move at the start");
            int revision = levels.Revision, shown = levels.ShownRevision;
            levels.SetFill(sea, .5f);
            Assert.AreNotEqual(revision, levels.Revision);
            Assert.AreEqual(levels.Basins.Level(sea, .5f), levels.Level(sea), "rules see the new level at once");
            Assert.AreEqual(Field.LevelOf(sea), levels.Shown(sea), "the picture has not moved yet");
            Assert.AreEqual(shown, levels.ShownRevision);
            Assert.IsTrue(levels.Step(.1f));
            Assert.Less(levels.Shown(sea), Field.LevelOf(sea));
            Assert.Greater(levels.Shown(sea), levels.Level(sea), "on its way");
            for (int i = 0; i < 200; i++) levels.Step(.05f);
            Assert.AreEqual(levels.Level(sea), levels.Shown(sea), "arrived");
            Assert.IsFalse(levels.Step(1));
            Assert.Less(levels.Scale(sea), 1);
            revision = levels.Revision;
            levels.SetFill(sea, .5f);
            Assert.AreEqual(revision, levels.Revision, "no change, no revision");
            levels.SetFill(sea, 1);
            levels.Snap();
            Assert.AreEqual(Field.LevelOf(sea), levels.Shown(sea), "loading snaps");
            for (int body = 0; body < levels.Count; body++)
                if (body != sea) Assert.AreEqual(Field.LevelOf(body), levels.Level(body), Field.Lakes[body].Name + " untouched");
        }

        [Test]
        public void DepthAndTheWaterRuleFollowTheSinkingLevel()
        {
            var levels = new WaterLevels(Field);
            int sea = Field.SeaIndex;
            float full = Field.LevelOf(sea);
            Vector3 shallow = SeaSpot(1.5f, 3f), deep = SeaSpot(15, 24);
            float shallowGround = Field.SurfaceRadius(shallow), deepGround = Field.SurfaceRadius(deep);
            Assert.IsTrue(levels.TryDepth(shallow * (full - 1), out float depth));
            Assert.AreEqual(1, depth, 1e-3f);
            Assert.IsTrue(levels.TryDepth(shallow * (full + 1), out depth), "just above the surface");
            Assert.AreEqual(-1, depth, 1e-3f);
            Assert.IsFalse(levels.TryDepth(shallow * (full + 3), out _), "high above the water");
            Assert.IsTrue(levels.InWater(shallow * (shallowGround + .1f)), "the full sea covers the shallows");
            Assert.IsFalse(levels.InWater(shallow * (full + 1)), "air above the water is not water");
            // Half the sea is gone: the shallows are dry land, the deep still carries.
            levels.SetFill(sea, .5f);
            levels.Snap();
            float half = levels.Level(sea);
            Assert.Less(half, shallowGround, "the level fell below the shallows");
            Assert.IsFalse(levels.TryDepth(shallow * (shallowGround + .1f), out _), "no swimming over dry ground");
            Assert.IsFalse(levels.InWater(shallow * (shallowGround + .1f)), "dry ground can be built on");
            Assert.IsTrue(levels.TryDepth(deep * (deepGround + 1), out depth));
            Assert.AreEqual(half - deepGround - 1, depth, 1e-2f, "depth below the lowered surface");
            Assert.IsTrue(levels.InWater(deep * (deepGround + .1f)));
            // Empty: no water anywhere in the body.
            levels.SetFill(sea, 0);
            levels.Snap();
            Assert.IsTrue(levels.Empty(sea));
            Assert.IsFalse(levels.TryDepth(deep * (deepGround + .2f), out _));
            Assert.IsFalse(levels.InWater(deep * (deepGround + .1f)));
            Assert.IsFalse(levels.InWater(Vector3.zero), "the centre is no direction");
            Assert.IsFalse(levels.Empty(0), "the mountain lake is still full");
        }

        // ------------------------------------------------------------------ swell

        [Test]
        public void TheSwellStaysWithinItsAmplitudeAndMoves()
        {
            var waves = new WaterWaves(Field.Lakes[Field.SeaIndex].Direction, Field.Radius);
            Assert.AreEqual(WaterWaves.Count, waves.Vectors.Length);
            Assert.AreEqual(WaterWaves.Count, waves.Amplitudes.Length);
            Assert.That(waves.MaxHeight, Is.InRange(.15f, .3f), "a gentle swell");
            float low = float.MaxValue, high = float.MinValue, moved = 0;
            for (int i = 0; i < 4000; i++)
            {
                Vector3 d = ShippedWorld.Fibonacci(i, 4000);
                float h = waves.Height(d, 3.7f);
                Assert.LessOrEqual(Mathf.Abs(h), waves.MaxHeight + 1e-4f);
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
                moved = Mathf.Max(moved, Mathf.Abs(waves.Height(d, 4.7f) - h));
            }
            Assert.Greater(high, waves.MaxHeight * .5f, "crests");
            Assert.Less(low, -waves.MaxHeight * .5f, "troughs");
            Assert.Greater(moved, .05f, "the surface moves with time");
        }

        [Test]
        public void TheSwellIsSmoothOnTheWaterGridAndTrueToLengthOnTheSea()
        {
            Vector3 centre = Field.Lakes[Field.SeaIndex].Direction;
            var waves = new WaterWaves(centre, Field.Radius);
            // Neighbouring vertices of the 2.5-m water grid differ by a small share of the swell everywhere (no seam).
            float step = 2.5f / Field.Radius, worst = 0;
            for (int i = 0; i < 3000; i++)
            {
                Vector3 d = ShippedWorld.Fibonacci(i, 3000);
                Vector3 side = Vector3.Cross(d, Mathf.Abs(d.y) < .9f ? Vector3.up : Vector3.right).normalized;
                Vector3 next = (d + side * step).normalized;
                worst = Mathf.Max(worst, Mathf.Abs(waves.Height(next, 1) - waves.Height(d, 1)));
            }
            Assert.Less(worst, waves.MaxHeight * .75f, "no jump between neighbouring vertices");
            // At the sea's centre every wave vector lies in the tangent plane: the shortest wave is 10 m long.
            for (int w = 0; w < WaterWaves.Count; w++)
            {
                Vector3 k = waves.Vectors[w];
                Assert.AreEqual(0, Vector3.Dot(k.normalized, centre), 1e-4f, "wave " + w + " runs along the sea");
                Assert.GreaterOrEqual(2 * Mathf.PI / k.magnitude, 10 - 1e-3f, "at least four quads per wave");
                Assert.Greater(waves.Vectors[w].w, 0, "it travels");
            }
        }

        [Test]
        public void TheSwellFadesOutAtTheShore()
        {
            Assert.AreEqual(0, WaterWaves.ShoreFade(0));
            Assert.AreEqual(0, WaterWaves.ShoreFade(-2), "dry ground");
            Assert.AreEqual(.5f, WaterWaves.ShoreFade(WaterWaves.FullDepth * .5f), 1e-5f);
            Assert.AreEqual(1, WaterWaves.ShoreFade(9));
            Assert.Greater(WaterWaves.ScaleOf(WaterKind.Sea), WaterWaves.ScaleOf(WaterKind.Lake), "lakes are calmer than the sea");
        }
    }
}
