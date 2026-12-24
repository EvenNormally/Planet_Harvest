using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Link states, fair supply, courier loops, sorter outlets and merger saves (ENTSCHEIDUNGEN.md #243).</summary>
    public class BeamLinkStateTests
    {
        private static BeamLinkState State(bool known = true, float distance = 5, bool stopped = false, bool target = true,
            bool holds = true, bool taken = true, bool full = false) =>
            BeamLinks.State(known, distance, 12, stopped, target, holds, taken, full);

        [Test]
        public void AnEmptySourceIsWaitingNotBroken()
        {
            Assert.AreEqual(BeamLinkState.Empty, State(holds: false, taken: false));
            Assert.IsTrue(BeamLinks.Healthy(BeamLinkState.Empty));
            Assert.AreEqual(BeamLinkState.Flowing, State());
        }

        [Test]
        public void EveryFaultHasItsOwnState()
        {
            Assert.AreEqual(BeamLinkState.Missing, State(known: false, distance: 99));
            Assert.AreEqual(BeamLinkState.TooFar, State(distance: 12.1f, stopped: true));
            Assert.AreEqual(BeamLinkState.Stopped, State(stopped: true, target: false));
            Assert.AreEqual(BeamLinkState.NoTarget, State(target: false, holds: false));
            Assert.AreEqual(BeamLinkState.Refused, State(taken: false));
            Assert.AreEqual(BeamLinkState.Full, State(full: true));
            foreach (BeamLinkState state in System.Enum.GetValues(typeof(BeamLinkState)))
                Assert.AreNotEqual("link.state." + (int)state, UI.Localization.Text("link.state." + (int)state), state.ToString());
        }

        [Test]
        public void ChainsAtOneSourceTakeTurns()
        {
            var served = new List<long> { 0, 0, 0 };
            var order = new List<int>();
            var first = new int[3];
            for (int step = 1; step <= 30; step++)
            {
                BeamLinks.ServeOrder(served, order);
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, order);
                // The source only ever has enough for the chain served first.
                served[order[0]] = step;
                first[order[0]]++;
            }
            CollectionAssert.AreEqual(new[] { 10, 10, 10 }, first);
        }

        private sealed class Routed : IBeamLinkGraph
        {
            public int LineCount => 1;
            public int TargetBuilding(int line) => 2;
            public int FeederCount(int line) => 1;
            public BeamLinkRef Feeder(int line, int index) => new BeamLinkRef(BeamDevice.Building, 1);
            public int RouteCount => 1;
            public void Route(int index, out int from, out int to) { from = 2; to = 3; }
        }

        [Test]
        public void ACourierRouteCountsAsConnection()
        {
            // 1 → chain → sender 2 → drones → receiver 3.
            var graph = new Routed();
            Assert.IsTrue(BeamLinks.Reaches(graph, 1, 3));
            Assert.IsTrue(BeamLinks.Reaches(graph, 2, 3));
            Assert.IsFalse(BeamLinks.Reaches(graph, 3, 1));
        }

        [Test]
        public void ASorterOutletFollowsTheChainItFills()
        {
            long small = SorterSplit.StepFor(BeamTiers.HopperVolume(0, 24 * HarvestInventory.CubicMetre), false);
            long big = SorterSplit.StepFor(BeamTiers.HopperVolume(BeamTiers.MkIV, 24 * HarvestInventory.CubicMetre), false);
            Assert.GreaterOrEqual(small, SorterSplit.Step);
            Assert.Greater(big, small);
            Assert.AreEqual(long.MaxValue, SorterSplit.StepFor(0, true));
        }

        [Test]
        public void AnOutletWithoutAChainIsNamed()
        {
            // A filters iron, the rest goes to B.
            var config = new int[SorterRules.Outlets * SorterRules.Fields];
            config[0] = (int)SorterMode.Filter; config[1] = SorterRules.Bit(MaterialId.IronOre); config[2] = 1;
            config[SorterRules.Fields] = (int)SorterMode.Rest; config[SorterRules.Fields + 2] = 1;
            config[2 * SorterRules.Fields + 2] = 1;
            var buffer = new HarvestInventory(1000 * HarvestInventory.CubicMetre);
            Assert.AreEqual(-1, SorterRules.Stuck(config, buffer, 0, out _));
            buffer.TryAdd(MaterialId.IronOre, 5 * HarvestInventory.CubicMetre);
            Assert.AreEqual(0, SorterRules.Stuck(config, buffer, 2, out var material));
            Assert.AreEqual(MaterialId.IronOre, material);
            Assert.AreEqual(-1, SorterRules.Stuck(config, buffer, 1, out _));

            // Copper came in while the device was splitting; now A filters iron and nobody takes the rest.
            config[SorterRules.Fields] = (int)SorterMode.Off;
            buffer.TryAdd(MaterialId.CopperOre, 3 * HarvestInventory.CubicMetre);
            Assert.AreEqual(SorterRules.NoOutlet, SorterRules.Stuck(config, buffer, 7, out material), "linked or not: no outlet names it");
            Assert.AreEqual(MaterialId.CopperOre, material);
            Assert.AreEqual(0, SorterRules.Stuck(config, buffer, 0, out material), "an outlet without a chain is the first thing to fix");
            Assert.AreEqual(MaterialId.IronOre, material);
        }

        [Test]
        public void SeveralChainsIntoOneMergerAreAValidSave()
        {
            var settings = ScriptableObject.CreateInstance<BeamSettings>();
            try
            {
                var chain = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
                chain.AddSegment();
                BeamLineSnapshot Line(int endpoint) => new BeamLineSnapshot
                {
                    nodes = new[] { Vector3.up * 100, Vector3.up * 100 + Vector3.right * 5 }, yaws = new float[2], foundations = new float[2],
                    chain = chain.Capture(),
                    endpoint = endpoint, linked = true
                };
                var state = new BeamNetworkSnapshot { lines = new BeamLineSnapshot[BeamLinks.MaxInputs] };
                for (int i = 0; i < state.lines.Length; i++) state.lines[i] = Line(7);
                Assert.DoesNotThrow(() => BeamNetwork.Validate(state, settings, 150, 17));
                state.lines = new BeamLineSnapshot[BeamLinks.MaxInputs + 1];
                for (int i = 0; i < state.lines.Length; i++) state.lines[i] = Line(7);
                Assert.Throws<InvalidDataException>(() => BeamNetwork.Validate(state, settings, 150, 17));
            }
            finally { Object.DestroyImmediate(settings); }
        }
    }
}
