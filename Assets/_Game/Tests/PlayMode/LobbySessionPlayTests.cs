using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The lobby flow over TCP on 127.0.0.1 (LAN test path, same steps as Steam): the host opens the lobby room, a
    /// loopback guest walks in (pose → roster), the host starts at the console, the planet scene adopts the session's
    /// transport and seats the guest after its hello.
    /// </summary>
    public class LobbySessionPlayTests
    {
        /// <summary>Own port: the game's crew port may be held by a running editor session.</summary>
        private const int Port = 24796;

        [TearDown]
        public void TearDown()
        {
            GameDriver.DisposeCurrent();
            CrewSession.End();
        }

        [UnityTest]
        public IEnumerator Lob01_TheHostLobbyTakesALoopbackGuestOntoThePlanet()
        {
            using var game = new GameDriver();
            var guest = new TcpCrewTransport();
            string roster = null;
            bool started = false;
            guest.Received += (peer, json) =>
            {
                // The first rosters may come before the host read the guest's first pose.
                if (json.Contains(CrewSession.RosterKind) && json.Contains("Testgast")) roster = json;
                if (json.Contains(CrewSession.StartKind)) started = true;
            };
            EarthMining miner = null;
            try
            {
                CrewSession.HostLan(Port);
                for (float limit = Time.realtimeSinceStartup + 20; SceneManager.GetActiveScene().name != CrewSession.LobbyScene
                     && Time.realtimeSinceStartup < limit;) yield return null;
                Assert.AreEqual(CrewSession.LobbyScene, SceneManager.GetActiveScene().name, "the host is in the lobby room");
                var room = Object.FindFirstObjectByType<LobbyRoom>();
                Assert.IsNotNull(room);
                Assert.AreEqual(CrewSession.Phase.Lobby, CrewSession.Current);

                guest.Join("127.0.0.1", Port, Time.unscaledTime);
                float nextPose = 0;
                for (float limit = Time.realtimeSinceStartup + 15; roster == null && Time.realtimeSinceStartup < limit;)
                {
                    guest.Tick(Time.unscaledTime);
                    if (guest.Joined && Time.unscaledTime >= nextPose)
                    {
                        nextPose = Time.unscaledTime + .1f;
                        guest.Send(CrewPeers.HostPeer, JsonUtility.ToJson(new LobbyPacket
                        {
                            kind = CrewSession.PoseKind, version = ExpeditionSnapshot.CurrentVersion, id = "loopback-guest", name = "Testgast",
                            position = room.transform.TransformPoint(LobbyRoom.Spawns[1]), rotation = room.transform.rotation
                        }));
                    }
                    yield return null;
                }
                Assert.IsNotNull(roster, "the host sends the roster back");
                var list = JsonUtility.FromJson<LobbyPacket>(roster);
                Assert.AreEqual(2, list.players.Length, "host and guest are in the room");
                Assert.AreEqual("Testgast", list.players[1].name);
                Assert.AreEqual(list.players[1].peer, list.self, "the guest learns which entry is its own");

                Assert.IsTrue(EventSystem.current, "the room has an event system for its keys");
                Assert.IsFalse(EventSystem.current.currentSelectedGameObject, "nothing is selected while the player walks (jump confirms in menus)");

                CrewSession.StartGame(false);
                for (float limit = Time.realtimeSinceStartup + 90; (!started || !miner) && Time.realtimeSinceStartup < limit;)
                {
                    guest.Tick(Time.unscaledTime);
                    if (SceneManager.GetActiveScene().name == GameBoot.PlanetScene) miner = Object.FindFirstObjectByType<EarthMining>();
                    yield return null;
                }
                Assert.IsTrue(started, "the guest is told to load the planet");
                Assert.IsTrue(miner, "the host is on the planet");
                yield return new WaitForSecondsRealtime(.5f);
                Assert.AreEqual(CrewSession.Phase.Game, CrewSession.Current);
                Assert.IsTrue(miner.Crew.InSession && miner.Crew.Hosting, "the crew adopted the session's transport");

                string hello = "{\"kind\":\"hello\",\"world\":\"" + miner.Planet.WorldKey.Replace("\\", "\\\\").Replace("\"", "\\\"") +
                    "\",\"version\":" + ExpeditionSnapshot.CurrentVersion + ",\"id\":\"loopback-guest\",\"name\":\"Testgast\"}";
                guest.Send(CrewPeers.HostPeer, hello);
                for (float limit = Time.realtimeSinceStartup + 30; !miner.Crew.Paired && Time.realtimeSinceStartup < limit;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.IsTrue(miner.Crew.Paired, miner.Crew.Status);
                Assert.AreEqual("Testgast", miner.Crew.NameOf(1), "seat 1 carries the guest's name");
            }
            finally
            {
                guest.Dispose();
                if (miner && miner.Crew) miner.Crew.StopSession();
                CrewSession.End();
            }
        }

        [UnityTest]
        public IEnumerator Lob02_LeavingTheLobbyClosesTheLinkAndTheListener()
        {
            using var game = new GameDriver();
            var guest = new TcpCrewTransport();
            bool closed = false;
            guest.PeerClosed += peer => closed = true;
            try
            {
                CrewSession.HostLan(Port);
                for (float limit = Time.realtimeSinceStartup + 20; SceneManager.GetActiveScene().name != CrewSession.LobbyScene
                     && Time.realtimeSinceStartup < limit;) yield return null;
                Assert.AreEqual(CrewSession.LobbyScene, SceneManager.GetActiveScene().name);
                guest.Join("127.0.0.1", Port, Time.unscaledTime);
                for (float limit = Time.realtimeSinceStartup + 10; CrewSession.OpenPeers.Count == 0 && Time.realtimeSinceStartup < limit;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.AreEqual(1, CrewSession.OpenPeers.Count, "the guest is linked");
                CrewSession.Leave();
                Assert.AreEqual(CrewSession.Phase.None, CrewSession.Current);
                for (float limit = Time.realtimeSinceStartup + 10; !closed && Time.realtimeSinceStartup < limit;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.IsTrue(closed, "the guest notices the closed lobby");
                // The listener is gone from the system (also no child process of the editor inherited it).
                string listeners = string.Join(", ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(
                    System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners(), e => e.Port == Port),
                    e => e.ToString()));
                Assert.IsEmpty(listeners, "nobody listens on the lobby port any more");
                for (float limit = Time.realtimeSinceStartup + 30; SceneManager.GetActiveScene().name != GameBoot.PlanetScene
                     && Time.realtimeSinceStartup < limit;) yield return null;
                Assert.AreEqual(GameBoot.PlanetScene, SceneManager.GetActiveScene().name, "back to the title on the planet scene");
                yield return new WaitForSecondsRealtime(.5f);
            }
            finally
            {
                guest.Dispose();
                CrewSession.End();
            }
        }
    }
}
