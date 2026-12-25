using System;
using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Audio;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The sound board on its own, with the real bank: single sounds, places, gaps, loops, pause, no garbage.</summary>
    public class SoundBoardPlayTests
    {
        private GameObject ear;

        /// <summary>
        /// An empty scene and a fresh board: the board outlives scene changes, and a game scene left by another test class
        /// would bring its own listener and its own loops.
        /// </summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (SoundBoard.Current) UnityEngine.Object.DestroyImmediate(SoundBoard.Current.gameObject);
            var empty = SceneManager.CreateScene("Klangprobe " + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                // The runner lives in its own scene; only game scenes go.
                if (scene != empty && scene.isLoaded && !scene.name.StartsWith("InitTestScene"))
                    yield return SceneManager.UnloadSceneAsync(scene);
            }
            ear = new GameObject("Ohr", typeof(AudioListener));
            SoundBank bank = null;
#if UNITY_EDITOR
            bank = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Game/ScriptableObjects/SoundBank.asset");
#endif
            Assert.NotNull(bank, "the bank is imported");
            SoundBoard.Open(bank);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            if (SoundBoard.Current) UnityEngine.Object.DestroyImmediate(SoundBoard.Current.gameObject);
            UnityEngine.Object.Destroy(ear);
        }

        private static int Allocations(Action work, int times)
        {
            work();
            var recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            for (int i = 0; i < times; i++) work();
            recorder.enabled = false;
            int count = recorder.sampleBlockCount;
            recorder.CollectFromAllThreads();
            return count;
        }

        [UnityTest]
        public IEnumerator Board01_SingleSoundsPlayOnceKeepTheirGapAndTheirReach()
        {
            Assert.IsTrue(SoundBoard.Has(SoundId.UiClick));
            Assert.IsFalse(SoundBoard.Has(SoundId.None));
            Assert.IsTrue(SoundBoard.Play(SoundId.StepStone), "a step sounds");
            Assert.AreEqual(1, SoundBoard.Played(SoundId.StepStone));
            Assert.AreEqual(SoundId.StepStone, SoundBoard.Recent());
            Assert.GreaterOrEqual(SoundBoard.VoicesHeard, 1);
            Assert.IsFalse(SoundBoard.Play(SoundId.StepStone), "not twice inside its gap");
            Assert.IsFalse(SoundBoard.Play(SoundId.None));
            yield return new WaitForSecondsRealtime(.15f);
            Assert.IsTrue(SoundBoard.Play(SoundId.StepStone), "again after the gap");
            Assert.IsTrue(SoundBoard.PlayAt(SoundId.PlaceSmall, Vector3.forward * 10), "in reach");
            Assert.IsFalse(SoundBoard.PlayAt(SoundId.PlaceLarge, Vector3.forward * 5000), "beyond its reach nothing is played");
            Assert.AreEqual(0, SoundBoard.Played(SoundId.PlaceLarge));
            // Many at once: the board never throws and never uses more than its voices.
            for (int i = 0; i < 80; i++) SoundBoard.PlayAt((SoundId)(1 + i), Vector3.right * (i % 7));
            Assert.LessOrEqual(SoundBoard.VoicesHeard, SoundBoard.Voices);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Board02_ALoopFadesInFollowsChangesItsSoundAndLetsGo()
        {
            var loop = new SoundLoop(SoundId.PumpShoreLoop, .1f);
            Assert.IsFalse(loop.Heard);
            loop.SetAt(Vector3.forward * 5, 1, 1.1f);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsTrue(SoundBoard.LoopHeard(SoundId.PumpShoreLoop));
            Assert.AreEqual(1, loop.Volume, .01f);
            Assert.AreEqual(1, SoundBoard.LoopsHeard);
            loop.Sound = SoundId.WorkshopLoop;
            loop.SetAt(Vector3.forward * 5, .5f);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.IsTrue(SoundBoard.LoopHeard(SoundId.WorkshopLoop), "the new sound after the old one faded");
            Assert.IsFalse(SoundBoard.LoopHeard(SoundId.PumpShoreLoop));
            Assert.AreEqual(.5f, loop.Volume, .01f);
            loop.Stop();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(0, SoundBoard.LoopsHeard, "the source is free again");
            Assert.IsFalse(loop.Heard);
            // And it comes back.
            loop.Set(1);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsTrue(loop.Heard);
            loop.Cut();
        }

        [UnityTest]
        public IEnumerator Board03_ThePauseHoldsTheWorldButNotTheInterface()
        {
            var machine = new SoundLoop(SoundId.WorkshopLoop, .05f);
            var air = new SoundLoop(SoundId.AmbWindOpen, .05f);
            machine.Set(1);
            air.Set(1);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.AreEqual(2, SoundBoard.LoopsHeard);
            Time.timeScale = 0;
            yield return null;
            yield return null;
            Assert.IsFalse(SoundBoard.Play(SoundId.HitPick), "no tool in the pause");
            Assert.IsTrue(SoundBoard.Play(SoundId.UiClick), "the menu still clicks");
            Assert.AreEqual(2, SoundBoard.LoopsHeard, "loops are held, not dropped");
            Time.timeScale = 1;
            yield return null;
            yield return null;
            Assert.IsTrue(SoundBoard.Play(SoundId.HitPick));
            machine.Cut();
            air.Cut();
        }

        [UnityTest]
        public IEnumerator Board04_ManyMachinesShareAFewSteadyVoicesWithoutGarbage()
        {
            var voices = new SoundVoices(3, .05f);
            var places = new Vector3[12];
            for (int i = 0; i < places.Length; i++) places[i] = new Vector3(4 + i * 3, 0, 0);
            Action frame = () =>
            {
                voices.Begin(Vector3.zero);
                for (int i = 0; i < places.Length; i++) voices.Offer(i, SoundId.WorkshopLoop, places[i], 1, 1, 60);
                voices.End();
                SoundBoard.Play(SoundId.UiHover);
                SoundBoard.PlayAt(SoundId.BeamPacket, places[1]);
            };
            frame();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.AreEqual(3, voices.Heard, "the three nearest");
            Assert.AreEqual(3, SoundBoard.LoopsHeard);
            for (int i = 0; i < 3; i++) Assert.Less(voices.Ranks.Key(i), 3, "voice " + i);
            Assert.AreEqual(0, Allocations(frame, 120), "allocations in 120 frames of offering and playing");
            voices.Stop();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.AreEqual(0, SoundBoard.LoopsHeard);
        }
    }
}
