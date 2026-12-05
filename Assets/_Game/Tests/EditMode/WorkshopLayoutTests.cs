using System;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Geometry of the walk-in workshop hall (<see cref="WorkshopLayout"/> hall members) for every quarter turn.</summary>
    public class WorkshopLayoutTests
    {
        private const float Foot = -.4f;
        private const float Close = 2e-3f;
        private static readonly Vector2Int Cell = new Vector2Int(-3, 2);

        private static BuildSite Site() => BuildingFixture.Site(BuildingFixture.Sites());

        private static void Near(Vector3 expected, Vector3 actual, string message) =>
            Assert.Less(Vector3.Distance(expected, actual), Close, $"{message}: expected {expected:F4}, got {actual:F4}");

        private static bool Inside(RectInt rect, Vector2Int cell) =>
            cell.x >= rect.xMin && cell.x < rect.xMax && cell.y >= rect.yMin && cell.y < rect.yMax;

        [Test]
        public void HallPointsFollowTheSurfaceGridForEveryTurn()
        {
            var site = Site();
            for (int turns = 0; turns < 4; turns++)
            {
                var address = new GridAddress(0, Cell, turns);
                string label = $"turns {turns}";
                Near(SurfaceGrid.Centre(site, address, WorkshopLayout.HallCells, Foot),
                    WorkshopLayout.HallPoint(site, address, Foot, Vector3.zero), label + " origin = footprint centre");
                Near(SurfaceGrid.FrontCentre(site, address, WorkshopLayout.HallCells, Foot),
                    WorkshopLayout.HallPoint(site, address, Foot, new Vector3(0, 0, WorkshopLayout.HallHalfDepth)), label + " +z = front");

                var hall = new Vector3(2.5f, 1.2f, -3.1f);
                Vector3 right = SurfaceGrid.Right(site, turns), forward = SurfaceGrid.Forward(site, turns);
                Vector3 expected = SurfaceGrid.Centre(site, address, WorkshopLayout.HallCells, Foot) + right * hall.x + site.Up * hall.y +
                                   forward * hall.z;
                Near(expected, WorkshopLayout.HallPoint(site, address, Foot, hall), label + " point");
                Near(right * hall.x + site.Up * hall.y + forward * hall.z, WorkshopLayout.HallDirection(site, address, hall), label + " direction");
                Near(hall, WorkshopLayout.ToHall(site, address, Foot, expected), label + " round trip");

                // The apron lies on the −x side, where the gate opens.
                RectInt apron = WorkshopLayout.ApronRect(address);
                var apronCentre = new Vector2((apron.xMin + apron.width * .5f) * SurfaceGrid.CellSize,
                    (apron.yMin + apron.height * .5f) * SurfaceGrid.CellSize);
                Vector3 apronPoint = WorkshopLayout.HallPoint(site, address, Foot,
                    new Vector3(-WorkshopLayout.HallHalfWidth - WorkshopLayout.ApronDepth * .5f, 0, 0));
                Assert.Less(Vector2.Distance(apronCentre, SurfaceGrid.PlanePoint(site, apronPoint)), Close, label + " apron centre");
                Assert.AreEqual(6 * 12, apron.width * apron.height * 4, label + " apron 6 × 12 m");
                Assert.IsFalse(BuildingLedger.Overlaps(apron, WorkshopLayout.HallRect(address)), label);
                // Version 19: the catalogue workshop is the hall, its kept-free cells are the apron.
                Assert.AreEqual(WorkshopLayout.HallRect(address), SurfaceGrid.Cells(address, BuildingCatalog.Get(BuildingKind.Workshop).Cells), label);
                Assert.AreEqual(apron, WorkshopLayout.Exit(address), label + " old exit = apron");

                Vector3 exit = WorkshopLayout.ExitAxis(site, address);
                Near(-right, exit, label + " exit = −x");
                Near(WorkshopLayout.DeliveryForward(site, address), exit, label + " same side as the old exit");
                Vector3 gate = WorkshopLayout.GateCentre(site, address, Foot);
                Assert.IsTrue(Inside(apron, SurfaceGrid.CellOf(site, gate + exit * .5f)), label + " outside the gate: apron");
                Assert.IsTrue(Inside(WorkshopLayout.HallRect(address), SurfaceGrid.CellOf(site, gate - exit * .5f)), label + " inside: hall");

                WorkshopLayout.BayPose(site, address, Foot, out Vector3 bay, out Vector3 bayForward);
                Near(WorkshopLayout.HallPoint(site, address, Foot, WorkshopLayout.BaySocket), bay, label + " bay socket");
                Near(exit, bayForward, label + " small vehicles face the gate");
                Assert.IsTrue(WorkshopLayout.InBay(WorkshopLayout.ToHall(site, address, Foot, bay)), label);
                Vector3 console = WorkshopLayout.ConsolePoint(site, address, Foot);
                Assert.IsTrue(Inside(WorkshopLayout.HallRect(address), SurfaceGrid.CellOf(site, console)), label + " console inside");
                Assert.IsFalse(WorkshopLayout.InBay(WorkshopLayout.ToHall(site, address, Foot, console)), label + " console outside the bay");
                Assert.AreEqual(Foot, SurfaceGrid.HeightAbovePlane(site, console), Close, label + " at the foot height");
            }
        }

        [Test]
        public void TheBayIsBlockedByPlayersAndParkedVehiclesInside()
        {
            Assert.IsTrue(WorkshopLayout.InBay(WorkshopLayout.BaySocket));
            Assert.IsTrue(WorkshopLayout.InBay(WorkshopLayout.BayCentre));
            Assert.IsFalse(WorkshopLayout.InBay(WorkshopLayout.ConsoleSocket));
            Assert.IsFalse(WorkshopLayout.InBay(new Vector3(-6.85f, 0, 0)), "in the wall");
            Assert.IsFalse(WorkshopLayout.InBay(new Vector3(-2, 0, 3)), "on the footpath side");
            Assert.IsFalse(WorkshopLayout.InBay(new Vector3(-2, WorkshopLayout.InnerHeight + .5f, 0)), "above the roof");
            Near(new Vector3(4, 1.8f, 3), WorkshopLayout.BayHalf, "8 × 3.6 × 6 m spawn volume");

            var inside = new[] { new Vector3(5, 0, 4), new Vector3(-1, .2f, 0) };
            var outside = new[] { new Vector3(5, 0, 4), new Vector3(-12, 0, -1) };
            Assert.IsTrue(WorkshopLayout.BayBlocked(inside, ReadOnlySpan<Vector3>.Empty), "a player stands in the bay");
            Assert.IsFalse(WorkshopLayout.BayBlocked(outside, ReadOnlySpan<Vector3>.Empty), "players at the console and on the apron");
            Assert.IsTrue(WorkshopLayout.BayBlocked(outside, new[] { WorkshopLayout.BaySocket }), "a parked vehicle");
            Assert.IsFalse(WorkshopLayout.BayBlocked(ReadOnlySpan<Vector3>.Empty, ReadOnlySpan<Vector3>.Empty));
        }

        [Test]
        public void AssemblyCandidatesLieOutsideNearestFirst()
        {
            var site = Site();
            var footprint = new Vector2(5.5f, 10);
            var positions = new Vector3[20];
            var forwards = new Vector3[20];
            for (int turns = 0; turns < 4; turns++)
            {
                var address = new GridAddress(0, Cell, turns);
                string label = $"turns {turns}";
                int count = WorkshopLayout.AssemblyCandidates(site, address, Foot, footprint, positions, forwards);
                Assert.AreEqual(15, count, label);
                Assert.AreEqual(WorkshopLayout.MaxAssemblyCandidates, count);

                Vector3 first = WorkshopLayout.ToHall(site, address, Foot, positions[0]);
                Near(new Vector3(-7 - 6 - 1 - 5, 0, -1), first, label + " near edge 1 m beyond the apron, on the exit axis");
                float[] laterals = { 0, 4, -4, 8, -8 };
                Vector3 gate = WorkshopLayout.GateCentre(site, address, Foot);
                float previous = 0;
                RectInt hall = WorkshopLayout.HallRect(address), apron = WorkshopLayout.ApronRect(address);
                for (int i = 0; i < count; i++)
                {
                    Vector3 local = WorkshopLayout.ToHall(site, address, Foot, positions[i]);
                    Assert.AreEqual(-19 - 4 * (i / 5), local.x, Close, $"{label} candidate {i}: row");
                    Assert.AreEqual(-1 + laterals[i % 5], local.z, Close, $"{label} candidate {i}: lateral");
                    Assert.AreEqual(Foot, SurfaceGrid.HeightAbovePlane(site, positions[i]), Close, $"{label} candidate {i}: foot height");
                    Near(WorkshopLayout.ExitAxis(site, address), forwards[i], $"{label} candidate {i} faces outward");
                    float distance = Vector3.Distance(gate, positions[i]);
                    Assert.GreaterOrEqual(distance, previous - Close, $"{label} candidate {i}: nearest first");
                    previous = distance;

                    RectInt zone = WorkshopLayout.ZoneCells(address, footprint, i);
                    Assert.IsFalse(BuildingLedger.Overlaps(zone, hall), $"{label} candidate {i} overlaps the hall");
                    Assert.IsFalse(BuildingLedger.Overlaps(zone, apron), $"{label} candidate {i} overlaps the apron");
                    Assert.IsTrue(Inside(zone, SurfaceGrid.CellOf(site, positions[i])), $"{label} candidate {i}: zone covers its centre");
                    Assert.GreaterOrEqual(Math.Max(zone.width, zone.height) * SurfaceGrid.CellSize, footprint.y, label);
                    Assert.GreaterOrEqual(Math.Min(zone.width, zone.height) * SurfaceGrid.CellSize, footprint.x, label);
                }
            }

            var address0 = new GridAddress(0, Cell, 0);
            Assert.AreEqual(4, WorkshopLayout.AssemblyCandidates(site, address0, Foot, footprint, new Vector3[4], new Vector3[9]), "limited by the arrays");
            Assert.AreEqual(0, WorkshopLayout.AssemblyCandidates(site, address0, Foot, footprint, null, forwards));
        }
    }
}
