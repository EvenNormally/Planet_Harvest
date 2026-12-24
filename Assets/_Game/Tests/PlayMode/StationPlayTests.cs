using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Raumstation-Hub: orbit, teleport both ways, deck gravity, upgrade bank and saving aboard.</summary>
    public class StationPlayTests
    {
        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.3f);
        }

        [UnityTest]
        public IEnumerator StationOrbitsAndTheTeleporterCarriesThePlayerAboardAndBack()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var hub = mining.Hub;
            Assert.NotNull(hub);
            Assert.AreEqual(CrewLocation.Planet, mining.Location);
            float distance = Vector3.Distance(hub.transform.position, mining.Planet.transform.position);
            Assert.AreEqual(hub.OrbitRadius, distance, .5f, "Station orbits 900 m above the landing ground");
            Vector3 before = hub.transform.position;
            float phase = hub.Phase;
            yield return new WaitForSeconds(1);
            Assert.Greater(Vector3.Distance(before, hub.transform.position), 1.5f, "The station flies (≈13 m/s)");
            Assert.Greater(Mathf.Repeat(hub.Phase - phase, 1), 0);
            Vector3 toPlanet = (mining.Planet.transform.position - hub.transform.position).normalized;
            Assert.Greater(Vector3.Dot(-hub.transform.forward, toPlanet), .99f, "Panorama side (-Z) faces the planet");

            // Standing on the base pad and pressing E is Travel(); the host teleports at once.
            var body = mining.GetComponent<Rigidbody>();
            mining.Place(CrewLocation.Planet, mining.BasePad.Arrival(mining.BasePad.transform.forward).position,
                mining.BasePad.Arrival(mining.BasePad.transform.forward).rotation);
            Assert.IsTrue(mining.BasePad.Contains(mining.transform.position));
            mining.Travel();
            Assert.AreEqual(CrewLocation.Station, mining.Location);
            Assert.IsTrue(hub.Pad.Contains(mining.transform.position), "Arrival on the station pad");
            // Two seconds aboard a moving station: still on the deck, upright, not falling.
            yield return new WaitForSeconds(2);
            Vector3 local = hub.ToLocal(body.position);
            Assert.Less(new Vector2(local.x, local.z).magnitude, 2.6f, "Still inside the arrival node");
            Assert.AreEqual(1.1f, local.y, .25f, "Standing on the deck (capsule centre 1.1 m)");
            Assert.Greater(Vector3.Dot(mining.transform.up, hub.transform.up), .99f, "Station gravity: deck is down");
            Assert.IsTrue(mining.GetComponent<RadialPlayer>().IsGrounded);
            Vector3 relative = body.linearVelocity - hub.Gravity.FrameVelocity(body.position);
            Assert.Less(relative.magnitude, .5f, "No drift relative to the deck");

            mining.Place(CrewLocation.Station, hub.Pad.Arrival(-hub.transform.forward).position, hub.Pad.Arrival(-hub.transform.forward).rotation);
            mining.Travel();
            Assert.AreEqual(CrewLocation.Planet, mining.Location);
            Assert.IsTrue(mining.BasePad.Contains(mining.transform.position));
            yield return new WaitForSeconds(1);
            Assert.IsTrue(mining.GetComponent<RadialPlayer>().IsGrounded, "Back on the planet pad");
            Assert.Greater(Vector3.Dot(mining.transform.up, (mining.transform.position - mining.Planet.transform.position).normalized), .99f);
        }

        [UnityTest]
        public IEnumerator UpgradesAreBoughtOnlyAtTheStationBankAndTheLocationIsSaved()
        {
            yield return Load();
            var mining = Object.FindFirstObjectByType<EarthMining>();
            var freight = mining.Elevator.Freight;
            string path = System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".gz");
            try
            {
                CannonDriver.CompleteStage(mining);
                Assert.AreEqual(1, freight.CompletedContracts);
                // On the planet nothing opens a shop: there is no workbench any more.
                mining.OpenMenu(FieldMenu.Inventory);
                // Plan 3.3: the shared tempo boni are gone; the bank sells per-tool stages (hand drill stage 1 first).
                Assert.IsFalse(mining.ChooseToolLevel(MiningTool.Pick), "No purchases outside the bank");
                mining.CloseMenu();
                yield return EarthEquipmentTests.TeleportToBank(mining, StationDesk.ToolStages);
                Assert.IsTrue(mining.AtWorkshop, "Looking at the desk for tool stages");
                // Being aboard is not enough: the buyer stands at the desk.
                Vector3 atDesk = mining.transform.position;
                Quaternion facing = mining.transform.rotation;
                mining.OpenDesk(StationDesk.ToolStages);
                mining.Place(CrewLocation.Station, mining.Hub.ToWorld(mining.Hub.Layout.Arrival), facing);
                Assert.IsFalse(mining.ChooseToolLevel(MiningTool.Pick), "Too far from the desk");
                mining.Place(CrewLocation.Station, atDesk, facing);
                yield return new WaitForSeconds(.2f);
                mining.OpenDesk(StationDesk.ToolStages);
                long credits = freight.Credits;
                Assert.IsTrue(mining.ChooseToolLevel(MiningTool.Pick));
                Assert.AreEqual(1, mining.Equipment.Tools.Level(MiningTool.Pick));
                Assert.Less(freight.Credits, credits);
                mining.CloseMenu();

                mining.Crew.Save(path);
                Assert.AreEqual("Expedition gespeichert", mining.Crew.Status);
                Vector3 savedLocal = mining.Hub.ToLocal(mining.transform.position);
                mining.ArriveAt(CrewLocation.Planet);
                yield return new WaitForSeconds(.5f);
                mining.Crew.Load(path);
                Assert.AreEqual("Expedition geladen", mining.Crew.Status);
                Assert.AreEqual(CrewLocation.Station, mining.Location, "Loading puts the player back aboard");
                Assert.Less(Vector3.Distance(savedLocal, mining.Hub.ToLocal(mining.transform.position)), .3f);
                yield return new WaitForSeconds(1);
                Vector3 local = mining.Hub.ToLocal(mining.transform.position);
                Assert.AreEqual(1.1f, local.y, .25f, "Still standing on the deck after loading");
                Assert.AreEqual(1, mining.Equipment.Tools.Level(MiningTool.Pick));
            }
            finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        }

        [TearDown]
        public void Release() => GameDriver.DisposeCurrent();

        /// <summary>
        /// The model is the layout: whoever stands at the place the layout names and presses E gets the desk or the very
        /// tool of the mount looked at. While <see cref="GameDriver.EvidenceFlag"/> exists the rooms are photographed too.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryDeskAndEveryMountOfTheToolWallOpensWithEFromItsPlace()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var hub = mining.Hub;
            DrillRobotPlayTests.FulfilContracts(mining, StageGate.Workshop);
            mining.ArriveAt(CrewLocation.Station);
            yield return new WaitForFixedUpdate();
            var view = mining.GetComponentInChildren<Camera>();
            Assert.GreaterOrEqual(view.farClipPlane, SpaceStationHub.FarClip, "aboard the camera sees the whole planet");

            for (int place = 0; place < StationLayout.ToolPlaces; place++)
            {
                yield return StandAndUse(game, StationDesk.Tools, place);
                Assert.AreEqual(FieldMenu.Workshop, mining.Menu, $"mount {place + 1} opens");
                Assert.AreEqual(StationDesk.Tools, mining.Desk, $"mount {place + 1}");
                Assert.AreEqual(ToolRoom.OfferOf(place), mining.DeskOffer, $"mount {place + 1} opens its own tool");
                mining.CloseMenu();
                yield return null;
            }
            for (int desk = 1; desk < StationDesks.Count; desk++)
            {
                yield return StandAndUse(game, (StationDesk)desk, 0);
                Assert.AreEqual(FieldMenu.Workshop, mining.Menu, (StationDesk)desk + " opens");
                Assert.AreEqual((StationDesk)desk, mining.Desk);
                mining.CloseMenu();
                yield return null;
            }

            // Walking: from the teleporter through the door into the tool room, on the feet and without falling.
            mining.Place(CrewLocation.Station, hub.ToWorld(hub.Layout.Arrival), hub.ToWorld(Quaternion.LookRotation(Vector3.forward, Vector3.up)));
            yield return new WaitForSeconds(.3f);
            game.Hold(UnityEngine.InputSystem.Key.W);
            yield return new WaitForSeconds(3);
            game.Release();
            yield return new WaitForSeconds(.3f);
            Vector3 walked = hub.ToLocal(mining.transform.position);
            Assert.Greater(walked.z, 4.5f, "walked from the arrival node into the tool room");
            Assert.AreEqual(1.1f, walked.y, .3f, "on the deck all the way");

            if (!GameDriver.EvidenceOn) yield break;
            yield return Picture(game, "station_ankunft", new Vector3(0, 1.1f, 1.8f), Vector3.back, 0);
            yield return Picture(game, "station_werkzeugraum", new Vector3(0, 1.1f, 4.6f), Vector3.forward, 0);
            yield return Picture(game, "station_werkzeug_halter", new Vector3(.7f, 1.1f, 7.6f), new Vector3(-1, 0, .45f), 4);
            yield return Picture(game, "station_werkzeug_gesperrt", new Vector3(-.7f, 1.1f, 13), new Vector3(1, 0, .45f), 4);
            yield return Picture(game, "station_ausbauraum", new Vector3(-4.6f, 1.1f, 1.2f), new Vector3(-1, 0, -.2f), 0);
            hub.PlayUpgrade(StationDesk.Beam, 3);
            yield return new WaitForSeconds(1.4f);
            yield return Picture(game, "station_ausbau_montage", new Vector3(-6.2f, 1.1f, 2), new Vector3(-1, 0, -.6f), 4);
            yield return Picture(game, "station_pulte", new Vector3(-8, 1.1f, 0), new Vector3(.2f, 0, 1), 6);
            yield return Picture(game, "station_kuppel", new Vector3(0, 1.1f, -5.6f), Vector3.back, 0);
            yield return Picture(game, "station_kuppel_fenster", new Vector3(0, 1.1f, -9.4f), Vector3.back, 8);
            yield return Picture(game, "station_quartier", new Vector3(4.6f, 1.1f, 0), Vector3.right, 0);
            // From outside the player stays aboard; only the camera leaves.
            mining.Place(CrewLocation.Station, hub.ToWorld(hub.Layout.Arrival), hub.transform.rotation);
            yield return null;
            yield return Outside(game, "station_aussen_ganz", new Vector3(-75, 34, -100), new Vector3(0, 6, 6));
            yield return Outside(game, "station_aussen_module", new Vector3(24, 13, -30), new Vector3(-2, 2, 5));
            yield return Outside(game, "station_aussen_traeger", new Vector3(-30, 40, 26), new Vector3(4, 14, 6));
            mining.ArriveAt(CrewLocation.Planet);
            hub.SetPhase(0);
            yield return new WaitForSeconds(.5f);
            // From the ground: a long lens next to the cannon, the station right overhead.
            var cannon = mining.Elevator.transform;
            var lens = Lens(view, null);
            Vector3 eye = cannon.position + cannon.up * 4 + cannon.right * 60;
            lens.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(hub.transform.position - eye, cannon.forward));
            lens.fieldOfView = 12;
            yield return GameDriver.Evidence("station_vom_boden", .3f);
            Object.Destroy(lens.gameObject);
        }

        /// <summary>A second camera for a picture from outside; the player's own eyes belong to the player every frame.</summary>
        private static Camera Lens(Camera eyes, Transform parent)
        {
            var lens = new GameObject("Bildkamera").AddComponent<Camera>();
            lens.CopyFrom(eyes);
            lens.transform.SetParent(parent, false);
            lens.depth = eyes.depth + 10;
            lens.farClipPlane = SpaceStationHub.FarClip;
            return lens;
        }

        /// <summary>Stands at the place of a desk or mount, looks straight ahead and presses E once.</summary>
        private static IEnumerator StandAndUse(GameDriver game, StationDesk desk, int place)
        {
            var stand = game.Miner.Hub.StandPose(desk, place);
            game.Miner.Place(CrewLocation.Station, stand.position, stand.rotation);
            game.Look(0);
            // The body takes the new place with the next physics step, the look follows a frame later.
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(game.Miner.AtWorkshop, $"{desk} {place}: the look reaches it ({Seen(game.Miner)})");
            yield return game.Press(UnityEngine.InputSystem.Key.E);
        }

        /// <summary>What the eye's ray meets first: names the wall that hides a desk when the check above fails.</summary>
        private static string Seen(EarthMining mining)
        {
            var eye = mining.GetComponentInChildren<Camera>().transform;
            Vector3 from = mining.Hub.ToLocal(eye.position), along = mining.Hub.transform.InverseTransformDirection(eye.forward);
            string seen = Physics.Raycast(eye.position, eye.forward, out var hit, 8, ~0, QueryTriggerInteraction.Ignore)
                ? $"{hit.collider.name} at {hit.distance:F2} m" : "nothing";
            return $"{seen}, eye {from:F2} looking {along:F2}";
        }

        private static IEnumerator Picture(GameDriver game, string name, Vector3 local, Vector3 look, float pitch)
        {
            var hub = game.Miner.Hub;
            game.Miner.Place(CrewLocation.Station, hub.ToWorld(local), hub.ToWorld(Quaternion.LookRotation(look.normalized, Vector3.up)));
            game.Look(pitch);
            yield return new WaitForSeconds(.5f);
            yield return GameDriver.Evidence(name);
        }

        private static IEnumerator Outside(GameDriver game, string name, Vector3 eye, Vector3 target)
        {
            // The station flies: the camera rides with it.
            var lens = Lens(game.Miner.GetComponentInChildren<Camera>(), game.Miner.Hub.transform);
            lens.transform.localPosition = eye;
            lens.transform.localRotation = Quaternion.LookRotation(target - eye, Vector3.up);
            yield return GameDriver.Evidence(name, .3f);
            Object.Destroy(lens.gameObject);
        }
    }
}
