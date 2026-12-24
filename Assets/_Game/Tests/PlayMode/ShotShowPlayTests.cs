using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Shots of every size as the developer panel stages them: picture only, the freight stays as it is.</summary>
    public class ShotShowPlayTests
    {
        [UnityTest]
        public IEnumerator StagedShotsRunToTheEndWithoutTouchingTheFreight()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.4f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var show = mining.GetComponent<ShotShow>();
            Assert.IsNotNull(show);
            var cannon = mining.Elevator;
            var view = Camera.main;
            var rest = view.transform.localPosition;
            int arrivals = cannon.Freight.Arrivals, stages = cannon.Freight.CompletedContracts, blasts = 0, landed = 0;
            cannon.ShotFired += () => blasts++;
            cannon.ShotArrived += () => landed++;
            try
            {
                Assert.IsTrue(cannon.StageShot(ShotProfile.OfGrade(ShotKind.Water, 5)));
                Time.timeScale = 6;
                yield return Until(() => cannon.Firing.Fired);
                Assert.AreEqual(1, blasts);
                yield return null;
                Assert.IsTrue(cannon.Blast.JetVisible, "Water leaves as a jet.");
                Assert.IsFalse(cannon.Blast.ShellVisible);
                yield return Until(() => landed > 0);
                yield return null;
                Assert.AreEqual(1, landed);
                Assert.IsTrue(show.BannerShown, "The largest shots bring the banner.");
                Assert.IsFalse(show.Cutting, "The camera is long back.");
                yield return Until(() => !cannon.Staged);

                Assert.IsTrue(cannon.StageShot(ShotProfile.OfGrade(ShotKind.Solid, 1)));
                yield return Until(() => cannon.Firing.Fired);
                yield return null;
                Assert.IsTrue(cannon.Blast.ShellVisible);
                Assert.IsFalse(cannon.Blast.JetVisible);
                Assert.IsFalse(show.Cutting, "Small shots leave the camera alone.");
                yield return Until(() => !cannon.Staged);
                Assert.AreEqual(2, blasts);
                Assert.AreEqual(arrivals, cannon.Freight.Arrivals);
                Assert.AreEqual(stages, cannon.Freight.CompletedContracts);
                yield return Until(() => !ViewShake.Active);
                yield return null;
                Assert.Less(Vector3.Distance(rest, view.transform.localPosition), 1e-3f, "Cut and shake put the view back.");
            }
            finally
            {
                Time.timeScale = 1;
                ViewShake.Restore();
            }
        }

        private static IEnumerator Until(System.Func<bool> done)
        {
            for (float limit = Time.realtimeSinceStartup + 20; Time.realtimeSinceStartup < limit && !done();) yield return null;
            Assert.IsTrue(done(), "Took too long.");
        }
    }
}
