using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Destination list of the base teleporter (<see cref="TeleportTargets"/>): numbers, distances and reasons.</summary>
    public class TeleportTargetsTests
    {
        private SphereGround ground;
        private BuildSites sites;
        private BuildingLedger ledger;
        private EarthFreight wallet;
        private Func<PlacementRequest, PlacementResult> evaluate;
        private readonly List<TeleportTarget> rows = new List<TeleportTarget>();

        [SetUp]
        public void CreateWorld()
        {
            ground = new SphereGround();
            sites = BuildingFixture.Sites();
            ledger = new BuildingLedger();
            wallet = BuildingFixture.Wallet(16, 1000000);
            evaluate = BuildingFixture.Evaluator(ground);
        }

        private int Place(BuildingKind kind, Vector2Int cell)
        {
            var query = BuildingFixture.At(sites, kind, 0, cell, 0);
            int id = BuildRules.Place(query, ledger, sites, wallet, BuildingFixture.World(ground), evaluate, ground, out var check);
            Assert.Greater(id, 0, $"{kind}: {check.Reason}");
            return id;
        }

        private Vector3 CentreOf(int id)
        {
            var building = ledger.Find(id);
            return SurfaceGrid.Centre(BuildingFixture.Site(sites), building.Address, building.Cells, building.Foot);
        }

        [Test]
        public void TwoTeleportersAreNumberedByIdWithDistances()
        {
            int first = Place(BuildingKind.Teleporter, new Vector2Int(-6, 6));
            Place(BuildingKind.Buffer, new Vector2Int(-10, -10));
            int second = Place(BuildingKind.Teleporter, new Vector2Int(6, 6));
            Vector3 from = CentreOf(first) + new Vector3(0, 0, 3);

            Assert.AreEqual(2, TeleportTargets.List(ledger, sites, from, rows));
            Assert.AreEqual(2, rows.Count, "the buffer is no destination");
            Assert.AreEqual(first, rows[0].Id);
            Assert.AreEqual(1, rows[0].Number);
            Assert.AreEqual(second, rows[1].Id);
            Assert.AreEqual(2, rows[1].Number);
            for (int i = 0; i < rows.Count; i++)
            {
                Assert.IsTrue(rows[i].Usable, $"row {i}");
                Assert.IsNull(rows[i].ReasonKey);
                Assert.AreEqual(CentreOf(rows[i].Id), rows[i].CentreLocal);
                Assert.AreEqual(Vector3.Distance(from, CentreOf(rows[i].Id)), rows[i].Distance, 1e-4f);
            }
            Assert.AreEqual(3f, rows[0].Distance, 1e-3f);
            Assert.Greater(rows[1].Distance, 20f, "12 cells further east");

            // Removing #2 leaves one row; the list is cleared first.
            Assert.IsTrue(BuildRules.Remove(second, ledger, sites, wallet, null, out _, out string reason), reason);
            Assert.AreEqual(1, TeleportTargets.List(ledger, sites, from, rows));
            Assert.AreEqual(first, rows[0].Id);
            Assert.AreEqual(1, rows[0].Number);
            Assert.IsFalse(TeleportTargets.Resolve(second, ledger, out reason));
            Assert.AreEqual(TeleportTargets.GoneKey, reason);

            // A new pad gets the next number; a lower one disappearing moves it down.
            int third = Place(BuildingKind.Teleporter, new Vector2Int(6, 6));
            TeleportTargets.List(ledger, sites, from, rows);
            Assert.AreEqual(third, rows[1].Id);
            Assert.AreEqual(2, rows[1].Number);
            Assert.IsTrue(BuildRules.Remove(first, ledger, sites, wallet, null, out _, out reason), reason);
            TeleportTargets.List(ledger, sites, from, rows);
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(third, rows[0].Id);
            Assert.AreEqual(1, rows[0].Number);
        }

        [Test]
        public void MovingSwitchedOffAndUnsupportedPadsAreListedButNotUsable()
        {
            int first = Place(BuildingKind.Teleporter, new Vector2Int(-6, 6));
            int second = Place(BuildingKind.Teleporter, new Vector2Int(6, 6));
            Vector3 from = CentreOf(first);

            Assert.IsTrue(ledger.SetMoving(second, true));
            TeleportTargets.List(ledger, sites, from, rows);
            Assert.AreEqual(2, rows.Count, "still listed");
            Assert.IsTrue(rows[0].Usable);
            Assert.IsFalse(rows[1].Usable);
            Assert.AreEqual(TeleportTargets.MovingKey, rows[1].ReasonKey);
            Assert.IsFalse(TeleportTargets.Resolve(second, ledger, out string reason));
            Assert.AreEqual(TeleportTargets.MovingKey, reason);
            Assert.IsTrue(ledger.SetMoving(second, false));

            Assert.IsTrue(ledger.SetSwitchedOff(first, true));
            TeleportTargets.List(ledger, sites, from, rows);
            Assert.AreEqual(TeleportTargets.OffKey, rows[0].ReasonKey);
            Assert.IsFalse(rows[0].Usable);
            Assert.IsTrue(rows[1].Usable);
            Assert.IsTrue(ledger.SetSwitchedOff(first, false));

            // The ground under #2 is mined away: support lost.
            Vector3 axis = CentreOf(second);
            ground.Surface = p => Vector3.Angle(p, axis) < 1.2f ? BuildingFixture.PlanetRadius - 6 : BuildingFixture.PlanetRadius;
            Assert.AreEqual(SupportState.Lost, BuildRules.Support(second, ledger, sites, Matrix4x4.identity, ground, out _));
            TeleportTargets.List(ledger, sites, from, rows);
            Assert.AreEqual(2, rows.Count);
            Assert.IsTrue(rows[0].Usable);
            Assert.IsFalse(rows[1].Usable);
            Assert.AreEqual(TeleportTargets.NoSupportKey, rows[1].ReasonKey);
            Assert.IsFalse(TeleportTargets.Resolve(second, ledger, out reason));
            Assert.AreEqual(TeleportTargets.NoSupportKey, reason);
            Assert.IsTrue(TeleportTargets.Resolve(first, ledger, out reason));
            Assert.IsNull(reason);
        }

        [Test]
        public void ResolveRejectsVanishedAndForeignIds()
        {
            int pad = Place(BuildingKind.Teleporter, new Vector2Int(-6, 6));
            int buffer = Place(BuildingKind.Buffer, new Vector2Int(-10, -10));
            Assert.IsTrue(TeleportTargets.Resolve(pad, ledger, out string reason));
            Assert.IsFalse(TeleportTargets.Resolve(buffer, ledger, out reason), "not a teleporter");
            Assert.AreEqual(TeleportTargets.GoneKey, reason);
            Assert.IsFalse(TeleportTargets.Resolve(999, ledger, out reason));
            Assert.AreEqual(TeleportTargets.GoneKey, reason);
            Assert.IsFalse(TeleportTargets.Resolve(pad, null, out reason));
            Assert.AreEqual(TeleportTargets.GoneKey, reason);
            Assert.AreEqual(0, TeleportTargets.List(null, sites, Vector3.zero, rows));
            Assert.AreEqual(0, rows.Count);
        }
    }
}
