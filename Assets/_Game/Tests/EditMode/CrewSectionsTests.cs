using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Crew updates carry freight, vehicles, robots, water and backpacks only after a change. Whatever is left out, the guest
    /// must end up with exactly the state the host captured.
    /// </summary>
    public class CrewSectionsTests
    {
        private const int All = CrewSections.Freight | CrewSections.Vehicles | CrewSections.Fleet | CrewSections.Precision |
            CrewSections.Sweepers | CrewSections.Water | CrewSections.Licenses;

        /// <summary>A host state built anew for every update, like the running game captures it.</summary>
        private static ExpeditionSnapshot State(Action<ExpeditionSnapshot> change = null)
        {
            var state = new ExpeditionSnapshot
            {
                version = ExpeditionSnapshot.CurrentVersion, world = "test", removed = Array.Empty<Vector3Int>(),
                host = Miner(0, 5), guests = new[] { Miner(1, 7), Miner(2, 0) },
                freight = new EarthFreight(TestFreight.Act1()).Capture(),
                vehicles = new[] { new VehicleSnapshot { owned = true, position = new Vector3(1, 2, 3) }, new VehicleSnapshot() },
                fleet = new[] { new RobotSnapshot { id = 1, piece = 4, hopper = new long[HarvestInventory.MaterialSlots] } },
                precision = Array.Empty<RobotSnapshot>(), sweepers = Array.Empty<RobotSnapshot>(),
                waterWorks = new WaterWorksSnapshot { drawn = new long[] { 10, 0 } },
                licenses = Array.Empty<LicenseSnapshot>()
            };
            change?.Invoke(state);
            return state;
        }

        private static MinerSnapshot Miner(int seat, long stone)
        {
            var miner = new MinerSnapshot { seat = seat, id = "id" + seat, name = "Crew " + seat, online = true, consumables = new[] { 3, 0, 1 } };
            miner.amounts[(int)MaterialId.Stone] = stone;
            return miner;
        }

        private static ExpeditionSnapshot Copy(ExpeditionSnapshot state) => JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));

        /// <summary>Sends one update and checks what the guest applies against the host's whole state.</summary>
        private static int Send(CrewSectionsSent sent, CrewSectionsHeld held, Action<ExpeditionSnapshot> change, out int length)
        {
            string whole = JsonUtility.ToJson(Copy(State(change)));
            var update = State(change);
            int same = sent.Strip(update);
            length = JsonUtility.ToJson(update).Length;
            var received = Copy(update);
            held.Fill(received, same);
            Assert.AreEqual(whole, JsonUtility.ToJson(received), "the guest applies the host's whole state");
            return same;
        }

        [Test]
        public void OnlyWhatChangedTravelsAndTheGuestStaysExact()
        {
            var sent = new CrewSectionsSent();
            var held = new CrewSectionsHeld();
            int kits = CrewSections.Kit(0) | CrewSections.Kit(1) | CrewSections.Kit(2);
            Assert.AreEqual(0, Send(sent, held, null, out int first), "the first update is complete");
            Assert.AreEqual(All | kits, Send(sent, held, null, out int idle), "nothing changed");
            Assert.Less(idle, first);

            // Poses, places and hands travel without the backpack.
            Assert.AreEqual(All | kits, Send(sent, held, s => { s.guests[0].position = Vector3.up * 9; s.guests[0].act = 3; s.host.location = 1; }, out _));
            // One change after the other: only its own section is carried, once.
            Action<ExpeditionSnapshot> change = s => s.freight.credits = 77;
            Assert.AreEqual((All | kits) & ~CrewSections.Freight, Send(sent, held, change, out _));
            Assert.AreEqual(All | kits, Send(sent, held, change, out _));
            change += s => s.fleet[0].piece = 5;
            Assert.AreEqual((All | kits) & ~CrewSections.Fleet, Send(sent, held, change, out _));
            change += s => s.waterWorks.drawn[1] = 1;
            Assert.AreEqual((All | kits) & ~CrewSections.Water, Send(sent, held, change, out _));
            change += s => s.licenses = new[] { new LicenseSnapshot { line = "buffer", level = 1 } };
            Assert.AreEqual((All | kits) & ~CrewSections.Licenses, Send(sent, held, change, out _));
            change += s => s.vehicles[0].rider = 1;
            Assert.AreEqual((All | kits) & ~CrewSections.Vehicles, Send(sent, held, change, out _));
            change += s => s.guests[0].amounts[(int)MaterialId.Stone] = 0;
            Assert.AreEqual((All | kits) & ~CrewSections.Kit(1), Send(sent, held, change, out _));
            change += s => s.host.hotbarPins = new[] { "a", "" };
            Assert.AreEqual((All | kits) & ~CrewSections.Kit(0), Send(sent, held, change, out _));
        }

        [Test]
        public void AnEmptySectionIsNotAnUnchangedOne()
        {
            var sent = new CrewSectionsSent();
            var held = new CrewSectionsHeld();
            Send(sent, held, null, out _);
            Action<ExpeditionSnapshot> gone = s => s.fleet = Array.Empty<RobotSnapshot>();
            Assert.AreEqual(0, Send(sent, held, gone, out _) & CrewSections.Fleet, "the last robot left: that is a change");
            Assert.AreNotEqual(0, Send(sent, held, gone, out _) & CrewSections.Fleet);
        }

        [Test]
        public void AfterAJoinEverythingTravelsOnceMore()
        {
            var sent = new CrewSectionsSent();
            var held = new CrewSectionsHeld();
            Send(sent, held, null, out _);
            // The joining guest starts from the world packet; the shared baseline of the host starts over.
            var joined = new CrewSectionsHeld();
            joined.Fill(Copy(State()), 0);
            sent.Forget();
            Assert.AreEqual(0, Send(sent, joined, null, out _));
        }

        [Test]
        public void AGapWithoutAnEarlierCopyIsRefused()
        {
            var held = new CrewSectionsHeld();
            Assert.Throws<InvalidDataException>(() => held.Fill(Copy(State()), CrewSections.Freight));
            held.Fill(Copy(State()), 0);
            held.Fill(Copy(State()), CrewSections.Freight);
            held.Clear();
            Assert.Throws<InvalidDataException>(() => held.Fill(Copy(State()), CrewSections.Kit(1)), "nothing of the old world fills the new one");
        }

        [Test]
        public void TheGestureBitsAndTheAirborneBitDoNotTouch()
        {
            int gestures = 3 << ExpeditionCrew.ActGestureShift | 7 << ExpeditionCrew.ActCounterShift;
            Assert.AreEqual(0, ExpeditionCrew.ActAirborne & gestures);
            Assert.AreEqual(ExpeditionCrew.ActAirborne, ExpeditionCrew.ActMask & ExpeditionCrew.ActAirborne);
            Assert.AreEqual(gestures, ExpeditionCrew.ActMask & gestures);
            // Every flag has its own bit and passes the mask.
            int all = gestures;
            foreach (int bit in new[] { ExpeditionCrew.ActHolding, ExpeditionCrew.ActWorking, ExpeditionCrew.ActSwimming, ExpeditionCrew.ActRiding,
                         ExpeditionCrew.ActAirborne, ExpeditionCrew.ActAiming, ExpeditionCrew.ActToolOut, ExpeditionCrew.ActClimbing,
                         ExpeditionCrew.ActHanging })
            {
                Assert.AreEqual(0, all & bit, bit.ToString());
                all |= bit;
            }
            // The emote (#543): four bits of the held state and the two upper bits of the gesture, beside everything else.
            Assert.AreEqual(0, all & PlanetHarvest.Fun.EmoteCode.Bits & ~gestures, "the emote bits are free");
            all |= PlanetHarvest.Fun.EmoteCode.Bits;
            Assert.AreEqual(ExpeditionCrew.ActMask, all);
        }
    }
}
