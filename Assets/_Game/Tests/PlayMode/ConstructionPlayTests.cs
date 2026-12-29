using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// CON-*: the construction kit in the running game (plan §6): building into the air with the working level, walking up
    /// stairs, a building on a deck without terrain below, the height limit and removing parts. Previews start with
    /// <see cref="EarthMining.ChooseEntry"/> (the build panel is a separate test subject); aiming, level changes and
    /// confirming use the real keys. Parts that only set the stage are built through the host API the preview's confirm
    /// calls (<see cref="ModuleRegistry.TryPlace"/>).
    /// </summary>
    public class ConstructionPlayTests
    {
        /// <summary>The player's root sits this far above the feet (capsule centre, RadialPlayer).</summary>
        private const float FeetBelowRoot = 1.1f;

        private Mouse wheel;

        [TearDown]
        public void RemoveTestDevices()
        {
            if (wheel != null) InputSystem.RemoveDevice(wheel);
            wheel = null;
            GameDriver.DisposeCurrent();
        }

        private sealed class Ref<T>
        {
            public T Value;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Developer preset "mid" unlocks the kit and pays (the test is not about unlocking).</summary>
        private static IEnumerator Rich(GameDriver game)
        {
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            Assert.IsTrue(developer.SetCredits(100000));
            yield return null;
        }

        private static Transform View(GameDriver game) => game.Miner.GetComponentInChildren<Camera>().transform;

        private static Vector3 Up(GameDriver game, Vector3 world) => (world - game.Miner.Planet.transform.position).normalized;

        /// <summary>World point of the terrain on the radial line through <paramref name="world"/>.</summary>
        private static Vector3 GroundBelow(GameDriver game, Vector3 world)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 n = planet.InverseTransformPoint(world).normalized;
            return planet.TransformPoint(n * game.Miner.Planet.Earth.SurfaceRadius(n));
        }

        /// <summary>Stands on the meadow about 16 m from the elevator, looking away from it, level.</summary>
        private static IEnumerator Stand(GameDriver game)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 home = planet.InverseTransformPoint(game.Player.transform.position).normalized;
            Vector3 side = Vector3.Cross(home, Vector3.right).normalized;
            Vector3 n = (home * 150 + side * 16).normalized;
            Vector3 up = planet.TransformDirection(n);
            float ground = game.Miner.Planet.Earth.SurfaceRadius(n);
            Vector3 away = Vector3.ProjectOnPlane(planet.TransformDirection(n - home), up).normalized;
            game.Miner.Place(Station.CrewLocation.Planet, planet.TransformPoint(n * (ground + FeetBelowRoot + .1f)),
                Quaternion.LookRotation(away, up));
            game.Look(0);
            yield return new WaitForSeconds(.4f);
        }

        /// <summary>Puts the player's feet on plane point <paramref name="plane"/> at <paramref name="level"/> of a site, facing a world direction.</summary>
        private static IEnumerator PutOnDeck(GameDriver game, BuildSite site, Vector2 plane, int level, Vector3 facing)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 feet = planet.TransformPoint(SurfaceGrid.PointOnPlane(site, plane, level * ConstructionCatalog.LevelStep));
            Vector3 up = Up(game, feet);
            game.Miner.Place(Station.CrewLocation.Planet, feet + up * (FeetBelowRoot + .15f),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, up).normalized, up));
            game.Look(0);
            yield return new WaitForSeconds(.8f);
        }

        private static Vector3 Feet(GameDriver game)
        {
            Vector3 body = game.Player.transform.position;
            return body - Up(game, body) * FeetBelowRoot;
        }

        /// <summary>Height of the player's feet above the plane of a site (metres).</summary>
        private static float FeetHeight(GameDriver game, in BuildSite site) =>
            SurfaceGrid.HeightAbovePlane(site, game.Miner.Planet.transform.InverseTransformPoint(Feet(game)));

        private static Vector2 FeetPlane(GameDriver game, in BuildSite site) =>
            SurfaceGrid.PlanePoint(site, game.Miner.Planet.transform.InverseTransformPoint(Feet(game)));

        /// <summary>Deck level under the player's feet, or int.MinValue.</summary>
        private static int DeckUnderFeet(GameDriver game)
        {
            Vector3 feet = Feet(game);
            return game.Miner.Modules.DeckUnder(feet + Up(game, feet) * .3f, 1.2f, out _, out int level) ? level : int.MinValue;
        }

        private static BuildSite SiteOf(GameDriver game, Module module)
        {
            Assert.IsTrue(game.Miner.Sites.TryGet(module.Address.Site, out var site), "site of the part");
            return site;
        }

        private static Module Find(ModuleRegistry registry, ModuleAddress address)
        {
            var all = registry.Ledger.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Address == address) return all[i];
            Assert.Fail($"no part at {address}");
            return null;
        }

        private static Module Newest(ModuleRegistry registry)
        {
            var all = registry.Ledger.All;
            Assert.Greater(all.Count, 0);
            return all[all.Count - 1];
        }

        /// <summary>Builds a part through the host API with a query that snaps to <paramref name="cell"/> (floor slot) of a site.</summary>
        private static Module Build(GameDriver game, ModuleKind kind, in BuildSite site, Vector2Int cell, int turns, int level)
        {
            var entry = ConstructionCatalog.Get(kind);
            Vector2 front = SurfaceGrid.FrontPlane(new GridAddress(site.Id, cell, turns), entry.Cells);
            return Build(game, new ModuleQuery
            {
                Kind = kind, Aim = SurfaceGrid.PointOnPlane(site, front, level), Turns = turns, Level = level
            });
        }

        /// <summary>
        /// Builds a floor-slot part aimed at the middle of the footprint at <paramref name="cell"/> (stairs and ramps: at
        /// their foot): it lands exactly there when the cell lies on the module raster of what stands (#476).
        /// </summary>
        private static Module BuildOn(GameDriver game, ModuleKind kind, in BuildSite site, Vector2Int cell, int turns, int level)
        {
            var entry = ConstructionCatalog.Get(kind);
            Vector2 middle = SurfaceGrid.CentrePlane(new GridAddress(site.Id, cell, turns), entry.Cells);
            // Stairs and ramps are aimed at their foot: the middle of the lower edge.
            if (entry.Sloped) middle -= (Vector2)SurfaceGrid.ForwardAxis(turns) * (entry.Cells.y * SurfaceGrid.CellSize * .5f);
            var built = Build(game, new ModuleQuery
            {
                Kind = kind, Aim = SurfaceGrid.PointOnPlane(site, middle, level), Turns = turns, Level = level
            });
            Assert.AreEqual(cell, built.Address.Cell, $"{kind} on the raster");
            return built;
        }

        private static Module Build(GameDriver game, ModuleQuery query)
        {
            var registry = game.Miner.Modules;
            Assert.IsTrue(registry.TryPlace(query, out var check), $"{query.Kind} at level {query.Level}: {registry.LastReason} {registry.LastArgument}");
            return Find(registry, check.Address);
        }

        /// <summary>
        /// The first deck in front of the standing player: <paramref name="ahead"/> metres ahead, <paramref name="above"/>
        /// metres above the terrain there (in the frame of the site it lands in, founding one if needed). Turns 0.
        /// </summary>
        private static Module FirstDeck(GameDriver game, ModuleKind kind, float ahead, int above)
        {
            var planet = game.Miner.Planet.transform;
            var body = game.Player.transform;
            Vector3 up = Up(game, body.position);
            Vector3 forward = Vector3.ProjectOnPlane(body.forward, up).normalized;
            Vector3 aim = planet.InverseTransformPoint(GroundBelow(game, body.position + forward * ahead));
            var probe = game.Miner.Modules.Check(new ModuleQuery { Kind = kind, Aim = aim, Level = 0 });
            Assert.IsTrue(probe.HasPose, $"no site for the first deck: {probe.Reason}");
            int level = Mathf.RoundToInt(SurfaceGrid.HeightAbovePlane(probe.SiteGrid, aim)) + above;
            return Build(game, new ModuleQuery { Kind = kind, Aim = aim, Level = level });
        }

        /// <summary>Shift + one wheel notch on the test's own mouse (up for a positive <paramref name="notch"/>).</summary>
        private IEnumerator ShiftWheel(GameDriver game, int notch)
        {
            if (wheel == null)
            {
                wheel = InputSystem.AddDevice<Mouse>();
                yield return null;
            }
            wheel.MakeCurrent();
            game.Hold(Key.LeftShift);
            yield return null;
            InputSystem.QueueStateEvent(wheel, new MouseState { scroll = new Vector2(0, 120 * Mathf.Sign(notch)) });
            yield return null;
            InputSystem.QueueStateEvent(wheel, new MouseState());
            yield return null;
            game.Release();
            yield return null;
            yield return null;
        }

        /// <summary>Starts the buffer preview on the deck the player stands on and confirms with E once it is valid.</summary>
        private static IEnumerator BuildBufferOnDeck(GameDriver game, Ref<Building> built)
        {
            var miner = game.Miner;
            Assert.IsTrue(miner.ChooseEntry("buffer"), "buffer preview");
            yield return null;
            int before = miner.Buildings.Ledger.Count;
            for (int pitch = 20; pitch <= 75; pitch += 5)
            {
                game.Look(pitch);
                yield return null;
                miner.Planner.Refresh();
                if (!miner.Planner.HasTarget || !miner.Planner.Preview.Valid) continue;
                yield return game.Press(Key.E);
                yield return null;
                break;
            }
            Assert.AreEqual(before + 1, miner.Buildings.Ledger.Count, $"buffer on the deck: {miner.Planner.Status}");
            var ledger = miner.Buildings.Ledger;
            built.Value = ledger[ledger.Count - 1];
            Assert.AreEqual(BuildingKind.Buffer, built.Value.Kind);
            miner.Planner.Cancel();
        }

        /// <summary>Turns the view (pitch) until the aim ray's nearest hit is part <paramref name="id"/>.</summary>
        private static IEnumerator AimAt(GameDriver game, int id, int fromPitch, int toPitch)
        {
            var view = View(game);
            int last = 0;
            int step = toPitch >= fromPitch ? 3 : -3;
            for (int pitch = fromPitch; step > 0 ? pitch <= toPitch : pitch >= toPitch; pitch += step)
            {
                game.Look(pitch);
                yield return null;
                yield return null;
                if (game.Miner.Modules.TryAim(new Ray(view.position, view.forward), EarthMining.BuildReach, out int aimed) && aimed == id)
                    yield break;
                last = aimed;
            }
            Assert.Fail($"part {id} never aimed (last aimed part: {last})");
        }

        /// <summary>Copy of AcceptancePlayTests.DigPit: a round pit along the radial line through a world point.</summary>
        private static int DigPit(EarthMining miner, Vector3 worldGround, float radius, float depth, HarvestInventory into)
        {
            var planet = miner.Planet;
            Vector3 local = miner.Placement.ToLocal(worldGround);
            Vector3 up = local.normalized;
            int reach = Mathf.CeilToInt(depth + radius + 2);
            var centre = Vector3Int.FloorToInt(local);
            int mined = 0;
            using (planet.Batch())
            {
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = centre + new Vector3Int(x, y, z);
                    Vector3 offset = (Vector3)cell + Vector3.one * .5f - local;
                    float along = Vector3.Dot(offset, up);
                    if (along > 1.5f || along < -depth) continue;
                    if ((offset - up * along).magnitude > radius) continue;
                    if (miner.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(into, cell, out _)) mined++;
                }
            }
            // Hand the program material to the elevator so the save balance holds (pattern of PlatformLoweringPlayTests).
            var freight = miner.Elevator.Freight;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (into.AmountOf((MaterialId)m) > 0 && freight.Program.Contains((MaterialId)m))
                    freight.DeliverDirect((MaterialId)m, into.AmountOf((MaterialId)m));
            return mined;
        }

        // ------------------------------------------------------------------ tests

        [UnityTest]
        public IEnumerator Con01_APlateBuiltIntoTheAirFromTheGroundWithALevelChangeCarriesThePlayer()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var registry = miner.Modules;
            Assert.IsNotNull(registry, "ModuleRegistry on the miner");
            yield return Stand(game);
            game.Look(35);
            Assert.IsTrue(miner.ChooseEntry("floor"), "floor preview");
            yield return null;
            Assert.AreEqual(BuildChoice.Module, miner.Planner.Active);
            Assert.AreEqual(ModuleKind.Floor, miner.Planner.ModulePart);
            miner.Planner.Refresh();
            Assert.IsTrue(miner.Planner.HasTarget, "the plate preview aims at the meadow");
            int start = miner.Planner.WorkingLevel;

            // PageUp: one storey; Shift + wheel: one metre up and back down.
            yield return game.Press(Key.PageUp);
            Assert.AreEqual(start + ConstructionCatalog.Storey, miner.Planner.WorkingLevel, "PageUp = one storey");
            yield return ShiftWheel(game, 1);
            Assert.AreEqual(start + ConstructionCatalog.Storey + 1, miner.Planner.WorkingLevel, "Shift + wheel = 1 m");
            yield return ShiftWheel(game, -1);
            Assert.AreEqual(start + ConstructionCatalog.Storey, miner.Planner.WorkingLevel);
            Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);

            long credits = miner.Elevator.Freight.Credits;
            int count = registry.Count;
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(count + 1, registry.Count, "one plate placed");
            Assert.AreEqual(credits - ConstructionCatalog.Get(ModuleKind.Floor).Price, miner.Elevator.Freight.Credits, "price booked once");
            Assert.AreEqual(BuildChoice.Module, miner.Planner.Active, "the preview stays for the next part");
            var plate = Newest(registry);
            Assert.IsTrue(SiteOf(game, plate).IsFrame, "the first part founds the frame of its construction");
            Assert.Less(Vector3.Angle(registry.RootOf(plate.Id).up, Up(game, registry.RootOf(plate.Id).position)), .6f, "level at its own place");
            Assert.AreEqual(ModuleKind.Floor, plate.Kind);
            Assert.AreEqual(start + ConstructionCatalog.Storey, plate.Address.Level);
            Assert.IsNotNull(GameDriver.Find(ModuleModels.Prefix + "floor"), "scene object Modul:floor");
            miner.Planner.Cancel();

            // The player on the plate: it carries him at its level.
            var site = SiteOf(game, plate);
            Vector2 centre = SurfaceGrid.CentrePlane(new GridAddress(site.Id, plate.Address.Cell, plate.Address.Turns), plate.Entry.Cells);
            yield return PutOnDeck(game, site, centre, plate.Address.Level, View(game).forward);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(plate.Address.Level, FeetHeight(game, site), .35f, "stands on the plate, not fallen through");
            Assert.AreEqual(plate.Address.Level, DeckUnderFeet(game));
        }

        /// <summary>
        /// Far from the origin of its frame a deck leans by almost ten degrees against the radial pull. The player stands upright
        /// on it and does not slide (#567); off its rim the planet pulls again.
        /// </summary>
        [UnityTest]
        public IEnumerator Con08_FarFromItsOriginADeckStillFeelsLevel()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Stand(game);
            var first = FirstDeck(game, ModuleKind.Floor, 5, 30);
            var site = SiteOf(game, first);
            int level = first.Address.Level;
            var far = Build(game, new ModuleQuery
            {
                Kind = ModuleKind.Platform, Aim = SurfaceGrid.PointOnPlane(site, new Vector2(56, 0), level), Level = level, HasSite = true, Site = site.Id
            });
            Assert.AreEqual(site.Id, far.Address.Site);
            Vector3 deckUp = game.Miner.Planet.transform.TransformDirection(site.Up);
            Vector3 outward = game.Miner.Planet.transform.TransformDirection(SurfaceGrid.Forward(site, 1));
            yield return PutOnDeck(game, site, far.Cells.center * SurfaceGrid.CellSize, level, outward);

            var body = game.Player.transform;
            Vector3 start = body.position;
            Assert.IsTrue(game.Player.IsGrounded, "stands on the deck");
            Assert.Greater(Vector3.Angle(Up(game, start), deckUp), 8, "precondition: against the planet the deck leans");
            Assert.Less(Vector3.Angle(body.up, deckUp), .5f, "upright on the deck");
            yield return new WaitForSeconds(2);
            Assert.Less(Vector3.Distance(start, body.position), .05f, "and at rest");

            game.Hold(Key.W);
            for (float end = Time.time + 6; Time.time < end && FeetPlane(game, site).x < far.Cells.xMax * SurfaceGrid.CellSize + 1;)
                yield return new WaitForFixedUpdate();
            game.Release();
            for (float end = Time.time + 8; Time.time < end && !(game.Player.IsGrounded && FeetHeight(game, site) < level - 5);)
                yield return new WaitForFixedUpdate();
            Assert.Less(FeetHeight(game, site), level - 5, "fell off the rim");
            Assert.Less(Vector3.Angle(body.up, Up(game, body.position)), .5f, "on the ground the planet pulls again");
        }

        /// <summary>
        /// On the planet heart, 20 m from the centre: the preview shows the plate where the player is, also looking into the air
        /// (not on the old surface 300 m overhead), a deck of 12 m stands there, and he stands upright on its rim (#567 to #569).
        /// </summary>
        [UnityTest]
        public IEnumerator Con09_ADeckStandsOnThePlanetHeart()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            Vector3 n = planet.InverseTransformPoint(game.Player.transform.position).normalized;
            Vector3 up = planet.TransformDirection(n), forward = Vector3.ProjectOnPlane(planet.forward, up).normalized;
            float heart = miner.Planet.Earth.PlanetHeartRadius;
            Vector3 stand = planet.TransformPoint(n * (heart + 2.5f));
            var look = Quaternion.LookRotation(forward, up);
            miner.Place(Station.CrewLocation.Planet, stand, look);
            var pack = new HarvestInventory(20000 * HarvestInventory.CubicMetre);
            Assert.Greater(DigPit(miner, planet.TransformPoint(n * (heart + 12)), 11, 16, pack), 1000, "a hall over the heart");
            yield return new WaitForSeconds(1);
            miner.Place(Station.CrewLocation.Planet, stand, look);
            yield return new WaitForSeconds(1);
            Assert.IsTrue(game.Player.IsGrounded, "stands on the heart");

            // The preview: into the air and at the ground, always within reach.
            Assert.IsTrue(miner.ChooseEntry("floor"), "floor preview");
            foreach (float pitch in new[] { -20f, 50f })
            {
                game.Look(pitch);
                yield return null;
                yield return null;
                miner.Planner.Refresh();
                Assert.IsTrue(miner.Planner.Preview.Valid, $"pitch {pitch}: {miner.Planner.Status}");
                Assert.Less(Vector3.Distance(miner.Planner.Preview.Pose.position, game.Player.transform.position), 10, $"pitch {pitch}: where he is");
            }
            int count = miner.Modules.Count;
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(count + 1, miner.Modules.Count, miner.Planner.Status);
            miner.Planner.Cancel();
            var plate = Newest(miner.Modules);
            var site = SiteOf(game, plate);
            int level = plate.Address.Level;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                if (x != 0 || y != 0)
                    BuildOn(game, ModuleKind.Floor, site, plate.Address.Cell + new Vector2Int(2 * x, 2 * y), 0, level);

            Vector3 deckUp = planet.TransformDirection(site.Up);
            yield return PutOnDeck(game, site, new Vector2(5, 0), level, -planet.TransformDirection(SurfaceGrid.Forward(site, 1)));
            var body = game.Player.transform;
            Assert.IsTrue(game.Player.IsGrounded, "stands on the deck");
            Assert.Greater(Vector3.Angle(Up(game, body.position), deckUp), 10, "precondition: against the planet the deck leans");
            Assert.Less(Vector3.Angle(body.up, deckUp), .5f, "upright on the rim");
            Vector3 start = body.position;
            yield return new WaitForSeconds(1);
            Assert.Less(Vector3.Distance(start, body.position), .05f, "and at rest");
            yield return GameDriver.Evidence("konstruktion_deck_auf_dem_herz");
        }

        /// <summary>
        /// The first plate a player sets from the meadow without touching the level keys (aimed at the ground, or looking
        /// level so that the preview hangs in the air) lies on the terrain: its top is not below the ground under it.
        /// Found in the build check of QA-011, where such a plate vanished in the terrain.
        /// </summary>
        [UnityTest]
        public IEnumerator Con06_APlateSetFromTheGroundWithoutLevelKeysIsNotBuried([Values(35f, 0f)] float pitch)
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var registry = miner.Modules;
            var planet = miner.Planet.transform;
            yield return Stand(game);
            game.Look(pitch);
            Assert.IsTrue(miner.ChooseEntry("floor"), "floor preview");
            yield return null;
            miner.Planner.Refresh();
            Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
            int count = registry.Count;
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(count + 1, registry.Count, "one plate placed");
            var plate = Newest(registry);
            miner.Planner.Cancel();

            // Top of the plate (the level plane) against the terrain under its centre and near its four corners.
            var site = SiteOf(game, plate);
            Vector2 centre = SurfaceGrid.CentrePlane(new GridAddress(site.Id, plate.Address.Cell, plate.Address.Turns), plate.Entry.Cells);
            float top = plate.Address.Level * ConstructionCatalog.LevelStep;
            int above = 0;
            float atCentre = 0, lowest = float.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                Vector2 at = centre + (i == 0 ? Vector2.zero : new Vector2(i < 3 ? -1.8f : 1.8f, (i & 1) == 0 ? -1.8f : 1.8f));
                Vector3 world = planet.TransformPoint(SurfaceGrid.PointOnPlane(site, at, top));
                float over = Vector3.Dot(world - GroundBelow(game, world), Up(game, world));
                if (i == 0) atCentre = over;
                if (over > 0) above++;
                lowest = Mathf.Min(lowest, over);
            }
            TestContext.WriteLine($"pitch {pitch}: level {plate.Address.Level}, top over the terrain: centre {atCentre:0.00} m, lowest {lowest:0.00} m, {above} of 5 points above");
            Vector3 middle = planet.TransformPoint(SurfaceGrid.PointOnPlane(site, centre, top));
            var view = View(game);
            yield return game.EvidenceFrom("konstruktion_platte_am_boden_" + (pitch > 0 ? "gezielt" : "geradeaus"),
                middle - view.forward * 7 + Up(game, middle) * 3 + view.right * 2, middle);
            Assert.Greater(atCentre, .02f, "the plate's top lies above the terrain under its centre");
            // One level step plus the tilt of the site plane against the terrain over the plate (rim of a site).
            Assert.Less(atCentre, 1.6f, "and not more than a level step above it");
            Assert.GreaterOrEqual(above, 3, "at most the far corners dip into the terrain");
        }

        /// <summary>
        /// The preview is turned to the player once, when it starts (#477): stairs show him their lower end, turning the
        /// view afterwards no longer turns the part, R turns stairs by a quarter and turns a wall over on its edge.
        /// </summary>
        [UnityTest]
        public IEnumerator Con07_ThePreviewKeepsItsTurnsWhenTheViewTurnsAndRTurnsAWallOver()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            yield return Stand(game);
            game.Look(35);
            Assert.IsTrue(miner.ChooseEntry("stairs"), "stairs preview");
            yield return null;
            miner.Planner.Refresh();
            Assert.IsTrue(miner.Planner.HasTarget, "the preview aims at the meadow");
            Vector3 up = Up(game, game.Player.transform.position);
            Vector3 ahead = Vector3.ProjectOnPlane(View(game).forward, up).normalized;
            Vector3 rise = planet.TransformDirection(miner.Planner.ModuleCheck.Rotation * Vector3.forward);
            Assert.Greater(Vector3.Dot(rise, ahead), .7f, "the stairs rise away from the player: their lower end is his");
            int turns = miner.Planner.ModuleQuery.Turns;
            yield return GameDriver.Evidence("konstruktion_vorschau_treppe", .2f);

            // Look to the side: the part keeps its direction.
            var body = game.Player.transform;
            miner.Place(Station.CrewLocation.Planet, body.position, Quaternion.AngleAxis(90, up) * body.rotation);
            yield return new WaitForSeconds(.3f);
            game.Look(35);
            yield return null;
            miner.Planner.Refresh();
            Assert.AreEqual(turns, miner.Planner.ModuleQuery.Turns, "turning the view does not turn the part");
            yield return game.Press(Key.R);
            miner.Planner.Refresh();
            Assert.AreEqual((turns + 1) & 3, miner.Planner.ModuleQuery.Turns, "R: a quarter turn");

            // A wall: R turns it over on the same edge.
            Assert.IsTrue(miner.ChooseEntry("wall"), "wall preview");
            yield return null;
            miner.Planner.Refresh();
            var before = miner.Planner.ModuleCheck.Address;
            Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
            yield return game.Press(Key.R);
            miner.Planner.Refresh();
            var after = miner.Planner.ModuleCheck.Address;
            Assert.AreEqual(before.Cell, after.Cell, "the same edge");
            Assert.AreEqual(before.Edge, after.Edge, "the same edge");
            Assert.AreEqual(before.Turns ^ 2, after.Turns, "its front looks the other way");
            Assert.AreEqual(0, ModuleLedger.Residue(after.Cell.x) + ModuleLedger.Residue(after.Cell.y), "on a module line of the raster");
            yield return GameDriver.Evidence("konstruktion_vorschau_wand", .2f);
            miner.Planner.Cancel();
        }

        [UnityTest]
        public IEnumerator Con02_ThePlayerWalksUpStairsFromOneDeckToTheNextStorey()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            yield return Stand(game);
            var low = FirstDeck(game, ModuleKind.Platform, 5, 3);
            var site = SiteOf(game, low);
            int level = low.Address.Level;
            RectInt cells = low.Cells;
            // Turns 0: the stairs rise along the site's +y. Their foot stands on the last cell of the lower deck (#478), their
            // upper edge ends on the module line two cells beyond it, where the upper deck adjoins.
            var stairs = BuildOn(game, ModuleKind.Stairs, site, new Vector2Int(cells.xMin + 1, cells.yMax - 1), 0, level);
            var high = BuildOn(game, ModuleKind.Platform, site, new Vector2Int(cells.xMin, cells.yMax + 2), 0, level + ConstructionCatalog.Storey);
            yield return null;
            Assert.IsNotNull(miner.Modules.RootOf(stairs.Id), "stairs in the scene");
            Vector3 upStairs = planet.TransformDirection(SurfaceGrid.Forward(site, 0));
            Assert.Greater(Vector3.Dot(miner.Modules.RootOf(stairs.Id).forward, upStairs), .99f, "the stairs rise towards the upper deck");

            float x = (cells.xMin + 1.5f) * SurfaceGrid.CellSize;
            yield return PutOnDeck(game, site, new Vector2(x, (cells.yMax - 2.5f) * SurfaceGrid.CellSize), level, upStairs);
            Assert.AreEqual(level, FeetHeight(game, site), .35f, "starts on the lower deck");

            float upperStart = (high.Cells.yMin + .5f) * SurfaceGrid.CellSize;
            bool arrived = false;
            game.Hold(Key.W);
            for (float end = Time.time + 12; Time.time < end;)
            {
                yield return new WaitForFixedUpdate();
                if (FeetPlane(game, site).y > upperStart && DeckUnderFeet(game) == high.Address.Level) { arrived = true; break; }
            }
            game.Release();
            yield return new WaitForSeconds(.8f);
            Assert.IsTrue(arrived, $"walked up: feet at {FeetHeight(game, site):0.00} m, plane {FeetPlane(game, site)}");
            Assert.AreEqual(level + ConstructionCatalog.Storey, FeetHeight(game, site), .35f, "stands on level +4");
            Assert.AreEqual(high.Address.Level, DeckUnderFeet(game));
            var flight = miner.Modules.RootOf(stairs.Id);
            yield return game.EvidenceFrom("konstruktion_treppe_zwei_decks", flight.position + flight.right * 17 + flight.up * 7 - flight.forward * 4,
                flight.position + flight.up * 2 + flight.forward * 3);
        }

        [UnityTest]
        public IEnumerator Con03_ABufferOnADeckWorksWithoutTerrainBelowAndAfterSaveLoad()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            yield return Stand(game);
            var deck = FirstDeck(game, ModuleKind.Platform, 5, 3);
            var site = SiteOf(game, deck);
            RectInt cells = deck.Cells;
            Vector3 across = planet.TransformDirection(SurfaceGrid.Forward(site, 0));
            yield return PutOnDeck(game, site, new Vector2((cells.xMin + 2) * SurfaceGrid.CellSize, cells.yMin * SurfaceGrid.CellSize + 1),
                deck.Address.Level, across);

            var built = new Ref<Building>();
            yield return BuildBufferOnDeck(game, built);
            var buffer = built.Value;
            Assert.IsTrue(buffer.OnDeck, "stands on the deck");
            Assert.AreEqual(deck.Address.Level, buffer.DeckLevel);
            int id = buffer.Id;
            var view = GameDriver.Require("Gebäude:buffer").transform;
            Vector3 position = view.position;
            Assert.Less(Vector3.Angle(view.up, planet.TransformDirection(site.Up)), .5f, "upright to the site plane");

            // All terrain under the deck goes (the player steps off first).
            yield return Stand(game);
            var dug = new HarvestInventory(100000 * GameDriver.Unit);
            Assert.Greater(DigPit(miner, GroundBelow(game, position), 6, 7, dug), 100, "the ground under the deck was dug");
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(SupportState.Carries, buffer.Support, "the deck carries it");
            Assert.IsFalse(buffer.Paused, "it keeps working");
            Assert.Less(Vector3.Distance(position, GameDriver.Require("Gebäude:buffer").transform.position), .01f, "nothing sank");
            yield return game.EvidenceFrom("konstruktion_puffer_auf_deck_ueber_grube", position + view.right * 15 + view.up * 4 + view.forward * 9,
                position - view.up * 2);

            int modules = miner.Modules.Count;
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return null;
                yield return new WaitForSeconds(1.5f);
                miner = game.Miner;
                Assert.AreEqual(modules, miner.Modules.Count, "the parts are back");
                var restored = miner.Buildings.Ledger.Find(id);
                Assert.IsNotNull(restored, "the buffer is back");
                Assert.IsTrue(restored.OnDeck);
                Assert.AreEqual(deck.Address.Level, restored.DeckLevel);
                Assert.IsFalse(restored.Paused, "still working after loading, without terrain below");
                Assert.Less(Vector3.Distance(position, GameDriver.Require("Gebäude:buffer").transform.position), .05f);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Con04_AWallAboveTheHeightLimitIsRefusedAndOneLevelLowerIsValid()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var registry = miner.Modules;
            float top = miner.Elevator.TopRadius;
            Assert.Greater(top, 0, "the height limit of the tower crown is known");
            yield return Stand(game);
            game.Look(35);
            Assert.IsTrue(miner.ChooseEntry("wall"), "wall preview");
            yield return null;
            miner.Planner.Refresh();
            Assert.IsTrue(miner.Planner.HasTarget);

            // The first level whose wall reaches above the limit (pure check of the preview's own query; nothing booked).
            var query = miner.Planner.ModuleQuery;
            int refused = int.MinValue;
            for (int level = query.Level; level <= ConstructionCatalog.MaxLevel; level++)
            {
                var probe = query;
                probe.Level = level;
                if (registry.Check(probe).Reason == "place.tooHigh") { refused = level; break; }
            }
            Assert.Greater(refused, query.Level, "the limit lies above the meadow and within the level range");

            // Up there with the real keys: storeys with PageUp, the rest with Shift + wheel.
            int steps = refused - miner.Planner.WorkingLevel;
            for (int i = 0; i < steps / ConstructionCatalog.Storey; i++) yield return game.Press(Key.PageUp);
            for (int i = 0; i < steps % ConstructionCatalog.Storey; i++) yield return ShiftWheel(game, 1);
            Assert.AreEqual(refused, miner.Planner.WorkingLevel);
            Assert.IsFalse(miner.Planner.Preview.Valid);
            Assert.AreEqual("place.tooHigh", miner.Planner.Preview.Reason);
            Assert.IsInstanceOf<float>(miner.Planner.Preview.Argument);
            float over = (float)miner.Planner.Preview.Argument;
            Assert.That(over, Is.InRange(.1f, 1.1f), "metres above, one decimal");
            Assert.AreEqual(Mathf.Round(over * 10), over * 10, 1e-3f, "one decimal");
            Assert.IsNotEmpty(miner.Planner.Status, "the reason is shown");

            long credits = miner.Elevator.Freight.Credits;
            int count = registry.Count;
            yield return game.Press(Key.E);
            Assert.AreEqual(count, registry.Count, "refused: nothing built");
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits, "nothing booked");

            // One metre lower the wall's top stays below the limit.
            yield return ShiftWheel(game, -1);
            Assert.AreEqual(refused - 1, miner.Planner.WorkingLevel);
            Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
            yield return game.Press(Key.E);
            Assert.AreEqual(count + 1, registry.Count, "built just below the limit");
            var wall = Newest(registry);
            Assert.AreEqual(ModuleKind.Wall, wall.Kind);
            Assert.AreEqual(refused - 1, wall.Address.Level);
            var site = SiteOf(game, wall);
            ModuleRules.Pose(site, wall.Address, wall.Entry, out Vector3 centre, out Quaternion rotation);
            ModuleRules.Bounds(wall.Entry, out Vector3 min, out Vector3 max);
            float highest = HeightLimit.HighestRadius(centre, rotation, min, max);
            Assert.LessOrEqual(highest, top + HeightLimit.Tolerance, "no corner above the limit");
            Assert.Greater(highest, top - 1.05f, "less than a level below it");
            miner.Planner.Cancel();
        }

        /// <summary>
        /// #542: the cannon stands just above the planet heart, all ground lies far above its muzzle. Buildings, parts, masts
        /// and robots can still be placed there, and the limit is the one of the landing.
        /// </summary>
        [UnityTest]
        public IEnumerator Con06_GroundAboveTheLoweredCannonStaysBuildable()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var elevator = miner.Elevator;
            var planet = miner.Planet.transform;
            float top = elevator.TopRadius;
            elevator.RestorePlatform(elevator.PlatformDrop + elevator.DropToHeart - 14, true);
            yield return Stand(game);
            Vector3 feet = GroundBelow(game, game.Player.transform.position);
            float ground = Vector3.Distance(feet, planet.position);
            float muzzle = Vector3.Distance(elevator.Rig.Model.TransformPoint(new Vector3(0, elevator.Rig.CrownTop, 0)), planet.position);
            Assert.Less(muzzle, ground - 50, "the muzzle stands far below the meadow");
            Assert.AreEqual(top, elevator.TopRadius, .05f, "the limit stays where the landing put it");

            FirstDeck(game, ModuleKind.Floor, 5, 1);

            Vector3 up = Up(game, feet);
            Vector3 ahead = Vector3.ProjectOnPlane(game.Player.transform.forward, up).normalized;
            Vector3 side = Vector3.Cross(up, ahead);
            bool building = false, mast = false, robot = false;
            string buildingReason = null, mastReason = null, robotReason = null;
            for (int distance = 14; distance <= 44; distance += 6)
            for (int across = -18; across <= 18; across += 9)
            {
                Vector3 n = planet.InverseTransformPoint(feet + ahead * distance + side * across).normalized;
                if (!miner.Placement.Surface(n, out Vector3 point, out Vector3 normal)) continue;
                if (!mast)
                {
                    var plan = miner.Beams.Plan(point, 0, normal);
                    mast = plan.Valid;
                    mastReason = plan.Reason;
                    Assert.AreNotEqual("place.tooHigh", mastReason, "mast");
                }
                if (!robot)
                {
                    var plan = miner.Precision.Plan(DrillRobotPlayTests.OrderAt(miner.Precision, miner.Planet, point), point, 0, normal);
                    robot = plan.Valid;
                    robotReason = plan.Reason;
                    Assert.AreNotEqual("place.tooHigh", robotReason, "robot");
                }
                if (!building)
                {
                    miner.Place(Station.CrewLocation.Planet, point + up * (FeetBelowRoot + .1f) - ahead * 7, Quaternion.LookRotation(ahead, up));
                    yield return null;
                    var query = new BuildQuery
                    {
                        Kind = BuildingKind.Buffer, Aim = planet.InverseTransformPoint(point), View = planet.InverseTransformDirection(ahead)
                    };
                    building = miner.Buildings.TryPlace(in query, out var check);
                    buildingReason = check.Reason;
                    Assert.AreNotEqual("place.tooHigh", buildingReason, "building");
                }
            }
            Assert.IsTrue(building, $"building: {buildingReason}");
            Assert.IsTrue(mast, $"mast: {mastReason}");
            Assert.IsTrue(robot, $"robot: {robotReason}");
        }

        [UnityTest]
        public IEnumerator Con05_TheDeckUnderABufferCannotBeRemovedAFreeRailingCanWithOneRefund()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var registry = miner.Modules;
            var planet = miner.Planet.transform;
            yield return Stand(game);
            var deck = FirstDeck(game, ModuleKind.Platform, 5, 3);
            var site = SiteOf(game, deck);
            RectInt cells = deck.Cells;
            int level = deck.Address.Level;
            Vector3 across = planet.TransformDirection(SurfaceGrid.Forward(site, 0));
            yield return PutOnDeck(game, site, new Vector2((cells.xMin + 2) * SurfaceGrid.CellSize, cells.yMin * SurfaceGrid.CellSize + 1),
                level, across);
            var built = new Ref<Building>();
            yield return BuildBufferOnDeck(game, built);
            Assert.IsTrue(built.Value.OnDeck);

            // A railing on the deck's −x edge, beside a row of deck cells the buffer leaves free: the player stands in
            // that row later and must neither stand in the buffer nor look through it.
            RectInt taken = built.Value.Occupied;
            int row = cells.yMin;
            while (row < cells.yMax && row >= taken.yMin && row < taken.yMax) row++;
            Assert.Less(row, cells.yMax, $"no free deck row beside the buffer {taken}");
            int start = Mathf.Min(row, cells.yMax - 2);
            float edgeY = (row + .5f) * SurfaceGrid.CellSize;
            var railing = Build(game, new ModuleQuery
            {
                Kind = ModuleKind.Railing,
                Aim = SurfaceGrid.PointOnPlane(site, new Vector2(cells.xMin * SurfaceGrid.CellSize + .1f, (start + .5f) * SurfaceGrid.CellSize), level),
                Level = level
            });
            yield return null;

            long credits = miner.Elevator.Freight.Credits;
            int count = registry.Count;
            // N in a running preview ends it and starts the demolish mode (plan §7).
            Assert.IsTrue(miner.ChooseEntry("railing"), "a part preview");
            yield return null;
            yield return game.Press(Key.N);
            Assert.IsTrue(miner.Demolishing, "N starts the demolish mode");
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "the preview ended");

            // The deck under the buffer: marked as locked with what it carries; LMB keeps it.
            yield return PutOnDeck(game, site, new Vector2((cells.xMin + 2) * SurfaceGrid.CellSize, cells.yMin * SurfaceGrid.CellSize + 1),
                level, across);
            yield return AimAt(game, deck.Id, 80, 30);
            yield return null;
            var aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.Module, aim.Kind, "the deck is the target");
            Assert.AreEqual(deck.Id, aim.Id);
            Assert.IsFalse(aim.Allowed, "locked");
            Assert.AreEqual("construct.carries", aim.LockReason);
            Assert.AreEqual(UI.Localization.Text(BuildingCatalog.Get(BuildingKind.Buffer).NameKey), aim.LockArgument);
            Assert.AreSame(registry.RootOf(deck.Id), miner.DemolishMarked, "the whole deck is marked");
            yield return GameDriver.Evidence("abbau_deck_gesperrt", .3f);
            yield return game.PressMouse(MouseButton.Left);
            Assert.IsNotNull(registry.Ledger.Find(deck.Id), "the carrying deck stays");
            Assert.AreEqual(credits, miner.Elevator.Freight.Credits, "no refund for a refused removal");
            Assert.AreEqual(count, registry.Count);
            Assert.IsTrue(miner.Demolishing, "the mode stays on");

            // The free railing: marked red, removed with one click, refunded exactly once.
            Vector3 west = -planet.TransformDirection(SurfaceGrid.Right(site, 0));
            yield return PutOnDeck(game, site, new Vector2(cells.xMin * SurfaceGrid.CellSize + 3, edgeY), level, west);
            yield return AimAt(game, railing.Id, 0, 45);
            yield return null;
            aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.Module, aim.Kind);
            Assert.AreEqual(railing.Id, aim.Id, "the railing is the target");
            Assert.IsTrue(aim.Allowed);
            long refund = ConstructionCatalog.Get(ModuleKind.Railing).Price;
            Assert.AreEqual(refund, aim.Refund, "the HUD names the refund");
            Assert.AreSame(registry.RootOf(railing.Id), miner.DemolishMarked);
            Assert.Greater(miner.DemolishTintedCount, 0, "its renderers carry the tint");
            Assert.LessOrEqual(miner.DemolishTintedCount, registry.RootOf(railing.Id).GetComponentsInChildren<Renderer>().Length,
                "only the railing is marked: the deck lost its marking with the change of target");
            yield return game.PressMouse(MouseButton.Left);
            Assert.IsNull(registry.Ledger.Find(railing.Id), "the railing is gone");
            Assert.AreEqual(credits + refund, miner.Elevator.Freight.Credits, "100 % refund");
            Assert.AreEqual(count - 1, registry.Count);
            yield return game.PressMouse(MouseButton.Left);
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(credits + refund, miner.Elevator.Freight.Credits, "exactly one refund");
            Assert.IsNotNull(registry.Ledger.Find(deck.Id), "a second click does not take the locked deck behind it");
            Assert.IsTrue(miner.Demolishing);

            // RMB ends the mode.
            yield return game.PressMouse(MouseButton.Right);
            Assert.IsFalse(miner.Demolishing, "RMB ends the demolish mode");
            Assert.IsNull(miner.DemolishMarked);
        }

        /// <summary>
        /// QA-011: 300 parts in one site. Measures what the new systems cost per frame (registries, beam network), what
        /// one preview check, one aim and one deck query cost with that many parts, the frame time with a part preview
        /// and in the demolish mode, and the save. Writes Logs/QA-011-module.txt. Budget of the plan: 1 ms per frame for
        /// the new systems together (#173 f). Editor numbers; a player build is faster.
        /// </summary>
        [UnityTest]
        [Category("Profiling")]
        public IEnumerator Con90_ThreeHundredPartsStayInsideTheFrameBudget()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var miner = game.Miner;
            var registry = miner.Modules;
            yield return Stand(game);
            var first = FirstDeck(game, ModuleKind.Platform, 5, 3);
            var site = SiteOf(game, first);
            int level = first.Address.Level;
            var built = new Ref<Building>();
            yield return PutOnDeck(game, site, new Vector2((first.Cells.xMin + 2) * SurfaceGrid.CellSize, first.Cells.yMin * SurfaceGrid.CellSize + 1),
                level, miner.Planet.transform.TransformDirection(SurfaceGrid.Forward(site, 0)));
            yield return BuildBufferOnDeck(game, built);
            miner.GetComponent<DeveloperMode>().SetCredits(100000);

            // Floors of 2 × 2 cells in layers above the first deck until 300 parts stand.
            var floor = ConstructionCatalog.Get(ModuleKind.Floor);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int layer = 1; layer <= 6 && registry.Count < 300; layer++)
            for (int i = -9; i <= 9 && registry.Count < 300; i++)
            for (int j = -9; j <= 9 && registry.Count < 300; j++)
            {
                var cell = new Vector2Int(first.Cells.xMin + i * floor.Cells.x, first.Cells.yMin + j * floor.Cells.y);
                Vector2 front = SurfaceGrid.FrontPlane(new GridAddress(site.Id, cell, 0), floor.Cells);
                int at = level + layer * ConstructionCatalog.Storey;
                // All of them in this construction: beyond the rim of its frame a plate is refused instead of founding its own.
                registry.TryPlace(new ModuleQuery
                {
                    Kind = ModuleKind.Floor, Aim = SurfaceGrid.PointOnPlane(site, front, at), Level = at, HasSite = true, Site = site.Id
                }, out _);
            }
            double placeMs = clock.Elapsed.TotalMilliseconds;
            Assert.AreEqual(300, registry.Ledger.CountInSite(site.Id), $"300 parts placed (last refusal: {registry.LastReason} {registry.LastArgument})");
            yield return null;
            double syncMs = registry.LastFrameMs;
            yield return new WaitForSeconds(2);

            // One call of what a frame does at most once: preview check, aim ray, deck under the feet, locks.
            const int rounds = 2000;
            var probe = new ModuleQuery
            {
                Kind = ModuleKind.Floor, Level = level,
                Aim = SurfaceGrid.PointOnPlane(site, SurfaceGrid.FrontPlane(new GridAddress(site.Id,
                    new Vector2Int(first.Cells.xMin - 40, first.Cells.yMin), 0), floor.Cells), level)
            };
            clock.Restart();
            for (int i = 0; i < rounds; i++) registry.Check(probe);
            double checkMs = clock.Elapsed.TotalMilliseconds / rounds;
            var view = View(game);
            var ray = new Ray(view.position, view.forward);
            clock.Restart();
            for (int i = 0; i < rounds; i++) registry.TryAim(ray, 40, out _);
            double aimMs = clock.Elapsed.TotalMilliseconds / rounds;
            clock.Restart();
            for (int i = 0; i < rounds; i++) registry.DeckUnder(game.Player.transform.position, 3, out _, out _);
            double deckMs = clock.Elapsed.TotalMilliseconds / rounds;
            clock.Restart();
            for (int i = 0; i < rounds; i++) registry.LockReason(first.Id, out _);
            double lockMs = clock.Elapsed.TotalMilliseconds / rounds;

            // Per frame: the probes of the systems and the whole frame, idle / part preview / demolish mode.
            double[] systems = new double[3], frames = new double[3], peaks = new double[3];
            for (int mode = 0; mode < 3; mode++)
            {
                if (mode == 1) Assert.IsTrue(miner.ChooseEntry("floor"), "a part preview");
                if (mode == 2)
                {
                    yield return game.Press(Key.N);
                    Assert.IsTrue(miner.Demolishing);
                }
                yield return new WaitForSeconds(.5f);
                const int samples = 240;
                double sum = 0, peak = 0;
                float started = Time.realtimeSinceStartup;
                for (int i = 0; i < samples; i++)
                {
                    yield return null;
                    double now = registry.LastFrameMs + miner.Buildings.LastFrameMs + (miner.Beams ? miner.Beams.LastFrameMs : 0);
                    sum += now;
                    peak = Math.Max(peak, now);
                }
                systems[mode] = sum / samples;
                peaks[mode] = peak;
                frames[mode] = (Time.realtimeSinceStartup - started) * 1000 / samples;
            }
            yield return game.PressMouse(MouseButton.Right);

            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            double saveMs;
            long saveBytes;
            int packed = registry.Capture().Length;
            try
            {
                clock.Restart();
                miner.Crew.Save(path);
                saveMs = clock.Elapsed.TotalMilliseconds;
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                saveBytes = new FileInfo(path).Length;
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }

            var c = System.Globalization.CultureInfo.InvariantCulture;
            string report = string.Format(c,
                "QA-011 · 300 Konstruktionsteile (Editor, PlayMode)\n" +
                "Teile {0}, Gebäude auf Deck 1\n" +
                "Setzen der 299 Teile samt Szenenobjekten: {1:0.0} ms gesamt · Folgeframe der Teileverwaltung: {2:0.00} ms\n" +
                "Ein Aufruf: Vorschauprüfung {3:0.0000} ms · Zielstrahl {4:0.0000} ms · Deck unter den Füßen {5:0.0000} ms · " +
                "Rückbausperre {6:0.0000} ms\n" +
                "Systeme je Frame (Teile + Gebäude + Strahlnetz), Mittel / Spitze: Leerlauf {7:0.000} / {8:0.000} ms · " +
                "Teilvorschau {9:0.000} / {10:0.000} ms · Abbaumodus {11:0.000} / {12:0.000} ms\n" +
                "Ganzer Frame im Editor: Leerlauf {13:0.00} ms · Teilvorschau {14:0.00} ms · Abbaumodus {15:0.00} ms\n" +
                "Spielstand: {16:0.0} ms, {17} Bytes, Teile gepackt in {18} Zahlen\n",
                registry.Count, placeMs, syncMs, checkMs, aimMs, deckMs, lockMs,
                systems[0], peaks[0], systems[1], peaks[1], systems[2], peaks[2], frames[0], frames[1], frames[2],
                saveMs, saveBytes, packed);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/QA-011-module.txt", report);
            TestContext.WriteLine(report);
            Assert.Less(systems[0], 1.0, "idle: the new systems stay inside 1 ms");
            Assert.Less(systems[1] + checkMs + aimMs, 1.0, "part preview: systems plus one check and one aim");
            Assert.Less(systems[2] + aimMs + lockMs, 1.0, "demolish mode: systems plus one aim and one lock query");
        }
    }
}
