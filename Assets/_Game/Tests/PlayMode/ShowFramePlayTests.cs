using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Frame times of the big pictures (Docs/Reports/QA-032): the shots of the smallest and the largest grade, the water
    /// jet, the finale, and the rooms of the station. Real time per frame at normal speed; the waiting between the
    /// windows runs fast. Writes <c>Logs/qa-032.txt</c>; with <see cref="GameDriver.EvidenceFlag"/> a picture per window.
    /// </summary>
    public class ShowFramePlayTests
    {
        private readonly List<float> frames = new List<float>(4096);
        private readonly StringBuilder report = new StringBuilder();

        [TearDown]
        public void Release()
        {
            Time.timeScale = 1;
            ViewShake.Restore();
            GameDriver.DisposeCurrent();
        }

        [UnityTest]
        [Timeout(420000)]
        public IEnumerator Frm01_ShotsFinaleAndStationAreMeasured()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var cannon = mining.Elevator;
            // From the parking site: the whole cannon and the sky above it in the picture.
            var ground = mining.ParkingAnchor;
            Vector3 stand = ground.position + ground.up * 1.2f;
            Vector3 to = Vector3.ProjectOnPlane(cannon.MuzzlePoint - stand, ground.up).normalized;
            mining.Place(CrewLocation.Planet, stand, Quaternion.LookRotation(to, ground.up));
            game.Look(-32);
            yield return new WaitForSeconds(1.5f);
            report.AppendLine("window;frames;mean ms;p95 ms;worst ms");
            yield return Measure("ground at rest", 3);

            int fired = 0, landed = 0;
            cannon.ShotFired += () => fired++;
            cannon.ShotArrived += () => landed++;
            foreach (var (kind, grade, name) in new[] { (ShotKind.Solid, 1, "shot grade 1"), (ShotKind.Solid, 5, "shot grade 5"), (ShotKind.Water, 5, "water jet grade 5") })
            {
                int before = fired, arrived = landed;
                Assert.IsTrue(cannon.StageShot(ShotProfile.OfGrade(kind, grade)), name);
                Time.timeScale = 6;
                yield return Until(() => fired > before, 30);
                Time.timeScale = 1;
                yield return Measure(name + ", first second", 1);
                yield return GameDriver.Evidence("schuss_" + name.Replace(' ', '_').Replace(",", ""), 0);
                yield return Measure(name + ", 1 to 6 s", 5);
                Time.timeScale = 6;
                yield return Until(() => landed > arrived, 30);
                Time.timeScale = 1;
                yield return Measure(name + ", arrival", 3);
                yield return GameDriver.Evidence("ankunft_" + name.Replace(' ', '_').Replace(",", ""), 0);
                Time.timeScale = 6;
                yield return Until(() => !cannon.Staged, 30);
                Time.timeScale = 1;
            }
            Assert.AreEqual(3, fired);

            Assert.IsNotNull(mining.Finale);
            mining.RehearseFinale();
            Assert.IsTrue(mining.Finale.Playing, "the rehearsal runs");
            float begun = Time.time;
            int shot = 0;
            while (mining.Finale.Playing && Time.time - begun < 60)
            {
                float second = Time.time - begun;
                yield return Measure($"finale {second:00}-{second + 6:00} s", 6, () => !mining.Finale.Playing);
                yield return GameDriver.Evidence("finale_" + ++shot, 0);
            }
            Assert.IsFalse(mining.Finale.Playing, "the finale ends by itself");
            yield return new WaitForSeconds(1);

            mining.ArriveAt(CrewLocation.Station);
            yield return new WaitForSeconds(1);
            yield return Aboard(game, "station, tool room", new Vector3(0, 1.1f, 4.6f), Vector3.forward, 0);
            mining.Hub.PlayUpgrade(StationDesk.Beam, 3);
            yield return Aboard(game, "station, upgrade room fitting", new Vector3(-4.6f, 1.1f, 1.2f), new Vector3(-1, 0, -.2f), 0);
            yield return Aboard(game, "station, cupola window", new Vector3(0, 1.1f, -9.4f), Vector3.back, 8);
            yield return Aboard(game, "station, quarters", new Vector3(4.6f, 1.1f, 0), Vector3.right, 0);

            string text = report.ToString();
            Debug.Log("QA-032\n" + text);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/qa-032.txt", text);
            StringAssert.Contains("station, quarters", text);
        }

        private IEnumerator Aboard(GameDriver game, string name, Vector3 local, Vector3 look, float pitch)
        {
            var hub = game.Miner.Hub;
            game.Miner.Place(CrewLocation.Station, hub.ToWorld(local), hub.ToWorld(Quaternion.LookRotation(look.normalized, Vector3.up)));
            game.Look(pitch);
            yield return new WaitForSeconds(.6f);
            yield return Measure(name, 3);
        }

        /// <summary>Collects the real time of every frame for <paramref name="seconds"/> and adds a line to the report.</summary>
        private IEnumerator Measure(string name, float seconds, System.Func<bool> over = null)
        {
            frames.Clear();
            yield return null;
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end && (over == null || !over());)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000);
            }
            if (frames.Count == 0) yield break;
            frames.Sort();
            float sum = 0;
            foreach (float frame in frames) sum += frame;
            float p95 = frames[Mathf.Min(frames.Count - 1, Mathf.FloorToInt(frames.Count * .95f))];
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2:F1};{3:F1};{4:F1}", name, frames.Count, sum / frames.Count,
                p95, frames[frames.Count - 1]));
        }

        private static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            for (float limit = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < limit && !done();) yield return null;
            Assert.IsTrue(done(), "Took too long.");
        }
    }
}
