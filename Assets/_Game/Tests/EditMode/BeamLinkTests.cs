using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Logistics;

namespace PlanetHarvest.Tests
{
    /// <summary>Explicit beam connections (ENTSCHEIDUNGEN.md #233): feed rules, circles, saved feeders.</summary>
    public class BeamLinkTests
    {
        /// <summary>A network as plain lists: per line its feeders and the building it ends at (0 = port / none).</summary>
        private sealed class Graph : IBeamLinkGraph
        {
            public readonly List<List<BeamLinkRef>> Feeders = new List<List<BeamLinkRef>>();
            public readonly List<int> Targets = new List<int>();

            public int Add(int target, params int[] sourceBuildings)
            {
                var feeders = new List<BeamLinkRef>();
                foreach (int id in sourceBuildings) feeders.Add(new BeamLinkRef(BeamDevice.Building, id));
                Feeders.Add(feeders);
                Targets.Add(target);
                return Targets.Count - 1;
            }

            public int LineCount => Targets.Count;
            public int TargetBuilding(int line) => Targets[line];
            public int FeederCount(int line) => Feeders[line].Count;
            public BeamLinkRef Feeder(int line, int index) => Feeders[line][index];
        }

        [Test]
        public void FeedProblemFollowsTheDocumentedOrder()
        {
            Assert.AreEqual("link.noSource", BeamLinks.FeedProblem(false, true, 99, true, 99, 1, true));
            Assert.AreEqual("link.already", BeamLinks.FeedProblem(true, true, 0, false, 1, 10, false));
            Assert.AreEqual("link.maxFeeders", BeamLinks.FeedProblem(true, false, BeamLinks.MaxFeeders, false, 1, 10, false));
            Assert.AreEqual("link.ownTarget", BeamLinks.FeedProblem(true, false, 0, true, 1, 10, false));
            Assert.AreEqual("link.tooFar", BeamLinks.FeedProblem(true, false, 0, false, 10.01f, 10, false));
            Assert.AreEqual("link.tooFar", BeamLinks.FeedProblem(true, false, 0, false, float.PositiveInfinity, 10, false));
            Assert.AreEqual("link.circle", BeamLinks.FeedProblem(true, false, 0, false, 10, 10, true));
            Assert.IsNull(BeamLinks.FeedProblem(true, false, BeamLinks.MaxFeeders - 1, false, 10, 10, false));
        }

        [Test]
        public void AFunnelTakesNoNewSourceButKeepsItsOldOnes()
        {
            string Problem(bool known, bool already, float distance) =>
                BeamLinks.FeedProblem(known, already, already ? 1 : 0, false, distance, 10, false, funnel: true);
            Assert.AreEqual(BeamLinks.FunnelProblem, Problem(true, false, 1));
            Assert.AreEqual(BeamLinks.FunnelProblem, Problem(true, false, 99), "moving nearer would not help");
            Assert.AreEqual("link.already", Problem(true, true, 1), "a source of an older save stays linked");
            Assert.AreEqual("link.noSource", Problem(false, false, 1));
            Assert.AreNotEqual(BeamLinks.FunnelProblem, UI.Localization.Text(BeamLinks.FunnelProblem), "the reason has a text");
        }

        [Test]
        public void ReachesFollowsLinesOverBuildings()
        {
            var graph = new Graph();
            graph.Add(target: 2, 1);       // 1 → 2
            graph.Add(target: 3, 2);       // 2 → 3
            graph.Add(target: 0, 3);       // 3 → port
            graph.Add(target: 5, 4);       // 4 → 5 (separate)
            Assert.IsTrue(BeamLinks.Reaches(graph, 1, 3));
            Assert.IsTrue(BeamLinks.Reaches(graph, 2, 2), "a building reaches itself");
            Assert.IsFalse(BeamLinks.Reaches(graph, 3, 1), "lines only run forward");
            Assert.IsFalse(BeamLinks.Reaches(graph, 1, 5));
            Assert.IsFalse(BeamLinks.Reaches(graph, 0, 3), "ports and unknown ids end every path");
        }

        [Test]
        public void LinkingTheEndOfAChainBackIntoItsStartIsACircle()
        {
            var graph = new Graph();
            graph.Add(target: 2, 1);               // buffer 1 → merger 2
            int line = graph.Add(target: 1);       // a line that ends at buffer 1, no source yet
            Assert.IsTrue(BeamLinks.FeedMakesCircle(graph, line, new BeamLinkRef(BeamDevice.Building, 2)),
                "merger 2 would feed buffer 1, which already feeds merger 2");
            Assert.IsFalse(BeamLinks.FeedMakesCircle(graph, line, new BeamLinkRef(BeamDevice.Building, 7)));
            Assert.IsFalse(BeamLinks.FeedMakesCircle(graph, line, new BeamLinkRef(BeamDevice.RobotBox, 2)),
                "robot boxes have their own ids and never take a beam");
        }

        [Test]
        public void TargetThatAlreadyFeedsTheSourceIsACircle()
        {
            var graph = new Graph();
            graph.Add(target: 3, 2);               // 2 → 3
            int line = graph.Add(target: 0, 3);    // line fed by 3, no target yet
            Assert.IsTrue(BeamLinks.TargetMakesCircle(graph, line, 2), "2 feeds 3, 3 would feed 2");
            Assert.IsTrue(BeamLinks.TargetMakesCircle(graph, line, 3), "ending at its own source");
            Assert.IsFalse(BeamLinks.TargetMakesCircle(graph, line, 9));
        }

        [Test]
        public void SavedFeedersAreChecked()
        {
            Assert.IsTrue(BeamLinks.ValidFeeders(null), "older saves carry no feeders");
            Assert.IsTrue(BeamLinks.ValidFeeders(new BeamLinkRef[0]));
            var a = new BeamLinkRef(BeamDevice.Building, 4);
            var b = new BeamLinkRef(BeamDevice.Building, 4, 2);
            var c = new BeamLinkRef(BeamDevice.RobotBox, 4);
            Assert.IsTrue(BeamLinks.ValidFeeders(new[] { a, b, c }), "same id on another outlet or device is a different source");
            Assert.IsFalse(BeamLinks.ValidFeeders(new[] { a, a }), "twice");
            Assert.IsFalse(BeamLinks.ValidFeeders(new[] { new BeamLinkRef(BeamDevice.Building, 0) }), "id 0");
            Assert.IsFalse(BeamLinks.ValidFeeders(new[] { new BeamLinkRef(BeamDevice.Building, 1, BeamLinks.MaxOutlets) }), "outlet");
            Assert.IsFalse(BeamLinks.ValidFeeders(new[] { new BeamLinkRef { device = 9, id = 1 } }), "device");
            var many = new BeamLinkRef[BeamLinks.MaxFeeders + 1];
            for (int i = 0; i < many.Length; i++) many[i] = new BeamLinkRef(BeamDevice.Building, i + 1);
            Assert.IsFalse(BeamLinks.ValidFeeders(many), "too many");
        }

        [Test]
        public void LinkRefSurvivesJsonRoundTrip()
        {
            var line = new BeamLineSnapshot
            {
                feeders = new[] { new BeamLinkRef(BeamDevice.RobotBox, 12, 0), new BeamLinkRef(BeamDevice.Building, 3, 1) }, linked = true
            };
            var back = UnityEngine.JsonUtility.FromJson<BeamLineSnapshot>(UnityEngine.JsonUtility.ToJson(line));
            Assert.IsTrue(back.linked);
            Assert.AreEqual(2, back.feeders.Length);
            Assert.AreEqual(line.feeders[0], back.feeders[0]);
            Assert.AreEqual(line.feeders[1], back.feeders[1]);
        }

        [Test]
        public void ChainOfAnOlderSaveIsNotLinked()
        {
            var old = UnityEngine.JsonUtility.FromJson<BeamLineSnapshot>("{\"port\":3,\"endpoint\":0}");
            Assert.IsFalse(old.linked, "a save before version 24 adopts its sources in reach after loading");
            Assert.IsTrue(BeamLinks.ValidFeeders(old.feeders));
        }

        [Test]
        public void VersionTwentyThreeBecomesTwentyFourAndKeepsItsChainsForAdoption()
        {
            var state = new PlanetHarvest.Core.ExpeditionSnapshot
            {
                version = 23,
                host = new PlanetHarvest.Core.MinerSnapshot(),
                logistics = new BeamNetworkSnapshot
                {
                    lines = new[] { new BeamLineSnapshot { nodes = new[] { UnityEngine.Vector3.one }, port = 3 } }
                }
            };
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, state.version);
            var line = state.logistics.lines[0];
            Assert.IsFalse(line.linked, "the chain links its sources in reach once loaded (BeamNetwork.AdoptLegacyFeeders)");
            Assert.AreEqual(3, line.port, "ports keep their numbers (the water port takes the water plot's index)");
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, state.version, "upgrading twice is a no-op");
        }
    }
}
