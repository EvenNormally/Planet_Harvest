using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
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
    /// Routes on real ground (plan chapter 6.1, scenarios 10–12 and 30): a chain of the test world is taken down as a whole
    /// and built again as one planned route; then a bypass, the upgrade, the turn and the name, all while the books agree.
    /// </summary>
    public class RouteBuildPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [TearDown]
        public void End() => TestWorldDriver.End();

        [UnityTest, Timeout(300000)]
        public IEnumerator RouteIsPlannedBuiltChangedAndTakenDown()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var director = TestWorldDriver.Director;
            var bin = new HarvestInventory(long.MaxValue / 8);
            var plan = new RoutePlan();
            var old = NetworkPlayTests.LongestChain(beams);
            int port = old.Port, tier = old.Tier(1), total = beams.TotalMasts, lines = beams.Lines.Count;
            var material = beams.PortMaterial(port);
            Vector3 from = old.NodeLocal(0);
            Assert.Greater(tier, 0, "precondition: a tier below to start with");
            void Fill(HarvestInventory store)
            {
                long volume = store.FreeFor(material);
                if (volume > 0 && store.TryAdd(material, volume)) director.Ledger.Conjure(material, volume);
            }
            void Throw()
            {
                director.Ledger.Discard(bin);
                bin = new HarvestInventory(long.MaxValue / 8);
            }
            Fill(old.Chain.Hopper);
            yield return new WaitForSeconds(2);

            // The whole chain goes with everything on it, for exactly what its nodes cost.
            long credits = freight.Credits;
            int refund = Enumerable.Range(0, old.NodeCount).Sum(n => beams.RefundOf(old, n)), own = old.OwnMasts + (old.MastStart ? 1 : 0);
            Assert.IsFalse(beams.TryRemoveFrom(old, 0, freight, new HarvestInventory(Unit), out string reason), "no room for the load");
            Assert.AreEqual(credits, freight.Credits);
            Assert.IsTrue(beams.TryRemoveFrom(old, 0, freight, bin, out reason), reason);
            Assert.AreEqual(credits + refund, freight.Credits);
            Assert.AreEqual(lines - 1, beams.Lines.Count);
            Assert.AreEqual(total - own, beams.TotalMasts);
            Assert.Greater(bin.Amount, 0);
            Throw();
            Assert.IsEmpty(director.CheckBalance(), "after taking it down");
            yield return null;
            yield return new WaitForFixedUpdate();

            // Scenario 30: what the preview says is what stands.
            var order = new RouteOrder { points = new[] { from }, port = port, tier = tier - 1 };
            Assert.IsTrue(beams.PlanRoute(order, plan), plan.Reason);
            var places = plan.Nodes.Select(n => n.Foot).ToArray();
            int price = plan.Price;
            Assert.AreEqual(plan.Nodes.Count, plan.Masts, "a route is masts only, no hopper at its start");
            Assert.AreEqual(plan.Masts * beams.MastPriceOf(tier - 1), price);
            credits = freight.Credits;
            Assert.IsTrue(beams.TryBuildRoute(order, freight, out var line, out reason), reason);
            Assert.AreEqual(credits - price, freight.Credits, "one price");
            Assert.AreEqual(places.Length, line.NodeCount);
            for (int i = 0; i < places.Length; i++) Assert.Less(Vector3.Distance(places[i], line.NodeLocal(i)), .01f);
            Assert.IsTrue(line.MastStart, "it starts with a mast");
            Assert.AreEqual(plan.Masts, line.Masts);
            Assert.AreEqual(0, line.FeederList.Count, "a route from the ground has no source");
            Assert.AreEqual(port, line.Port);
            Assert.IsTrue(beams.IsConnected(line));
            Assert.GreaterOrEqual(line.MastCount, 3, "precondition of the bypass");
            Assert.IsNull(beams.Active, "the finished route is not the chain under construction");

            Assert.IsTrue(beams.TryNameRoute(line, "  <Hauptleitung> Nord\n"));
            Assert.AreEqual("Hauptleitung Nord", line.Name);
            Fill(line.Chain.Hopper);
            yield return new WaitForSeconds(2);
            Assert.IsEmpty(director.CheckBalance(), "while it runs");

            // Scenario 10: a bypass from mast 1 to mast 3 while it runs, over a point beside the way.
            Vector3 a = line.NodeLocal(1), b = line.NodeLocal(3);
            RouteOrder bypass = null;
            foreach (float aside in new[] { 5f, -5, 6.5f, -6.5f })
            {
                bypass = new RouteOrder
                {
                    startLine = line.Id, startNode = 1, startNodes = line.NodeCount, endLine = line.Id, endNode = 3, endNodes = line.NodeCount,
                    points = new[] { RoutePlanner.Along(a, b, RoutePlanner.Arc(a, b) / 2, aside) }, tier = tier - 1
                };
                if (beams.PlanRoute(bypass, plan)) break;
            }
            if (line.MastCount == 3)
            {
                // The last mast hands over to the port itself; it cannot become a junction.
                Assert.AreEqual("beam.junctionLast", plan.Reason);
                bypass.endNode = 2;
                Assert.IsTrue(beams.PlanRoute(bypass, plan), plan.Reason);
            }
            Assert.IsTrue(plan.Valid, plan.Reason);
            Assert.AreEqual(2, plan.Junctions);
            // Backwards it would be a circle; nothing is booked.
            credits = freight.Credits;
            var circle = JsonUtility.FromJson<RouteOrder>(JsonUtility.ToJson(bypass));
            (circle.startNode, circle.endNode) = (circle.endNode, circle.startNode);
            Assert.IsFalse(beams.TryBuildRoute(circle, freight, out _, out reason));
            Assert.AreEqual(Localization.Text("link.circle"), reason);
            Assert.AreEqual(credits, freight.Credits);
            beams.PlanRoute(bypass, plan);
            price = plan.Price;
            Assert.IsTrue(beams.TryBuildRoute(bypass, freight, out var second, out reason), reason);
            Assert.AreEqual(credits - price, freight.Credits);
            Assert.IsTrue(second.Branch && second.Into != null);
            Assert.IsFalse(beams.TryBuildRoute(bypass, freight, out _, out reason), "the chain the order was drawn on is another one now");
            Assert.AreEqual(Localization.Text("place.gridChanged"), reason);
            var trunk = beams.FindLine(line.Id);
            var tail = beams.Lines.First(l => l.Port == port);
            Assert.AreEqual("Hauptleitung Nord", tail.Name, "every part keeps the name");
            long carried = second.Chain.Delivered, delivered = tail.Chain.Delivered;
            for (int i = 0; i < 18; i++)
            {
                Fill(trunk.Chain.Hopper);
                yield return new WaitForSeconds(1);
                Assert.IsEmpty(director.CheckBalance(), "with the bypass");
            }
            Assert.Greater(second.Chain.Delivered, carried, "the bypass carries");
            Assert.Greater(tail.Chain.Delivered, delivered, "it reaches the port");

            // Scenario 11: one price for the whole route.
            int upgrade = beams.RouteUpgradePrice(trunk, tier);
            Assert.AreEqual(Enumerable.Range(0, trunk.NodeCount).Sum(n => Mathf.Max(0, beams.UpgradePrice(trunk, n, tier))), upgrade);
            credits = freight.Credits;
            Assert.IsTrue(beams.TryUpgradeRoute(trunk, tier, freight, out reason), reason);
            Assert.AreEqual(credits - upgrade, freight.Credits);
            for (int n = 0; n < trunk.NodeCount; n++) Assert.AreEqual(tier, trunk.Tier(n));
            Assert.IsFalse(beams.TryUpgradeRoute(trunk, tier, freight, out reason), "nothing left to raise");

            // The state survives a round trip with its name.
            string saved = JsonUtility.ToJson(beams.Capture());
            var state = JsonUtility.FromJson<BeamNetworkSnapshot>(saved);
            BeamNetwork.Validate(state, beams.Settings, miner.Planet.Data.Radius);
            beams.Restore(state);
            Assert.AreEqual(saved, JsonUtility.ToJson(beams.Capture()));
            trunk = beams.FindLine(line.Id);
            second = beams.FindLine(second.Id);
            tail = beams.FindLine(tail.Id);
            Assert.AreEqual("Hauptleitung Nord", tail.Name);
            yield return null;

            // Direction: not away from a port, nor so that a junction runs dry; an open route turns and turns back for nothing.
            Assert.AreEqual("route.reversePort", beams.ReverseProblem(tail, out _, out _));
            Assert.IsTrue(beams.TryRemoveFrom(second, 0, freight, bin, out reason), reason);
            Assert.AreEqual(1, beams.JunctionOf(trunk, trunk.MastCount).LeavingLines.Count);
            Throw();
            yield return null;
            yield return new WaitForFixedUpdate();
            var open = new RouteOrder { startLine = trunk.Id, startNode = trunk.MastCount, startNodes = trunk.NodeCount, points = bypass.points, tier = tier };
            Assert.IsTrue(beams.TryBuildRoute(open, freight, out var loose, out reason), reason);
            if (!loose.HasTarget)
            {
                Assert.AreEqual(loose, beams.Active, "an open route goes on with the next mast");
                Assert.AreEqual("route.needPoint", Plan(beams, plan, new RouteOrder { startLine = loose.Id, startNode = loose.MastCount, startNodes = loose.NodeCount, tier = tier }));
                var feet = Enumerable.Range(0, loose.NodeCount).Select(loose.NodeLocal).ToArray();
                // Contracts go on paying while the test waits: every call is judged on its own.
                Assert.IsNull(beams.ReverseProblem(loose, out int there, out _));
                credits = freight.Credits;
                Assert.IsTrue(beams.TryReverseRoute(loose, freight, out reason), reason);
                Assert.AreEqual(credits - there, freight.Credits);
                Assert.IsFalse(loose.Branch);
                Assert.IsNotNull(loose.Into, "it now ends where it began");
                CollectionAssert.AreEqual(feet.Reverse(), Enumerable.Range(0, loose.NodeCount).Select(loose.NodeLocal));
                yield return new WaitForSeconds(1);
                Assert.IsEmpty(director.CheckBalance(), "turned around");
                Assert.IsNull(beams.ReverseProblem(loose, out int back, out _));
                Assert.AreEqual(0, there + back, "there and back costs nothing");
                credits = freight.Credits;
                Assert.IsTrue(beams.TryReverseRoute(loose, freight, out reason), reason);
                Assert.AreEqual(credits - back, freight.Credits);
                Assert.IsTrue(loose.Branch && loose.Into == null);
            }

            // Scenario 12: take down what is left, from the far end of the network to the hopper.
            Assert.IsTrue(beams.TryRemoveFrom(loose, 0, freight, bin, out reason), reason);
            Assert.IsTrue(beams.TryRemoveFrom(tail, 2, freight, bin, out reason) || tail.MastCount < 2, reason);
            Throw();
            Assert.IsEmpty(director.CheckBalance(), "at the end");
            director.CheckDrift();
            Assert.IsEmpty(director.Drifts, string.Join("; ", director.Drifts));
        }

        /// <summary>
        /// The card, the crosshair and the keys: start on the ground, a point, the port; taking points back; the mast's
        /// window names, raises and shortens the route.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCardPlansWithTheCrosshairAndTheWindowChangesTheRoute()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            var planner = miner.Planner;
            var planet = miner.Planet.transform;
            var bin = new HarvestInventory(long.MaxValue / 8);
            var old = NetworkPlayTests.LongestChain(beams);
            int port = old.Port, tier = old.Tier(1);
            Vector3 from = planet.TransformPoint(old.NodeLocal(0)), next = planet.TransformPoint(old.NodeLocal(1));
            Assert.IsTrue(beams.TryRemoveFrom(old, 0, freight, bin, out string reason), reason);
            TestWorldDriver.Director.Ledger.Discard(bin);
            beams.BuildTier = tier - 1;
            Vector3 up = (from - planet.position).normalized;
            miner.Place(Station.CrewLocation.Planet, from + up * 1.2f - Vector3.ProjectOnPlane(next - from, up).normalized * 5,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(next - from, up).normalized, up));
            yield return new WaitForSeconds(.5f);

            // Planner: the route part of the planner (Route, RouteStarted, RoutePoints, RouteReady, ConfirmRoute, "route.startHere").
            // The crosshair is put exactly there for one evaluation; the keys below go the normal way.
            void Aim(Vector3 target, Vector3 eye)
            {
                miner.GetComponentInChildren<Camera>().transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, up));
                planner.Refresh();
            }
            Assert.IsTrue(BuildingCatalog.TryGet("route", out var entry));
            Assert.IsTrue(miner.ChooseBuilding(entry), miner.BuildMessage);
            Assert.AreEqual(BuildChoice.Route, planner.Active);

            Vector3 portPoint = beams.PortPoint(port), outward = Vector3.ProjectOnPlane(from - portPoint, up).normalized;
            Aim(portPoint, portPoint + outward * 5 + up);
            Assert.AreEqual("route.startPort", planner.Preview.Reason, "a port is no start");
            Assert.IsFalse(planner.ConfirmRoute());
            Aim(from, from + up * 9 + outward);
            Assert.IsTrue(planner.Preview.Valid, planner.Status);
            StringAssert.Contains(Localization.Text("route.startHere"), planner.Status);
            Assert.IsTrue(planner.ConfirmRoute());
            Assert.IsTrue(planner.RouteStarted);
            Assert.AreEqual(1, planner.RoutePoints);
            Aim(next, next + up * 9 + outward);
            Assert.IsTrue(planner.ConfirmRoute(), planner.Status);
            Assert.AreEqual(2, planner.RoutePoints);

            // The cancel key takes one step back at a time.
            yield return game.PressMouse(UnityEngine.InputSystem.LowLevel.MouseButton.Right);
            Assert.AreEqual(1, planner.RoutePoints);
            Assert.AreEqual(BuildChoice.Route, planner.Active);

            Aim(portPoint, portPoint + outward * 5 + up);
            Assert.IsTrue(planner.RouteReady, planner.Status);
            Assert.AreEqual(port, planner.Route.Port);
            Assert.AreEqual(port, beams.PreviewPort);
            yield return game.EvidenceFrom("strecke_vorschau", from + Vector3.Cross(up, outward) * 20 + up * 9, portPoint);
            Aim(portPoint, portPoint + outward * 5 + up);
            int price = planner.Route.Price, masts = planner.Route.Masts, lines = beams.Lines.Count;
            Assert.Greater(masts, 0);
            StringAssert.Contains(price.ToString(), planner.Title);
            StringAssert.Contains(masts.ToString(), planner.Status);
            long credits = freight.Credits;
            Assert.IsTrue(planner.ConfirmRoute(), miner.BuildMessage);
            Assert.AreEqual(credits - price, freight.Credits);
            Assert.AreEqual(lines + 1, beams.Lines.Count);
            var line = beams.Lines.First(l => l.Port == port);
            Assert.IsTrue(line.MastStart, "the first point carries a mast");
            Assert.AreEqual(masts, line.Masts);
            Assert.IsFalse(planner.RouteStarted, "ready for the next route");
            Assert.AreEqual(BuildChoice.Route, planner.Active);
            yield return null;

            // A standing mast is a start as well; back once, back twice ends the mode.
            Vector3 mast = planet.TransformPoint(line.NodeLocal(1));
            Aim(mast + up, mast + up * 1.5f + outward * 4);
            Assert.IsTrue(planner.Preview.Valid, planner.Status);
            Assert.IsTrue(planner.ConfirmRoute());
            Assert.AreEqual(0, planner.RoutePoints);
            Assert.IsTrue(planner.RouteStarted);
            yield return game.PressMouse(UnityEngine.InputSystem.LowLevel.MouseButton.Right);
            Assert.IsFalse(planner.RouteStarted);
            yield return game.PressMouse(UnityEngine.InputSystem.LowLevel.MouseButton.Right);
            Assert.AreEqual(BuildChoice.None, planner.Active);

            // The window of a mast: name, tier, taking down from here.
            miner.Place(Station.CrewLocation.Planet, mast + up * 1.2f + outward * 3, Quaternion.LookRotation(-outward, up));
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(miner.OpenDevice(DeviceTarget.Of(line, 1)));
            yield return null;
            Assert.IsInstanceOf<RoutePart>(miner.GetComponent<EarthHud>().Building.Face, "the route is what the window shows");
            GameDriver.Require(RoutePart.NameField).GetComponent<TMPro.TMP_InputField>().text = "Nordleitung";
            GameDriver.Click(RoutePart.RenameButton);
            Assert.AreEqual("Nordleitung", line.Name);
            GameDriver.Click(RoutePart.UpgradeButton);
            for (int n = 0; n < line.NodeCount; n++) Assert.AreEqual(tier, line.Tier(n));
            yield return GameDriver.Evidence("strecke_fenster");
            int nodes = line.NodeCount;
            GameDriver.Click(RoutePart.RemoveFromButton);
            Assert.AreEqual(nodes, line.NodeCount, "the first click asks");
            GameDriver.Click(RoutePart.RemoveFromButton);
            Assert.AreEqual(1, line.NodeCount, miner.BuildMessage);
            yield return null;
            yield return null;
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "the window of a mast that is gone closes");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance());
        }

        private static string Plan(BeamNetwork beams, RoutePlan plan, RouteOrder order)
        {
            beams.PlanRoute(order, plan);
            return plan.Reason;
        }
    }
}
