using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Planets.Flora;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Plants that are in memory do not come out of the ground again: the camera walks, rides and rises along fixed ways
    /// and the test counts what a player would see as popping (moving limits, copies between two levels, sectors that are
    /// generated inside the picture or a second time).
    /// </summary>
    public class FloraPopPlayTests
    {
        private struct Way
        {
            public float LimitTravel, Growing, Changing;
            public int Late, Again, Generated, Frames, Samples;

            public override string ToString() =>
                $"limit travel {LimitTravel:0.0} m, late sectors {Late}, generated {Generated} (again {Again}), " +
                $"growing {(Samples > 0 ? Growing / Samples : 0):0} plants, between levels {(Samples > 0 ? Changing / Samples : 0):0} plants, {Frames} frames";
        }

        [TearDown]
        public void ReleaseInput()
        {
            FloraQuality.Reset();
            GameDriver.DisposeCurrent();
        }

        [UnityTest]
        public IEnumerator Pop01_LoadedPlantsDoNotComeOutOfTheGroundAgain()
        {
            FloraQuality.Reset();
            using var game = new GameDriver();
            yield return game.Load();
            // The settings of this machine must not decide the test.
            FloraQuality.Reach = FloraReach.Medium;
            FloraQuality.Preload = FloraPreload.Around;
            var miner = game.Miner;
            var flora = miner.Flora;
            var renderer = flora.Renderer;
            var field = miner.Planet.Earth;
            var planet = miner.Planet.transform;
            Vector3 start = field.SpawnDirection.normalized;
            Vector3 axis = Vector3.Cross(start, Mathf.Abs(start.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 feet = planet.TransformPoint(start * field.SurfaceRadius(start)), up = planet.TransformDirection(start);
            miner.Place(Station.CrewLocation.Planet, feet + up * 1.2f, Quaternion.LookRotation(planet.TransformDirection(Vector3.Cross(axis, start)), up));
            yield return new WaitForSeconds(.5f);
            game.Player.enabled = false;
            miner.GetComponent<Rigidbody>().isKinematic = true;
            var view = miner.GetComponentInChildren<Camera>().transform;
            renderer.LoadAll(view.position);
            yield return new WaitForSecondsRealtime(1);

            var walk = new Way();
            yield return Travel(view, planet, field, renderer, flora, start, axis, 0, 100, 5, 1.7f, 1.7f, w => walk = w);
            Debug.Log($"[FloraPop] walk 100 m at 5 m/s: {walk}");
            var ride = new Way();
            yield return Travel(view, planet, field, renderer, flora, start, axis, 100, 400, 25, 2.5f, 2.5f, w => ride = w);
            Debug.Log($"[FloraPop] ride 300 m at 25 m/s: {ride}");
            // Away for longer than the old keeping time, then the same way back.
            yield return new WaitForSecondsRealtime(10);
            var back = new Way();
            yield return Travel(view, planet, field, renderer, flora, start, axis, 400, 0, 25, 2.5f, 2.5f, w => back = w);
            Debug.Log($"[FloraPop] back 400 m at 25 m/s: {back}");
            var rise = new Way();
            yield return Travel(view, planet, field, renderer, flora, start, axis, 0, 0, 0, 2, 14, w => rise = w, 4);
            var sink = new Way();
            yield return Travel(view, planet, field, renderer, flora, start, axis, 0, 0, 0, 14, 2, w => sink = w, 4);
            Debug.Log($"[FloraPop] camera 2 m to 14 m: {rise}; back down: {sink}");
            Debug.Log($"[FloraPop] sectors in memory {flora.LoadedSectors}, limits {renderer.TreeLimit}/{renderer.UnderLimit} m, " +
                      $"{renderer.DrawnPlants} plants, {renderer.DrawCalls} calls, renderer {renderer.LastFrameMs:0.00} ms");

            Assert.AreEqual(0, walk.LimitTravel + ride.LimitTravel + back.LimitTravel + rise.LimitTravel + sink.LimitTravel, .01f,
                "the limits stay where they are while the eye moves");
            Assert.AreEqual(0, walk.Changing + ride.Changing + back.Changing, "no plant is drawn as a growing or shrinking copy between two levels");
            Assert.AreEqual(0, walk.Late + ride.Late + back.Late, "no sector is generated when its plants may already show");
            Assert.AreEqual(0, back.Again, "what was loaded on the way out is still there on the way back");
        }

        /// <summary>
        /// Moves the camera along a great circle from <paramref name="from"/> to <paramref name="to"/> metres at a speed, at a
        /// height above the ground that goes from <paramref name="low"/> to <paramref name="high"/>. Speed 0: stands for
        /// <paramref name="seconds"/>.
        /// </summary>
        private static IEnumerator Travel(Transform view, Transform planet, Planets.EarthPlanetField field, FloraRenderer renderer, FloraWorld flora,
            Vector3 start, Vector3 axis, float from, float to, float speed, float low, float high, System.Action<Way> done, float seconds = 0)
        {
            var way = new Way();
            int late = renderer.LateSectors, again = flora.RegeneratedSectors, generated = flora.GeneratedSectors;
            float trees = renderer.ShownTreeLimit, under = renderer.ShownUnderLimit;
            float length = Mathf.Abs(to - from), gone = 0, time = 0;
            float total = speed > 0 ? length / speed : seconds;
            while (time < total)
            {
                float step = Mathf.Min(Time.unscaledDeltaTime, .05f);
                time += step;
                gone = Mathf.Min(length, gone + speed * step);
                float share = total > 0 ? Mathf.Clamp01(time / total) : 1, metres = Mathf.MoveTowards(from, to, gone);
                Vector3 direction = Quaternion.AngleAxis(metres / field.Radius * Mathf.Rad2Deg, axis) * start;
                Vector3 ahead = Vector3.Cross(axis, direction) * (to >= from ? 1 : -1);
                Vector3 eye = planet.TransformPoint(direction * (field.SurfaceRadius(direction) + Mathf.Lerp(low, high, share)));
                view.SetPositionAndRotation(eye, Quaternion.LookRotation(planet.TransformDirection(ahead), planet.TransformDirection(direction)));
                yield return null;
                way.Frames++;
                way.LimitTravel += Mathf.Abs(renderer.ShownTreeLimit - trees) + Mathf.Abs(renderer.ShownUnderLimit - under);
                trees = renderer.ShownTreeLimit;
                under = renderer.ShownUnderLimit;
                if (way.Frames % 12 != 0) continue;
                renderer.CountUnfinished(eye, out int growing, out int changing);
                way.Growing += growing;
                way.Changing += changing;
                way.Samples++;
            }
            // The limits may still glide after the eye has arrived.
            float end = Time.realtimeSinceStartup + 3;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                way.LimitTravel += Mathf.Abs(renderer.ShownTreeLimit - trees) + Mathf.Abs(renderer.ShownUnderLimit - under);
                trees = renderer.ShownTreeLimit;
                under = renderer.ShownUnderLimit;
            }
            way.Late = renderer.LateSectors - late;
            way.Again = flora.RegeneratedSectors - again;
            way.Generated = flora.GeneratedSectors - generated;
            done(way);
        }
    }
}
