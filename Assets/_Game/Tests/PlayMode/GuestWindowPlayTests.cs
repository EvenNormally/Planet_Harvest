using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Net;
using PlanetHarvest.TestWorld;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The device windows and the network (#598): what the faces of sorter, store and drone sender make of their controls is
    /// exactly what a guest may send and the host accepts, the page with the check boxes asks once for all of its ticks, and
    /// an open window on the host follows a guest. How a real guest's screen looks still needs a second game.
    /// </summary>
    public class GuestWindowPlayTests
    {
        private const int Port = 24805, LoopbackPort = 24806;
        private const MaterialId First = MaterialId.IronOre, Second = MaterialId.CopperOre;
        /// <summary>Notices with which the host turns a rule change down.</summary>
        private static readonly string[] Refusals = { "place.invalid", "place.reach", "place.gridChanged", "courier.circle", "courier.noReceiver" };

        private static LoopbackHost loopback;

        /// <summary>Ends the session here as well: a failing nested coroutine never reaches the end of its test.</summary>
        [TearDown]
        public void End()
        {
            var miner = Object.FindFirstObjectByType<EarthMining>();
            if (miner && miner.Crew && (miner.Crew.Hosting || miner.Crew.IsGuest)) miner.Crew.StopSession();
            loopback?.Dispose();
            loopback = null;
            TestWorldDriver.End();
        }

        // ------------------------------------------------------------------ helpers

        private static IEnumerator Until(GuestProbe guest, System.Func<bool> condition, string what, float seconds = 15)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !condition() && Time.realtimeSinceStartup < end;)
            {
                guest.Tick();
                yield return null;
            }
            Assert.IsTrue(condition(), what + " (" + guest.Notice + ")");
        }

        private static IEnumerator Pump(GuestProbe guest, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                guest.Tick();
                yield return null;
            }
        }

        private static IEnumerator Join(EarthMining miner, GuestProbe guest)
        {
            guest.Join(Port);
            yield return Until(guest, () => guest.Ready, "the guest has the world");
        }

        private static Building Of(EarthMining miner, BuildingKind kind)
        {
            var ledger = miner.Buildings.Ledger;
            for (int i = 0; i < ledger.Count; i++) if (ledger[i].Kind == kind) return ledger[i];
            Assert.Fail("the test world has no " + kind);
            return null;
        }

        private static bool Same(int[] a, int[] b) => a != null && b != null && a.SequenceEqual(b);

        private static IEnumerator Open(GameDriver game, int id, string face)
        {
            Assert.IsTrue(game.Miner.OpenDevice(DeviceTarget.Building(id)), "the window opens");
            yield return null;
            yield return null;
            GameDriver.Require(face);
        }

        /// <summary>Opens the list of a setting row; its options are clicked by <see cref="CasingDropdown.OptionName"/>.</summary>
        private static IEnumerator OpenList(string row)
        {
            GameDriver.Click(row);
            yield return null;
        }

        private static void Option(int index) => GameDriver.Click(CasingDropdown.OptionName + index);

        /// <summary>Clicks the line of a material on the open page of check boxes.</summary>
        private static void Tick(MaterialId material)
        {
            for (int i = 0; GameDriver.Find(CasingPick.RowName + i) is GameObject row; i++)
            {
                if (GameDriver.TextOf(row, "Text") != material.Name()) continue;
                GameDriver.Click(row.name);
                return;
            }
            Assert.Fail(material + " is not on the page");
        }

        /// <summary>Number of the material's line in the store's list.</summary>
        private static int StoreRow(MaterialId material)
        {
            for (int i = 0; GameDriver.Find(StoragePart.MaterialPrefix + i) is GameObject row; i++)
                if (GameDriver.TextOf(row, "Name") == material.Name()) return i;
            Assert.Fail(material + " is not in the store's list");
            return -1;
        }

        /// <summary>
        /// One click, one change of rules. The ledger counts every change that is not a repetition; a face applies its
        /// change within the click, so nothing else can count in between.
        /// </summary>
        private static void Once(EarthMining miner, System.Action click, string what)
        {
            int before = miner.Buildings.Ledger.Revision;
            click();
            Assert.AreEqual(before + 1, miner.Buildings.Ledger.Revision, what + ": one change");
        }

        /// <summary>Ticks two materials on the open page: nothing changes before "apply", which then changes the rules once.</summary>
        private static IEnumerator PickTwo(EarthMining miner, Building building)
        {
            GameDriver.Require(CasingPick.PageName);
            var held = building.Config;
            int before = miner.Buildings.Ledger.Revision;
            Tick(First);
            yield return null;
            Tick(Second);
            yield return null;
            Assert.AreSame(held, building.Config, "ticks alone change nothing");
            Assert.AreEqual(before, miner.Buildings.Ledger.Revision);
            Once(miner, () => GameDriver.Click(CasingPick.ApplyName), "two ticks applied together");
            yield return null;
            Assert.IsNull(GameDriver.Find(CasingPick.PageName), "the page closes");
        }

        /// <summary>Where a guest stands at a building, and a place far out of reach of it.</summary>
        private static void Places(EarthMining miner, int id, out Vector3 beside, out Vector3 far, out Vector3 up)
        {
            beside = miner.Buildings.RootOf(id).position;
            up = (beside - miner.Planet.transform.position).normalized;
            far = beside + Vector3.Cross(up, Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward).normalized * 40;
        }

        // ------------------------------------------------------------------ what the windows set, a guest may send

        [UnityTest, Timeout(300000)]
        public IEnumerator Gw01_TheRulesOfTheSorterWindowPassTheHostFromAGuestBesideIt()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var sorter = Of(miner, BuildingKind.Sorter);
            int id = sorter.Id;
            var start = SorterRules.Default();
            Assert.IsTrue(miner.ConfigureSorter(id, start));

            yield return Open(game, id, SorterScreen.PartName);
            yield return OpenList(SorterScreen.MaterialPrefix + 1);
            Option(SorterScreen.MaterialsOption);
            yield return null;
            yield return PickTwo(miner, sorter);
            yield return OpenList(SorterScreen.PriorityRow);
            Once(miner, () => Option(1), "contract first");
            yield return null;
            Once(miner, () => GameDriver.Click(SorterScreen.WaitPrefix + 1), "the others wait");
            yield return null;
            Once(miner, () => GameDriver.Click(SorterScreen.RatePrefix + 1 + ":Mehr"), "limit per minute");

            var wanted = SorterRules.WithMaterial(SorterRules.WithMaterial(start, 1, First), 1, Second);
            wanted = SorterRules.WithRate(SorterRules.WithWaits(SorterRules.WithContractFirst(wanted, true), 1, true), 1, StorageRules.RateSteps[1]);
            var recorded = (int[])sorter.Config.Clone();
            CollectionAssert.AreEqual(wanted, recorded, "the window set what was clicked");
            miner.CloseMenu();
            Assert.IsTrue(miner.ConfigureSorter(id, start));
            CollectionAssert.AreEqual(start, sorter.Config);

            miner.Crew.Host(Port);
            Assert.IsTrue(miner.Crew.Hosting);
            using (var guest = new GuestProbe(miner.Planet, "fenster-probe", miner.Beams.Settings))
            {
                yield return Join(miner, guest);
                Places(miner, id, out var beside, out var far, out var up);
                string text = SorterConfigText.Format(recorded);
                guest.SendText("building_sorter", id, text, far, up);
                yield return Until(guest, () => guest.Notice == "place.reach", "a sorter is set only from beside it");
                CollectionAssert.AreEqual(start, sorter.Config, "refused: nothing changes");

                guest.SendText("building_sorter", id, text, beside, up);
                yield return Until(guest, () => Same(recorded, sorter.Config), "the host takes the rules of the window");
                yield return Until(guest, () => guest.Notice == "sorter.changed", "and says so instead of refusing");
            }
            miner.Crew.StopSession();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Gw02_TheRulesOfTheStoreWindowPassTheHostFromAnywhere()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var store = Of(miner, BuildingKind.GreatStore);
            int id = store.Id;
            var start = StorageRules.Default();
            Assert.IsTrue(miner.ConfigureStorage(id, start));

            yield return Open(game, id, StoragePart.PartName);
            GameDriver.Click(StoragePart.PagePrefix + StoragePart.MaterialPage);
            yield return null;
            int iron = StoreRow(First), copper = StoreRow(Second);
            Once(miner, () => GameDriver.Click(StoragePart.MinPrefix + iron + ":Mehr"), "minimum");
            yield return null;
            Once(miner, () => GameDriver.Click(StoragePart.MaxPrefix + iron + ":Mehr"), "maximum");
            yield return null;
            Once(miner, () => GameDriver.Click(StoragePart.MaxPrefix + iron + ":Mehr"), "maximum again");
            yield return null;
            Once(miner, () => GameDriver.Click(StoragePart.MaterialPrefix + copper), "a material is closed");
            yield return null;
            GameDriver.Click(StoragePart.PagePrefix + StoragePart.PortPage);
            yield return null;
            string outlet = StoragePart.OutletPrefix + 0;
            yield return OpenList(outlet + ":Art");
            Once(miner, () => Option((int)OutletMode.Overflow), "mode of an outlet");
            yield return null;
            Once(miner, () => GameDriver.Click(outlet + ":Rate:Mehr"), "limit of an outlet");

            var wanted = StorageRules.WithMax(StorageRules.WithMin(start, First, StorageRules.StockSteps[1]), First, StorageRules.StockSteps[2]);
            wanted = StorageRules.WithOutlet(StorageRules.WithAllowed(wanted, Second, false), 0, OutletMode.Overflow, 1, StorageRules.RateSteps[1], 0);
            var recorded = (int[])store.Config.Clone();
            CollectionAssert.AreEqual(wanted, recorded, "the window set what was clicked");
            miner.CloseMenu();
            Assert.IsTrue(miner.ConfigureStorage(id, start));
            CollectionAssert.AreEqual(start, store.Config);

            miner.Crew.Host(Port);
            Assert.IsTrue(miner.Crew.Hosting);
            using (var guest = new GuestProbe(miner.Planet, "fenster-probe", miner.Beams.Settings))
            {
                yield return Join(miner, guest);
                Places(miner, id, out _, out var far, out var up);
                // The host is silent when it takes the rules of a store, and a store needs nobody beside it.
                guest.SendText("building_config", id, BuildingConfigText.Format(recorded), far, up);
                yield return Until(guest, () => Same(recorded, store.Config), "the host takes the rules of the window");
                yield return Pump(guest, .5f);
                CollectionAssert.DoesNotContain(Refusals, guest.Notice, "no refusal");

                guest.SendText("building_config", id, BuildingConfigText.Format(StorageRules.WithOnly(recorded, MaterialId.Stone)), far, up);
                yield return Until(guest, () => guest.Notice == "place.invalid", "the rule of a silo is refused here");
                CollectionAssert.AreEqual(recorded, store.Config, "refused: nothing changes");
            }
            miner.Crew.StopSession();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Gw03_TheRouteOfTheDroneSenderWindowPassesTheHostFromAnywhere()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var ledger = miner.Buildings.Ledger;
            var sender = Of(miner, BuildingKind.DroneSender);
            int id = sender.Id;
            var start = CourierRules.Default();
            Assert.IsTrue(miner.ConfigureCourier(id, start));
            // The list names the receivers in the order of the ledger; entry 0 takes the route away.
            int receiver = 0, entry = 0;
            for (int i = 0, n = 0; i < ledger.Count && receiver == 0; i++)
            {
                if (ledger[i].Kind != BuildingKind.DroneReceiver) continue;
                n++;
                if (miner.Beams.RouteMakesCircle(id, ledger[i].Id)) continue;
                receiver = ledger[i].Id;
                entry = n;
            }
            Assert.Greater(receiver, 0, "precondition: a receiver that does not lead back into the sender");
            Assert.LessOrEqual(entry, CourierRules.ReceiverLimit, "precondition: it is in the list");

            yield return Open(game, id, CourierScreen.PartName);
            yield return OpenList("CourierReceiver");
            Once(miner, () => Option(entry), "receiver");
            yield return null;
            GameDriver.Click("CourierMaterial");
            yield return null;
            yield return PickTwo(miner, sender);
            yield return OpenList("CourierStart");
            Once(miner, () => Option((int)CourierStart.MinLoad), "start");
            yield return null;
            int threshold = CourierRules.Threshold(sender.Config);
            Once(miner, () => GameDriver.Click("CourierThreshold:Mehr"), "least load");
            yield return null;
            Once(miner, () => GameDriver.Click(BuildingScreen.SwitchButton), "the window's own switch");

            var wanted = CourierRules.With(start, CourierRules.TargetField, receiver);
            wanted = CourierRules.With(wanted, CourierRules.MaskField, SorterRules.Bit(First) | SorterRules.Bit(Second));
            wanted = CourierRules.With(wanted, CourierRules.StartField, (int)CourierStart.MinLoad);
            wanted = CourierRules.With(wanted, CourierRules.ThresholdField, threshold + 5);
            wanted = CourierRules.With(wanted, CourierRules.EnabledField, 0);
            var recorded = (int[])sender.Config.Clone();
            CollectionAssert.AreEqual(wanted, recorded, "the window set what was clicked");
            miner.CloseMenu();
            Assert.IsTrue(miner.ConfigureCourier(id, start));
            CollectionAssert.AreEqual(start, sender.Config);

            miner.Crew.Host(Port);
            Assert.IsTrue(miner.Crew.Hosting);
            using (var guest = new GuestProbe(miner.Planet, "fenster-probe", miner.Beams.Settings))
            {
                yield return Join(miner, guest);
                Places(miner, id, out _, out var far, out var up);
                // Too large a number is no valid text: the host drops it without a word.
                guest.SendText("building_courier", id,
                    CourierRules.Format(CourierRules.With(recorded, CourierRules.ThresholdField, CourierRules.MaxThreshold + 1)), far, up);
                yield return Pump(guest, 1);
                CollectionAssert.AreEqual(start, sender.Config, "out of range: nothing changes");

                guest.SendText("building_courier", id, CourierRules.Format(recorded), far, up);
                yield return Until(guest, () => Same(recorded, sender.Config), "the host takes the route of the window");
                yield return Until(guest, () => guest.Notice == "courier.changed", "and says so instead of refusing");
            }
            miner.Crew.StopSession();
        }

        // ------------------------------------------------------------------ the host's window while a guest changes rules

        [UnityTest, Timeout(300000)]
        public IEnumerator Gw04_AnOpenStoreWindowOfTheHostShowsWhatAGuestSet()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var store = Of(miner, BuildingKind.GreatStore);
            int id = store.Id, min = 1000;
            Assert.IsTrue(miner.ConfigureStorage(id, StorageRules.Default()));
            miner.Crew.Host(Port);
            Assert.IsTrue(miner.Crew.Hosting);
            using (var guest = new GuestProbe(miner.Planet, "fenster-probe", miner.Beams.Settings))
            {
                yield return Join(miner, guest);
                yield return Open(game, id, StoragePart.PartName);
                GameDriver.Click(StoragePart.PagePrefix + StoragePart.MaterialPage);
                yield return null;
                string stepper = StoragePart.MinPrefix + StoreRow(First);
                string Shown() => GameDriver.TextOf(GameDriver.Require(stepper), "Wert");
                Assert.AreEqual(Localization.Text("storage.none"), Shown(), "no minimum yet");

                Places(miner, id, out _, out var far, out var up);
                var rules = StorageRules.WithAllowed(StorageRules.WithMin(store.Config, First, min), Second, false);
                guest.SendText("building_config", id, BuildingConfigText.Format(rules), far, up);
                yield return Until(guest, () => Same(rules, store.Config), "the guest's rule arrives");
                yield return Until(guest, () => Shown() == Localization.Format("rules.number", min), "the open window shows it", 3);

                // The next click of the host builds on the guest's rules, not on those the window opened with.
                GameDriver.Click(stepper + ":Mehr");
                CollectionAssert.AreEqual(StorageRules.WithMin(rules, First, StorageRules.StepOf(StorageRules.StockSteps, min, 1)), store.Config);
            }
            miner.CloseMenu();
            miner.Crew.StopSession();
        }

        // ------------------------------------------------------------------ the windows of a real guest

        /// <summary>The part of a crew packet these tests read or write (the names are the network format).</summary>
        [System.Serializable]
        private sealed class Packet
        {
            public string kind, world, id, name, text;
            public int version, choice;
        }

        /// <summary>
        /// A host that is only a link: it answers a hello with a world recorded before and keeps every building request that
        /// arrives. It decides nothing, so the game of this process can be the guest and its requests can be counted.
        /// </summary>
        private sealed class LoopbackHost : System.IDisposable
        {
            private readonly TcpCrewTransport link = new TcpCrewTransport();
            public readonly List<Packet> Requests = new List<Packet>();

            public LoopbackHost(int port, List<string> world)
            {
                link.Received += (peer, json) =>
                {
                    var packet = JsonUtility.FromJson<Packet>(json);
                    if (packet.kind == "hello") foreach (string part in world) link.Send(peer, part);
                    else if (packet.kind.StartsWith("building_", System.StringComparison.Ordinal)) Requests.Add(packet);
                };
                link.Host(port);
            }

            public void Tick() => link.Tick(Time.unscaledTime);
            public void Dispose() => link.Dispose();
        }

        /// <summary>Hosts for a moment and keeps what a joining guest gets: the terrain packets and the world packet.</summary>
        private static IEnumerator RecordWorld(EarthMining miner, List<string> world)
        {
            miner.Crew.Host(Port);
            Assert.IsTrue(miner.Crew.Hosting);
            bool whole = false, greeted = false;
            using (var link = new TcpCrewTransport())
            {
                link.Received += (_, json) =>
                {
                    string kind = JsonUtility.FromJson<Packet>(json).kind;
                    if (whole || (kind != "terrain" && kind != "world")) return;
                    world.Add(json);
                    whole = kind == "world";
                };
                link.Join("127.0.0.1", Port, Time.unscaledTime);
                for (float end = Time.realtimeSinceStartup + 20; !whole && Time.realtimeSinceStartup < end;)
                {
                    link.Tick(Time.unscaledTime);
                    if (!greeted && link.Joined)
                    {
                        greeted = true;
                        link.Send(CrewPeers.HostPeer, JsonUtility.ToJson(new Packet
                        {
                            kind = "hello", world = miner.Planet.WorldKey, version = ExpeditionSnapshot.CurrentVersion, id = "fenster-gast", name = "Gast"
                        }));
                    }
                    yield return null;
                }
            }
            miner.Crew.StopSession();
            Assert.IsTrue(whole, "the world is recorded");
        }

        private static IEnumerator Pump(float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                loopback.Tick();
                yield return null;
            }
        }

        /// <summary>Exactly one new request arrived, and the host's own check would take its text.</summary>
        private static IEnumerator OneRequest(int before, string kind, Building building, int[] rules, string what)
        {
            // Long enough for a second request to show up as well.
            yield return Pump(.5f);
            Assert.AreEqual(before + 1, loopback.Requests.Count, what + ": one request");
            var sent = loopback.Requests[before];
            Assert.AreEqual(kind, sent.kind);
            Assert.AreEqual(building.Id, sent.choice);
            var read = kind == "building_sorter" ? SorterConfigText.Parse(sent.text) : kind == "building_courier" ? CourierRules.Parse(sent.text)
                : BuildingConfigText.Parse(sent.text);
            CollectionAssert.AreEqual(rules, read, what);
            Assert.IsTrue(BuildingLedger.ValidConfig(building.Kind, read), what + ": valid for the host");
        }

        /// <summary>
        /// This game is the guest here: its windows ask the host, once for every "apply", change nothing themselves and build
        /// the next request on the one that is still open.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Gw05_AGuestsWindowAsksOnceForAllTicks()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            int sorterId = Of(miner, BuildingKind.Sorter).Id, storeId = Of(miner, BuildingKind.GreatStore).Id, senderId = Of(miner, BuildingKind.DroneSender).Id;
            Assert.IsTrue(miner.ConfigureSorter(sorterId, SorterRules.Default()));
            Assert.IsTrue(miner.ConfigureStorage(storeId, StorageRules.Default()));
            Assert.IsTrue(miner.ConfigureCourier(senderId, CourierRules.Default()));

            var world = new List<string>();
            yield return RecordWorld(miner, world);
            loopback = new LoopbackHost(LoopbackPort, world);
            miner.Crew.Join("127.0.0.1", LoopbackPort);
            for (float end = Time.realtimeSinceStartup + 30; !miner.Crew.Paired && Time.realtimeSinceStartup < end;)
            {
                loopback.Tick();
                yield return null;
            }
            Assert.IsTrue(miner.Crew.IsGuest && miner.Crew.Paired, "this game is the guest: " + miner.Crew.Status);
            yield return Pump(.5f);
            // Joining replaced the objects of the ledger, the ids stayed.
            var ledger = miner.Buildings.Ledger;
            Building sorter = ledger.Find(sorterId), store = ledger.Find(storeId), sender = ledger.Find(senderId);
            var requests = loopback.Requests;

            yield return Open(game, sorterId, SorterScreen.PartName);
            yield return OpenList(SorterScreen.MaterialPrefix + 1);
            Option(SorterScreen.MaterialsOption);
            yield return null;
            Tick(First);
            Tick(Second);
            yield return Pump(.3f);
            Assert.IsEmpty(requests, "ticks alone ask nothing");
            var named = SorterRules.WithMaterial(SorterRules.WithMaterial(sorter.Config, 1, First), 1, Second);
            GameDriver.Click(CasingPick.ApplyName);
            CollectionAssert.AreEqual(named, miner.ShownConfig(sorterId), "the window follows the click at once");
            CollectionAssert.AreEqual(SorterRules.Default(), SorterRules.OrDefault(sorter.Config), "the rules themselves are the host's");
            yield return OneRequest(0, "building_sorter", sorter, named, "materials of the sorter");
            // No answer yet: the next click must not take the materials back.
            GameDriver.Click(SorterScreen.RatePrefix + 1 + ":Mehr");
            yield return OneRequest(1, "building_sorter", sorter, SorterRules.WithRate(named, 1, StorageRules.RateSteps[1]), "limit on top of the materials");

            requests.Clear();
            yield return Open(game, senderId, CourierScreen.PartName);
            GameDriver.Click("CourierMaterial");
            yield return null;
            Tick(First);
            Tick(Second);
            yield return Pump(.3f);
            Assert.IsEmpty(requests, "ticks alone ask nothing");
            var route = CourierRules.With(sender.Config, CourierRules.MaskField, SorterRules.Bit(First) | SorterRules.Bit(Second));
            GameDriver.Click(CasingPick.ApplyName);
            yield return OneRequest(0, "building_courier", sender, route, "materials of the sender");
            GameDriver.Click(BuildingScreen.SwitchButton);
            yield return OneRequest(1, "building_courier", sender, CourierRules.With(route, CourierRules.EnabledField, 0), "switched off on top of the materials");

            requests.Clear();
            yield return Open(game, storeId, StoragePart.PartName);
            GameDriver.Click(StoragePart.PagePrefix + StoragePart.MaterialPage);
            yield return null;
            GameDriver.Click(StoragePart.MinPrefix + StoreRow(First) + ":Mehr");
            yield return OneRequest(0, "building_config", store, StorageRules.WithMin(store.Config, First, StorageRules.StockSteps[1]), "minimum of the store");
            miner.CloseMenu();
        }
    }
}
