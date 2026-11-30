using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Intake sorting, terminal shipping, cabin queue, auto shipping, unlocks, save v7 → v8, hotbar and yard ring.</summary>
    public class ShippingTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static HarvestInventory Pack(params (MaterialId material, int cubicMetres)[] contents)
        {
            var pack = new HarvestInventory(100 * Unit);
            foreach (var (material, amount) in contents) Assert.IsTrue(pack.TryAdd(material, amount * Unit));
            return pack;
        }

        [Test]
        public void UnloadSortsAMixedBackpackIntoItsContainersAndKeepsWhatDoesNotFit()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.SetAutoShip(MaterialId.Stone, false);
            var pack = Pack((MaterialId.Soil, 5), (MaterialId.Stone, 15), (MaterialId.IronOre, 2), (MaterialId.Regolith, 1));
            var result = freight.Unload(pack);
            Assert.AreEqual(5 * Unit, freight.Container(MaterialId.Soil).Amount);
            Assert.AreEqual(12 * Unit, freight.Container(MaterialId.Stone).Amount, "Stone container holds 12 m³.");
            Assert.AreEqual(2 * Unit, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(19 * Unit, result.Moved);
            Assert.AreEqual(3 * Unit, result.Left);
            Assert.AreEqual(MaterialId.Stone, result.Full);
            Assert.AreEqual(3 * Unit, pack.AmountOf(MaterialId.Stone), "The rest stays in the backpack.");
            Assert.AreEqual(Unit, pack.AmountOf(MaterialId.Regolith), "Not deliverable: untouched.");
            Assert.AreEqual(MaterialId.None, freight.Flying, "Auto shipping off: the full stone container waits.");
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre), "Iron in the backpack was discovered.");
        }

        [Test]
        public void FullContainerShipsItselfOnlyWithAutoShipping()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.IsTrue(freight.AutoShip(MaterialId.Soil), "Default: auto shipping on.");
            freight.Unload(Pack((MaterialId.Soil, 20)));
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            Assert.AreEqual(20 * Unit, freight.CabinLoad);
            Assert.AreEqual(0, freight.Container(MaterialId.Soil).Amount);

            var manual = new EarthFreight(TestFreight.Act1());
            manual.SetAutoShip(MaterialId.Soil, false);
            manual.Unload(Pack((MaterialId.Soil, 20)));
            Assert.AreEqual(MaterialId.None, manual.Flying);
            manual.SetAutoShip(MaterialId.Soil, true);
            Assert.AreEqual(MaterialId.Soil, manual.Flying, "Switching auto shipping on sends a full container at once.");
        }

        [Test]
        public void PartialShipmentNeedsOneCubicMetreAndPaysOnArrival()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(10 * Unit);
            pack.TryAdd(MaterialId.Stone, Unit / 2);
            freight.Unload(pack);
            Assert.IsFalse(freight.Ship(MaterialId.Stone), "Half a cubic metre is not worth a trip.");
            pack.TryAdd(MaterialId.Stone, 3 * Unit);
            freight.Unload(pack);
            Assert.IsTrue(freight.Ship(MaterialId.Stone));
            Assert.IsFalse(freight.Ship(MaterialId.Stone), "Container is empty after departure.");
            Assert.AreEqual(0, freight.Credits);
            freight.Advance(EarthFreight.LegSeconds);
            Assert.AreEqual(1, freight.Arrivals);
            Assert.AreEqual((MaterialId.Stone, 3 * Unit + Unit / 2, 8L), freight.LastArrival);
            Assert.AreEqual(8, freight.Credits);
            Assert.AreEqual(3 * Unit + Unit / 2, freight.Delivered(MaterialId.Stone));
        }

        [Test]
        public void QueueRunsTripsInOrderWithOneLoadPerTrip()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.Unload(Pack((MaterialId.Soil, 4), (MaterialId.Stone, 3), (MaterialId.IronOre, 2)));
            Assert.IsTrue(freight.Ship(MaterialId.Stone));
            Assert.IsTrue(freight.Ship(MaterialId.Soil));
            Assert.IsTrue(freight.Ship(MaterialId.IronOre));
            Assert.AreEqual(MaterialId.Stone, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.Soil, MaterialId.IronOre }, freight.Queue);
            Assert.IsFalse(freight.Ship(MaterialId.Soil), "Already queued.");
            Assert.AreEqual(2 * EarthFreight.LegSeconds, freight.TripRemaining, 1e-4f);
            freight.Advance(2 * EarthFreight.LegSeconds);
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.IronOre }, freight.Queue);
            freight.Advance(4 * EarthFreight.LegSeconds);
            Assert.AreEqual(MaterialId.None, freight.Flying);
            Assert.AreEqual(3, freight.Arrivals);
            Assert.AreEqual(9 * Unit, freight.TotalDelivered);
        }

        [Test]
        public void ContractShippingSendsOnlyWhatTheContractStillNeeds()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            freight.Unload(Pack((MaterialId.Soil, 6), (MaterialId.Stone, 4), (MaterialId.IronOre, 3)));
            Assert.AreEqual(2, freight.ShipContract(), "Landing contract: soil and stone, not iron.");
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.Stone }, freight.Queue);
            Assert.AreEqual(3 * Unit, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(14 * Unit, freight.NeededForContract(MaterialId.Soil), "20 needed, 6 in the cabin.");
            freight.Advance(20);
            Assert.AreEqual(0, freight.ShipContract(), "Nothing left in the needed containers.");
        }

        [Test]
        public void NoDoubleBookingAcrossUnloadShipAndArrival()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 23), (MaterialId.Stone, 12));
            long total = pack.Amount;
            freight.Unload(pack);
            freight.Unload(pack);
            freight.ShipContract();
            for (int i = 0; i < 20; i++)
            {
                long booked = pack.Amount + freight.AtDock + freight.InFlight + freight.TotalDelivered;
                Assert.AreEqual(total, booked, $"Balance step {i}");
                freight.Advance(.7f);
                freight.Unload(pack);
                freight.ShipContract();
            }
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(total, freight.TotalDelivered + freight.AtDock + freight.InFlight + pack.Amount);
        }

        [Test]
        public void UnlockStagesFollowTheContractsAndDiscovery()
        {
            var program = TestFreight.Act1();
            var freight = new EarthFreight(program);
            Assert.AreEqual(0, MaterialUnlocks.Stage(program, MaterialId.Soil));
            Assert.AreEqual(1, MaterialUnlocks.Stage(program, MaterialId.IronOre));
            Assert.AreEqual(3, MaterialUnlocks.Stage(program, MaterialId.Quartz));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Soil));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Stone));
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            Assert.AreEqual(2, freight.Unlocks.Count);
            // Stage: fulfilling the landing contract activates "Tragwerk", which asks for iron.
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            Assert.AreEqual(MaterialId.IronOre, freight.Unlocks.Latest);
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.CopperOre));
            // Discovery: quartz mined early gets its container at once.
            var pack = Pack((MaterialId.Quartz, 1));
            Assert.AreEqual(1, freight.Unlocks.Discover(pack));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Quartz));
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.CopperOre));
            Assert.Throws<System.ArgumentException>(() => freight.Unlocks.Restore(1 << (int)MaterialId.Gold), "Not in the program.");
        }

        [Test]
        public void VersionSevenSaveMigratesCabinQueueAndUnlocks()
        {
            var program = TestFreight.Act1();
            var state = new ExpeditionSnapshot
            {
                version = 7,
                host = new MinerSnapshot { amounts = new long[HarvestInventory.MaterialSlots] },
                guest = new MinerSnapshot { amounts = new long[HarvestInventory.MaterialSlots] },
                freight = new FreightSnapshot
                {
                    deliveredByMaterial = new long[HarvestInventory.MaterialSlots], loadsByMaterial = new long[HarvestInventory.MaterialSlots],
                    flying = MaterialId.Stone, returning = false, progress = .4f, credits = 5
                }
            };
            state.freight.loadsByMaterial[(int)MaterialId.Stone] = 12 * Unit;
            state.freight.loadsByMaterial[(int)MaterialId.Soil] = 3 * Unit;
            state.guest.amounts[(int)MaterialId.CopperOre] = Unit;
            state.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(12 * Unit, state.freight.cabinLoad, "The flying container load moves into the cabin.");
            Assert.AreEqual(0, state.freight.loadsByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(3 * Unit, state.freight.loadsByMaterial[(int)MaterialId.Soil]);
            Assert.IsEmpty(state.freight.queue);
            Assert.AreEqual(0, state.freight.manualShipping, "Auto shipping on everywhere.");
            var freight = new EarthFreight(program);
            freight.Restore(state.freight);
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Soil));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.Stone));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.CopperOre), "In a backpack: unlocked.");
            Assert.IsFalse(freight.Unlocks.IsUnlocked(MaterialId.Quartz));
            Assert.IsTrue(freight.AutoShip(MaterialId.Stone));
            freight.Advance(EarthFreight.LegSeconds);
            Assert.AreEqual(12 * Unit, freight.Delivered(MaterialId.Stone), "The migrated cabin load arrives once.");
            Assert.AreEqual(5 + 30, freight.Credits);
            // Round trip of the new fields.
            freight.SetAutoShip(MaterialId.Soil, false);
            freight.Ship(MaterialId.Soil);
            var copy = new EarthFreight(program);
            copy.Restore(JsonUtility.FromJson<FreightSnapshot>(JsonUtility.ToJson(freight.Capture())));
            Assert.IsFalse(copy.AutoShip(MaterialId.Soil));
            CollectionAssert.AreEqual(freight.Queue, copy.Queue);
            Assert.AreEqual(freight.Unlocks.Mask, copy.Unlocks.Mask);
            Assert.AreEqual(freight.Arrivals, copy.Arrivals);
        }

        [Test]
        public void HotbarHoldsToolsScannerAndBuildingsButNeverMaterials()
        {
            var tools = new MiningTools();
            var entries = new List<HotbarEntry>();
            foreach (bool scanner in new[] { false, true })
            foreach (bool beam in new[] { false, true })
            foreach (bool robot in new[] { false, true })
            for (int owned = 1; owned <= MiningTools.AllOwned; owned += 2)
            {
                tools.Restore(owned, MiningTool.Pick);
                Hotbar.Compose(tools, scanner, beam, robot, entries);
                Assert.LessOrEqual(entries.Count, Hotbar.MaxSlots);
                Assert.AreEqual(HotbarKind.Tool, entries[0].Kind, "Slot 1 is always the starting tool.");
                int buildings = 0;
                foreach (var entry in entries)
                {
                    Assert.IsTrue(entry.Kind == HotbarKind.Tool || entry.Kind == HotbarKind.Scanner || entry.Kind == HotbarKind.Building);
                    if (entry.Kind == HotbarKind.Tool) Assert.IsTrue(tools.Owns(entry.Tool));
                    if (entry.Kind == HotbarKind.Building) buildings++;
                }
                Assert.AreEqual((beam ? 1 : 0) + (robot ? 1 : 0), buildings, "Locked buildings are not shown.");
            }
            tools.Restore(MiningTools.AllOwned, MiningTool.Drill);
            Hotbar.Compose(tools, true, true, true, entries);
            Assert.AreEqual(9, entries.Count);
            Assert.AreEqual(BuildChoice.Robot, entries[8].Building);
        }

        [Test]
        public void YardRingKeepsWalkwayGapsAndLanes()
        {
            var openings = new[]
            {
                new ElevatorYardLayout.Opening(0, 2.1f), new ElevatorYardLayout.Opening(180, 2.45f),
                new ElevatorYardLayout.Opening(90, 0, ElevatorYardLayout.Lane * .5f)
            };
            var size = new Vector2(1.6f, 1.5f);
            var layout = ElevatorYardLayout.Solve(7.7f, size, 12, openings);
            Assert.AreEqual(12, layout.Angles.Length);
            float inner = layout.Radius - size.y / 2;
            Assert.GreaterOrEqual(inner - 7.7f, ElevatorYardLayout.Walkway - 1e-3f, "Walkway between platform and ring.");
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = layout.Position(i);
                for (int j = 0; j < i; j++)
                {
                    float centre = Vector3.Distance(p, layout.Position(j));
                    // Inner corners are closer than centres: scale the centre distance to the inner radius.
                    Assert.GreaterOrEqual(centre * inner / layout.Radius - size.x, ElevatorYardLayout.Gap - 1e-2f, $"Gap {i}/{j}");
                }
                foreach (var opening in openings)
                {
                    // Container sides keep the opening's half width plus the lane free.
                    Vector3 axis = Quaternion.Euler(0, opening.Angle, 0) * Vector3.forward;
                    if (Vector3.Dot(p, axis) <= 0) continue;
                    float lateral = Vector3.Cross(axis, p).magnitude;
                    Assert.GreaterOrEqual(lateral - size.x / 2, opening.HalfWidth + opening.Clearance - .05f, $"Lane {opening.Angle} slot {i}");
                }
            }
            // Deterministic: host and guest compute the same ring.
            CollectionAssert.AreEqual(layout.Angles, ElevatorYardLayout.Solve(7.7f, size, 12, openings).Angles);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0, layout.Angles[0])), Mathf.Abs(Mathf.DeltaAngle(0, layout.Angles[11])),
                "The first reserved slots are next to the bridge.");
        }
    }
}
