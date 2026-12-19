using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The sea as a pumpable body in the scene: its surface sinks in steps, lays ground dry and finally vanishes.</summary>
    public class SeaPumpPlayTests
    {
        /// <summary>Sets the remaining share of a water body (the scene shows it within a few seconds).</summary>
        private static void SetFill(GameDriver game, int body, float fill) => game.Miner.Water.DeveloperSetFill(body, fill);

        /// <summary>A direction of a body whose original ground lies between two depths below its full level.</summary>
        private static Vector3 Spot(EarthPlanetField field, int body, float minDepth, float maxDepth)
        {
            for (int i = 0; i < 20000; i++)
            {
                Vector3 d = CoastWorldSurvey.Fibonacci(i, 20000);
                if (field.WaterBodyAt(d) != body) continue;
                float depth = field.LevelOf(body) - field.SurfaceRadius(d);
                if (depth > minDepth && depth < maxDepth) return d;
            }
            Assert.Fail($"no ground of body {body} between {minDepth} and {maxDepth} m");
            return default;
        }

        /// <summary>Radius (planet-local) of the first vertex of a body's first surface mesh: where the picture is.</summary>
        private static float SurfaceRadius(GameDriver game, Transform body)
        {
            var filter = body.GetComponentInChildren<MeshFilter>();
            return game.Miner.Planet.transform.InverseTransformPoint(filter.transform.TransformPoint(filter.sharedMesh.vertices[0])).magnitude;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Sea01_TheSeaSinksInStepsLaysGroundDryAndFinallyHasNoSurface()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            var landscape = game.Miner.Landscape;
            var levels = landscape.Water;
            int sea = field.SeaIndex;
            var surface = landscape.WaterBodies[sea];
            float full = field.LevelOf(sea);
            Vector3 shallow = Spot(field, sea, 1.5f, 3), deep = Spot(field, sea, 15, 24);
            Vector3 shallowGround = planet.transform.TransformPoint(shallow * (field.SurfaceRadius(shallow) + .1f));
            Vector3 deepGround = planet.transform.TransformPoint(deep * (field.SurfaceRadius(deep) + .1f));
            Assert.IsTrue(landscape.InLake(shallowGround), "the full sea covers the shallows");
            Assert.AreEqual(full, SurfaceRadius(game, surface), .01f, "the surface starts at the full level");
            float last = full;
            foreach (float fill in new[] { .75f, .5f, .25f })
            {
                SetFill(game, sea, fill);
                yield return new WaitForSeconds(2.5f);
                float shown = SurfaceRadius(game, surface);
                TestContext.WriteLine($"fill {fill:P0}: surface at {shown - field.Radius:F2} m");
                Assert.Less(shown, last - .5f, $"the surface sank at {fill:P0}");
                Assert.AreEqual(levels.Basins.Level(sea, fill), shown, .05f, "it stands where the basin curve puts it");
                Assert.IsTrue(surface.gameObject.activeSelf);
                Assert.IsTrue(landscape.TryWaterDepth(deepGround, out float depth), "the deep still holds water");
                // The visible surface carries the swell of this moment (WaterLevels.WaveAt), up to about ±0.15 m on the sea.
                Assert.AreEqual(levels.Surface(sea, deep.normalized) - field.SurfaceRadius(deep) - .1f, depth, .02f,
                    "depth is measured from the visible surface");
                last = shown;
            }
            Assert.IsFalse(landscape.InLake(shallowGround), "the former shallows are land now");
            Assert.IsFalse(landscape.TryWaterDepth(shallowGround, out _), "nobody swims there");
            for (int body = 0; body < field.Lakes.Count; body++)
                if (body != sea) Assert.AreEqual(1, landscape.WaterBodies[body].localScale.x, 1e-5f, field.Lakes[body].Name + " did not move");
            SetFill(game, sea, 0);
            yield return new WaitForSeconds(.5f);
            Assert.IsFalse(surface.gameObject.activeSelf, "an empty sea has no surface");
            Assert.IsFalse(landscape.TryWaterDepth(deepGround, out _), "and no water");
            Assert.IsFalse(landscape.InLake(deepGround), "its bed can be built on");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Sea02_ThePlayerFloatsAtTheLoweredSeaLevel()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            var landscape = game.Miner.Landscape;
            int sea = field.SeaIndex;
            SetFill(game, sea, .5f);
            yield return new WaitForSeconds(2.5f);
            float level = landscape.Water.Shown(sea);
            Assert.Less(level, field.LevelOf(sea) - 3, "half the sea is gone");
            Vector3 deep = Spot(field, sea, 15, 24);
            Vector3 up = planet.transform.TransformDirection(deep);
            game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(deep * (level + 1)),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(3);
            float height = planet.transform.InverseTransformPoint(game.Player.transform.position).magnitude - level;
            TestContext.WriteLine($"sea at {level - field.Radius:F2} m, player {height:F2} m above it");
            Assert.IsTrue(game.Player.IsSwimming, "swims in the lowered sea");
            Assert.AreEqual(-.4f, height, .9f, "floats at the lowered surface, not at the old sea level");
            Assert.IsFalse(game.Player.IsGrounded);
        }
        [UnityTest, Timeout(300000)]
        public IEnumerator Sea02_AFloatingPumpRidesTheSinkingSeaToItsBedAndAShorePumpFallsDryAboveItsIntake()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"), "the end preset unlocks the floating pump");
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
            var miner = game.Miner;
            var registry = miner.Buildings;
            var planet = miner.Planet.transform;
            var levels = miner.Landscape.Water;
            int sea = miner.Planet.Earth.SeaIndex;

            yield return PumpDriver.Place(game, BuildingKind.ShorePump, sea);
            int shoreId = PumpDriver.Built;
            Assert.Greater(shoreId, 0, $"a shore pump at the sea: {PumpDriver.Refused}");
            var shoreSpot = registry.IntakeOf(shoreId);
            Assert.AreEqual(sea, shoreSpot.Body);
            Assert.Greater(shoreSpot.FloorFill, 0, "six metres of lift do not reach the bed of the sea");

            yield return PumpDriver.Place(game, BuildingKind.FloatPump, sea, 3);
            int floatId = PumpDriver.Built;
            Assert.Greater(floatId, 0, $"a floating pump on the sea: {PumpDriver.Refused}");
            var floating = registry.Ledger.Find(floatId);
            var root = registry.RootOf(floatId);
            float Height() => planet.InverseTransformPoint(root.position).magnitude;
            yield return new WaitForSeconds(1);
            float bed = Height() - (levels.Shown(sea) - PumpRules.FloatDraft - Height());
            Assert.AreEqual(levels.Shown(sea) - PumpRules.FloatDraft, Height(), .5f, "rides on the full water line");
            long drawn = miner.Water.Drawn(sea);
            yield return new WaitForSeconds(3);
            Assert.Greater(miner.Water.Drawn(sea), drawn, "both pumps draw from the sea");
            Assert.AreEqual(PumpStatus.Pumping, registry.PumpStatusOf(floatId));
            Assert.Greater(floating.Content.Amount, 0);

            // Half empty: the floating pump sank with the line; the shore pump still reaches or not, by its own floor.
            float full = Height();
            SetFill(game, sea, .5f);
            yield return new WaitForSeconds(4);
            Assert.Less(Height(), full - .5f, "the floating pump sank with the sea");
            Assert.AreEqual(Mathf.Max(levels.Shown(sea) - PumpRules.FloatDraft, Height()), Height(), .5f, "still on the line");

            // Below the shore pump's floor: it falls dry, the floating pump goes on.
            SetFill(game, sea, shoreSpot.FloorFill * .5f);
            yield return new WaitForSeconds(1);
            Assert.AreEqual(PumpStatus.OutOfReach, registry.PumpStatusOf(shoreId), "the line is below the shore pump's intake");
            long shoreTank = registry.Ledger.Find(shoreId).Content.Amount;
            yield return new WaitForSeconds(1);
            Assert.AreEqual(shoreTank, registry.Ledger.Find(shoreId).Content.Amount, "a dry pump draws nothing");

            // Empty: it stands on the bed, where its saved foot is.
            SetFill(game, sea, 0);
            yield return new WaitForSeconds(5);
            Assert.AreEqual(PumpStatus.Empty, registry.PumpStatusOf(floatId));
            float low = Height();
            Assert.Less(low, full - 2, "it came down with the sea");
            yield return new WaitForSeconds(1);
            Assert.AreEqual(low, Height(), .02f, "and rests on the bed");
            TestContext.WriteLine($"floating pump: {full - miner.Planet.Earth.Radius:F1} m → {low - miner.Planet.Earth.Radius:F1} m; shore pump floor fill {shoreSpot.FloorFill:P0}");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Sea03_AGuestReceivesThePumpAndTheFallingWaterOfTheHost()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            yield return null;
            var miner = game.Miner;
            var crew = miner.Crew;
            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, $"a shore pump at the mountain lake: {PumpDriver.Refused}");
            yield return new WaitForSeconds(2);
            Assert.Greater(miner.Water.Drawn(0), 0);

            var link = new CrewConnection();
            var seen = new System.Collections.Generic.List<long>();
            bool pumpSeen = false;
            var pattern = new System.Text.RegularExpressions.Regex("\"waterWorks\":\\{\"drawn\":\\[(\\d+)");
            try
            {
                crew.Host();
                string hello = "{\"kind\":\"hello\",\"world\":\"" + miner.Planet.WorldKey.Replace("\\", "\\\\").Replace("\"", "\\\"") +
                    "\",\"version\":" + ExpeditionSnapshot.CurrentVersion + "}";
                link.Opened += () => link.Send(hello);
                link.Received += json =>
                {
                    var match = pattern.Match(json);
                    if (match.Success) seen.Add(long.Parse(match.Groups[1].Value));
                    pumpSeen |= json.Contains("\"kind\":" + (int)BuildingKind.ShorePump);
                };
                link.Join("127.0.0.1", ExpeditionCrew.Port, Time.unscaledTime);
                for (float limit = Time.realtimeSinceStartup + 30; !crew.Paired && Time.realtimeSinceStartup < limit;)
                {
                    link.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.IsTrue(crew.Paired, crew.Status);
                for (float limit = Time.realtimeSinceStartup + 8; Time.realtimeSinceStartup < limit;)
                {
                    link.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.IsTrue(pumpSeen, "the guest was told about the pump building");
                Assert.GreaterOrEqual(seen.Count, 2, "the drawn volume is part of the snapshot and of the updates");
                Assert.Greater(seen[0], 0);
                Assert.Greater(seen[seen.Count - 1], seen[0], "the guest sees the lake fall while the host pumps");
                Assert.LessOrEqual(seen[seen.Count - 1], miner.Water.Drawn(0));
            }
            finally
            {
                link.Dispose();
                if (miner && miner.Crew) miner.Crew.StopSession();
            }
        }
    }
}
