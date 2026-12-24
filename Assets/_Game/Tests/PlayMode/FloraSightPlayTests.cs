using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Planets.Flora;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The drawing limits of the vegetation come from the setting and stay where they are when the camera rises.</summary>
    public class FloraSightPlayTests
    {
        [TearDown]
        public void ReleaseInput()
        {
            FloraQuality.Reset();
            GameDriver.DisposeCurrent();
        }

        [UnityTest]
        public IEnumerator TheLimitsFollowTheSettingAndNotTheHeightOfTheCamera()
        {
            using var game = new GameDriver();
            yield return game.Load();
            FloraQuality.Reach = FloraReach.Medium;
            FloraQuality.Preload = FloraPreload.Off;
            var miner = game.Miner;
            var renderer = miner.Flora.Renderer;
            var field = miner.Planet.Earth;
            var planet = miner.Planet.transform;
            Vector3 direction = field.SpawnDirection.normalized;
            Vector3 feet = planet.TransformPoint(direction * field.SurfaceRadius(direction)), up = planet.TransformDirection(direction);
            Vector3 along = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            miner.Place(Station.CrewLocation.Planet, feet + up * 1.2f, Quaternion.LookRotation(along, up));
            yield return new WaitForSeconds(.5f);

            // Only the camera is lifted; the scene goes with the test, so nothing has to be put back.
            game.Player.enabled = false;
            miner.GetComponent<Rigidbody>().isKinematic = true;
            var view = miner.GetComponentInChildren<Camera>().transform;
            view.SetPositionAndRotation(feet + up * 2, Quaternion.LookRotation(along, up));
            yield return Settled(renderer);
            Expect(renderer, FloraRange.Of(FloraReach.Medium));

            view.SetPositionAndRotation(feet + up * 45, Quaternion.LookRotation(along - up * .3f, up));
            yield return Settled(renderer);
            Expect(renderer, FloraRange.Of(FloraReach.Medium));
            Assert.Less(renderer.DrawnPlants, 30000, "plants drawn from above");
            Debug.Log($"[Flora] from 45 m: limits {renderer.TreeLimit}/{renderer.UnderLimit} m, {renderer.DrawnPlants} plants, " +
                      $"{renderer.DrawCalls} calls, {renderer.LastFrameMs:0.00} ms");

            // A wider setting glides out, a smaller one glides back in.
            FloraQuality.Reach = FloraReach.High;
            yield return Settled(renderer);
            Expect(renderer, FloraRange.Of(FloraReach.High));
            Debug.Log($"[Flora] from 45 m, high: limits {renderer.TreeLimit}/{renderer.UnderLimit} m, {renderer.DrawnPlants} plants, " +
                      $"{renderer.DrawCalls} calls, {renderer.LastFrameMs:0.00} ms");
            FloraQuality.Reach = FloraReach.Low;
            yield return Settled(renderer);
            Expect(renderer, FloraRange.Of(FloraReach.Low));
        }

        /// <summary>Waits for the next scan and until the shown limit has arrived at the sorted one.</summary>
        private static IEnumerator Settled(FloraRenderer renderer)
        {
            yield return new WaitForSecondsRealtime(.6f);
            // Coming down, the sorted limit drops only at the end of the glide, so both must agree for a moment.
            float end = Time.realtimeSinceStartup + 30;
            while (Time.realtimeSinceStartup < end && (Shader.GetGlobalVector("_PH_FloraFar").x != renderer.TreeLimit ||
                   renderer.ShownTreeLimit != renderer.TreeLimit || renderer.ShownUnderLimit != renderer.UnderLimit)) yield return null;
            yield return null;
        }

        private static void Expect(FloraRenderer renderer, FloraRange range)
        {
            Assert.AreEqual(range.Trees, renderer.TreeLimit, .01f);
            Assert.AreEqual(range.Under, renderer.UnderLimit, .01f);
            Vector4 told = Shader.GetGlobalVector("_PH_FloraFar");
            Assert.AreEqual(renderer.TreeLimit, told.x, .01f, "the terrain knows the limit");
            Assert.AreEqual(told.x * FloraSight.ThinFrom, told.z, .01f, "and where the trees thin out");
        }
    }
}
