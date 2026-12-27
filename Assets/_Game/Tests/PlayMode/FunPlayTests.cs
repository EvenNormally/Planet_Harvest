using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Construction;
using PlanetHarvest.Fun;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using static PlanetHarvest.Tests.FunDriverKit;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// FUN-*: emotes, furniture, doors and game tables in the running game (#543–#548), alone. Furniture that only sets
    /// the stage is built through the rule the build mode's confirm runs; sitting, playing, leaving and the wheel use the
    /// real keys.
    /// </summary>
    public class FunPlayTests
    {
        private Mouse pointer;

        [TearDown]
        public void Release()
        {
            if (pointer != null) InputSystem.RemoveDevice(pointer);
            pointer = null;
            Time.timeScale = 1;
            GameDriver.DisposeCurrent();
        }

        private IEnumerator MoveMouse(Vector2 pixels)
        {
            if (pointer == null)
            {
                pointer = InputSystem.AddDevice<Mouse>();
                yield return null;
            }
            pointer.MakeCurrent();
            InputSystem.QueueStateEvent(pointer, new MouseState { delta = pixels });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pointer, new MouseState());
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Fun01_TheWheelPlaysEmotesInTheOutsideViewAndWalkingEndsThem()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Stand(game);
            var fun = game.Miner.Fun;
            Assert.NotNull(fun, "the fun runs with the player");
            Assert.IsFalse(fun.Viewing);

            // A tap repeats the last emote; in a fresh game that is the wave.
            yield return game.Press(Key.T);
            Assert.IsFalse(fun.WheelOpen, "a tap never leaves the wheel open");
            Assert.IsTrue(fun.Viewing, "the player sees the own figure wave");
            Assert.NotNull(fun.OwnRig, "an own figure stands where the player stands");
            Assert.AreEqual(Gesture.Wave, game.Miner.Crew.LocalGesture, "the crew sees the same gesture");
            Assert.IsTrue(game.Player.Posed, "the body holds still for the gesture");
            yield return new WaitForSecondsRealtime(EmoteWheelRule.GestureSeconds + .5f);
            Assert.IsFalse(fun.Viewing, "the view returns by itself");
            Assert.IsFalse(game.Player.Posed);

            // Held, the wheel opens; the mouse picks the field, letting go plays it. Field 2 lies to the right: dancing.
            Assert.AreEqual("dance", EmoteWheelRule.Entries[2].Id);
            game.Hold(Key.T);
            yield return new WaitForSecondsRealtime(EmoteWheelRule.TapSeconds + .15f);
            Assert.IsTrue(fun.WheelOpen, "holding the key opens the wheel");
            Assert.NotNull(GameDriver.Find(UI.EmoteWheel.PanelName), "the wheel is on the screen");
            yield return MoveMouse(new Vector2(FunDriver.WheelPixels * 1.5f, 0));
            Assert.AreEqual(2, fun.WheelSlot, "the pointer lies on the field to the right");
            yield return GameDriver.Evidence("spass_emote_rad");
            game.Release();
            yield return null;
            yield return null;
            Assert.IsFalse(fun.WheelOpen);
            Assert.AreEqual(Emote.Dance, fun.Held, "letting go plays the field");
            Assert.AreEqual(Emote.Dance, game.Miner.Crew.LocalEmote, "the crew sees it");
            Assert.AreEqual(Emote.Dance, EmoteCode.State(game.Miner.Crew.ActOf(game.Miner.Crew.LocalSeat)), "it rides in the display flags");
            Assert.IsTrue(fun.Viewing);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.AreEqual(Emote.Dance, fun.OwnRig.Emote, "the own figure dances");
            yield return GameDriver.Evidence("spass_emote_tanzen");
            yield return new WaitForSecondsRealtime(3f);
            Assert.AreEqual(Emote.Dance, fun.Held, "a dance goes on until the player ends it");

            // Walking on ends it.
            yield return game.HoldFor(.35f, Key.W);
            yield return null;
            Assert.AreEqual(Emote.None, fun.Held, "walking ends the dance");
            Assert.IsFalse(fun.Viewing);
            Assert.IsFalse(game.Player.Posed);
            Assert.AreEqual(Emote.None, game.Miner.Crew.LocalEmote);

            // Sitting on the ground lasts; a jump gets up.
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(game.Player.IsGrounded);
            fun.Perform(EmoteWheelRule.Entries[6]);
            Assert.AreEqual(Emote.SitGround, fun.Held);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return GameDriver.Evidence("spass_emote_sitzen_boden");
            Assert.AreEqual(Emote.SitGround, fun.Held);
            yield return game.Press(Key.Space);
            Assert.AreEqual(Emote.None, fun.Held, "a jump gets up");

            // A menu ends everything at once.
            for (float end = Time.time + 4; Time.time < end && !game.Player.IsGrounded;) yield return null;
            yield return new WaitForSeconds(.3f);
            fun.Perform(EmoteWheelRule.Entries[2]);
            Assert.AreEqual(Emote.Dance, fun.Held);
            yield return game.Press(Key.Tab);
            yield return null;
            Assert.AreEqual(Emote.None, fun.Held, "no dancing behind an open menu");
            Assert.IsFalse(fun.Viewing);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Fun02_ABenchSeatsThePlayerAndEGetsUpAgain()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Stand(game);
            var miner = game.Miner;
            var fun = miner.Fun;
            long credits = miner.Elevator.Freight.Credits;
            var bench = Furnish(game, BuildingKind.Bench, 5);
            Assert.AreEqual(credits - BuildingCatalog.Get(BuildingKind.Bench).Price(0), miner.Elevator.Freight.Credits, "a bench costs its price once");
            Assert.AreEqual(new Vector2Int(1, 1), bench.Entry.Cells, "furniture stands on a single cell");
            yield return new WaitForSeconds(.3f);
            var root = miner.Buildings.RootOf(bench.Id);

            yield return FaceBuilding(game, bench, Vector3.forward, 2.2f);
            Assert.AreEqual(2, fun.FreeSeats(bench));
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
            yield return game.Press(Key.E);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "furniture has no window");
            Assert.NotNull(fun.Seat, "E sits down");
            Assert.AreEqual(bench.Id, fun.Seat.Building);
            Assert.IsTrue(game.Player.Seated, "the body rests");
            Assert.IsTrue(fun.Viewing, "the player sees the own figure sit");
            Assert.AreEqual(Emote.SitSeat, miner.Crew.LocalEmote, "the crew sees it");
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(Emote.SitSeat, fun.OwnRig.Emote);
            var anchor = FunParts.Find(root, Furnishings.SeatName(fun.Seat.Index));
            Assert.Less(Vector3.Distance(game.Player.transform.position, SeatRule.SeatCentre(anchor.position, anchor.up)), .4f, "the body is on its seat");
            Vector3 held = game.Player.transform.position;
            yield return new WaitForSecondsRealtime(1f);
            Assert.Less(Vector3.Distance(held, game.Player.transform.position), .01f, "and stays there");
            yield return GameDriver.Evidence("spass_bank_sitzen");

            // The wheel still gestures from the seat; it never takes the seat away.
            fun.Perform(EmoteWheelRule.Entries[0]);
            Assert.NotNull(fun.Seat);
            fun.Perform(EmoteWheelRule.Entries[2]);
            Assert.NotNull(fun.Seat, "nobody dances on a bench");
            Assert.AreEqual(Emote.SitSeat, miner.Crew.LocalEmote);

            yield return game.Press(Key.E);
            Assert.IsNull(fun.Seat, "E gets up");
            Assert.IsFalse(game.Player.Seated);
            Assert.IsFalse(fun.Viewing);
            Assert.AreEqual(Emote.None, miner.Crew.LocalEmote);
            yield return new WaitForSeconds(.8f);
            Assert.IsTrue(game.Player.IsGrounded, "the player stands in front of the bench");
            Vector3 local = anchor.InverseTransformPoint(game.Player.transform.position);
            Assert.Greater(local.z, .5f, $"in front of the seat, not inside the bench: {local}");
            Assert.Less(local.z, 1.2f);

            // A seat that is taken away lets the sitter stand.
            yield return FaceBuilding(game, bench, Vector3.forward, 2.2f);
            yield return game.Press(Key.E);
            Assert.NotNull(fun.Seat);
            Assert.IsTrue(miner.Buildings.TryRemove(bench.Id), "the bench is removed");
            yield return null;
            yield return null;
            Assert.IsNull(fun.Seat, "no seat without its bench");
            Assert.IsFalse(game.Player.Seated);
            yield return new WaitForSeconds(.8f);
            Assert.IsTrue(game.Player.IsGrounded);

            // A menu that opens while sitting gets the player up in front of the seat, not inside it.
            var second = Furnish(game, BuildingKind.Bench, 5);
            yield return new WaitForSeconds(.3f);
            yield return FaceBuilding(game, second, Vector3.forward, 2.2f);
            yield return game.Press(Key.E);
            Assert.NotNull(fun.Seat);
            anchor = fun.Seat.Anchor;
            yield return game.Press(Key.Tab);
            yield return null;
            Assert.IsNull(fun.Seat, "nobody sits behind an open menu");
            local = anchor.InverseTransformPoint(game.Player.transform.position);
            Assert.Greater(local.z, .5f, $"in front of the seat, not inside the bench: {local}");
            Assert.AreNotEqual(FieldMenu.Closed, miner.Menu, "the menu is open");
            miner.CloseMenu();
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);

            // A save loaded while sitting takes the body where the save says: the seat lets go first.
            yield return FaceBuilding(game, second, Vector3.forward, 2.2f);
            Vector3 stood = game.Player.transform.position;
            string earlier = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(earlier);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                yield return game.Press(Key.E);
                Assert.NotNull(fun.Seat);
                yield return new WaitForSecondsRealtime(.4f);
                miner.Crew.Load(earlier);
                yield return new WaitForSeconds(.8f);
                Assert.IsNull(fun.Seat, "a loaded save ends sitting");
                Assert.IsFalse(game.Player.Seated);
                Assert.IsFalse(fun.Viewing);
                Assert.Less(Vector3.Distance(stood, game.Player.transform.position), .6f, "the body stands where the save put it");
                Assert.AreEqual(1, miner.Buildings.Ledger.CountOf(BuildingKind.Bench));
            }
            finally
            {
                if (File.Exists(earlier)) File.Delete(earlier);
            }

            // Saved while sitting, the player comes back standing in front of the seat.
            yield return FaceBuilding(game, second, Vector3.forward, 2.2f);
            yield return game.Press(Key.E);
            Assert.NotNull(fun.Seat);
            yield return new WaitForSecondsRealtime(.5f);
            Vector3 seated = game.Player.transform.position, seatUp = Up(game, seated);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                Assert.NotNull(fun.Seat, "saving leaves the player on the seat");
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(1, game.Miner.Buildings.Ledger.CountOf(BuildingKind.Bench), "the bench is back");
                Assert.IsNull(game.Miner.Fun.Seat, "sitting is never saved");
                Assert.IsFalse(game.Player.Seated);
                Vector3 away = Vector3.ProjectOnPlane(game.Player.transform.position - seated, seatUp);
                Assert.Greater(away.magnitude, .5f, "the loaded player stands in front of the bench, not in it");
                Assert.Less(away.magnitude, 1.6f);
                Assert.IsTrue(game.Player.IsGrounded);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Fun03_FurnitureStandsOnADeckThroughTheBuildModeAndTheTrampolineThrowsThePlayer()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Stand(game);
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            var deck = FirstDeck(game, ModuleKind.Platform, 5, 2);
            var site = SiteOf(game, deck);
            RectInt cells = deck.Cells;
            int level = deck.Address.Level;
            Vector3 across = planet.TransformDirection(SurfaceGrid.Forward(site, 0));
            PutFeet(game, OnDeck(game, site, new Vector2((cells.xMin + 2) * SurfaceGrid.CellSize, cells.yMin * SurfaceGrid.CellSize + 1), level), across);
            game.Look(0);
            yield return new WaitForSeconds(.8f);

            // The card of the tab "Einrichtung" starts a preview like any other; E sets it on the deck.
            Assert.AreEqual((int)BuildingCategory.Furnishing, UI.BuildPanel.CategoryOf("trampoline"));
            Assert.IsTrue(miner.ChooseEntry("trampoline"), "trampoline preview");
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
            Assert.AreEqual(before + 1, miner.Buildings.Ledger.Count, $"trampoline on the deck: {miner.Planner.Status}");
            var trampoline = miner.Buildings.Ledger[miner.Buildings.Ledger.Count - 1];
            Assert.AreEqual(BuildingKind.Trampoline, trampoline.Kind);
            Assert.IsTrue(trampoline.OnDeck, "it stands on the deck");
            miner.Planner.Cancel();
            yield return new WaitForSeconds(.3f);

            var root = miner.Buildings.RootOf(trampoline.Id);
            var cloth = FunParts.Find(root, Furnishings.Cloth);
            Assert.NotNull(cloth);
            Vector3 up = Up(game, cloth.position);
            yield return game.EvidenceFrom("spass_trampolin_auf_deck", cloth.position + up * 3 - across * 6 + Vector3.Cross(up, across) * 3, cloth.position);

            // Dropped from 2.5 m the cloth throws the player higher than a jump would.
            int bounces = miner.Fun.Bounces;
            game.Miner.Place(Station.CrewLocation.Planet, cloth.position + up * (FeetBelowRoot + 2.5f), Quaternion.LookRotation(across, up));
            float highest = 0;
            bool thrown = false;
            for (float end = Time.time + 6; Time.time < end;)
            {
                if (miner.Fun.Bounces > bounces) thrown = true;
                if (thrown) highest = Mathf.Max(highest, Vector3.Dot(game.Player.transform.position - cloth.position, up) - FeetBelowRoot);
                yield return null;
            }
            Assert.IsTrue(thrown, $"landing on the cloth counts as a bounce: body at {root.InverseTransformPoint(game.Player.transform.position)}, " +
                $"grounded {game.Player.IsGrounded}, cloth at {root.InverseTransformPoint(cloth.position)}");
            Assert.Greater(highest, 2.2f, "the cloth throws the player up");
            Assert.Less(highest, 20f, "but not into orbit");
            Assert.Greater(miner.Fun.Bounces, bounces + 1, "and keeps doing so while the player comes down on it");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Fun04_DoorsAndGateOpenForThePlayerBlockWhenShutAndSurviveSaving()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Stand(game);
            var miner = game.Miner;
            var registry = miner.Modules;
            var deck = FirstDeck(game, ModuleKind.Platform, 6, 1);
            var site = SiteOf(game, deck);
            RectInt cells = deck.Cells;
            int level = deck.Address.Level;
            float cell = SurfaceGrid.CellSize;
            // A sliding door on the deck's −x edge, a gate on its −y edge.
            var door = Build(game, new ModuleQuery
            {
                Kind = ModuleKind.Door, Aim = SurfaceGrid.PointOnPlane(site, new Vector2(cells.xMin * cell + .1f, (cells.yMin + 1) * cell), level), Level = level
            });
            var gate = Build(game, new ModuleQuery
            {
                Kind = ModuleKind.Gate, Aim = SurfaceGrid.PointOnPlane(site, new Vector2((cells.xMin + 1) * cell, cells.yMin * cell + .1f), level), Level = level
            });
            Build(game, new ModuleQuery
            {
                Kind = ModuleKind.Window, Aim = SurfaceGrid.PointOnPlane(site, new Vector2(cells.xMax * cell - .1f, (cells.yMin + 1) * cell), level), Level = level
            });
            yield return null;
            yield return null;
            Assert.AreEqual(2, registry.DoorCount, "door and gate move, the window does not");

            // Far away both are shut and block the way.
            Vector3 middle = OnDeck(game, site, new Vector2(cells.center.x * cell, cells.center.y * cell), level);
            Vector3 up = Up(game, middle);
            ModuleRules.Pose(site, door.Address, door.Entry, out Vector3 doorLocal, out Quaternion doorTurn);
            ModuleRules.Pose(site, gate.Address, gate.Entry, out Vector3 gateLocal, out Quaternion gateTurn);
            var planet = miner.Planet.transform;
            Vector3 doorAt = planet.TransformPoint(doorLocal), gateAt = planet.TransformPoint(gateLocal);
            // An edge part's +z is its outside (kit contract); here that is away from the deck.
            Vector3 outOfDoor = planet.TransformDirection(doorTurn * Vector3.forward);
            if (Vector3.Dot(outOfDoor, doorAt - middle) < 0) outOfDoor = -outOfDoor;
            PutFeet(game, GroundBelow(game, middle - outOfDoor * 22), outOfDoor);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0, registry.DoorOpen(door.Id), 1e-3f, "nobody near: shut");
            Assert.AreEqual(0, registry.DoorOpen(gate.Id), 1e-3f);
            Assert.IsTrue(Blocked(doorAt + up * 1.2f - outOfDoor * 1.5f, outOfDoor, 3), "a shut door blocks");
            Vector3 outOfGate = planet.TransformDirection(gateTurn * Vector3.forward);
            if (Vector3.Dot(outOfGate, gateAt - middle) < 0) outOfGate = -outOfGate;
            Assert.IsTrue(Blocked(gateAt + up * 1.2f - outOfGate * 1.5f, outOfGate, 3), "a shut gate blocks");
            yield return game.EvidenceFrom("spass_tuer_zu", doorAt + outOfDoor * 7 + up * 2.5f + Vector3.Cross(up, outOfDoor) * 4, doorAt + up * 1.5f);

            // On the deck in front of the gate: it swings open, away from who comes, and lets through.
            PutFeet(game, gateAt - outOfGate * 2.5f, outOfGate);
            yield return new WaitForSeconds(DoorRule.GateSeconds + .8f);
            Assert.AreEqual(1, registry.DoorOpen(gate.Id), 1e-3f, "somebody near: the gate is open");
            Assert.IsFalse(Blocked(gateAt + up * 1.2f - outOfGate * 1.5f, outOfGate, 3), "an open gate lets through");
            yield return game.EvidenceFrom("spass_tor_offen", gateAt + outOfGate * 8 + up * 2.5f + Vector3.Cross(up, outOfGate) * 4, gateAt + up * 1.5f);

            // In front of the door: it slides open and the real body walks out through it.
            PutFeet(game, doorAt - outOfDoor * 2f, outOfDoor);
            yield return new WaitForSeconds(DoorRule.Seconds + .8f);
            Assert.AreEqual(1, registry.DoorOpen(door.Id), 1e-3f, "somebody near: the door is open");
            Assert.IsFalse(Blocked(doorAt + up * 1.2f - outOfDoor * 1.5f, outOfDoor, 3), "an open door lets through");
            yield return game.EvidenceFrom("spass_tuer_offen", doorAt + outOfDoor * 7 + up * 2.5f + Vector3.Cross(up, outOfDoor) * 4, doorAt + up * 1.5f);
            Vector3 start = game.Player.transform.position;
            yield return game.HoldFor(1.2f, Key.W);
            float walked = Vector3.Dot(game.Player.transform.position - start, outOfDoor);
            Assert.Greater(walked, 2.4f, "the body walked out through the door");

            // Away again: both shut. Saved and loaded they stand as they were; whether a door is open is never saved.
            PutFeet(game, GroundBelow(game, middle - outOfDoor * 22), outOfDoor);
            yield return new WaitForSeconds(DoorRule.GateSeconds + .8f);
            Assert.AreEqual(0, registry.DoorOpen(door.Id), 1e-3f, "shut behind the player");
            int modules = registry.Count;
            Furnish(game, BuildingKind.PlantPot, 4);
            Furnish(game, BuildingKind.Lamp, 4, 3);
            int buildings = miner.Buildings.Ledger.Count;
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(modules, game.Miner.Modules.Count, "every part is back");
                Assert.AreEqual(2, game.Miner.Modules.DoorCount, "door and gate move again");
                Assert.AreEqual(buildings, game.Miner.Buildings.Ledger.Count, "the furniture is back");
                Assert.AreEqual(1, game.Miner.Buildings.Ledger.CountOf(BuildingKind.PlantPot));
                Assert.AreEqual(1, game.Miner.Buildings.Ledger.CountOf(BuildingKind.Lamp));
                Assert.IsNull(game.Miner.Fun.Seat);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        /// <summary>True if any solid collider is hit by the ray within <paramref name="distance"/> (triggers and the player's own body do not count).</summary>
        private static bool Blocked(Vector3 from, Vector3 direction, float distance)
        {
            Physics.SyncTransforms();
            foreach (var hit in Physics.RaycastAll(from, direction.normalized, distance, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.GetComponentInParent<Player.RadialPlayer>()) return true;
            return false;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Fun05_AirHockeyAndFootballRunAgainstTheTablesOwnOpponentAndELeaves()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Stand(game);
            var miner = game.Miner;
            var fun = miner.Fun;
            var hockey = Furnish(game, BuildingKind.AirHockey, 6);
            var football = Furnish(game, BuildingKind.Foosball, 3, -5);
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(2, fun.Tables.Tables.Count, "both tables are known");

            // --- air hockey: the table rests until somebody stands at it
            var table = fun.Tables.Of(hockey);
            Assert.NotNull(table);
            Assert.IsFalse(table.Manned);
            var game1 = (AirHockeyRules)table.Game;
            Vector2 rest = game1.Puck;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(rest, game1.Puck, "an empty table does not play");

            var side = table.SideA;
            PutFeet(game, side.position + side.forward * -.9f, side.forward);
            yield return new WaitForSeconds(.5f);
            yield return LookUntilAimed(game, hockey);
            yield return game.Press(Key.E);
            Assert.NotNull(fun.Table, $"E takes a side: {miner.BuildMessage}");
            Assert.AreEqual(0, fun.Table.Side, "the nearer side");
            Assert.AreEqual(Emote.Play, fun.Held);
            Assert.IsTrue(game.Player.Seated, "the body stands still at the table");
            Assert.AreEqual(UI.GuideFun.Hockey, fun.State);
            yield return null;
            yield return null;
            Assert.AreEqual(miner.Crew.LocalSeat, table.Players[0], "the table knows its player from where the body stands");
            Assert.AreEqual(-1, table.Players[1], "the other side plays by itself");

            // The mouse leads the mallet across the own half.
            Vector2 mallet = game1.MalletA;
            yield return MoveMouse(new Vector2(120, 0));
            yield return new WaitForSeconds(.3f);
            Assert.Greater(Mathf.Abs(game1.MalletA.x - mallet.x), .1f, "the mallet follows the mouse");
            Assert.GreaterOrEqual(game1.MalletA.y, 0, "and never leaves its half");
            var part = FunParts.Find(table.Root, Furnishings.MalletA);
            Vector3 shown = table.Field.InverseTransformPoint(part.position);
            Assert.AreEqual(game1.MalletA.x, shown.x, .02f, "the model shows what the rules say");
            Assert.AreEqual(game1.MalletA.y, shown.z, .02f);
            yield return GameDriver.Evidence("spass_airhockey_spiel");

            // Left alone against the table's opponent, goals fall and are counted.
            Time.timeScale = 4;
            for (float end = Time.realtimeSinceStartup + 60; game1.Goals == 0 && Time.realtimeSinceStartup < end;) yield return null;
            Time.timeScale = 1;
            Assert.Greater(game1.Goals, 0, "a goal falls");
            Assert.AreEqual(game1.Goals, game1.ScoreA + game1.ScoreB);
            Assert.Greater(game1.Hits, 0, "the puck was played");
            var board = table.Root.GetComponentInChildren<TMPro.TextMeshPro>();
            Assert.NotNull(board, "the score stands above the table");
            StringAssert.Contains(game1.ScoreA.ToString(), board.text);
            StringAssert.Contains(game1.ScoreB.ToString(), board.text);

            yield return game.Press(Key.E);
            Assert.IsNull(fun.Table, "E leaves the table");
            Assert.IsFalse(game.Player.Seated);
            Assert.AreEqual(Emote.None, fun.Held);
            yield return null;
            yield return null;
            Assert.IsFalse(table.Manned);
            yield return new WaitForSeconds(.6f);
            Assert.IsTrue(game.Player.IsGrounded, "the player stands beside the table again");

            // --- table football: the mouse slides the rods, the tool key kicks
            var pitch = fun.Tables.Of(football);
            var game2 = (FoosballRules)pitch.Game;
            side = pitch.SideB;
            PutFeet(game, side.position + side.forward * -.9f, side.forward);
            yield return new WaitForSeconds(.5f);
            yield return LookUntilAimed(game, football);
            yield return game.Press(Key.E);
            Assert.NotNull(fun.Table, $"E takes a side: {miner.BuildMessage}");
            Assert.AreEqual(1, fun.Table.Side);
            Assert.AreEqual(UI.GuideFun.Football, fun.State);
            var rod = FunParts.Find(pitch.Root, Furnishings.RodName(1, 2));
            Vector3 rodRest = rod.localPosition;
            Quaternion rodTurn = rod.localRotation;
            // the rods run away from the player: the mouse pushes them in and pulls them out
            yield return MoveMouse(new Vector2(0, 200));
            yield return new WaitForSeconds(.3f);
            Assert.Greater((rod.localPosition - rodRest).magnitude, .02f, "the rods slide with the mouse");
            yield return GameDriver.Evidence("spass_tischkicker_spiel");
            bool spun = false;
            int mined = miner.Planet.Data.RemovedCount;
            yield return game.PressMouse(MouseButton.Left);
            for (float end = Time.time + .6f; Time.time < end;)
            {
                if (Quaternion.Angle(rod.localRotation, rodTurn) > 15) spun = true;
                yield return null;
            }
            Assert.IsTrue(spun, "the tool key spins the rods");
            Assert.AreEqual(mined, miner.Planet.Data.RemovedCount, "the tool itself stays away: nothing is mined at the table");
            Time.timeScale = 4;
            for (float end = Time.realtimeSinceStartup + 90; game2.Goals == 0 && Time.realtimeSinceStartup < end;) yield return null;
            Time.timeScale = 1;
            Assert.Greater(game2.Goals, 0, "a goal falls at the football table");
            yield return game.Press(Key.Space);
            Assert.IsNull(fun.Table, "a jump leaves the table too");

            // The registry swaps a building's model under the same root when the ground under it changes (moved to a
            // slope, lowered). The table then finds the parts of its new model; the game and its score stay.
            for (float end = Time.time + 4; Time.time < end && !game.Player.IsGrounded;) yield return null;
            int scoreA = game2.ScoreA, scoreB = game2.ScoreB;
            var oldField = pitch.Field;
            var model = oldField;
            while (model.parent != pitch.Root) model = model.parent;
            var copy = UnityEngine.Object.Instantiate(model.gameObject, pitch.Root);
            copy.name = model.name;
            copy.transform.SetLocalPositionAndRotation(model.localPosition, model.localRotation);
            // a fresh model carries no score board yet
            foreach (var label in copy.GetComponentsInChildren<TMPro.TextMeshPro>(true)) UnityEngine.Object.DestroyImmediate(label.gameObject);
            UnityEngine.Object.Destroy(model.gameObject);
            yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(pitch.Field && pitch.Field != oldField, "the table found the field of its new model");
            Assert.IsTrue(pitch.SideA && pitch.SideB, "and both sides");
            Assert.AreSame(pitch, fun.Tables.Of(football), "it is still the same table");
            Assert.AreSame(game2, pitch.Game);
            Assert.AreEqual(scoreA, game2.ScoreA);
            Assert.AreEqual(scoreB, game2.ScoreB);
            board = pitch.Root.GetComponentInChildren<TMPro.TextMeshPro>();
            Assert.NotNull(board, "the score stands above the new model");
            StringAssert.Contains(scoreA.ToString(), board.text);
            side = pitch.SideA;
            PutFeet(game, side.position + side.forward * -.9f, side.forward);
            yield return new WaitForSeconds(.5f);
            yield return LookUntilAimed(game, football);
            yield return game.Press(Key.E);
            Assert.NotNull(fun.Table, "E takes a side at the new model");
            rod = FunParts.Find(pitch.Root, Furnishings.RodName(0, 2));
            rodRest = rod.localPosition;
            yield return MoveMouse(new Vector2(0, 200));
            yield return new WaitForSeconds(.3f);
            Assert.Greater((rod.localPosition - rodRest).magnitude, .02f, "the rods of the new model slide with the mouse");
            yield return game.Press(Key.E);
            Assert.IsNull(fun.Table);
        }
    }
}
