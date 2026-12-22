using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.TestWorld;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Junction masts on real ground (ENTSCHEIDUNGEN.md #292): the long chain of station 42 gets a branch that joins it
    /// again further on, while it carries material. Nothing is lost, the state survives a round trip, the window sets the
    /// rule, and taking everything down again gives the old chain and every credit back.
    /// </summary>
    public class NetworkPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [TearDown]
        public void End() => TestWorldDriver.End();

        internal static BeamLine LongestChain(BeamNetwork beams)
        {
            var line = beams.Lines.Where(l => l.Port > 0 && !l.Branch).OrderByDescending(l => l.MastCount).First();
            Assert.GreaterOrEqual(line.MastCount, 4, "precondition: a chain with four masts");
            return line;
        }

        /// <summary>Extends the open branch by one mast beside the way between two points.</summary>
        internal static void MastBeside(EarthMining miner, Vector3 from, Vector3 to)
        {
            var beams = miner.Beams;
            Vector3 centre = miner.Planet.transform.position, middle = (from + to) / 2, up = (middle - centre).normalized;
            Vector3 across = Vector3.Cross(up, (to - from).normalized).normalized;
            string reason = "no ground";
            foreach (float shift in new[] { 4f, -4, 5.5f, -5.5f, 3, -3 })
            {
                Vector3 probe = middle + across * shift;
                if (!Physics.Raycast(probe + up * 12, -up, out var hit, 30, GroundLayer.GroundMask, QueryTriggerInteraction.Ignore)) continue;
                if (beams.TryBuild(hit.point, miner.Elevator.Freight, out reason, 0, hit.normal, part: BeamPart.Mast)) return;
            }
            Assert.Fail("no place for the branch mast: " + reason);
        }

        /// <summary>Chains and junctions of the network under test, for a failure.</summary>
        private static string Describe(BeamNetwork beams, MaterialId material)
        {
            var text = new System.Text.StringBuilder();
            foreach (var junction in beams.Junctions)
            {
                text.Append($"\njunction {junction.Id} Mk {junction.Logic.Tier + 1} loop {junction.Logic.Loop.Amount / (double)Unit:F1} takes {junction.Logic.Takes(material)} room {junction.Logic.Room(material)}");
                foreach (var line in junction.ArrivingLines.Concat(junction.LeavingLines))
                    text.Append($"\n  chain {line.Id} {(line.Branch ? "branch" : "hopper")} masts {line.MastCount} port {line.Port} end {line.EndpointId} connected {beams.IsConnected(line)} " +
                        $"blocked {line.Chain.Blocked} hopper {line.Chain.Hopper.Amount / (double)Unit:F1} lane {line.Chain.Volume / (double)Unit:F1} delivered {line.Chain.Delivered / (double)Unit:F1} " +
                        $"open {string.Join("", Enumerable.Range(0, line.MastCount + 1).Select(i => line.Chain.IsLinkOpen(i) ? "1" : "0"))}");
            }
            return text.ToString();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator NetABranchLeavesAndJoinsAgainWithoutLosingAnything()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var director = TestWorldDriver.Director;
            var trunk = LongestChain(beams);
            var material = beams.PortMaterial(trunk.Port);
            int port = trunk.Port, masts = trunk.MastCount, total = beams.TotalMasts, lines = beams.Lines.Count;
            beams.BuildTier = trunk.Tier(1);
            Vector3 Foot(BeamLine line, int node) => miner.Planet.transform.TransformPoint(line.NodeLocal(node));
            Vector3 second = Foot(trunk, 2), third = Foot(trunk, 3);
            void Fill(HarvestInventory store)
            {
                long volume = store.FreeFor(material);
                if (volume > 0 && store.TryAdd(material, volume)) director.Ledger.Conjure(material, volume);
            }
            Fill(trunk.Chain.Hopper);
            yield return new WaitForSeconds(1.5f);

            // The first node and the last mast before the port are refused, with a reason and without a booking.
            long credits = freight.Credits;
            int standing = beams.Junctions.Count;
            Assert.IsFalse(beams.TryBranch(trunk, 0, freight, out string reason));
            Assert.AreEqual(Localization.Text(trunk.IsFunnel(0) ? "beam.junctionHopper" : "beam.junctionFirst"), reason);
            Assert.IsFalse(beams.TryBranch(trunk, masts, freight, out reason));
            Assert.AreEqual(credits, freight.Credits);

            // Build mode: the mast card on the standing mast offers the branch and names its price.
            var view = miner.GetComponentInChildren<Camera>().transform;
            var before = new Pose(view.position, view.rotation);
            Vector3 orb = beams.Orb(trunk, 2), up2 = (orb - miner.Planet.transform.position).normalized;
            Vector3 eye = orb + Vector3.Cross(up2, (third - second).normalized).normalized * 3;
            view.SetPositionAndRotation(eye, Quaternion.LookRotation(orb - eye, up2));
            // Planner: the beam tool without an open chain, aimed at a standing mast, offers a branch there.
            miner.Planner.Toggle(BuildChoice.Beam);
            miner.Planner.Refresh();
            Assert.IsTrue(miner.Planner.HasTarget && miner.Planner.Preview.Valid, miner.Planner.Status);
            Assert.AreEqual(Localization.Format("build.branchHere", beams.JunctionPriceOf(trunk.Tier(2))), miner.Planner.Status);
            miner.Planner.Cancel();
            view.SetPositionAndRotation(before.position, before.rotation);
            beams.BuildTier = trunk.Tier(1);

            // Branch at mast 2 of the running chain, one mast beside it, joining again at the old mast 3.
            Assert.IsTrue(beams.TryBranch(trunk, 2, freight, out reason), reason);
            Assert.AreEqual(credits - beams.JunctionPriceOf(trunk.Tier(2)), freight.Credits);
            Assert.AreEqual(standing + 1, beams.Junctions.Count);
            var first = beams.JunctionOf(trunk, trunk.MastCount);
            Assert.AreEqual(total, beams.TotalMasts, "the mast became a junction, none was added");
            Assert.IsEmpty(director.CheckBalance(), "splitting a loaded chain");
            MastBeside(miner, second, third);
            var branch = beams.Active;
            var tail = first.LeavingLines.First(l => l != branch);
            Assert.AreEqual(port, tail.Port, "the part behind the junction keeps the port");
            Assert.IsFalse(beams.TryMerge(branch, trunk, 1, freight, out reason), "back into its own supply");
            Assert.AreEqual(Localization.Text("link.circle"), reason);
            Assert.IsTrue(beams.TryMerge(branch, tail, 1, freight, out reason), reason);
            Assert.AreEqual(standing + 2, beams.Junctions.Count);
            var second2 = beams.JunctionOf(tail, tail.MastCount);
            Assert.AreEqual(2, second2.ArrivingLines.Count);
            Assert.AreEqual(1, second2.LeavingLines.Count);

            // It runs: both ways carry, everything arrives.
            var last = second2.LeavingLines[0];
            long delivered = last.Chain.Delivered, branched = branch.Chain.Delivered;
            // Two seconds per segment: the way over three chains takes a good twelve.
            for (int i = 0; i < 20; i++)
            {
                Fill(trunk.Chain.Hopper);
                yield return new WaitForSeconds(1);
                Assert.IsEmpty(director.CheckBalance(), "while it runs");
            }
            Assert.Greater(branch.Chain.Delivered - branched, 4 * Unit, "the branch carries" + Describe(beams, material));
            Assert.Greater(last.Chain.Delivered - delivered, 8 * Unit, "it reaches the port" + Describe(beams, material));
            Assert.IsTrue(first.Logic.InletPosition != Vector3.zero);

            // Round trip in the middle of it.
            string saved = JsonUtility.ToJson(beams.Capture());
            var state = JsonUtility.FromJson<BeamNetworkSnapshot>(saved);
            BeamNetwork.Validate(state, beams.Settings, miner.Planet.Data.Radius);
            beams.Restore(state);
            Assert.AreEqual(saved, JsonUtility.ToJson(beams.Capture()), "the same network");
            Assert.IsEmpty(director.CheckBalance(), "after the round trip");
            yield return new WaitForSeconds(1);
            trunk = beams.FindLine(trunk.Id);
            first = beams.FindJunction(first.Id);

            // The window of the mast shows the junction part and sets its rule.
            Assert.IsTrue(miner.OpenDevice(DeviceTarget.Of(trunk, trunk.MastCount)));
            yield return null;
            GameDriver.Require(JunctionPart.PartName);
            GameDriver.Click(JunctionPart.RulePrefix + JunctionRule.Priority);
            Assert.AreEqual(JunctionRule.Priority, first.Logic.Rule);
            var order = first.LeavingLines.Select(l => l.Id).ToArray();
            yield return null;
            GameDriver.Click(JunctionPart.RaisePrefix + 1);
            CollectionAssert.AreEqual(order.Reverse(), first.LeavingLines.Select(l => l.Id));
            miner.CloseMenu();
            yield return null;

            // A busy junction stays; without the branch the chain is one again.
            var bin = new HarvestInventory(long.MaxValue / 8);
            Assert.IsFalse(beams.TryRemoveNode(trunk, trunk.MastCount, freight, bin, out reason));
            Assert.AreEqual(Localization.Text("beam.junctionBusy"), reason);
            credits = freight.Credits;
            second2 = beams.FindJunction(second2.Id);
            branch = beams.FindLine(branch.Id);
            long refund = beams.RefundOf(branch, 1);
            foreach (var junction in new[] { first, second2 }) refund += beams.RefundOf(junction.LeavingLines[0], 0);
            Assert.IsTrue(beams.TryRemoveNode(branch, 1, freight, bin, out reason), reason);
            Assert.AreEqual(1, first.LeavingLines.Count, "with its only mast the connection is gone");
            foreach (var junction in new[] { second2, first })
            {
                Assert.IsNull(beams.JunctionRemoveProblem(junction), "a junction with one way through can go");
                var line = junction.ArrivingLines[0];
                Assert.IsTrue(beams.TryRemoveNode(line, line.MastCount, freight, bin, out reason), reason);
            }
            director.Ledger.Discard(bin);
            Assert.AreEqual(standing, beams.Junctions.Count);
            Assert.AreEqual(lines, beams.Lines.Count, "one chain again");
            trunk = beams.FindLine(trunk.Id);
            Assert.AreEqual(port, trunk.Port);
            Assert.AreEqual(masts - 2, trunk.MastCount, "both junction masts are gone");
            Assert.AreEqual(credits + refund, freight.Credits, "the branch mast and twice two junction masts");
            Assert.IsEmpty(director.CheckBalance(), "after taking it down");
            director.CheckDrift();
            Assert.IsEmpty(director.Drifts, string.Join("; ", director.Drifts));
        }
    }
}
