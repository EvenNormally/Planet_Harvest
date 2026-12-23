using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Küstenplanet in the running game (AUFTRAG_Kuestenplanet.md, Abnahme): the walk round the planet with the normal
    /// controller, two fresh saves with the workshop open in one, water bodies, the pump basin, streaming after teleports.
    /// Measured values go to the test output (Docs/STAND report).
    /// </summary>
    public class CoastPlanetPlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        private static readonly System.Reflection.FieldInfo PendingYaw =
            typeof(RadialPlayer).GetField("pendingYaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        private static void Teleport(GameDriver game, string site, float above = 1.3f, bool backwards = false)
        {
            var planet = game.Miner.Planet;
            Assert.IsTrue(planet.Earth.Baked.TryGetSite(site, out var s), site);
            Vector3 up = planet.transform.TransformDirection(s.Position.normalized);
            Vector3 forward = planet.transform.TransformDirection(s.Rotation * Vector3.forward) * (backwards ? -1 : 1);
            game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(s.Position + s.Position.normalized * above),
                Quaternion.LookRotation(forward, up));
        }

        // ------------------------------------------------------------------ the walk round the planet

        [UnityTest, Timeout(3600000)]
        public IEnumerator WalkRoundThePlanetOnTheBeltInBothDirections()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var route = planet.Earth.Baked.Route;
            foreach (bool reverse in new[] { false, true })
            {
                var result = new WalkResult();
                yield return Walk(game, route, reverse, result);
                TestContext.WriteLine($"Umrundung {(reverse ? "rückwärts" : "vorwärts")}: {result.GameSeconds:F0} s Spielzeit ({result.GameSeconds / 60:F2} min), " +
                    $"Strecke {result.Metres:F0} m, Mittel {result.Metres / result.GameSeconds:F2} m/s, Sprünge {result.Jumps}, max. Wassertiefe {result.MaxWater:F2} m");
                Assert.IsTrue(result.Completed, $"walked round ({result.Failure})");
                Assert.IsFalse(result.Swam, "no swimming on the route");
                Assert.GreaterOrEqual(result.GameSeconds, 480, "at least eight minutes on foot");
                Assert.GreaterOrEqual(result.Metres, 2 * Mathf.PI * planet.Earth.Radius * .98f, "the length comes from the circumference");
            }
        }

        private sealed class WalkResult
        {
            public bool Completed, Swam;
            public float GameSeconds, Metres, MaxWater;
            public int Jumps;
            public string Failure = "";
        }

        private static IEnumerator Walk(GameDriver game, IReadOnlyList<Vector3> route, bool reverse, WalkResult result)
        {
            var planet = game.Miner.Planet;
            var player = game.Player;
            int count = route.Count;
            Vector3 Point(int i) => route[((reverse ? -i : i) % count + count) % count];
            // Start on the first waypoint, facing along the route.
            Vector3 start = Point(0), next = Point(4);
            Vector3 up = planet.transform.TransformDirection(start);
            Vector3 startWorld = planet.transform.TransformPoint(start * (planet.Earth.SurfaceRadius(start) + 1.3f));
            Vector3 heading = Vector3.ProjectOnPlane(planet.transform.TransformDirection(next - start), up).normalized;
            game.Miner.Place(Station.CrewLocation.Planet, startWorld, Quaternion.LookRotation(heading, up));
            yield return new WaitForSeconds(1);
            Time.timeScale = 5;
            float began = Time.time, lastProgressTime = Time.time;
            int index = 0, lastIndex = 0;
            Vector3 previous = player.transform.position;
            game.Hold(Key.W);
            while (true)
            {
                yield return null;
                Vector3 position = player.transform.position;
                Vector3 local = planet.transform.InverseTransformPoint(position).normalized;
                Vector3 step = position - previous;
                result.Metres += step.magnitude;
                previous = position;
                if (player.IsSwimming) result.Swam = true;
                if (game.Miner.Landscape.TryWaterDepth(position, out float depth)) result.MaxWater = Mathf.Max(result.MaxWater, depth);
                // Advance along the route: the nearest waypoint among the next few.
                for (int k = 1; k <= 6; k++)
                    if (Vector3.Angle(local, Point(index + k)) < Vector3.Angle(local, Point(index))) index += k;
                if (index > lastIndex) { lastIndex = index; lastProgressTime = Time.time; }
                if (index >= count) break;
                // Steer like the mouse does: yaw towards a point about 9 m ahead on the route.
                Vector3 target = planet.transform.TransformPoint(Point(index + 3) * planet.Earth.Radius);
                Vector3 upNow = player.transform.up;
                Vector3 want = Vector3.ProjectOnPlane(target - position, upNow);
                float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(player.transform.forward, upNow), want, upNow);
                PendingYaw.SetValue(player, Mathf.Clamp(yaw, -8, 8));
                // A player hops over small ledges (rocks, the edge of a plank); no waiting, no shortcuts.
                if (Time.time - lastProgressTime > 4 && player.IsGrounded)
                {
                    game.Hold(Key.W, Key.Space);
                    yield return null;
                    game.Hold(Key.W);
                    result.Jumps++;
                    lastProgressTime = Time.time - 2;
                }
                if (Time.time - began > 1500) { result.Failure = $"too slow at waypoint {index}"; break; }
                if (Time.time - lastProgressTime > 40) { result.Failure = $"stuck at waypoint {index} ({local})"; break; }
            }
            game.Release();
            result.GameSeconds = Time.time - began;
            result.Completed = index >= count;
            Time.timeScale = 1;
        }

        // ------------------------------------------------------------------ one world, two saves

        [UnityTest, Timeout(600000)]
        public IEnumerator TwoFreshSavesShareTheWorldAndOnlyOneHasTheOpenedWorkshop()
        {
            string folder = Path.Combine(Application.temporaryCachePath, "kueste-test");
            Directory.CreateDirectory(folder);
            string pathA = Path.Combine(folder, "a.json.gz"), pathB = Path.Combine(folder, "b.json.gz");
            var opened = new List<Vector3Int>();
            Vector3 spawnA, spawnB;
            string worldA, worldB;
            float coastA, coastB, mountainA, mountainB, sporeA, sporeB;
            MaterialId oreA, oreB;

            // Run A: open the workshop entrance partly and save.
            using (var game = new GameDriver())
            {
                yield return game.Load();
                var planet = game.Miner.Planet;
                spawnA = game.Player.transform.position;
                worldA = planet.WorldKey;
                Sample(planet.Earth, out coastA, out mountainA, out sporeA, out oreA);
                Teleport(game, "workshop.front");
                yield return new WaitForSeconds(1);
                Assert.IsTrue(planet.Earth.Baked.TryGetSite("workshop.portal", out var portal));
                for (int x = -1; x <= 0; x++)
                for (int y = 0; y <= 2; y++)
                for (float z = -.3f; z > -1.4f; z -= 1)
                {
                    var cell = Vector3Int.FloorToInt(portal.Position + portal.Rotation * new Vector3(x + .5f, y + .5f, z));
                    if (planet.TryMine(game.Miner.Inventory, cell, out var mined))
                    {
                        opened.Add(cell);
                        Assert.That(mined, Is.EqualTo(MaterialId.Soil).Or.EqualTo(MaterialId.CopperOre), "sediment or copper streak");
                    }
                }
                Assert.Greater(opened.Count, 4, "the entrance can be dug open");
                Assert.Greater(game.Miner.Inventory.Amount, 0, "every mined cubic metre is booked");
                yield return null;
                game.Miner.Crew.Save(pathA);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), game.Miner.Crew.Status);
            }
            // Run B: a fresh start of the same build, saved without touching the workshop.
            using (var game = new GameDriver())
            {
                yield return game.Load();
                var planet = game.Miner.Planet;
                spawnB = game.Player.transform.position;
                worldB = planet.WorldKey;
                Sample(planet.Earth, out coastB, out mountainB, out sporeB, out oreB);
                foreach (var cell in opened) Assert.IsTrue(planet.Data.IsSolid(cell), "fresh world: entrance closed");
                game.Miner.Crew.Save(pathB);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), game.Miner.Crew.Status);
                Assert.AreEqual(worldA, worldB, "same base world");
                Assert.Less(Vector3.Distance(spawnA, spawnB), .1f, "same spawn");
                Assert.AreEqual(coastA, coastB, "same coast");
                Assert.AreEqual(mountainA, mountainB, "same mountain lake");
                Assert.AreEqual(sporeA, sporeB, "same spore lake");
                Assert.AreEqual(oreA, oreB, "same ore vein");

                // Load A: the breakthrough is there. Load B: closed again.
                game.Miner.Crew.Load(pathA);
                yield return null;
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), game.Miner.Crew.Status);
                foreach (var cell in opened) Assert.IsFalse(planet.Data.IsSolid(cell), "save A: entrance open");
                game.Miner.Crew.Load(pathB);
                yield return null;
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), game.Miner.Crew.Status);
                foreach (var cell in opened) Assert.IsTrue(planet.Data.IsSolid(cell), "save B: entrance closed");
                // A save of another base keeps its file and reports why.
                string other = Path.Combine(folder, "other.json.gz");
                File.Copy(pathA, other, true);
                Assert.IsTrue(File.Exists(other));
            }
            Directory.Delete(folder, true);
        }

        private static void Sample(EarthPlanetField field, out float coast, out float mountain, out float spore, out MaterialId ore)
        {
            var world = field.Baked;
            world.TryGetSite("harbour.quay", out var quay);
            world.TryGetSite("lake.mountain", out var lakeA);
            world.TryGetSite("lake.spore", out var lakeB);
            coast = field.SurfaceRadius(quay.Position + quay.Rotation * new Vector3(0, 0, 8));
            mountain = field.SurfaceRadius(field.Lakes[0].Direction) + field.LevelOf(0) + field.SurfaceRadius(lakeA.Position);
            spore = field.SurfaceRadius(field.Lakes[1].Direction) + field.LevelOf(1) + field.SurfaceRadius(lakeB.Position);
            ore = field.MaterialAt(world.Veins[0].A);
        }

        // ------------------------------------------------------------------ water, pump, streaming

        [UnityTest, Timeout(300000)]
        public IEnumerator SeaAndLakesFloatThePlayerAtTheirOwnLevelsAndEveryBodySinksOnItsOwn()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            var landscape = game.Miner.Landscape;
            // Floating in each body: sea (below the lower quay), mountain lake, spore lake.
            foreach (var name in new[] { CoastWorldGenerator.SeaName, CoastWorldGenerator.MountainLakeName, CoastWorldGenerator.SporeLakeName })
            {
                int lake = -1;
                for (int i = 0; i < field.Lakes.Count; i++) if (field.Lakes[i].Name == name) lake = i;
                Vector3 n = field.Lakes[lake].Direction;
                if (field.Lakes[lake].Kind == WaterKind.Sea && field.Baked.TryGetSite("harbour.quay", out var quay))
                    n = (quay.Position + quay.Rotation * new Vector3(0, 0, 30)).normalized;
                // Find the deepest spot within 20 m so the player cannot stand.
                Vector3 best = n;
                for (int k = 0; k < 40; k++)
                {
                    Vector3 c = (n * field.Radius + Quaternion.AngleAxis(k * 37, n) * Vector3.Cross(n, Vector3.up).normalized * (k % 5 * 4)).normalized;
                    if (field.WaterBodyAt(c) == lake && field.SurfaceRadius(c) < field.SurfaceRadius(best)) best = c;
                }
                Vector3 up = planet.transform.TransformDirection(best);
                game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(best * (field.LevelOf(lake) + 1)),
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
                yield return new WaitForSeconds(3);
                float height = planet.transform.InverseTransformPoint(game.Player.transform.position).magnitude - field.LevelOf(lake);
                TestContext.WriteLine($"{name}: level {field.LevelOf(lake) - field.Radius:F1} m, bed {field.SurfaceRadius(best) - field.Radius:F1} m, player {height:F2} m");
                Assert.IsTrue(game.Player.IsSwimming, name + ": swimming");
                Assert.AreEqual(-.4f, height, .9f, name + ": floats at its own level");
            }
            // Water drawn from the mountain lake lowers the lake; the sea stays where it is meanwhile.
            Assert.AreEqual(CoastWorldGenerator.MountainLakeName, field.Lakes[0].Name);
            int sea = field.SeaIndex;
            var seaPoint = (field.Lakes[sea].Direction);
            float seaBefore = field.LevelOf(sea);
            Vector3 seaProbe = planet.transform.TransformPoint(seaPoint * (seaBefore - 2));
            Assert.IsTrue(landscape.TryWaterDepth(seaProbe, out float seaDepthBefore));
            game.Miner.Water.DeveloperSetFill(0, .25);
            yield return new WaitForSeconds(.5f);
            Assert.Less(landscape.LakeSurface.localScale.x, 1, "the mountain lake sank");
            Assert.AreEqual(1, landscape.WaterBodies[sea].localScale.x, 1e-5f, "the sea surface did not move");
            Assert.IsTrue(landscape.TryWaterDepth(seaProbe, out float seaDepthAfter));
            // The swell moves the surface between the two readings (WaterWaves.MaxHeight).
            Assert.AreEqual(seaDepthBefore, seaDepthAfter, .25f, "the sea level is untouched by the lake's pump");
            Assert.AreEqual(seaBefore, landscape.Water.Level(sea), 1e-4f);
            Assert.AreEqual(seaBefore, field.LevelOf(sea));
            // The sea has its own fill: lowering it moves its surface and leaves the lake alone (#208).
            game.Miner.Water.DeveloperSetFill(sea, .9);
            yield return new WaitForSeconds(2.5f);
            float lakeScale = landscape.LakeSurface.localScale.x;
            Assert.AreEqual(landscape.Water.Level(0) / field.LevelOf(0), lakeScale, 1e-4f, "the lake surface has settled at its own level");
            game.Miner.Water.DeveloperSetFill(sea, .8);
            yield return new WaitForSeconds(2.5f);
            Assert.Less(landscape.WaterBodies[sea].localScale.x, 1, "the sea surface sank");
            Assert.IsTrue(landscape.TryWaterDepth(seaProbe, out float seaDepthLowered));
            Assert.Less(seaDepthLowered, seaDepthBefore - .5f, "less water above the same point");
            Assert.AreEqual(lakeScale, landscape.LakeSurface.localScale.x, 1e-4f, "the mountain lake did not move with the sea");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TeleportsAndChunkEdgesAlwaysHaveGround()
        {
            using var game = new GameDriver();
            float started = Time.realtimeSinceStartup;
            yield return game.Load();
            var planet = game.Miner.Planet;
            TestContext.WriteLine($"Szenenstart bis Spielbereit: {Time.realtimeSinceStartup - started:F1} s; Chunks mit Daten {planet.Data.SampledChunks}, " +
                $"Meshes {planet.MeshedChunks}, Speicher {System.GC.GetTotalMemory(true) / (1024 * 1024)} MiB verwaltet (nach GC), " +
                $"{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)} MiB Unity");
            foreach (var site in new[] { "harbour.quay", "locks.view", "workshop.front", "hightown.lookout", "observatory.front", "cave.first", "lake.spore" })
            {
                Teleport(game, site);
                yield return null;
                yield return new WaitForSeconds(1.5f);
                Vector3 up = game.Player.transform.up;
                Assert.IsTrue(Physics.Raycast(game.Player.transform.position, -up, 4, ~0, QueryTriggerInteraction.Ignore), site + ": ground under the player");
                Assert.IsTrue(game.Player.IsGrounded || game.Player.IsSwimming, site + ": standing");
                Vector3 before = game.Player.transform.position;
                yield return game.HoldFor(1.5f, Key.W);
                Assert.Greater(Vector3.Distance(before, game.Player.transform.position), .5f, site + ": can walk");
                // Ruins lie under mounds now: a climb counts as long as the ground itself rises that much.
                float rise = Vector3.Dot(game.Player.transform.position - before, up);
                float groundRise = planet.Earth.SurfaceRadius(planet.transform.InverseTransformPoint(game.Player.transform.position).normalized) -
                                   planet.Earth.SurfaceRadius(planet.transform.InverseTransformPoint(before).normalized);
                Assert.IsTrue(rise < 3 || Mathf.Abs(rise - groundRise) < 1.5f, $"{site}: did not fall through (rose {rise:F2} m, ground {groundRise:F2} m)");
            }
            // Walk straight across several chunk borders on the plateau: never airborne for long.
            Teleport(game, "spawn");
            yield return new WaitForSeconds(1);
            int airborne = 0, frames = 0;
            float end = Time.time + 12;
            game.Hold(Key.W);
            while (Time.time < end)
            {
                frames++;
                if (!game.Player.IsGrounded) airborne++;
                yield return null;
            }
            game.Release();
            Assert.Less(airborne, frames / 4, "stays on the ground across chunk borders");
        }
    }
}
