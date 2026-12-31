using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.TestWorld;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Stations 41 to 4B of the test world with their real chains, sorters, mergers, drones and pumps: everything arrives
    /// where it may, nothing gets lost, breaks and backlogs heal by themselves, a reset gives the start state back.
    /// </summary>
    public class TestWorldLogisticsPlayTests
    {
        [TearDown]
        public void End() => TestWorldDriver.End();

        private static bool Ok(string id) => TestWorldDriver.Station(id).Report.State == StationState.Ok || TestWorldDriver.Station(id).Report.State == StationState.Info;

        [UnityTest, Timeout(300000)]
        public IEnumerator TwlEveryLogisticsStationReachesItsExpectedState()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            // The stations run side by side: one wait covers them all.
            string[] ids = { "41", "42", "43", "44", "45", "46", "47", "48", "49", "4A", "4B", "4C", "4D", "4E", "4F", "4G", "66", "67" };
            TestWorldDriver.Run(TestWorldDriver.Station("67"), "tour");
            bool all = false;
            for (float end = Time.time + 110; Time.time < end && !all;)
            {
                all = true;
                foreach (string id in ids)
                {
                    TestWorldDriver.Director.Measure(TestWorldDriver.Station(id));
                    all &= Ok(id);
                }
                yield return new WaitForSeconds(.5f);
            }
            foreach (string id in ids) TestContext.WriteLine(TestWorldDriver.Describe(TestWorldDriver.Station(id)));
            var off = new System.Collections.Generic.List<string>();
            foreach (string id in ids) if (!Ok(id)) off.Add(TestWorldDriver.Describe(TestWorldDriver.Station(id)));
            Assert.IsEmpty(off, string.Join("\n", off));
            Assert.IsTrue(TestWorldDriver.Has(TestWorldDriver.Station("67"), "foreignRefused"), "the tour through all levels ran");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled in the whole world");
        }

        /// <summary>Stations 4E, 4F and 4G: rebuilding in full flow, a route laid twice and one refused, iron that backs up again.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TwlRebuildingWhileRunningLosesNothing()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var director = TestWorldDriver.Director;
            director.WatchBalance = true;
            TestStation rebuild = TestWorldDriver.Station("4G"), route = TestWorldDriver.Station("4F"), blockade = TestWorldDriver.Station("4E");
            yield return new WaitForSeconds(3);
            TestWorldDriver.Run(route, "impossible");
            yield return TestWorldDriver.Until(route, () => TestWorldDriver.Has(route, "routeRefused") && route.Report.State == StationState.Ok, 40, "refused and delivered");
            TestWorldDriver.Run(route, "again");
            yield return TestWorldDriver.Until(route, () => route.Report.State == StationState.Ok, 40, "the route laid again delivers");

            TestWorldDriver.Run(rebuild, "branch");
            yield return TestWorldDriver.Until(rebuild, () => TestWorldDriver.Row(rebuild, "branches").Actual == 2, 5, "the branch stands");
            yield return new WaitForSeconds(5);
            Assert.IsEmpty(director.CheckBalance(), "with a branch");
            TestWorldDriver.Run(rebuild, "cut");
            yield return TestWorldDriver.Until(rebuild, () => TestWorldDriver.Row(rebuild, "branches").Actual < 2, 5, "the branch is gone");
            TestWorldDriver.Run(rebuild, "upgrade");
            yield return TestWorldDriver.Until(rebuild, () => rebuild.Report.State == StationState.Ok && TestWorldDriver.Row(rebuild, "rate").HasExpected, 40, "the new rate");
            Assert.AreEqual(480, TestWorldDriver.Row(rebuild, "rate").Expected, 1);

            yield return TestWorldDriver.Until(blockade, () => TestWorldDriver.Row(blockade, "rate").HasExpected && blockade.Report.State == StationState.Ok, 90,
                "copper keeps its full rate beside the iron");
            foreach (var station in new[] { rebuild, route, blockade }) Assert.IsEmpty(station.Notes);
            Assert.IsEmpty(director.CheckBalance(), "nothing is lost or doubled in the whole world");
            director.CheckDrift();
            Assert.IsEmpty(director.Drifts, string.Join("; ", director.Drifts));
        }

        /// <summary>Stations 44 to 46: overflow past a closed store, priority instead of shares, a merger inlet closed and opened.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TwlSorterAndMergerRulesDistributeAsSet()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var director = TestWorldDriver.Director;
            director.WatchBalance = true;
            TestStation sorter = TestWorldDriver.Station("44"), share = TestWorldDriver.Station("45"), merger = TestWorldDriver.Station("46");
            foreach (var station in new[] { sorter, share, merger })
                yield return TestWorldDriver.Until(station, () => station.Report.State == StationState.Ok, 60, "as built");

            TestWorldDriver.Run(sorter, "overflow");
            TestWorldDriver.Run(share, "priority");
            TestWorldDriver.Run(merger, "close");
            yield return TestWorldDriver.Until(sorter, () => sorter.Report.State == StationState.Ok, 40, "the iron leaves over C");
            yield return TestWorldDriver.Until(share, () => TestWorldDriver.Has(share, "first") && share.Report.State == StationState.Ok, 60, "nearly everything over A");
            yield return TestWorldDriver.Until(merger, () => TestWorldDriver.Has(merger, "inletHolds"), 10, "the inlet is closed");
            Assert.AreNotEqual(StationState.Ok, merger.Report.State, "its load is still missing at the port");

            // The windows of both with real chains behind them: every row readable in both languages.
            var problems = new System.Collections.Generic.List<string>();
            var ledger = game.Miner.Buildings.Ledger;
            for (int i = 0, seen = 0; i < ledger.Count; i++)
            {
                var building = ledger[i];
                bool shown = building.Kind == BuildingKind.Merger ? game.Miner.Beams.LinesAtEndpoint(building.Id) == 3
                    : building.Kind == BuildingKind.Sorter && SorterRules.Mode(building.Config, 0) == SorterMode.Priority;
                if (!shown) continue;
                var before = building.Config;
                if (building.Kind == BuildingKind.Merger) Assert.IsTrue(game.Miner.Buildings.Ledger.SetConfig(building.Id, MergerRules.WithMode(before, MergerMode.Priority)));
                yield return BuildingWindowPlayTests.LookAt(game, DeviceTarget.Building(building.Id), building.Kind + "_Regeln" + seen++, problems);
                if (building.Kind == BuildingKind.Merger) Assert.IsTrue(game.Miner.Buildings.Ledger.SetConfig(building.Id, before));
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.IsEmpty(director.CheckBalance(), "nothing is lost or doubled in the whole world");

            // "Nearly everything over A" holds from the first cubic metres on, while the load still comes in at the pace of
            // outlet A. A scenario started now would count what is still on its way as its own load, handed out by the old
            // rules. How long the windows above take depends on the frame rate, so wait for the whole load.
            yield return TestWorldDriver.Until(share, () =>
            {
                StationRow over = TestWorldDriver.Row(share, "first"), beside = TestWorldDriver.Row(share, "second");
                return over.Expected >= 79.5 && over.Actual + beside.Actual >= over.Expected - .5;
            }, 60, "the whole load in order has arrived");

            TestWorldDriver.Run(sorter, "filter");
            TestWorldDriver.Run(share, "share");
            TestWorldDriver.Run(merger, "open");
            foreach (var station in new[] { sorter, share, merger })
            {
                yield return TestWorldDriver.Until(station, () => station.Report.State == StationState.Ok, 60, "back to normal");
                Assert.IsEmpty(station.Notes);
            }
            Assert.IsEmpty(director.CheckBalance(), "nothing is lost or doubled in the whole world");
        }

        /// <summary>
        /// Logistics mode and overview (#301) over the whole test world: every chain is judged, networks join at junctions
        /// and buildings, the backlog station shows up as a problem, P colours the beams and marks the nearest chains,
        /// the world map shows globe, lines and markers, every text fits in both languages, a problem turns the globe and a
        /// marker opens its device window.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TwlLogisticsModeAndOverviewShowEveryChain()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var hud = miner.GetComponent<EarthHud>();
            TestStation backlog = TestWorldDriver.Station("48"), sorter = TestWorldDriver.Station("44");
            yield return TestWorldDriver.Until(sorter, () => sorter.Report.State == StationState.Ok, 60, "as built");
            yield return TestWorldDriver.Until(backlog, () => backlog.Report.State == StationState.Ok, 60, "as built");
            yield return new WaitForSeconds(2.5f);
            miner.RefreshLogistics();
            var stats = miner.LogisticsStatus;
            Assert.AreEqual(miner.Beams.Lines.Count, stats.Count, "every chain is judged");
            Assert.Less(stats.Networks.Count, stats.Count, "chains join into networks");
            bool backedUp = false, running = false;
            for (int i = 0; i < stats.Count; i++)
            {
                backedUp |= stats.State(i) == LineState.Backlog;
                running |= stats.State(i) == LineState.Normal || stats.State(i) == LineState.Busy;
            }
            Assert.IsTrue(running, "some chain runs");
            Assert.IsTrue(backedUp, "the backlog station backs up");
            Assert.IsNotEmpty(stats.Problems, "and is listed as a problem");
            Assert.Greater(stats.Totals.Transport, 0, "material goes to the ports");
            // The sorter feeds the merger over buildings: one network.
            foreach (var junction in miner.Beams.Junctions)
                if (junction.ArrivingLines.Count > 0 && junction.LeavingLines.Count > 0)
                    Assert.AreEqual(stats.NetworkOf(stats.IndexOf(junction.ArrivingLines[0].Id)), stats.NetworkOf(stats.IndexOf(junction.LeavingLines[0].Id)),
                        "a junction joins its chains");

            // P: beams take the state colours, the nearest chains carry marks.
            Assert.IsTrue(TestWorldDriver.Director.Teleport(sorter));
            yield return new WaitForSeconds(.5f);
            miner.SetLogisticsMode(true);
            yield return new WaitForSeconds(.6f);
            Assert.IsTrue(miner.Beams.ShowsStates);
            var overlay = Object.FindFirstObjectByType<LogisticsOverlay>();
            Assert.IsNotNull(overlay);
            Assert.Greater(overlay.Shown, 0, "chains near the player carry marks");
            Assert.LessOrEqual(overlay.Shown, LogisticsOverlay.MaxMarks);
            yield return GameDriver.Evidence("logistikmodus", .3f);

            // The world map: globe, beam lines, markers and problems; every text fits in both languages.
            miner.OpenMenu(FieldMenu.Logistics);
            yield return null;
            var map = hud.Logistics;
            Assert.IsTrue(map.View.Shown, "the stage is on");
            yield return Within(20, () => map.View.Globe.Ready && map.View.Settled);
            Assert.IsTrue(map.View.Globe.Ready, "the snapshot is complete");
            for (int face = 0; face < Art.GlobeMath.Faces; face++)
                Assert.AreEqual(Art.GlobeMath.VerticesPerFace(Art.GlobeMath.Quads), map.View.Globe.MeshOf(face).vertexCount, "face " + face);
            Vector3 player = miner.Planet.transform.InverseTransformPoint(game.Player.transform.position);
            Assert.Less(Vector3.Angle(player, map.View.Facing), 1, "the globe opens above the player");
            Assert.AreEqual(miner.Beams.Lines.Count, map.Lines.Lines, "every chain is on the map");
            Assert.Greater(map.Lines.Segments, 0, "with its spans");
            Assert.Greater(map.Markers.Plates, 0, "devices are marked");

            // The nearest sorter: turned to, its marker is on the map and framed.
            int building = 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < miner.Buildings.Ledger.Count; i++)
            {
                var root = miner.Buildings.Ledger[i].Kind == BuildingKind.Sorter ? miner.Buildings.RootOf(miner.Buildings.Ledger[i].Id) : null;
                if (!root || (root.position - game.Player.transform.position).sqrMagnitude >= nearest) continue;
                nearest = (root.position - game.Player.transform.position).sqrMagnitude;
                building = miner.Buildings.Ledger[i].Id;
            }
            Assert.Greater(building, 0, "the station has a sorter");
            Assert.IsTrue(map.Turn(DeviceTarget.Building(building)));
            map.View.SetZoom(1);
            yield return Within(10, () => map.View.Settled && map.Markers.Leads(map.Markers.IndexOf(DeviceTarget.Building(building))));
            int marker = map.Markers.IndexOf(DeviceTarget.Building(building));
            Assert.IsTrue(map.Markers.Leads(marker), "its marker is on the map");
            yield return null;
            Assert.IsTrue(map.Markers.Highlighted, "and framed");
            var problems = new System.Collections.Generic.List<string>();
            var previous = Localization.Language;
            foreach (var language in new[] { GameLanguage.English, GameLanguage.German })
            {
                Localization.Language = language;
                yield return null;
                yield return null;
                GameDriver.Require(LogisticsScreen.ObjectName);
                Assert.Greater(map.ProblemCount, 0);
                Canvas.ForceUpdateCanvases();
                foreach (var label in hud.CanvasRoot.Find(LogisticsScreen.ObjectName).GetComponentsInChildren<TMPro.TMP_Text>())
                {
                    if (string.IsNullOrWhiteSpace(label.text)) continue;
                    label.ForceMeshUpdate();
                    if (label.isTextOverflowing || (label.isTextTruncated && label.overflowMode != TMPro.TextOverflowModes.Ellipsis))
                        problems.Add($"{language}: {label.transform.parent.name}/{label.name} \"{label.text}\" is cut");
                    if (label.text.Contains("{0") || label.text.Contains("logistics.") || label.text.Contains("map."))
                        problems.Add($"{language}: {label.name} shows \"{label.text}\"");
                }
            }
            yield return GameDriver.Evidence("weltkarte_nah", .2f);

            // Every material of the program has its own key for its path; "all" shows every line again.
            foreach (var material in miner.Elevator.Freight.Program.Materials)
            {
                GameDriver.Click(LogisticsScreen.FilterPrefix + material.Id);
                yield return null;
                Assert.AreEqual(material.Id, map.Filter);
            }
            GameDriver.Click(LogisticsScreen.FilterButton);
            Assert.AreEqual(MaterialId.None, map.Filter, "back to all materials");
            yield return null;

            // A problem turns the globe to its place.
            GameDriver.Click(LogisticsScreen.HomeButton);
            map.View.SetZoom(0);
            yield return Within(10, () => map.View.Settled);
            yield return GameDriver.Evidence("weltkarte", .2f);
            Vector3 heading = map.View.Heading;
            var first = stats.Problems[0];
            GameDriver.Click(LogisticsScreen.ProblemPrefix + 0);
            Assert.Greater(Vector3.Angle(heading, map.View.Heading), .1f, "the globe turns");
            if (map.Lines.TryMiddle(first.Id, out var middle) && first.Kind < ProblemKind.RobotFull)
                Assert.Less(Vector3.Angle(middle, map.View.Heading), .5f, "to the chain with the problem");
            yield return Within(10, () => map.View.Settled);
            yield return null;
            Assert.IsTrue(map.Markers.Highlighted, "the place is framed");
            Assert.IsTrue(map.Info.Shown, "and its card is open");

            // The world button switches the mode off; a marker opens the window of its device.
            GameDriver.Click(LogisticsScreen.WorldButton);
            Assert.IsFalse(miner.LogisticsMode);
            Assert.IsFalse(miner.Beams.ShowsStates);
            Assert.IsTrue(map.Turn(DeviceTarget.Building(building)));
            map.View.SetZoom(1);
            yield return Within(10, () => map.View.Settled && map.Markers.Leads(map.Markers.IndexOf(DeviceTarget.Building(building))));
            GameDriver.Click(WorldMapMarkers.NameOf(MapMarkerKind.Building, building));
            yield return null;
            Assert.AreEqual(FieldMenu.Building, miner.Menu, "the device window opens");
            Assert.IsFalse(map.View.Shown, "the stage is off while the map is closed");
            miner.CloseMenu();
            Localization.Language = previous;

            // Marking a network: the mode is on and only that network's chains carry marks.
            int marked = stats.Networks[0].Id;
            miner.MarkNetwork(marked);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
            Assert.IsTrue(miner.LogisticsMode);
            Assert.AreEqual(marked, miner.MarkedNetwork);
            yield return new WaitForSeconds(.4f);
            int inNetwork = 0;
            for (int i = 0; i < stats.Count; i++) if (stats.Networks[stats.NetworkOf(i)].Id == marked) inNetwork++;
            Assert.AreEqual(Mathf.Min(inNetwork, LogisticsOverlay.MaxMarks), overlay.Shown, "every chain of the marked network, however far");
            miner.SetLogisticsMode(false);
            Assert.AreEqual(-1, miner.MarkedNetwork);

            // A running chain that starts to back up says so once.
            TestWorldDriver.Run(backlog, "open");
            yield return TestWorldDriver.Until(backlog, () => StatesOf(miner, LineState.Backlog) == 0, 40, "the backlog drains");
            TestWorldDriver.Run(backlog, "close");
            float until = Time.realtimeSinceStartup + 60;
            while (string.IsNullOrEmpty(miner.LastJamNotice) && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsNotEmpty(miner.LastJamNotice, "the jam is reported");
            StringAssert.Contains(Localization.Text("logistics.state." + (int)LineState.Backlog), miner.LastJamNotice);
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>Waits until <paramref name="done"/>, at most <paramref name="seconds"/> of real time.</summary>
        private static IEnumerator Within(float seconds, System.Func<bool> done)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end && !done();) yield return null;
        }

        private static int StatesOf(EarthMining miner, LineState state)
        {
            miner.RefreshLogistics();
            int count = 0;
            for (int i = 0; i < miner.LogisticsStatus.Count; i++) if (miner.LogisticsStatus.State(i) == state) count++;
            return count;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwlBacklogBreakLoopAndMixingBehaveAndResetRestoresAStation()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var director = TestWorldDriver.Director;
            director.WatchBalance = true;
            TestStation backlog = TestWorldDriver.Station("48"), broken = TestWorldDriver.Station("49"), share = TestWorldDriver.Station("45"),
                water = TestWorldDriver.Station("4B"), direct = TestWorldDriver.Station("41"), tiers = TestWorldDriver.Station("43");

            TestWorldDriver.Run(share, "circle");
            TestWorldDriver.Run(water, "mixing");
            yield return TestWorldDriver.Until(share, () => TestWorldDriver.Has(share, "circleRefused"), 5, "the loop was tried");
            Assert.AreEqual(StationState.Ok, TestWorldDriver.Row(share, "circleRefused").State, TestWorldDriver.Describe(share));
            yield return TestWorldDriver.Until(water, () => TestWorldDriver.Has(water, "mixingRefused"), 5, "mixing was tried");
            Assert.AreEqual(StationState.Ok, TestWorldDriver.Row(water, "mixingRefused").State, TestWorldDriver.Describe(water));

            // A mast out of reach interrupts, back in place the chain runs on by itself.
            TestWorldDriver.Run(broken, "apart");
            yield return TestWorldDriver.Until(broken, () => TestWorldDriver.Has(broken, "breakDistance"), 10, "the break is shown");
            TestWorldDriver.Run(broken, "back");
            yield return TestWorldDriver.Until(broken, () => broken.Report.State == StationState.Ok, 40, "everything arrives after the repair");

            // Without a taker the chain backs up; opened it drains without loss.
            yield return TestWorldDriver.Until(backlog, () => backlog.Report.State == StationState.Ok, 60, "the backlog reaches the hopper");
            TestWorldDriver.Run(backlog, "open");
            yield return TestWorldDriver.Until(backlog, () => backlog.Report.State == StationState.Ok, 60, "it drains completely");

            // The junction mast sends everything over the first way.
            TestStation junction = TestWorldDriver.Station("47");
            // The station's first load (split evenly) has to be through: packets still under way would count for the next rule.
            yield return TestWorldDriver.Until(junction, () => TestWorldDriver.Has(junction, "way2") &&
                TestWorldDriver.Row(junction, "way1").Actual + TestWorldDriver.Row(junction, "way2").Actual > 23.9, 40, "the even split is through");
            TestWorldDriver.Run(junction, "priority");
            yield return TestWorldDriver.Until(junction, () => TestWorldDriver.Row(junction, "way1").Expected > 20 && junction.Report.State == StationState.Ok, 40,
                "priority for the first way");

            // One slow node limits a fast chain.
            TestWorldDriver.Run(tiers, "slowNode");
            yield return TestWorldDriver.Until(tiers, () => tiers.Report.State == StationState.Ok &&
                TestWorldDriver.Row(tiers, "rate").HasExpected, 40, "the slow node sets the pace");
            Assert.AreEqual(120, TestWorldDriver.Row(tiers, "rate").Expected, 1);

            // The target goes: the chain says so and keeps its load.
            TestWorldDriver.Run(broken, "targetGone");
            yield return TestWorldDriver.Until(broken, () => broken.Report.State == StationState.Ok && TestWorldDriver.Has(broken, "noTarget"), 10, "no target");

            // A reset touches only its own station.
            int buildings = game.Miner.Buildings.Ledger.Count, lines = game.Miner.Beams.Lines.Count, junctions = game.Miner.Beams.Junctions.Count;
            Assert.IsTrue(director.Reset(direct));
            Assert.IsEmpty(direct.Notes);
            Assert.AreEqual(buildings, game.Miner.Buildings.Ledger.Count);
            Assert.AreEqual(lines, game.Miner.Beams.Lines.Count);
            Assert.IsTrue(director.Reset(TestWorldDriver.Station("47")));
            Assert.IsEmpty(TestWorldDriver.Station("47").Notes);
            Assert.AreEqual(lines, game.Miner.Beams.Lines.Count, "the junction station stands again");
            Assert.AreEqual(junctions, game.Miner.Beams.Junctions.Count);
            Assert.IsTrue(director.Reset(broken));
            Assert.IsEmpty(broken.Notes);
            Assert.AreEqual(buildings + 1, game.Miner.Buildings.Ledger.Count, "the demolished merger stands again");
            yield return TestWorldDriver.Until(direct, () => direct.Report.State == StationState.Ok, 40, "the rebuilt chain delivers");
            Assert.IsEmpty(director.CheckBalance(), "nothing is lost or doubled in the whole world");
            director.CheckDrift();
            Assert.IsEmpty(director.Drifts, "nor at any moment on the way: " + string.Join("; ", director.Drifts));
        }
    }
}
