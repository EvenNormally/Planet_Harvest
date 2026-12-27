using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Fun;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using static PlanetHarvest.Tests.FunDriverKit;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// FUN-N*: the fun between two players (#543–#547), host and a guest probe on a real TCP link. Emotes and seats ride in
    /// the pose's display flags, a nudge and a table's input are intents the host checks, the table's state comes back to
    /// the guest. How it looks on a guest's own screen needs a second instance (#286).
    /// </summary>
    public class FunNetworkPlayTests
    {
        private const int Port = 24803;

        private Mouse pointer;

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

        [TearDown]
        public void Release()
        {
            if (pointer != null) InputSystem.RemoveDevice(pointer);
            pointer = null;
            Time.timeScale = 1;
            GameDriver.DisposeCurrent();
            Net.CrewSession.End();
        }

        private static IEnumerator Join(GameDriver game, TestWorld.GuestProbe guest)
        {
            game.Miner.Crew.Host(Port);
            Assert.IsTrue(game.Miner.Crew.Hosting);
            guest.Join(Port);
            for (float end = Time.realtimeSinceStartup + 30; !guest.Ready && Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
            Assert.IsTrue(guest.Ready, "the guest is in the crew");
        }

        /// <summary>Sends the guest's pose every frame for some seconds, the way a real guest does.</summary>
        private static IEnumerator Pose(TestWorld.GuestProbe guest, Vector3 feet, Vector3 up, Vector3 forward, int act, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                guest.SendPose(feet, up, forward, act);
                guest.Tick();
                yield return null;
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator FunN01_AGuestsEmoteAndSeatReachTheHostAndNudgeAndHighFiveWorkBothWays()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Stand(game);
            var miner = game.Miner;
            var fun = miner.Fun;
            var crew = miner.Crew;
            var bench = Furnish(game, BuildingKind.Bench, 5, 4);
            using var guest = new TestWorld.GuestProbe(miner.Planet, "spass-probe", miner.Beams.Settings);
            yield return Join(game, guest);

            var body = game.Player.transform;
            Vector3 up = Up(game, body.position);
            Vector3 ahead = Vector3.ProjectOnPlane(body.forward, up).normalized;
            Vector3 hostFeet = body.position - up * FeetBelowRoot;
            Vector3 guestFeet = GroundBelow(game, hostFeet + ahead * 1.3f);

            // --- a dance arrives as the flags of the guest's figure
            yield return Pose(guest, guestFeet, up, -ahead, 0, .6f);
            Assert.AreEqual(Emote.None, EmoteCode.State(crew.ActOf(guest.Seat)));
            yield return Pose(guest, guestFeet, up, -ahead, EmoteCode.StateBits(Emote.Dance), .6f);
            Assert.AreEqual(Emote.Dance, EmoteCode.State(crew.ActOf(guest.Seat)), "the host sees the guest dance");
            yield return GameDriver.Evidence("spass_gast_tanzt");
            yield return Pose(guest, guestFeet, up, -ahead, 0, .3f);
            Assert.AreEqual(Emote.None, EmoteCode.State(crew.ActOf(guest.Seat)), "and stop");

            // --- the host nudges the guest: E on a crew member in reach
            game.Look(18);
            yield return Pose(guest, guestFeet, up, -ahead, 0, .3f);
            Assert.AreEqual(guest.Seat, fun.AimedMate, "the guest stands under the crosshair");
            Assert.IsFalse(fun.MateHandUp);
            Assert.AreEqual(0, guest.Nudges);
            game.Hold(Key.E);
            yield return Pose(guest, guestFeet, up, -ahead, 0, .1f);
            game.Release();
            yield return Pose(guest, guestFeet, up, -ahead, 0, .5f);
            Assert.AreEqual(1, guest.Nudges, "the guest is told that it was nudged");
            Assert.AreEqual(guest.Seat, guest.NudgedSeat);
            // the next one comes at once: one nudge per interval
            game.Hold(Key.E);
            yield return Pose(guest, guestFeet, up, -ahead, 0, .1f);
            game.Release();
            yield return Pose(guest, guestFeet, up, -ahead, 0, .3f);
            Assert.AreEqual(1, guest.Nudges, "nobody is nudged twice within the interval");

            // --- the guest nudges the host: the host's body is pushed away from the guest
            yield return Pose(guest, guestFeet, up, -ahead, 0, ExpeditionCrew.NudgeInterval);
            Vector3 before = body.position;
            guest.SendNudge(crew.LocalSeat, guestFeet, up, -ahead);
            yield return Pose(guest, guestFeet, up, -ahead, 0, .7f);
            float pushed = Vector3.Dot(body.position - before, -ahead);
            Assert.Greater(pushed, .25f, "the host is pushed away from the guest");
            Assert.Less(pushed, 4f, "a nudge, not a launch");
            Assert.AreEqual(2, guest.Nudges, "every machine hears about it");
            Assert.AreEqual(crew.LocalSeat, guest.NudgedSeat);
            // from far away nothing happens
            yield return Pose(guest, guestFeet + ahead * 12, up, -ahead, 0, ExpeditionCrew.NudgeInterval + .2f);
            before = body.position;
            guest.SendNudge(crew.LocalSeat, guestFeet + ahead * 12, up, -ahead);
            yield return Pose(guest, guestFeet + ahead * 12, up, -ahead, 0, .6f);
            Assert.Less(Vector3.Distance(before, body.position), .05f, "a nudge needs an arm's length");
            Assert.AreEqual(2, guest.Nudges);

            // --- high-five: the guest raises its hand, the host's E answers it and the hands meet
            hostFeet = body.position - up * FeetBelowRoot;
            guestFeet = GroundBelow(game, hostFeet + ahead * 1.2f);
            yield return Pose(guest, guestFeet, up, -ahead, 0, .4f);
            int hand = EmoteCode.GestureBits((int)Gesture.HighFive) | 1 << ExpeditionCrew.ActCounterShift;
            yield return Pose(guest, guestFeet, up, -ahead, hand, .4f);
            Assert.AreEqual(guest.Seat, fun.AimedMate);
            Assert.IsTrue(fun.MateHandUp, "the host sees the raised hand");
            int fives = fun.HighFives;
            game.Hold(Key.E);
            yield return Pose(guest, guestFeet, up, -ahead, hand, .1f);
            game.Release();
            yield return Pose(guest, guestFeet, up, -ahead, hand, 1.5f);
            Assert.AreEqual(Gesture.HighFive, crew.LocalGesture, "E answers a raised hand with the own");
            Assert.AreEqual(fives + 1, fun.HighFives, "two hands met");
            Assert.AreEqual(2, guest.Nudges, "and nobody was nudged");
            yield return Pose(guest, guestFeet, up, -ahead, hand, 1.5f);
            Assert.AreEqual(fives + 1, fun.HighFives, "one clap per pair of hands");

            // --- a seat the guest holds is taken: the host gets the other one
            yield return new WaitForSeconds(1f);
            var root = miner.Buildings.RootOf(bench.Id);
            var first = FunParts.Find(root, Furnishings.SeatName(0));
            Vector3 seatFeet = first.position - first.up * Furnishings.SeatHeight + first.forward * Furnishings.SeatForward(BuildingKind.Bench);
            int sits = EmoteCode.StateBits(Emote.SitSeat);
            yield return Pose(guest, seatFeet, first.up, first.forward, sits, .5f);
            Assert.AreEqual(1, fun.FreeSeats(bench), "the guest holds one of the two seats");
            var guestTick = miner.StartCoroutine(Pose(guest, seatFeet, first.up, first.forward, sits, 8f));
            yield return FaceBuilding(game, bench, Vector3.forward, 2.2f);
            yield return game.Press(Key.E);
            Assert.NotNull(fun.Seat, "E sits down beside the guest");
            Assert.AreEqual(1, fun.Seat.Index, "on the free seat");
            yield return new WaitForSecondsRealtime(.6f);
            Assert.AreEqual(1, fun.FreeSeats(bench), "the guest still holds its seat (the own one never counts as taken)");
            Assert.NotNull(fun.Seat, "both keep their seats");
            yield return GameDriver.Evidence("spass_bank_zu_zweit");
            miner.StopCoroutine(guestTick);

            // Both on one seat (they sat down in the same moment): the higher crew seat gets up, here the guest; the host stays.
            var second = FunParts.Find(root, Furnishings.SeatName(1));
            Vector3 sameFeet = second.position - second.up * Furnishings.SeatHeight + second.forward * Furnishings.SeatForward(BuildingKind.Bench);
            yield return Pose(guest, sameFeet, second.up, second.forward, sits, .6f);
            Assert.NotNull(fun.Seat, "the lower crew seat keeps the place");
            Assert.IsTrue(SeatRule.Yields(guest.Seat, crew.LocalSeat), "the guest is the one who gets up");
            yield return game.Press(Key.E);
            Assert.IsNull(fun.Seat);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator FunN02_AGuestPlaysAirHockeyAgainstTheHostsTableUntilAGoalFalls()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Stand(game);
            var miner = game.Miner;
            var hockey = Furnish(game, BuildingKind.AirHockey, 6);
            yield return new WaitForSeconds(.4f);
            var table = miner.Fun.Tables.Of(hockey);
            Assert.NotNull(table);
            var rules = (AirHockeyRules)table.Game;
            using var guest = new TestWorld.GuestProbe(miner.Planet, "tisch-probe", miner.Beams.Settings);
            yield return Join(game, guest);

            // A guest that only stands at the table does not play: it needs the play emote at a side.
            var side = table.SideB;
            Vector3 up = side.up, feet = side.position, facing = side.forward;
            yield return Pose(guest, feet, up, facing, 0, .5f);
            Assert.IsFalse(table.Manned, "standing there is not playing");
            Assert.AreEqual(0, guest.Tables, "a resting table sends nothing");

            int plays = EmoteCode.StateBits(Emote.Play);
            yield return Pose(guest, feet, up, facing, plays, .5f);
            Assert.AreEqual(guest.Seat, table.Players[1], "the host knows the guest at side B from its pose");
            Assert.AreEqual(-1, table.Players[0], "side A plays by itself");
            Assert.Greater(guest.Tables, 0, "the running table reaches the guest");
            Assert.AreEqual(hockey.Id, guest.TableId);
            Assert.AreEqual(rules.StateLength, guest.TableState.Length);
            Assert.AreEqual(new Vector2Int(-1, guest.Seat), guest.TablePlayers);

            // Input for a side the guest does not stand at is ignored; its own side follows it.
            Vector2 before = rules.MalletB;
            for (float end = Time.realtimeSinceStartup + .6f; Time.realtimeSinceStartup < end;)
            {
                guest.SendTableInput(hockey.Id, .4f, -.3f, false, feet, up, facing, plays);
                guest.Tick();
                yield return null;
            }
            Assert.AreEqual(.4f, rules.MalletB.x, .08f, "the guest's mallet goes where the guest leads it");
            Assert.AreEqual(-.3f, rules.MalletB.y, .08f);
            Assert.AreNotEqual(before, rules.MalletB);
            // wild values stay on the table and in the own half
            for (float end = Time.realtimeSinceStartup + .5f; Time.realtimeSinceStartup < end;)
            {
                guest.SendTableInput(hockey.Id, 50, 50, false, feet, up, facing, plays);
                guest.Tick();
                yield return null;
            }
            Assert.LessOrEqual(rules.MalletB.y, 0, "never across the middle");
            Assert.LessOrEqual(Mathf.Abs(rules.MalletB.x), AirHockeyRules.HalfWidth);

            // The guest chases the puck until a goal falls; the host counts, the guest hears the same score.
            Time.timeScale = 3;
            for (float end = Time.realtimeSinceStartup + 90; rules.Goals == 0 && Time.realtimeSinceStartup < end;)
            {
                Vector2 puck = rules.Puck;
                guest.SendTableInput(hockey.Id, puck.x, Mathf.Min(puck.y - .03f, -.05f), false, feet, up, facing, plays);
                guest.Tick();
                yield return null;
            }
            Time.timeScale = 1;
            Assert.Greater(rules.Goals, 0, "a goal falls");
            Assert.Greater(rules.Hits, 0);
            int packets = guest.Tables;
            yield return Pose(guest, feet, up, facing, plays, .4f);
            Assert.Greater(guest.Tables, packets, "the table keeps sending while it runs");
            var heard = new AirHockeyRules();
            heard.Read(guest.TableState);
            Assert.AreEqual(rules.ScoreA, heard.ScoreA, "the guest hears the host's score");
            Assert.AreEqual(rules.ScoreB, heard.ScoreB);

            // The guest walks away: the table rests and stops sending.
            yield return Pose(guest, feet - facing * 6, up, facing, 0, .6f);
            Assert.IsFalse(table.Manned, "nobody at the table");
            packets = guest.Tables;
            yield return Pose(guest, feet - facing * 6, up, facing, 0, .5f);
            Assert.AreEqual(packets, guest.Tables, "a resting table sends nothing");

            // Another guest's word for a table it does not stand at changes nothing.
            Vector2 mallet = rules.MalletB;
            guest.SendTableInput(hockey.Id, -.4f, -.8f, false, feet - facing * 6, up, facing, 0);
            yield return Pose(guest, feet - facing * 6, up, facing, 0, .3f);
            Assert.AreEqual(mallet, rules.MalletB, "input counts only at the table");
        }

        /// <summary>Own port of the lobby test: the game's crew port may be held by a running editor session.</summary>
        private const int LobbyPort = 24804;

        /// <summary>
        /// #550: the same wheel works while the crew waits in the lobby room. A guest's emote flags come in with its
        /// pose and show on its figure; the host's own emote goes out with the roster.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator FunN03_EmotesWorkInTheLobbyRoomAndTravelWithPoseAndRoster()
        {
            using var game = new GameDriver();
            var guest = new Net.TcpCrewTransport();
            string roster = null;
            guest.Received += (peer, json) =>
            {
                if (json.Contains(Net.CrewSession.RosterKind) && json.Contains("Tanzgast")) roster = json;
            };
            try
            {
                Net.CrewSession.HostLan(LobbyPort);
                for (float limit = Time.realtimeSinceStartup + 20; UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != Net.CrewSession.LobbyScene
                     && Time.realtimeSinceStartup < limit;) yield return null;
                var room = Object.FindFirstObjectByType<Net.LobbyRoom>();
                Assert.IsNotNull(room, "the host is in the lobby room");
                yield return new WaitForSecondsRealtime(1f);
                var emotes = room.Emotes;
                Assert.NotNull(emotes, "the lobby room has the emotes");

                // the guest walks in and dances
                guest.Join("127.0.0.1", LobbyPort, Time.unscaledTime);
                int act = EmoteCode.StateBits(Emote.Dance);
                Vector3 place = room.transform.TransformPoint(Net.LobbyRoom.Spawns[1]) - room.transform.up * .1f;
                IEnumerator GuestFor(float seconds)
                {
                    float next = 0;
                    for (float limit = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < limit;)
                    {
                        guest.Tick(Time.unscaledTime);
                        if (guest.Joined && Time.unscaledTime >= next)
                        {
                            next = Time.unscaledTime + .1f;
                            guest.Send(Net.CrewPeers.HostPeer, JsonUtility.ToJson(new Net.LobbyPacket
                            {
                                kind = Net.CrewSession.PoseKind, version = ExpeditionSnapshot.CurrentVersion, id = "dance-guest", name = "Tanzgast",
                                position = place, rotation = room.transform.rotation, act = act
                            }));
                        }
                        yield return null;
                    }
                }
                yield return GuestFor(2.5f);
                Assert.IsNotNull(roster, "the host sends the roster back");
                var rig = room.RigOf(0);
                Assert.NotNull(rig, "the guest's figure stands in the room");
                Assert.AreEqual(Emote.Dance, rig.Emote, "the guest's figure dances");
                var list = JsonUtility.FromJson<Net.LobbyPacket>(roster);
                Assert.AreEqual(Emote.Dance, EmoteCode.State(list.players[1].act), "the host passes the guest's emote on to the others");
                Assert.AreEqual(Emote.None, EmoteCode.State(list.players[0].act), "the host does nothing yet");
                // flags the room has no use for never reach a figure (no furniture here)
                act = EmoteCode.StateBits(Emote.SitSeat) | 1 << 20;
                yield return GuestFor(.6f);
                Assert.AreEqual(Emote.None, rig.Emote, "a seat emote shows as standing in the room");
                act = 0;
                yield return GuestFor(.4f);

                // the host: a tap on the key waves, held the wheel opens and the field to the right dances
                yield return game.Press(Key.T);
                Assert.IsTrue(emotes.Viewing, "the host sees the own figure wave");
                Assert.NotNull(emotes.OwnRig, "an own figure stands where the host stands");
                yield return GuestFor(EmoteWheelRule.GestureSeconds + .5f);
                Assert.IsFalse(emotes.Viewing, "the view returns by itself");
                game.Hold(Key.T);
                yield return GuestFor(EmoteWheelRule.TapSeconds + .15f);
                Assert.IsTrue(emotes.WheelOpen, "holding the key opens the wheel");
                Assert.NotNull(GameDriver.Find(UI.EmoteWheel.PanelName), "the wheel is on the lobby's screen");
                yield return MoveMouse(new Vector2(FunDriver.WheelPixels * 1.5f, 0));
                Assert.AreEqual(2, emotes.WheelSlot, "the pointer lies on the field to the right");
                yield return GameDriver.Evidence("spass_lobby_rad");
                game.Release();
                roster = null;
                yield return GuestFor(.8f);
                Assert.AreEqual(Emote.Dance, emotes.Held, "letting go plays the field");
                Assert.IsTrue(emotes.Viewing);
                Assert.AreEqual(Emote.Dance, emotes.OwnRig.Emote, "the own figure dances");
                Assert.IsNotNull(roster);
                list = JsonUtility.FromJson<Net.LobbyPacket>(roster);
                Assert.AreEqual(Emote.Dance, EmoteCode.State(list.players[0].act), "the guest sees the host dance");
                yield return GameDriver.Evidence("spass_lobby_tanzen");

                // walking on ends it
                yield return game.HoldFor(.35f, Key.W);
                yield return GuestFor(.4f);
                Assert.AreEqual(Emote.None, emotes.Held, "walking ends the dance");
                Assert.IsFalse(emotes.Viewing);
                list = JsonUtility.FromJson<Net.LobbyPacket>(roster);
                Assert.AreEqual(Emote.None, EmoteCode.State(list.players[0].act));
            }
            finally
            {
                guest.Dispose();
                Net.CrewSession.End();
            }
        }
    }
}
