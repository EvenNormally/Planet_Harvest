using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Planets.Flora;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The drawing limits of the vegetation follow the height of the camera in the running game.</summary>
    public class FloraSightPlayTests
    {
        [TearDown]
        public void ReleaseInput() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator TheLimitsFollowTheHeightOfTheCamera()
        {
            using var game = new GameDriver();
            yield return game.Load();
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
            Expect(renderer, field.Radius, FloraSight.EyeHeight(field.SurfaceRadius(direction) + 2, field.SurfaceRadius(direction), field.Radius));
            float low = renderer.TreeLimit;

            view.SetPositionAndRotation(feet + up * 45, Quaternion.LookRotation(along - up * .3f, up));
            yield return Settled(renderer);
            Expect(renderer, field.Radius, FloraSight.EyeHeight(field.SurfaceRadius(direction) + 45, field.SurfaceRadius(direction), field.Radius));
            Assert.Greater(renderer.TreeLimit, low, "from above the forest shows farther");
            Assert.Less(renderer.DrawnPlants, 30000, "plants drawn from above");
            Debug.Log($"[Flora] from 45 m: limits {renderer.TreeLimit}/{renderer.UnderLimit} m, {renderer.DrawnPlants} plants, " +
                      $"{renderer.DrawCalls} calls, {renderer.LastFrameMs:0.00} ms");

            view.SetPositionAndRotation(feet + up * 2, Quaternion.LookRotation(along, up));
            yield return Settled(renderer);
            Assert.LessOrEqual(renderer.TreeLimit, low + FloraSight.Step, "back on the ground the limit comes back");
        }

        /// <summary>Waits for the next scan and until the shown limit has arrived at the sorted one.</summary>
        private static IEnumerator Settled(FloraRenderer renderer)
        {
            yield return new WaitForSecondsRealtime(.6f);
            // Coming down, the sorted limit drops only at the end of the glide, so both must agree for a moment.
            float end = Time.realtimeSinceStartup + 20;
            while (Time.realtimeSinceStartup < end && Shader.GetGlobalVector("_PH_FloraFar").x != renderer.TreeLimit) yield return null;
            yield return null;
        }

        private static void Expect(FloraRenderer renderer, float radius, float eyeHeight)
        {
            // A single step down is ignored on purpose.
            Assert.AreEqual(FloraSight.Trees(radius, eyeHeight), renderer.TreeLimit, FloraSight.Step + .01f);
            Assert.AreEqual(FloraSight.Undergrowth(radius, eyeHeight), renderer.UnderLimit, FloraSight.Step + .01f);
            Vector4 told = Shader.GetGlobalVector("_PH_FloraFar");
            Assert.AreEqual(renderer.TreeLimit, told.x, .01f, "the terrain knows the limit");
            Assert.AreEqual(told.x * FloraSight.ThinFrom, told.z, .01f, "and where the trees thin out");
        }
    }
}
