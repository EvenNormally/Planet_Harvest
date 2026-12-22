using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class BeamChainTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private sealed class CountingSink : IBeamSink
        {
            public readonly HarvestInventory Store = new HarvestInventory(1000 * Unit);
            public bool Open = true;
            public long Accept(HarvestInventory source, MaterialId material, long volume) =>
                Open ? source.TransferTo(Store, material, volume) : 0;
        }

        private static BeamChain Chain(int segments)
        {
            var chain = new BeamChain(6, 4, .5f);
            for (int i = 0; i < segments; i++) chain.AddSegment();
            return chain;
        }

        private static long Total(BeamChain chain, CountingSink sink) => chain.Hopper.Amount + chain.Lane.Amount + sink.Store.Amount;

        [Test]
        public void LumpsTravelSlotBySlotAndArriveWithoutLoss()
        {
            var chain = Chain(2);
            var sink = new CountingSink();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 3 * Unit));
            chain.Advance(.5f, sink);
            Assert.AreEqual(MaterialId.Stone, chain.Slot(0));
            Assert.IsTrue(chain.MovedIn(0));
            Assert.AreEqual(2 * Unit, chain.Hopper.Amount);
            Assert.AreEqual(Unit, chain.Lane.Amount);
            // Eight slots: the first lump needs eight steps to reach the head and one more to be delivered.
            chain.Advance(.5f * 7, sink);
            Assert.AreEqual(0, sink.Store.Amount);
            Assert.AreEqual(MaterialId.Stone, chain.Slot(7));
            chain.Advance(.5f, sink);
            Assert.AreEqual(Unit, sink.Store.Amount);
            chain.Advance(30, sink);
            Assert.AreEqual(3 * Unit, sink.Store.AmountOf(MaterialId.Stone));
            Assert.AreEqual(0, chain.Lane.Amount);
            Assert.AreEqual(3 * Unit, chain.Delivered);
        }

        [Test]
        public void ClosedTargetBacksUpTheWholeChainAndNothingIsLost()
        {
            var chain = Chain(1);
            var sink = new CountingSink { Open = false };
            chain.Hopper.TryAdd(MaterialId.Soil, 6 * Unit);
            chain.Advance(20, sink);
            Assert.IsTrue(chain.Blocked);
            Assert.AreEqual(4, chain.LumpCount, "Every slot is occupied, no lump overlaps another.");
            Assert.AreEqual(2 * Unit, chain.Hopper.Amount);
            Assert.AreEqual(6 * Unit, Total(chain, sink));
            sink.Open = true;
            chain.Advance(20, sink);
            Assert.IsFalse(chain.Blocked);
            Assert.AreEqual(6 * Unit, sink.Store.Amount);
            Assert.AreEqual(6 * Unit, Total(chain, sink));
        }

        [Test]
        public void UnconnectedChainHoldsLumpsAtTheLastMast()
        {
            var chain = Chain(1);
            chain.Hopper.TryAdd(MaterialId.Stone, Unit);
            chain.Advance(10, null);
            Assert.AreEqual(MaterialId.Stone, chain.Slot(3));
            Assert.IsTrue(chain.Blocked);
            Assert.AreEqual(Unit, chain.Lane.Amount);
        }

        [Test]
        public void SegmentsCanOnlyBeRemovedWhenEmpty()
        {
            var chain = Chain(2);
            var sink = new CountingSink { Open = false };
            chain.Hopper.TryAdd(MaterialId.Stone, Unit);
            chain.Advance(10, sink);
            Assert.IsFalse(chain.TryRemoveSegment(), "The lump waits in the last segment.");
            sink.Open = true;
            chain.Advance(.5f, sink);
            Assert.IsTrue(chain.TryRemoveSegment());
            Assert.IsTrue(chain.TryRemoveSegment());
            Assert.IsFalse(chain.TryRemoveSegment());
            Assert.AreEqual(0, chain.SlotCount);
        }

        [Test]
        public void SnapshotRoundtripRestoresSlotsHopperAndTimer()
        {
            var chain = Chain(2);
            chain.Hopper.TryAdd(MaterialId.Stone, 2 * Unit);
            chain.Hopper.TryAdd(MaterialId.Soil, 3 * Unit);
            chain.Advance(1.7f, null);
            var json = JsonUtility.ToJson(chain.Capture());
            var copy = Chain(0);
            copy.Restore(JsonUtility.FromJson<BeamChainSnapshot>(json));
            Assert.AreEqual(chain.SlotCount, copy.SlotCount);
            for (int i = 0; i < chain.SlotCount; i++) Assert.AreEqual(chain.Slot(i), copy.Slot(i));
            Assert.AreEqual(chain.Hopper.Amount, copy.Hopper.Amount);
            Assert.AreEqual(chain.Lane.Amount, copy.Lane.Amount);
            Assert.AreEqual(chain.StepProgress, copy.StepProgress, 1e-6);
            var state = chain.Capture();
            Assert.AreEqual(5 * Unit, BeamChain.Holding(state, MaterialId.Stone) + BeamChain.Holding(state, MaterialId.Soil));
            state.slots = new MaterialId[3];
            Assert.Throws<InvalidDataException>(() => copy.Restore(state));
        }

        [Test]
        public void ElevatorSinkFillsTheMatchingContainerAndBacksUpDuringFlight()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var sink = new PortSink(freight) { Material = MaterialId.IronOre };
            var chain = Chain(1);
            chain.Hopper.TryAdd(MaterialId.IronOre, 6 * Unit);
            // The iron container holds 4 m³: the fourth lump fills it, the load moves into the cabin and the container is free again.
            chain.Advance(.5f * 8, sink);
            Assert.AreEqual(MaterialId.IronOre, freight.Flying);
            Assert.AreEqual(4 * Unit, freight.CabinLoad);
            Assert.AreEqual(0, freight.Container(MaterialId.IronOre).Amount);
            chain.Advance(.5f * 2, sink);
            Assert.IsFalse(chain.Blocked, "The container takes lumps while the cabin is away.");
            Assert.AreEqual(6 * Unit, freight.InFlight + freight.Container(MaterialId.IronOre).Amount + chain.Lane.Amount + chain.Hopper.Amount);
            freight.Advance(2 * EarthFreight.LegSeconds);
            chain.Advance(10, sink);
            Assert.AreEqual(4 * Unit, freight.Delivered(MaterialId.IronOre));
            Assert.AreEqual(2 * Unit, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(0, chain.LumpCount);
        }

        [Test]
        public void PortSinkTakesOnlyItsOwnMaterialAndBooksEveryLumpOnce()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var stonePort = new PortSink(freight) { Material = MaterialId.Stone };
            var ironPort = new PortSink(freight) { Material = MaterialId.IronOre };
            var stoneChain = Chain(1);
            var ironChain = Chain(1);
            stoneChain.Hopper.TryAdd(MaterialId.Stone, 3 * Unit);
            ironChain.Hopper.TryAdd(MaterialId.IronOre, 2 * Unit);
            for (int i = 0; i < 40; i++)
            {
                stoneChain.Advance(.5f, stonePort);
                ironChain.Advance(.5f, ironPort);
            }
            Assert.AreEqual(3 * Unit, freight.Container(MaterialId.Stone).Amount);
            Assert.AreEqual(2 * Unit, freight.Container(MaterialId.IronOre).Amount);
            Assert.AreEqual(0, stoneChain.LumpCount + ironChain.LumpCount);
            // A foreign lump at a port is refused and waits (no loss, no double booking).
            var wrong = Chain(1);
            wrong.Hopper.TryAdd(MaterialId.Soil, Unit);
            for (int i = 0; i < 10; i++) wrong.Advance(.5f, stonePort);
            Assert.IsTrue(wrong.Blocked);
            Assert.AreEqual(Unit, wrong.Lane.Amount + wrong.Hopper.Amount);
            Assert.AreEqual(0, freight.Container(MaterialId.Soil).Amount);
        }

        [Test]
        public void MigratedChainTakesThePortOfItsSingleMaterialWhenInReach()
        {
            var program = TestFreight.Act1();
            var chain = Chain(2);
            chain.Hopper.TryAdd(MaterialId.Stone, 2 * Unit);
            var state = chain.Capture();
            int stonePort = program.IndexOf(MaterialId.Stone) + 1;
            Assert.AreEqual(stonePort, BeamNetwork.MigratedPort(state, program, port => true));
            Assert.AreEqual(0, BeamNetwork.MigratedPort(state, program, port => false), "Out of reach: stays unconnected");
            var mixed = Chain(2);
            mixed.Hopper.TryAdd(MaterialId.Stone, 2 * Unit);
            mixed.Hopper.TryAdd(MaterialId.Soil, Unit);
            Assert.AreEqual(0, BeamNetwork.MigratedPort(mixed.Capture(), program, port => true), "Mixed leftovers would block a port");
            Assert.AreEqual(0, BeamNetwork.MigratedPort(Chain(2).Capture(), program, port => true), "Empty chain: no guess");
        }

        [Test]
        public void VersionNineChainBecomesTheFirstLineOfVersionTen()
        {
            var chain = Chain(2);
            chain.Hopper.TryAdd(MaterialId.Stone, Unit);
            var state = new PlanetHarvest.Core.ExpeditionSnapshot
            {
                version = 9,
                logistics = new BeamNetworkSnapshot
                {
                    nodes = new[] { Vector3.one, Vector3.one * 2, Vector3.one * 3 }, yaws = new float[3], foundations = new float[3],
                    chain = chain.Capture()
                }
            };
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(1, state.logistics.lines.Length);
            Assert.AreEqual(3, state.logistics.lines[0].nodes.Length);
            Assert.AreEqual(-1, state.logistics.lines[0].port, "Assigned on load");
            Assert.AreEqual(0, state.logistics.active);
            Assert.IsEmpty(state.logistics.nodes);
            Assert.AreEqual(Unit, BeamNetwork.Holding(state.logistics, MaterialId.Stone), "Balance keeps the hopper content");
            // JSON round trip of the new layout.
            var copy = JsonUtility.FromJson<PlanetHarvest.Core.ExpeditionSnapshot>(JsonUtility.ToJson(state));
            Assert.AreEqual(3, copy.logistics.lines[0].nodes.Length);
            Assert.AreEqual(-1, copy.logistics.lines[0].port);
        }

        [Test]
        public void SnapshotValidationBoundsTheChainsOnOnePort()
        {
            var settings = ScriptableObject.CreateInstance<BeamSettings>();
            try
            {
                BeamLineSnapshot Line(int port) => new BeamLineSnapshot
                {
                    nodes = new[] { Vector3.one, Vector3.one * 2 }, yaws = new float[2], foundations = new float[2], port = port,
                    chain = Chain(1).Capture()
                };
                var ok = new BeamNetworkSnapshot { lines = new[] { Line(1), Line(2) }, active = -1 };
                BeamNetwork.Validate(ok, settings, 150, 17);
                // A port takes several chains at the higher logistics tiers (LogisticsTiers); one more than the best tier is broken.
                int most = LogisticsTiers.LinesPerPort(int.MaxValue);
                Assert.Greater(most, 1, "precondition");
                BeamNetworkSnapshot Crowded(int count)
                {
                    var state = new BeamNetworkSnapshot { lines = new BeamLineSnapshot[count], active = -1 };
                    for (int i = 0; i < count; i++) state.lines[i] = Line(2);
                    return state;
                }
                Assert.DoesNotThrow(() => BeamNetwork.Validate(Crowded(most), settings, 150, 17));
                Assert.Throws<InvalidDataException>(() => BeamNetwork.Validate(Crowded(most + 1), settings, 150, 17));
                var outside = new BeamNetworkSnapshot { lines = new[] { Line(30) }, active = -1 };
                Assert.Throws<InvalidDataException>(() => BeamNetwork.Validate(outside, settings, 150, 17));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void PortTakingAFractionShrinksTheLumpInsteadOfCountingItTwice()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(10 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 7 * Unit / 2));
            freight.Load(pack, MaterialId.IronOre);
            var sink = new PortSink(freight) { Material = MaterialId.IronOre };
            var chain = Chain(1);
            chain.Hopper.TryAdd(MaterialId.IronOre, 2 * Unit);
            long total = 11 * Unit / 2;
            chain.Advance(.5f * 5, sink);
            // The container had room for 0.5 m³, ran full and shipped; the other half stays in the head slot.
            Assert.AreEqual(Unit / 2, chain.SlotVolume(3));
            Assert.IsTrue(chain.Blocked);
            Assert.AreEqual(total, freight.Container(MaterialId.IronOre).Amount + freight.InFlight + chain.Lane.Amount + chain.Hopper.Amount);
            Assert.AreEqual(chain.Lane.Amount + chain.Hopper.Amount, BeamChain.Holding(chain.Capture(), MaterialId.IronOre));
            chain.Advance(10, sink);
            Assert.AreEqual(0, chain.Lane.Amount);
            Assert.AreEqual(0, chain.LumpCount);
            Assert.AreEqual(total, freight.Container(MaterialId.IronOre).Amount + freight.InFlight);
        }

        [Test]
        public void RestBelowOneCubicMetreLeavesTheHopper()
        {
            var chain = Chain(1);
            var sink = new CountingSink();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 2 * Unit + Unit * 4 / 10));
            chain.Advance(10, sink);
            Assert.AreEqual(0, chain.Hopper.Amount, "The 0.4 m³ rest is carried off as a small lump");
            Assert.AreEqual(2 * Unit + Unit * 4 / 10, sink.Store.Amount);
            Assert.AreEqual(0, chain.Lane.Amount);
        }
    }
}
