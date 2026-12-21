using System;
using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using PlanetHarvest.TestWorld;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Loads the planet scene with the test planet, waits for the stations and cleans up after the test.</summary>
    internal static class TestWorldDriver
    {
        private const string WorldPath = "Assets/_Game/ScriptableObjects/TestWorld.asset";

        public static TestWorldDirector Director => TestGround.Current ? TestGround.Current.Director : null;

        public static IEnumerator Load(GameDriver game)
        {
#if UNITY_EDITOR
            var world = UnityEditor.AssetDatabase.LoadAssetAtPath<EarthPlanetSettings>(WorldPath);
            Assert.IsTrue(world, "the test planet exists");
            TestGround.UseWorld(world);
            yield return game.Load();
            var ground = TestGround.Attach();
            Assert.IsTrue(TestGround.Active, "the test world is active from the start");
            for (float end = Time.realtimeSinceStartup + 60; Time.realtimeSinceStartup < end && !ground.Ready;) yield return null;
            Assert.IsTrue(ground.Ready, "the stations stand");
            Assert.IsTrue(ground.Director.OnTestWorld, "the test planet is loaded");
#else
            Assert.Ignore("editor only");
            yield break;
#endif
        }

        public static void End()
        {
            if (TestGround.Current) Object.Destroy(TestGround.Current.gameObject);
            TestGround.UseWorld(null);
            GameDriver.DisposeCurrent();
        }

        public static TestStation Station(string id)
        {
            var station = Director.Find(id);
            Assert.IsNotNull(station, "station " + id);
            return station;
        }

        public static void Run(TestStation station, string scenario)
        {
            foreach (var s in station.Scenarios)
                if (s.Key == "testworld.scenario." + station.Id + "." + scenario) { Director.Run(station, s); return; }
            Assert.Fail("station " + station.Id + " has no scenario " + scenario);
        }

        /// <summary>Waits until the condition holds (game time) and fails with the measured rows otherwise.</summary>
        public static IEnumerator Until(TestStation station, Func<bool> condition, float seconds, string what)
        {
            for (float end = Time.time + seconds; Time.time < end;)
            {
                Director.Measure(station);
                if (condition()) yield break;
                yield return new WaitForSeconds(.2f);
            }
            Assert.Fail($"{station.Id}: {what}\n{Describe(station)}");
        }

        public static string Describe(TestStation station)
        {
            var text = new System.Text.StringBuilder();
            text.Append(station.Id).Append(' ').Append(station.Report.State);
            foreach (var row in station.Report.Rows)
                text.Append("\n  ").Append(row.State).Append(' ').Append(row.Key).Append(' ').Append(row.Material).Append(' ')
                    .Append(row.HasExpected ? row.Expected.ToString("F2") + " / " : "").Append(row.Actual.ToString("F2"));
            foreach (var note in station.Notes) text.Append("\n  ! ").Append(note);
            return text.ToString();
        }

        public static StationRow Row(TestStation station, string key)
        {
            foreach (var row in station.Report.Rows) if (row.Key == "testworld.row." + key) return row;
            Assert.Fail("no row " + key + "\n" + Describe(station));
            return default;
        }

        public static bool Has(TestStation station, string key)
        {
            foreach (var row in station.Report.Rows) if (row.Key == "testworld.row." + key) return true;
            return false;
        }
    }
}
