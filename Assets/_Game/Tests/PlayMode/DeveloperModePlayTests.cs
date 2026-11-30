using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Sprint, developer flight and developer shortcuts on the 150-m planet.</summary>
    public class DeveloperModePlayTests
    {
        private static IEnumerator Run(RadialPlayer player, Keyboard keys, Key[] held, float seconds, System.Action<float> sample)
        {
            InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(held));
            InputSystem.Update();
            float end = Time.time + seconds;
            while (Time.time < end) { sample?.Invoke(Time.time); yield return new WaitForFixedUpdate(); }
            InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            InputSystem.Update();
        }

        [UnityTest]
        public IEnumerator SprintIsFasterAndFlightIgnoresGravityAndCollision()
        {
            var keys = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.5f);
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var player = miner.GetComponent<RadialPlayer>();
            var body = player.GetComponent<Rigidbody>();
            float walk = 0, sprint = 0;
            yield return Run(player, keys, new[] { Key.W }, 1.5f, _ => walk = Mathf.Max(walk, Vector3.ProjectOnPlane(body.linearVelocity, player.transform.up).magnitude));
            yield return new WaitForSeconds(.3f);
            yield return Run(player, keys, new[] { Key.W, Key.LeftShift }, 1.5f, _ =>
                sprint = Mathf.Max(sprint, Vector3.ProjectOnPlane(body.linearVelocity, player.transform.up).magnitude));
            Assert.Greater(walk, 2, "Walks");
            Assert.AreEqual(walk * RadialPlayer.SprintFactor, sprint, walk * .15f, "Sprint is 1.75 times the walking speed");

            // Flight: rises with Space, passes through the ground with C (noclip), no gravity.
            Assert.IsTrue(DeveloperMode.Allowed, "Editor runs allow the developer mode");
            player.Flying = true;
            Vector3 centre = miner.Planet.transform.position;
            float start = Vector3.Distance(body.position, centre);
            yield return Run(player, keys, new[] { Key.Space }, 1f, null);
            float up = Vector3.Distance(body.position, centre);
            Assert.Greater(up - start, 8, "Rises");
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(up, Vector3.Distance(body.position, centre), .3f, "Hovers without gravity");
            yield return Run(player, keys, new[] { Key.C }, 1.4f, null);
            Assert.Less(Vector3.Distance(body.position, centre), start - 4, "Sinks into the ground: no collision");
            player.Flying = false;
            InputSystem.RemoveDevice(keys);
        }

        [UnityTest]
        public IEnumerator ShortcutsTaintTheSaveButItStillSavesAndLoads()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.NotNull(developer);
            Assert.IsFalse(DeveloperMode.Tainted);
            var freight = miner.Elevator.Freight;
            typeof(DeveloperMode).GetMethod("CompleteContract", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(developer, null);
            Assert.AreEqual(1, freight.CompletedContracts, "The landing contract is fulfilled");
            Assert.IsTrue(DeveloperMode.Tainted);
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status, "A developer save skips the balance check");
                Assert.IsTrue(ExpeditionSnapshot.Read(path).developer);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(1, freight.CompletedContracts);
            }
            finally
            {
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".bak");
            }
        }
    }
}
