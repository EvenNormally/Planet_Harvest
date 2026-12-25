using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The sound of the running game: what the player does is heard, what merely stands after loading is not.</summary>
    public class SoundPlayTests
    {
        /// <summary>The board outlives scene changes and counts on: every test starts with a fresh one.</summary>
        [SetUp]
        public void SetUp()
        {
            if (SoundBoard.Current) UnityEngine.Object.DestroyImmediate(SoundBoard.Current.gameObject);
        }

        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        private static readonly SoundId[] Steps =
        {
            SoundId.StepRegolith, SoundId.StepStone, SoundId.StepSoil, SoundId.StepOre, SoundId.StepCrystal, SoundId.StepBiomass,
            SoundId.StepDeck, SoundId.StepWade
        };

        private static int Sum(SoundId[] ids)
        {
            int sum = 0;
            foreach (var id in ids) sum += SoundBoard.Played(id);
            return sum;
        }

        /// <summary>The single sounds played since play number <paramref name="since"/>, oldest first.</summary>
        private static List<SoundId> Heard(int since)
        {
            var list = new List<SoundId>();
            int count = Mathf.Min(SoundBoard.PlayedTotal - since, SoundBoard.Remembered);
            for (int back = count - 1; back >= 0; back--) list.Add(SoundBoard.Recent(back));
            return list;
        }

        private static string Names(List<SoundId> ids)
        {
            var text = new StringBuilder();
            foreach (var id in ids) text.Append(id).Append(' ');
            return text.ToString();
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

        private static Action Step(MonoBehaviour component)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var method = component.GetType().GetMethod("LateUpdate", flags) ?? component.GetType().GetMethod("Update", flags);
            Assert.NotNull(method, $"{component.GetType().Name} has a step");
            return (Action)Delegate.CreateDelegate(typeof(Action), component, method);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Game01_LoadingIsSilentThenStepsJumpsWindowsAndTheHotbarAreHeard()
        {
            using var game = new GameDriver();
            yield return game.Load();
            Assert.NotNull(SoundBoard.Current, "the game opens the sound board");
            Assert.IsTrue(SoundBoard.Has(SoundId.UiClick), "with the bank of the model library");
            yield return new WaitForSeconds(1.5f);
            var loaded = Heard(0);
            TestContext.WriteLine($"after loading: {Names(loaded)}");
            foreach (var id in loaded)
                Assert.IsTrue(id == SoundId.AmbGust, $"{id} sounded although nothing happened but loading");
            Assert.Greater(SoundBoard.LoopsHeard, 0, "the place has its ambience");

            int mark = SoundBoard.PlayedTotal;
            yield return game.HoldFor(3, Key.W);
            int steps = Sum(Steps);
            TestContext.WriteLine($"3 s of walking: {Names(Heard(mark))}");
            Assert.GreaterOrEqual(steps, 4, "walking is heard");
            Assert.LessOrEqual(steps, 14, "at the pace of the feet, not every frame");
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(steps, Sum(Steps), "standing still is silent");

            mark = SoundBoard.PlayedTotal;
            yield return game.Press(Key.Space);
            yield return new WaitForSeconds(1.6f);
            TestContext.WriteLine($"a jump: {Names(Heard(mark))}");
            Assert.AreEqual(1, SoundBoard.Played(SoundId.JumpUp), "one jump, one take-off");

            mark = SoundBoard.PlayedTotal;
            yield return game.Press(Key.Escape);
            Assert.AreEqual(FieldMenu.Pause, game.Miner.Menu);
            Assert.AreEqual(1, SoundBoard.Played(SoundId.UiPause), "the pause menu has its sound");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(FieldMenu.Closed, game.Miner.Menu);
            TestContext.WriteLine($"pause and back: {Names(Heard(mark))}");
            Assert.AreEqual(1, SoundBoard.Played(SoundId.UiClose), "and closing it");

            // Another filled slot of the hotbar (a fresh game holds one tool): one tick, then the tool's own sound.
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().ApplyPreset("end"));
            yield return new WaitForSeconds(1.5f);
            int ticks = SoundBoard.Played(SoundId.HotbarTick);
            var equipment = game.Miner.Equipment;
            int other = -1;
            for (int i = 0; i < 6 && other < 0; i++)
                if (i != equipment.Slot && (equipment.Entries[i].Kind == Player.HotbarKind.Tool || equipment.Entries[i].Kind == Player.HotbarKind.Scanner)) other = i;
            Assert.GreaterOrEqual(other, 0, "the end preset puts a second tool or the scanner on the hotbar");
            mark = SoundBoard.PlayedTotal;
            yield return game.Press((Key)((int)Key.Digit1 + other));
            yield return new WaitForSeconds(.4f);
            TestContext.WriteLine($"hotbar slot {other + 1}: {Names(Heard(mark))}");
            Assert.AreEqual(other, equipment.Slot);
            Assert.AreEqual(ticks + 1, SoundBoard.Played(SoundId.HotbarTick), "the hotbar ticks once per change");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Game02_TheToolIsHeardOnTheGround()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return new WaitForSeconds(1);
            game.Look(70);
            yield return null;
            int mark = SoundBoard.PlayedTotal;
            yield return game.HoldMouse(MouseButton.Left, 2);
            yield return new WaitForSeconds(.3f);
            var heard = Heard(mark);
            TestContext.WriteLine($"2 s of the hand tool on the ground: {Names(heard)}");
            bool tool = false;
            foreach (var id in heard)
            {
                string name = id.ToString();
                tool |= name.StartsWith("Hit") || name.StartsWith("Impact") || name.StartsWith("Break");
            }
            Assert.IsTrue(tool, "the tool and the ground it strikes are heard");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Game03_AVehicleStartsRunsAndStops()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return new WaitForSeconds(1);
            const VehicleKind kind = VehicleKind.HoverBike;
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(kind));
            yield return null;
            var body = game.Miner.Vehicles.Body(kind);
            game.Miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.8f);
            Assert.AreEqual(0, SoundBoard.Played(SoundId.BikeStart), "a parked bike is silent");
            int mark = SoundBoard.PlayedTotal;
            yield return game.Press(Key.E);
            Assert.AreEqual(kind, game.Miner.Riding, "boarded with E");
            yield return new WaitForSeconds(2);
            Assert.AreEqual(1, SoundBoard.Played(SoundId.BikeStart), "the engine starts once");
            Assert.IsTrue(SoundBoard.LoopHeard(SoundId.BikeIdle), "and idles");
            int steps = Sum(Steps);
            yield return game.HoldFor(2.5f, Key.W);
            Assert.IsTrue(SoundBoard.LoopHeard(SoundId.BikeRun), "driving is heard");
            Assert.AreEqual(steps, Sum(Steps), "no footsteps in the saddle");
            yield return game.Press(Key.E);
            yield return new WaitForSeconds(1.2f);
            TestContext.WriteLine($"mount, drive, dismount: {Names(Heard(mark))}");
            Assert.AreNotEqual(kind, game.Miner.Riding);
            Assert.AreEqual(1, SoundBoard.Played(SoundId.BikeStop), "and stops once");
            Assert.IsFalse(SoundBoard.LoopHeard(SoundId.BikeRun), "the engine is off");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Game04_TheSoundSystemsAllocateNothingPerFrameAndStayInTheVoiceBudget()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            yield return new WaitForSeconds(2);
            var audio = UnityEngine.Object.FindFirstObjectByType<ExpeditionAudio>();
            Assert.NotNull(audio);
            var parts = new MonoBehaviour[]
            {
                audio, audio.Body, audio.Tools, audio.Crew, audio.Logistics, audio.Vehicles, audio.Ambience, SoundBoard.Current
            };
            foreach (var part in parts)
            {
                Assert.NotNull(part);
                int count = Allocations(Step(part), 120);
                TestContext.WriteLine($"{part.GetType().Name}: {count} allocations in 120 steps");
                Assert.AreEqual(0, count, $"{part.GetType().Name} allocates while it runs");
            }
            TestContext.WriteLine($"end preset: {SoundBoard.LoopsHeard} loops, {SoundBoard.VoicesHeard} single voices");
            Assert.LessOrEqual(SoundBoard.LoopsHeard + SoundBoard.VoicesHeard, 32, "within the real voices of the mixer");
        }

        /// <summary>
        /// The loudest moment of the game, the largest shot heard from the yard, stays below full scale at the output:
        /// the layers of the cannon add up, and each alone is levelled by the bank.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Game05_TheLargestShotDoesNotClipTheOutput()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return new WaitForSeconds(1);
            var cannon = game.Miner.Elevator;
            Assert.IsTrue(cannon.StageShot(Logistics.ShotProfile.OfGrade(Logistics.ShotKind.Solid, 5)));
            var window = new float[1024];
            float peak = 0, before = 0;
            int full = 0, frames = 0;
            bool fired = false;
            float end = Time.realtimeSinceStartup + 40, after = -1;
            while (Time.realtimeSinceStartup < end && (after < 0 || Time.realtimeSinceStartup < after))
            {
                fired |= cannon.Firing.Fired;
                if (fired && after < 0) after = Time.realtimeSinceStartup + 7;
                for (int channel = 0; channel < 2; channel++)
                {
                    AudioListener.GetOutputData(window, channel);
                    for (int i = 0; i < window.Length; i++)
                    {
                        float level = Mathf.Abs(window[i]);
                        if (level > peak) peak = level;
                        if (level >= .999f) full++;
                    }
                }
                if (!fired) before = peak;
                frames++;
                yield return null;
            }
            Assert.IsTrue(fired, "the staged shot fires");
            float distance = Vector3.Distance(SoundBoard.EarPosition(game.Miner.transform.position), cannon.transform.position);
            TestContext.WriteLine($"grade 5 shot from {distance:0} m: peak {20 * Mathf.Log10(Mathf.Max(peak, 1e-6f)):0.0} dBFS " +
                $"(before the shot {20 * Mathf.Log10(Mathf.Max(before, 1e-6f)):0.0}), {full} samples at full scale, {frames} frames");
            if (peak < 1e-4f) Assert.Inconclusive("the editor gives no audio output (muted or no device): nothing measured");
            Assert.AreEqual(0, full, "the sum of the shot clips the output");
            Assert.Less(peak, .9f, "about 1 dB of room over the loudest moment");
        }
    }
}
