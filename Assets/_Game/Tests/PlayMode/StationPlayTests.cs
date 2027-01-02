using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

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
        public IEnumerator BankBenchFollowsTheOfferAndDebitsOneStage()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var dev = miner.GetComponent<Core.DeveloperMode>();
            var freight = miner.Elevator.Freight;
            var tools = miner.Equipment.Tools;
            const MiningTool drill = MiningTool.Pick;
            int price = tools.UpgradePrice(drill);
            Assert.IsTrue(dev.SetCampaignStage(tools.NextRequiredContracts(drill)));
            Assert.IsTrue(dev.SetCredits(price - 1));
            yield return EarthEquipmentTests.TeleportToBank(miner, StationDesk.ToolStages);
            miner.OpenDesk(StationDesk.ToolStages);
            yield return new WaitForSecondsRealtime(.25f);

            var order = GameDriver.Require(BankMenu.BuyName).GetComponent<Button>();
            var table = GameDriver.Child(order.gameObject, "Drehtisch").GetComponent<Image>();
            var port = GameDriver.Child(GameDriver.Require("Bankkarte"), "Preisfeld");
            Assert.AreSame(table, order.targetGraphic);
            Assert.AreSame(DeviceArtLibrary.Get("Bank/UpgradeBay"), table.sprite);
            Assert.AreSame(DeviceArtLibrary.Get("Bank/CreditPort"), GameDriver.Child(port, "Fassung").GetComponent<Image>().sprite);
            Assert.AreSame(GameIcons.Tool(drill), GameDriver.Child(order.gameObject, "Bild").GetComponent<Image>().sprite);
            var wallet = GameDriver.Child(GameDriver.Require("Bankkarte"), "Guthaben");
            Assert.AreEqual(Localization.Number(price - 1), GameDriver.TextOf(wallet, "Zahl"));
            Assert.AreEqual(Localization.Text("bank.oneMissing"), GameDriver.TextOf(port, "Zustand"));
            Assert.IsFalse(order.IsInteractable());
            GameDriver.Click(BankMenu.BuyName);
            Assert.AreEqual(price - 1, freight.Credits);

            Assert.IsTrue(dev.SetCredits(price));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.IsTrue(order.IsInteractable());
            var events = UnityEngine.EventSystems.EventSystem.current;
            events.SetSelectedGameObject(order.gameObject);
            yield return game.Press(UnityEngine.InputSystem.Key.Enter);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.AreEqual(0, freight.Credits);
            Assert.AreEqual(Localization.Number(0), GameDriver.TextOf(wallet, "Zahl"));
            Assert.AreEqual(1, tools.Level(drill));
            Assert.IsFalse(order.IsInteractable());
            Assert.AreSame(GameDriver.Require(BankMenu.RowPrefix + 0), events.currentSelectedGameObject);
            yield return game.Press(UnityEngine.InputSystem.Key.Escape);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
        }

        [UnityTest]
        public IEnumerator BankScrollBarLeavesTheSavingsGoalReachable()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var dev = miner.GetComponent<Core.DeveloperMode>();
            Assert.IsTrue(dev.ApplyPreset("end"));
            yield return EarthEquipmentTests.TeleportToBank(miner, StationDesk.ToolStages);
            miner.OpenDesk(StationDesk.ToolStages);
            yield return new WaitForSecondsRealtime(.32f);

            var root = (RectTransform)GameDriver.Require("Bankkarte").transform;
            var list = root.GetComponentInChildren<ScrollRect>();
            Assert.IsTrue(list.verticalScrollbar.isActiveAndEnabled);
            var events = UnityEngine.EventSystems.EventSystem.current;
            var order = GameDriver.Require(BankMenu.BuyName);
            var pin = GameDriver.Require(SavingsGoalPin.ObjectName);
            var issues = new System.Collections.Generic.List<string>();
            GamepadMenuPlayTests.Unreached(root, "Bank", issues);
            Assert.IsEmpty(issues, string.Join(" | ", issues));
            events.SetSelectedGameObject(order);
            yield return null;
            yield return game.Press(UnityEngine.InputSystem.Key.RightArrow);
            Assert.AreSame(pin, events.currentSelectedGameObject);
            yield return game.Press(UnityEngine.InputSystem.Key.LeftArrow);
            Assert.AreSame(order, events.currentSelectedGameObject);
            yield return game.Press(UnityEngine.InputSystem.Key.Escape);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
        }

        [UnityTest]
        public IEnumerator BankWithoutPaintedPartsHasTheOriginalPurchaseKey()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var before = GameIcons.Library;
            var fallback = new GameObject("Test", typeof(RectTransform));
            try
            {
                GameIcons.Library = null;
                var panel = fallback.AddComponent<BankMenu>();
                panel.Initialize(game.Miner, (RectTransform)fallback.transform);
                Assert.IsNull(GameDriver.Child(fallback, "Drehtisch"));
                Assert.IsNotNull(GameDriver.Child(fallback, "Bildfeld"));
                var key = GameDriver.Child(fallback, BankMenu.BuyName).GetComponent<Button>();
                Assert.AreSame(key.GetComponent<Image>(), key.targetGraphic);
            }
            finally
            {
                GameIcons.Library = before;
                Object.Destroy(fallback);
            }
            yield return null;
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

        private const int Port = 24801;

        /// <summary>
        /// A guest buys at the tool wall with one request, as E at a mount sends it (#524): the host sells exactly what the
        /// guest's look card offered, says so, and answers every refusal with its reason instead of staying silent.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator AGuestBuysAtTheMountAndIsToldWhyWhenTheHostRefuses()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var developer = mining.GetComponent<Core.DeveloperMode>();
            Assert.IsTrue(developer.SetCampaignStage(StageGate.Workshop));
            var freight = mining.Elevator.Freight;
            var layout = mining.Hub.Layout;
            // A fresh guest owns the hand drill only: the first tool on sale and the first one still locked.
            var fresh = new MiningTools();
            int onSale = -1, locked = -1;
            for (int place = 0; place < MiningTools.Count; place++)
            {
                var state = ToolOffer.For(place, fresh, new Consumables(), freight).State;
                if (state == MountState.Offered && onSale < 0) onSale = place;
                if (state == MountState.Locked && locked < 0) locked = place;
            }
            Assert.GreaterOrEqual(onSale, 0, "precondition: a tool is on sale");
            Assert.GreaterOrEqual(locked, 0, "precondition: a tool is still locked");
            int price = MiningTools.Spec((MiningTool)onSale).Price, scanner = HandToolCatalog.ScannerPrice(1);

            mining.Crew.Host(Port);
            Assert.IsTrue(mining.Crew.Hosting);
            using var guest = new TestWorld.GuestProbe(mining.Planet, "wand-probe", mining.Beams.Settings);
            guest.Join(Port);
            for (float end = Time.realtimeSinceStartup + 30; !guest.Ready && Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
            Assert.IsTrue(guest.Ready, "the guest is in the crew");

            IEnumerator Answer(string kind, int choice, Vector3 from, string expected, string what)
            {
                int heard = guest.Notices;
                guest.SendAboard(kind, choice, from);
                for (float end = Time.realtimeSinceStartup + 10; guest.Notices == heard && Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
                Assert.Greater(guest.Notices, heard, what + ": the host answers");
                Assert.AreEqual(expected, guest.Notice, what);
            }

            Vector3 atWall = layout.StandAt(StationDesk.Tools, onSale);
            // One credit short: nothing is sold, the guest hears what is missing.
            Assert.IsTrue(developer.SetCredits(price - 1));
            yield return Answer("equip", onSale, atWall, "bank.missing", "one credit short");
            Assert.AreEqual(price - 1, freight.Credits);
            // Not at the wall: the desk is too far.
            Assert.IsTrue(developer.SetCredits(price + 500));
            yield return Answer("equip", onSale, layout.Arrival, "station.deskFar", "from the teleporter");
            Assert.AreEqual(price + 500, freight.Credits);
            // A tool behind its stage or its delivery: refused with the reason its sign shows.
            Assert.IsTrue(ToolOffer.For(locked, fresh, new Consumables(), freight).Notice(out string lockedKey, out _));
            yield return Answer("equip", locked, layout.StandAt(StationDesk.Tools, locked), lockedKey, "a locked tool");
            Assert.AreEqual(price + 500, freight.Credits);
            // At the mount with the credits: sold once, for its price.
            yield return Answer("equip", onSale, atWall, "station.bought", "the purchase");
            Assert.AreEqual(500, freight.Credits, "the tool's price and nothing else");
            // The scanner, once its stage is done: a request that names a stage the guest does not own buys nothing, the
            // right one buys one stage.
            Assert.IsTrue(developer.SetCampaignStage(HandToolCatalog.ScannerUnlockContracts));
            Assert.IsTrue(developer.SetCredits(scanner + 500));
            Vector3 atScanner = layout.StandAt(StationDesk.Tools, ToolRoom.ScannerPlace);
            guest.SendAboard("scanner_upgrade", 1, atScanner);
            for (float end = Time.time + 1; Time.time < end;) { guest.Tick(); yield return null; }
            Assert.AreEqual(scanner + 500, freight.Credits, "a stale request buys nothing");
            yield return Answer("scanner_upgrade", 0, atScanner, "station.bought", "the scanner");
            Assert.AreEqual(500, freight.Credits);
            // The same request again (a second press before the answer): the guest is at stage 1 now, nothing more is sold.
            guest.SendAboard("scanner_upgrade", 0, atScanner);
            for (float end = Time.time + 1; Time.time < end;) { guest.Tick(); yield return null; }
            Assert.AreEqual(500, freight.Credits, "a doubled request buys once");
        }

        /// <summary>
        /// The model is the layout: whoever stands at the place the layout names and presses E gets the desk, or at the tool
        /// wall the very tool of the mount looked at, bought or equipped without a window (#524). While
        /// <see cref="GameDriver.EvidenceFlag"/> exists the rooms are photographed too.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryDeskOpensAndEveryMountOfTheToolWallIsUsedWithEFromItsPlace()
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

            // Without credits nothing is bought: every mount is reached, names itself on the look card and opens no window.
            var developer = mining.GetComponent<Core.DeveloperMode>();
            var tools = mining.Equipment.Tools;
            var freight = mining.Elevator.Freight;
            // The ground harvested for the stages passed planet marks; their premiums are paid in the next frame (#629).
            yield return null;
            Assert.IsTrue(developer.SetCredits(0));
            int onSale = -1;
            for (int place = 0; place < StationLayout.ToolPlaces; place++)
            {
                int owned = tools.Ownership;
                yield return StandAndUse(game, StationDesk.Tools, place);
                Assert.AreEqual(FieldMenu.Closed, mining.Menu, $"mount {place + 1} opens no window");
                Assert.AreEqual(place, mining.Spot.Place, $"mount {place + 1} is the one looked at");
                Assert.AreEqual(owned, tools.Ownership, $"mount {place + 1}: nothing is bought without credits");
                Assert.AreEqual(0, freight.Credits);
                var offer = ToolOffer.For(place, tools, mining.Equipment.Consumables, freight);
                if (place < MiningTools.Count && offer.State == MountState.Offered && onSale < 0) onSale = place;
            }
            Assert.GreaterOrEqual(onSale, 0, "a tool is on sale after the workshop stage");

            // E at a mount buys exactly the tool looked at; one credit short buys nothing; E again takes it into the hand.
            var tool = (MiningTool)onSale;
            int price = MiningTools.Spec(tool).Price;
            Assert.IsTrue(developer.SetCredits(price - 1));
            Assert.AreEqual(MountBlock.Credits, ToolOffer.For(onSale, tools, mining.Equipment.Consumables, freight).Block);
            yield return StandAndUse(game, StationDesk.Tools, onSale);
            Assert.IsFalse(tools.Owns(tool), "one credit short buys nothing");
            Assert.AreEqual(price - 1, freight.Credits);
            Assert.IsTrue(developer.SetCredits(price + 50));
            yield return StandAndUse(game, StationDesk.Tools, onSale);
            Assert.IsTrue(tools.Owns(tool), $"E at mount {onSale + 1} buys {tool}");
            Assert.AreEqual(50, freight.Credits, "its price and nothing else");
            Assert.AreEqual(tool, tools.Active, "a bought tool is in the hand");
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            Assert.IsTrue(tools.Select(MiningTool.Pick, freight, false));
            yield return StandAndUse(game, StationDesk.Tools, onSale);
            Assert.AreEqual(tool, tools.Active, "E at an owned tool equips it");
            Assert.AreEqual(50, freight.Credits, "equipping costs nothing");
            Assert.AreEqual(MountAction.None, ToolOffer.For(onSale, tools, mining.Equipment.Consumables, freight).Action, "nothing left to do at the tool in hand");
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
            // The door is shut for whoever stands on the teleporter (#641) and out of the way once one reaches it.
            yield return new WaitForSeconds(1.6f);
            Assert.AreEqual(0, hub.DoorRun("Tools"), "shut and locked behind nobody");
            game.Look(0);
            if (GameDriver.EvidenceOn) yield return GameDriver.Evidence("station_tuer_zu");
            game.Hold(UnityEngine.InputSystem.Key.W);
            float least = 1;
            for (float until = Time.time + 3; Time.time < until;)
            {
                if (Mathf.Abs(hub.ToLocal(mining.transform.position).z - 2.75f) < .25f) least = Mathf.Min(least, StationDoorRules.Leaf(hub.DoorRun("Tools")));
                yield return null;
            }
            game.Release();
            Assert.Greater(least, .8f, "nobody walks through a leaf");
            yield return new WaitForSeconds(.3f);
            Vector3 walked = hub.ToLocal(mining.transform.position);
            Assert.Greater(walked.z, 4.5f, "walked from the arrival node into the tool room");
            Assert.AreEqual(1.1f, walked.y, .3f, "on the deck all the way");

            // A fitting at fixed shares of its run: arrived, at work, scanning. The tools stand at the turntable, not beside it.
            mining.Place(CrewLocation.Station, hub.ToWorld(new Vector3(-6.2f, 1.1f, 2)), hub.ToWorld(Quaternion.LookRotation(new Vector3(-1, 0, -.6f).normalized, Vector3.up)));
            game.Look(4);
            yield return new WaitForSeconds(.5f);
            hub.PlayUpgrade(StationDesk.Vehicles, 2, 0);
            Vector3 table = hub.Layout.Turntable.position;
            foreach (float share in new[] { .20f, .40f, .66f })
            {
                while (hub.Bay.Running && hub.Bay.Progress < share) yield return null;
                Assert.IsTrue(hub.Bay.Running, $"the fitting still runs at {share}");
                foreach (var tip in new[] { hub.Bay.WorkingTip(true), hub.Bay.WorkingTip(false) })
                {
                    Vector3 off = tip - table;
                    Assert.Less(new Vector2(off.x, off.z).magnitude, 1.2f, $"a tip stands over the turntable at {share}");
                    Assert.Greater(off.y, 0, "and above its top");
                }
                if (GameDriver.EvidenceOn) yield return GameDriver.Evidence("station_ausbau_montage_" + Mathf.RoundToInt(share * 100), 0);
            }

            if (!GameDriver.EvidenceOn) yield break;
            foreach (float run in new[] { .2f, .55f, .75f })
            {
                mining.Place(CrewLocation.Station, hub.ToWorld(new Vector3(0, 1.1f, 0)), hub.ToWorld(Quaternion.LookRotation(Vector3.forward, Vector3.up)));
                yield return new WaitForSeconds(1.6f);
                mining.Place(CrewLocation.Station, hub.ToWorld(new Vector3(0, 1.1f, .95f)), hub.ToWorld(Quaternion.LookRotation(Vector3.forward, Vector3.up)));
                game.Look(2);
                while (hub.DoorRun("Tools") < run) yield return null;
                yield return GameDriver.Evidence("station_tuer_" + Mathf.RoundToInt(run * 100), 0);
            }
            yield return Picture(game, "station_ankunft", new Vector3(0, 1.1f, 1.8f), Vector3.back, 0);
            yield return Picture(game, "station_werkzeugraum", new Vector3(0, 1.1f, 4.6f), Vector3.forward, 0);
            yield return Picture(game, "station_werkzeug_halter", new Vector3(.7f, 1.1f, 7.6f), new Vector3(-1, 0, .45f), 4);
            yield return Picture(game, "station_werkzeug_gesperrt", new Vector3(-.7f, 1.1f, 13), new Vector3(1, 0, .45f), 4);
            yield return Picture(game, "station_ausbauraum", new Vector3(-4.6f, 1.1f, 1.2f), new Vector3(-1, 0, -.2f), 0);
            yield return Picture(game, "station_pulte", new Vector3(-8, 1.1f, 0), new Vector3(.2f, 0, 1), 6);
            yield return Picture(game, "station_kuppel", new Vector3(0, 1.1f, -5.6f), Vector3.back, 0);
            yield return Picture(game, "station_kuppel_fenster", new Vector3(0, 1.1f, -9.4f), Vector3.back, 8);
            yield return Picture(game, "station_kuppel_seite", new Vector3(1.5f, 1.1f, -7.4f), new Vector3(-.2f, 0, -1), 0);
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

        /// <summary>
        /// The planet in the windows: aboard a whole stand-in globe hangs before the live planet, turned like it, and takes a
        /// new snapshot when somebody mines; back on the ground nothing of it is left in the sky.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator TheWindowsShowAWholePlanetThatFollowsTheMining()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var hub = mining.Hub;
            var window = hub.Window;
            Assert.NotNull(window);
            Assert.IsFalse(window.Shown, "never seen from the ground");
            Assert.IsNull(window.Globe.MeshOf(0), "and no work is spent on it there");

            // In the cupola, looking out: the panorama side is -Z.
            mining.Place(CrewLocation.Station, hub.ToWorld(new Vector3(0, 1.1f, -5.6f)), hub.ToWorld(Quaternion.LookRotation(Vector3.back, Vector3.up)));
            game.Look(0);
            for (float end = Time.realtimeSinceStartup + 20; !window.Shown && Time.realtimeSinceStartup < end;) yield return null;
            Assert.IsTrue(window.Shown, "the globe is there within a few seconds");
            Assert.IsTrue(window.Complete);
            for (int face = 0; face < Art.GlobeMath.Faces; face++) Assert.NotNull(window.Globe.MeshOf(face), "face " + face);
            if (window.Maps.Supported)
            {
                foreach (Art.PlanetSurfaceMaps.Map map in System.Enum.GetValues(typeof(Art.PlanetSurfaceMaps.Map)))
                    Assert.IsTrue(window.Maps.Texture(map) && window.Maps.Texture(map).IsCreated(), "map " + map);
            }
            Assert.IsFalse(hub.Reveal.Waiting || hub.Reveal.Playing, "a test run sees the station as it always is");
            Vector3 sun = hub.transform.rotation * WindowSunRules.Local(WindowSunRules.Angle(hub.Phase));
            Assert.Less(Vector3.Angle(sun, -RenderSettings.sun.transform.forward), 2, "the sun of the station shines aboard");

            yield return null;
            var planet = mining.Planet;
            Vector3 centre = planet.transform.position, station = hub.transform.position, globe = window.Globe.transform.position;
            float orbit = Vector3.Distance(station, centre), scale = window.Globe.transform.lossyScale.x;
            // The station has flown on for a part of a frame since the globe was placed: up to a metre.
            Assert.Less(Vector3.Distance(WindowPlanetRules.Position(station, centre), globe), 1.5f, "it stands where the rules say");
            Assert.AreEqual(WindowPlanetRules.Scale(orbit, planet.Earth.Radius), scale, .005f);
            Assert.Less(Quaternion.Angle(planet.transform.rotation, window.Globe.transform.rotation), .1f, "the side below the station is the side one sees");
            Vector3 eye = mining.GetComponentInChildren<Camera>().transform.position;
            Assert.IsTrue(WindowPlanetRules.Hides(eye, globe, planet.Earth.Radius * scale, centre, planet.Earth.Radius), "the live planet lies behind it");

            // Somebody digs below the station: the window follows.
            int snapshots = window.Globe.Snapshots, removed = planet.Data.RemovedCount;
            Vector3 below = planet.transform.InverseTransformPoint(station).normalized;
            Assert.IsTrue(planet.TryGround(below, out _, out _, out var cell), "ground below the station");
            var pack = new HarvestInventory(50 * HarvestInventory.CubicMetre);
            Assert.IsTrue(planet.TryMine(pack, cell, out _));
            Assert.Greater(planet.Data.RemovedCount, removed);
            for (float end = Time.realtimeSinceStartup + 20; window.Globe.Snapshots == snapshots && Time.realtimeSinceStartup < end;) yield return null;
            Assert.Greater(window.Globe.Snapshots, snapshots, "a new snapshot after mining");
            Assert.IsTrue(window.Shown, "the old picture stays meanwhile");

            // The first look, once more on demand: shut until somebody steps in, then night, sunrise, and everything as before.
            hub.Reveal.Rehearse();
            yield return null;
            yield return null;
            Assert.IsTrue(hub.Reveal.Playing, "the visitor stands in the cupola already");
            Assert.IsTrue(WindowSunRules.Eclipsed(hub.Reveal.SunAngle), "it begins in the shadow of the planet");
            for (float end = Time.realtimeSinceStartup + 10; hub.Reveal.Elapsed < 2.5f && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual(1, hub.RevealDim, .01f, "the lamps are down");
            hub.Reveal.Skip();
            yield return null;
            Assert.IsFalse(hub.Reveal.Playing);
            Assert.AreEqual(0, hub.RevealDim);

            // A large pit below the station: the planet in the window gets the dent, in its ground and in its colour.
            float original = planet.Earth.SurfaceRadius(below);
            const float pit = 36;
            var job = new ExcavationJob(ExcavationShape.Sphere(below * (original - 6) / planet.CellSize, pit / planet.CellSize),
                new HarvestInventory(400000 * GameDriver.Unit), mining.IsFoundation);
            mining.Excavations.RunNow(job);
            Assert.Greater(job.Mined, 1000, "a pit");
            GlobeMath.Locate(below, WindowPlanetRules.Quads, out int side, out float x, out float y);
            int vertex = Mathf.RoundToInt(y) * (WindowPlanetRules.Quads + 1) + Mathf.RoundToInt(x);
            float shownRadius = original;
            for (float end = Time.realtimeSinceStartup + 60; Time.realtimeSinceStartup < end;)
            {
                yield return null;
                if (!window.Globe.Ready) continue;
                shownRadius = window.Globe.MeshOf(side).vertices[vertex].magnitude;
                if (shownRadius < original - 10) break;
            }
            Assert.Less(shownRadius, original - 10, "the pit is in the window's planet");
            Assert.AreEqual((Color32)GlobeMath.Rock(original - shownRadius), window.Globe.MeshOf(side).colors32[vertex], "bare rock where it was dug");
            yield return Picture(game, "station_kuppel_abbau", new Vector3(0, 1.1f, -9.4f), Vector3.back, 8);

            mining.ArriveAt(CrewLocation.Planet);
            yield return null;
            yield return null;
            Assert.IsFalse(window.Shown, "back on the ground it is gone");
        }

        /// <summary>
        /// The red switch on the rail of the cupola (#636): a look and E shuts the shutters and opens them again; while they
        /// move it does nothing. A guest works the same switch through the host, only from beside it.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator TheRedSwitchShutsAndOpensTheCupolaForTheCrew()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var hub = mining.Hub;
            Assert.IsTrue(hub.HasShutters && hub.Layout.HasSwitch, "the model has shutters and their switch");
            var place = hub.Layout.Switch;
            // Beside the line of the rail's middle, an arm's length away, looking down at the lever.
            Vector3 stand = new Vector3(place.position.x - .25f, 1.1f, place.position.z + .95f), way = place.position - stand;
            way.y = 0;
            // The station flies on for a physics step before it carries the body: the second try makes up for that.
            Vector3 aim = stand;
            for (int i = 0; i < 2; i++)
            {
                mining.Place(CrewLocation.Station, hub.ToWorld(aim), hub.ToWorld(Quaternion.LookRotation(way.normalized, Vector3.up)));
                yield return new WaitForSeconds(.3f);
                Vector3 off = stand - hub.ToLocal(mining.transform.position);
                off.y = 0;
                aim += off;
            }
            Vector3 eye = hub.ToLocal(mining.GetComponentInChildren<Camera>().transform.position);
            Vector3 down = place.position - eye;
            game.Look(Mathf.Atan2(-down.y, new Vector2(down.x, down.z).magnitude) * Mathf.Rad2Deg);
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(mining.AtShutterSwitch, "the look reaches the switch: " + Seen(mining));
            Assert.AreEqual(1, hub.ShutterOpen, "the cupola rests open");
            var lever = hub.Layout.SwitchLever;
            Quaternion up = lever.localRotation;
            if (GameDriver.EvidenceOn) yield return GameDriver.Evidence("station_kuppelschalter_offen");

            // The station flies, its colliders trail behind the picture: the look must hold in every frame, not in every other.
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                Assert.IsTrue(mining.AtShutterSwitch, "frame " + i);
            }
            yield return game.Press(UnityEngine.InputSystem.Key.E);
            Assert.IsTrue(hub.ShuttersShut, "E shuts it");
            Assert.IsTrue(hub.ShuttersBusy, "the shutters are on their way");
            Assert.IsFalse(mining.UseShutterSwitch(), "meanwhile the switch does nothing");
            Assert.IsTrue(hub.ShuttersShut);
            yield return Settle(hub);
            Assert.AreEqual(0, hub.ShutterOpen, "the cupola is shut");
            Assert.AreEqual(StationShutterRules.LeverThrow, Quaternion.Angle(up, lever.localRotation), .5f, "the lever is down");
            if (GameDriver.EvidenceOn) yield return GameDriver.Evidence("station_kuppelschalter_zu");
            yield return game.Press(UnityEngine.InputSystem.Key.E);
            Assert.IsFalse(hub.ShuttersShut, "E opens it again");
            yield return Settle(hub);
            Assert.AreEqual(1, hub.ShutterOpen);

            mining.Crew.Host(Port + 1);
            using var guest = new TestWorld.GuestProbe(mining.Planet, "klappen-probe", mining.Beams.Settings);
            guest.Join(Port + 1);
            for (float end = Time.realtimeSinceStartup + 30; !guest.Ready && Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
            Assert.IsTrue(guest.Ready, "the guest is in the crew");
            guest.SendAboard("cupola", 1, hub.Layout.Arrival);
            for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
            Assert.IsFalse(hub.ShuttersShut, "too far from the switch");
            guest.SendAboard("cupola", 1, stand);
            for (float end = Time.realtimeSinceStartup + 10; !hub.ShuttersShut && Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
            Assert.IsTrue(hub.ShuttersShut, "the host shuts it for the guest");
            yield return Settle(hub);

            // The first look at the planet goes before the switch, then the cupola is as the crew set it.
            hub.Reveal.Rehearse();
            yield return null;
            yield return null;
            Assert.IsTrue(hub.ShuttersBusy, "the first look holds the shutters");
            hub.Reveal.Skip();
            Assert.AreEqual(0, hub.ShutterOpen, "shut as before");
            if (GameDriver.EvidenceOn)
            {
                yield return Picture(game, "station_kuppel_zu", new Vector3(0, 1.1f, -5.6f), Vector3.back, 0);
                yield return Outside(game, "station_aussen_kuppel_zu", new Vector3(6, 4.5f, -19), new Vector3(0, 1.8f, -10));
            }
        }

        private static IEnumerator Settle(SpaceStationHub hub)
        {
            for (float end = Time.realtimeSinceStartup + 12; hub.ShuttersBusy && Time.realtimeSinceStartup < end;) yield return null;
            // The lever falls faster than the shutters, but not within the same frame.
            yield return new WaitForSeconds(.3f);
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
