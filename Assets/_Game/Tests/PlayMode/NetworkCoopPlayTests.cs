using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Beam network in co-op: guests name chains by their stable id, also after other chains came and went.</summary>
    public class NetworkCoopPlayTests
    {
        private const int Port = 24797;

        [TearDown]
        public void End() => TestWorldDriver.End();

        private static IEnumerator Until(GuestProbe guest, System.Func<bool> condition, string what)
        {
            for (float end = Time.realtimeSinceStartup + 15; !condition() && Time.realtimeSinceStartup < end;)
            {
                guest.Tick();
                yield return null;
            }
            Assert.IsTrue(condition(), what + " (" + guest.Notice + ")");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator NetAGuestReachesItsChainByIdAfterAnotherOneIsGone()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var beams = game.Miner.Beams;
            var director = TestWorldDriver.Director;
            var planet = game.Miner.Planet.transform;
            var first = beams.Lines[0];
            var line = beams.Lines.Last(l => l.MastCount > 0 && l.Tier(1) < BeamTiers.MkIII);
            Assert.AreNotSame(first, line, "precondition");
            CollectionAssert.AllItemsAreUnique(beams.Lines.Select(l => l.Id).ToArray());

            game.Miner.Crew.Host(Port);
            Assert.IsTrue(game.Miner.Crew.Hosting);
            using (var guest = new GuestProbe(game.Miner.Planet, "netz-probe", beams.Settings))
            {
                guest.Join(Port);
                yield return Until(guest, () => guest.Ready, "the guest has the world");

                void Upgrade(int id, int nodes)
                {
                    Vector3 foot = planet.TransformPoint(line.NodeLocal(1)), up = (foot - planet.position).normalized;
                    guest.SendBeamNode("beam_upgrade", id, 1, nodes, -1, foot, up);
                }

                // The host removes the first chain: every index moves, the ids stay.
                int gone = first.Id, id = line.Id, tier = line.Tier(1);
                var bin = new HarvestInventory(long.MaxValue / 8);
                for (int node = first.MastCount; node >= 0; node--)
                    Assert.IsTrue(beams.TryRemoveNode(first, node, game.Miner.Elevator.Freight, bin, out string reason), reason);
                director.Ledger.Discard(bin);
                Assert.IsNull(beams.FindLine(gone));
                var others = beams.Lines.Where(l => l != line && l.MastCount > 0).Select(l => l.Tier(1)).ToArray();
                Upgrade(id, line.NodeCount);
                yield return Until(guest, () => line.Tier(1) == tier + 1, "the named chain is upgraded");
                CollectionAssert.AreEqual(others, beams.Lines.Where(l => l != line && l.MastCount > 0).Select(l => l.Tier(1)).ToArray(), "no other chain");

                // A chain that is gone or changed meanwhile is refused.
                Upgrade(gone, first.NodeCount);
                yield return Until(guest, () => guest.Notice == "place.gridChanged", "the removed chain is refused");
                Assert.AreEqual(tier + 1, line.Tier(1));
            }
            game.Miner.Crew.StopSession();

            // A guest keeps the chain objects by id, whatever happens to the others.
            var state = JsonUtility.FromJson<BeamNetworkSnapshot>(JsonUtility.ToJson(beams.Capture()));
            state.lines = state.lines.Skip(1).ToArray();
            state.active = -1;
            var kept = beams.Lines.Skip(1).ToArray();
            beams.Replica = true;
            try { beams.Restore(state); }
            finally { beams.Replica = false; }
            CollectionAssert.AreEqual(kept, beams.Lines, "the same objects");
            Assert.AreEqual(state.nextLine, beams.Capture().nextLine);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator NetAGuestBranchesMergesAndSetsTheRule()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var planet = miner.Planet.transform;
            var trunk = NetworkPlayTests.LongestChain(beams);
            beams.BuildTier = trunk.Tier(1);
            Vector3 second = planet.TransformPoint(trunk.NodeLocal(2)), third = planet.TransformPoint(trunk.NodeLocal(3));
            miner.Crew.Host(Port);
            using (var guest = new GuestProbe(miner.Planet, "netz-probe", beams.Settings))
            {
                guest.Join(Port);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                void Send(string kind, BeamLine line, int node, int value)
                {
                    Vector3 foot = planet.TransformPoint(line.NodeLocal(node)), up = (foot - planet.position).normalized;
                    guest.SendBeamNode(kind, line.Id, node, line.NodeCount, value, foot, up);
                }

                Send("beam_branch", trunk, 2, 0);
                yield return Until(guest, () => trunk.Into != null, "the guest's branch starts");
                var junction = beams.JunctionOf(trunk, trunk.MastCount);
                NetworkPlayTests.MastBeside(miner, second, third);
                var branch = beams.Active;
                var tail = junction.LeavingLines.First(l => l != branch);
                Send("beam_merge", tail, 1, branch.Id);
                yield return Until(guest, () => branch.Into != null, "the guest's branch joins");
                Send("beam_rule", trunk, trunk.MastCount, (int)JunctionRule.Overflow);
                yield return Until(guest, () => junction.Logic.Rule == JunctionRule.Overflow, "the guest sets the rule");
                Send("beam_rule", trunk, trunk.MastCount, 9);
                yield return Until(guest, () => guest.Notice == "place.gridChanged", "a rule that does not exist is refused");
                Assert.AreEqual(JunctionRule.Overflow, junction.Logic.Rule);
            }
            miner.Crew.StopSession();
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance());
        }

        /// <summary>A guest sets the rules of a store from anywhere; broken numbers and other buildings are refused (#297).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NetAGuestSetsStorageRules()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            Building Of(BuildingKind kind)
            {
                var ledger = miner.Buildings.Ledger;
                for (int i = 0; i < ledger.Count; i++) if (ledger[i].Kind == kind) return ledger[i];
                return null;
            }
            Building store = Of(BuildingKind.GreatStore), sorter = Of(BuildingKind.Sorter);
            miner.Crew.Host(Port);
            using (var guest = new GuestProbe(miner.Planet, "netz-probe", miner.Beams.Settings))
            {
                guest.Join(Port);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                Vector3 foot = planet.TransformPoint(miner.Beams.Lines[0].NodeLocal(0)), up = (foot - planet.position).normalized;
                var rules = StorageRules.WithMin(null, MaterialId.IronOre, 1000);
                guest.SendText("building_config", store.Id, BuildingConfigText.Format(rules), foot, up);
                yield return Until(guest, () => StorageRules.Min(store.Config, MaterialId.IronOre) == 1000, "the guest's rule arrives");
                guest.SendText("building_config", store.Id, "1,2,3", foot, up);
                yield return Until(guest, () => guest.Notice == "place.invalid", "broken numbers are refused");
                CollectionAssert.AreEqual(rules, store.Config);
                var before = sorter.Config;
                guest.SendText("building_config", sorter.Id, BuildingConfigText.Format(rules), foot, up);
                for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
                Assert.AreSame(before, sorter.Config, "a sorter takes no storage rules");

                // Its own rules arrive as "building_sorter": both modes, and nonsense changes nothing.
                // Unlike store rules they need the guest beside the sorter.
                var splitting = SorterRules.WithSplit(before, 70, 30, 0);
                var root = miner.Buildings.RootOf(sorter.Id);
                Vector3 beside = root.position, above = (beside - planet.position).normalized;
                guest.SendText("building_sorter", sorter.Id, SorterConfigText.Format(splitting), beside, above);
                yield return Until(guest, () => SorterRules.Splits(sorter.Config) && SorterRules.Percent(sorter.Config, 0) == 70, "the guest's ratio arrives");
                guest.SendText("building_sorter", sorter.Id, SorterConfigText.Format(splitting).Replace("70,30,0", "0,0,0"), beside, above);
                for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
                Assert.AreEqual(70, SorterRules.Percent(sorter.Config, 0), "a split without any part is refused");
                guest.SendText("building_sorter", sorter.Id, SorterConfigText.Format(SorterRules.WithDevice(sorter.Config, false)), beside, above);
                yield return Until(guest, () => !SorterRules.Splits(sorter.Config), "and sorts again");

                // Merger rules travel the same way.
                var merger = Of(BuildingKind.Merger);
                var inlets = MergerRules.WithMode(null, MergerMode.Priority);
                guest.SendText("building_config", merger.Id, BuildingConfigText.Format(inlets), foot, up);
                yield return Until(guest, () => MergerRules.Mode(merger.Config) == MergerMode.Priority, "the guest's inlet rule arrives");

                // And the cargo dock's mode and material (#305).
                var dock = Of(BuildingKind.CargoDock);
                var docking = DockRules.WithMaterial(DockRules.WithMode(null, DockMode.Load), MaterialId.Titanium);
                guest.SendText("building_config", dock.Id, BuildingConfigText.Format(docking), foot, up);
                yield return Until(guest, () => DockRules.Mode(dock.Config) == DockMode.Load && DockRules.Material(dock.Config) == MaterialId.Titanium,
                    "the guest's dock setting arrives");

                // The logistics statistic (#301) reaches the guest once a second and fits its chains.
                yield return Until(guest, () => guest.LogisticsStats.Length > 0, "the host's statistic arrives");
                var lines = miner.Beams.Lines;
                var replica = new LogisticsStats();
                replica.Begin(lines.Count);
                for (int i = 0; i < lines.Count; i++) replica.Set(i, new LineFacts { Id = lines[i].Id, Masts = lines[i].Masts });
                replica.Finish();
                Assert.IsTrue(replica.Apply(guest.LogisticsStats), guest.LogisticsStats);
                int judged = 0;
                for (int i = 0; i < lines.Count; i++) if (replica.State(i) != LineState.Off) judged++;
                Assert.Greater(judged, 0, "the host's states replace the guest's");
            }
            miner.Crew.StopSession();
        }

        /// <summary>
        /// The network travels whole only when its layout changes; in between the guest keeps exactly the host's amounts from
        /// the packed content (LOGISTIKNETZ_PLAN.md chapter 12).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NetTheLayoutTravelsOnceAndTheContentStaysExact()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            miner.Crew.Host(Port);
            using (var guest = new GuestProbe(miner.Planet, "netz-probe", beams.Settings))
            {
                guest.Join(Port);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                var bin = new HarvestInventory(400 * HarvestInventory.CubicMetre);
                var line = NetworkPlayTests.LongestChain(beams);
                Assert.IsTrue(line.IsFunnel(0), "precondition: a chain filled by hand");
                var material = line.Port > 0 ? beams.PortMaterial(line.Port) : MaterialId.Stone;
                Assert.IsTrue(bin.TryAdd(material, bin.Capacity));
                TestWorldDriver.Director.Ledger.Conjure(material, bin.Capacity);
                bool Exact()
                {
                    for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                        if (guest.InBeams((MaterialId)m) != BeamNetwork.Holding(beams.Capture(), (MaterialId)m)) return false;
                    return true;
                }

                yield return Until(guest, () => guest.Updates > 5 && Exact(), "the same amounts after joining");
                int layouts = guest.Layouts;
                long bytes = guest.BeamBytes, all = guest.BytesReceived;
                // The host changes in every frame somewhere, so the guest is compared with what the host held a moment ago:
                // it has to show such a state exactly, never a mixture or an estimate.
                var held = new System.Collections.Generic.Queue<(float at, string amounts)>();
                string Amounts(System.Func<MaterialId, long> of) => string.Join(",", Enumerable.Range(1, HarvestInventory.MaterialSlots - 1).Select(m => of((MaterialId)m)));
                void Remember()
                {
                    var state = beams.Capture();
                    held.Enqueue((Time.time, Amounts(m => BeamNetwork.Holding(state, m))));
                    while (held.Count > 0 && Time.time - held.Peek().at > 1) held.Dequeue();
                }
                int matches = 0, frames = 0;
                float started = Time.time;
                string Layout() => string.Join("\n", beams.Lines.Select(l => $"{l.Id} port {l.Port} end {l.EndpointId} feed {string.Join("/", l.FeederList)} nodes " +
                    string.Join(" ", Enumerable.Range(0, l.NodeCount).Select(i => l.NodeLocal(i).ToString("F4") + l.Tier(i)))));
                string before = Layout();
                int changes = 0;
                for (float end = Time.time + 10; Time.time < end;)
                {
                    Remember();
                    beams.Feed(bin, miner.Planet.transform.TransformPoint(line.NodeLocal(0)), 2);
                    Remember();
                    guest.Tick();
                    string shown = Amounts(guest.InBeams);
                    frames++;
                    if (held.Any(h => h.amounts == shown)) matches++;
                    string now = Layout();
                    if (now != before) changes++;
                    before = now;
                    yield return null;
                }
                float seconds = Time.time - started;
                Debug.Log($"Koop-Abgleich: Strahlinhalt {(guest.BeamBytes - bytes) / seconds / 1024:F1} KB/s von {(guest.BytesReceived - all) / seconds / 1024:F0} KB/s, " +
                    $"{beams.Lines.Count} Ketten, {beams.TotalMasts} Masten, {matches} von {frames} Bildern mit exaktem Hoststand");
                // A robot of the test world digs beside its hopper: that one may sink meanwhile, which is a change.
                Assert.LessOrEqual(guest.Layouts - layouts, changes, "without a change the layout does not travel again");
                Assert.LessOrEqual(guest.Layouts - layouts, seconds / .5f + 1, "and while something sinks at most twice a second");
                Assert.Greater(guest.BeamBytes, bytes, "the content did");
                Assert.Greater(matches, frames / 2, "the guest shows exactly what the host held a moment ago");
                Assert.IsTrue(beams.TryNameRoute(line, "Abgleich"));
                yield return Until(guest, () => guest.Layouts > layouts, "a changed name travels");
                yield return Until(guest, Exact, "and the content after it");
                TestWorldDriver.Director.Ledger.Discard(bin);
            }
            miner.Crew.StopSession();
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance());
        }

        /// <summary>
        /// A guest's route is planned again by the host and booked once; an order drawn on an older state of the chain and a
        /// broken one change nothing (scenario 22).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NetAGuestBuildsChangesAndNamesARoute()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var planet = miner.Planet.transform;
            var old = NetworkPlayTests.LongestChain(beams);
            int port = old.Port, tier = old.Tier(1) - 1;
            Vector3 from = old.NodeLocal(0), foot = planet.TransformPoint(from), up = (foot - planet.position).normalized;
            var bin = new HarvestInventory(long.MaxValue / 8);
            Assert.IsTrue(beams.TryRemoveFrom(old, 0, freight, bin, out string reason), reason);
            TestWorldDriver.Director.Ledger.Discard(bin);
            yield return null;
            miner.Crew.Host(Port);
            using (var guest = new GuestProbe(miner.Planet, "netz-probe", beams.Settings))
            {
                guest.Join(Port);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                void Send(string kind, int id, string text) => guest.SendText(kind, id, text, foot, up);
                int lines = beams.Lines.Count;
                var order = new RouteOrder { points = new[] { from }, port = port, tier = tier };
                var plan = new RoutePlan();
                Assert.IsTrue(beams.PlanRoute(order, plan), plan.Reason);
                Send("route_build", 0, "{ broken");
                Send("route_build", 0, JsonUtility.ToJson(order));
                yield return Until(guest, () => beams.Lines.Count == lines + 1, "the guest's route stands");
                var line = beams.Lines.First(l => l.Port == port);
                Assert.IsTrue(line.MastStart, "a route starts with a mast");
                Assert.AreEqual(plan.Masts, line.Masts);
                // The same order again: its places and its port are taken.
                Send("route_build", 0, JsonUtility.ToJson(order));
                Send("route_name", line.Id, "Gastleitung");
                yield return Until(guest, () => line.Name == "Gastleitung", "the guest names it");
                Assert.AreEqual(lines + 1, beams.Lines.Count, "built once");

                int nodes = line.NodeCount;
                Vector3 mast = planet.TransformPoint(line.NodeLocal(1));
                guest.SendBeamNode("beam_route", line.Id, 1, nodes, (int)RouteAction.Upgrade, mast, up);
                yield return Until(guest, () => line.Tier(1) == tier + 1, "the guest raises the whole route");
                for (int n = 0; n < nodes; n++) Assert.AreEqual(tier + 1, line.Tier(n));
                guest.SendBeamNode("beam_route", line.Id, 1, nodes - 1, (int)RouteAction.Remove, mast, up);
                yield return Until(guest, () => guest.Notice == "place.gridChanged", "an action on an older state is refused");
                Assert.AreEqual(nodes, line.NodeCount);
                guest.SendBeamNode("beam_route", line.Id, 1, nodes, (int)RouteAction.Remove, mast, up);
                yield return Until(guest, () => beams.Lines.Count == lines, "the guest takes it down");
            }
            miner.Crew.StopSession();
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance());
        }
    }
}
