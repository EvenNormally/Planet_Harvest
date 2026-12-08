using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Diving in the scene (picture, haze, sound) and the visible and audible work of the pumps.</summary>
    public class UnderwaterPlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        /// <summary>Managed allocations of the main thread while <paramref name="work"/> runs <paramref name="times"/> times.</summary>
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

        private static T Private<T>(object target, string method) where T : Delegate =>
            (T)Delegate.CreateDelegate(typeof(T), target, target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic));

        [UnityTest, Timeout(300000)]
        public IEnumerator Dive01_TheViewChangesUnderWaterAndComesBackAbove()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            int sea = field.SeaIndex;
            var view = Camera.main.GetComponent<UnderwaterView>();
            Assert.NotNull(view, "the game camera has the underwater view");
            Assert.IsFalse(view.Under);
            Assert.AreEqual(0, view.Blend);
            Assert.IsFalse(view.Volume.enabled, "no second grade above water");
            Assert.IsFalse(view.LowPass.enabled);
            bool fog = RenderSettings.fog;
            int enqueued = UnderwaterFeature.Enqueued;
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(enqueued, UnderwaterFeature.Enqueued, "above water the pass is never enqueued");

            Vector3 deep = default;
            for (int i = 0; i < 20000 && deep == default; i++)
            {
                Vector3 d = CoastWorldSurvey.Fibonacci(i, 20000);
                if (field.WaterBodyAt(d) == sea && field.LevelOf(sea) - field.SurfaceRadius(d) > 15) deep = d;
            }
            Assert.AreNotEqual(default(Vector3), deep);
            Vector3 up = planet.transform.TransformDirection(deep);
            game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(deep * (field.LevelOf(sea) - 6)),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(.6f);
            TestContext.WriteLine($"blend {view.Blend:F2}, depth {view.Depth:F2} m, cutoff {view.LowPass.cutoffFrequency:F0} Hz, motes {view.Motes.particleCount}");
            Assert.IsTrue(view.Under, "the lens is under water");
            Assert.AreEqual(1, view.Blend);
            Assert.AreEqual(sea, view.Body);
            Assert.Greater(view.Depth, .5f);
            Assert.IsTrue(view.Volume.enabled);
            Assert.AreEqual(1, view.Volume.weight, .01f, "the grade has faded in");
            Assert.IsTrue(view.LowPass.enabled);
            Assert.AreEqual(UnderwaterView.MuffledCutoff, view.LowPass.cutoffFrequency, 1);
            Assert.IsFalse(RenderSettings.fog, "the scene haze belongs to the air");
            Assert.Greater(view.Motes.particleCount, 0);
            Assert.AreEqual(1, view.Splashes);
            Assert.Greater(UnderwaterFeature.Enqueued, enqueued, "the pass runs under water");
            Vector3 eye = view.transform.position;
            int count = Allocations(() => view.Show(eye, false), 120);
            Assert.AreEqual(0, count, "allocations in 120 evaluations");

            Vector3 above = planet.transform.TransformPoint(deep * (field.LevelOf(sea) + 60));
            game.Miner.Place(Station.CrewLocation.Planet, above, Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(.6f);
            Assert.IsFalse(view.Under, "back in the air");
            Assert.IsFalse(view.Volume.enabled);
            Assert.IsFalse(view.LowPass.enabled);
            Assert.AreEqual(fog, RenderSettings.fog, "the haze is back as it was");
            Assert.AreEqual(2, view.Splashes);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Work01_APumpMovesSoundsAndHandsOverWithoutAllocating([Values(BuildingKind.ShorePump, BuildingKind.FloatPump)] BuildingKind kind)
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
            var registry = miner.Buildings;
            var audio = UnityEngine.Object.FindFirstObjectByType<ExpeditionAudio>();
            Assert.NotNull(audio);
            Assert.AreEqual(0, audio.PumpsHeard, "nothing pumps yet");

            yield return PumpDriver.Place(game, kind, miner.Planet.Earth.SeaIndex);
            int pump = PumpDriver.Built;
            Assert.Greater(pump, 0, $"{kind} at the sea: {PumpDriver.Refused}");
            yield return new WaitForSeconds(2);
            Assert.AreEqual(PumpStatus.Pumping, registry.PumpStatusOf(pump));
            float angle = registry.RigAngle(pump);
            yield return new WaitForSeconds(.13f);
            Assert.AreNotEqual(angle, registry.RigAngle(pump), "the machine turns");
            Assert.AreEqual(1, audio.PumpsHeard, "and is heard");
            Assert.IsFalse(registry.HandoverShown(pump), "no beam without a tank");
            if (kind == BuildingKind.FloatPump)
            {
                // Afloat the outriggers stay folded, whatever the swell does.
                var leg = ModelLibrary.Find(registry.RootOf(pump), "Stelze0");
                Assert.NotNull(leg);
                var folded = leg.localRotation;
                float most = 0;
                for (float end = Time.time + 6; Time.time < end;)
                {
                    most = Mathf.Max(most, Quaternion.Angle(folded, leg.localRotation));
                    yield return null;
                }
                Assert.Less(most, .5f, "degrees an outrigger moved while the pump floats");
            }
            var beams = Private<Action>(registry, "ShowHandovers");
            var rigs = Private<Action<float>>(registry, "StepRigs");
            var sound = Private<Action>(audio, "PumpSound");
            int alone = Allocations(beams, 120);

            // The float pump stands off the shore: its tank goes on the nearest land, within the 64 m of its beam.
            float range = PumpRules.HandoverRangeOf(kind);
            yield return PumpDriver.PlaceNear(game, BuildingKind.BallTank, registry.RootOf(pump).position, 6, range - 4);
            int tank = PumpDriver.Built;
            if (tank == 0 && kind == BuildingKind.FloatPump) Assert.Ignore($"no land for a tank within {range} m of this float pump: {PumpDriver.Refused}");
            Assert.Greater(tank, 0, $"a ball tank near the pump: {PumpDriver.Refused}");
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(registry.HandoverShown(pump), "the beam to the tank is shown");
            Assert.Greater(registry.Ledger.Find(tank).Content.Amount, 0, "water arrives in the tank");
            int linked = Allocations(beams, 120), moving = Allocations(() => rigs(.016f), 120), heard = Allocations(sound, 120);
            TestContext.WriteLine($"{kind}: allocations in 120 calls: beam search {alone}, beam {linked}, rigs {moving}, sound {heard}");
            Assert.AreEqual(0, alone, "searching for a tank");
            Assert.AreEqual(0, linked, "drawing the beam");
            Assert.AreEqual(0, moving, "moving the parts");
            Assert.AreEqual(0, heard, "placing the voices");
        }
    }
}
