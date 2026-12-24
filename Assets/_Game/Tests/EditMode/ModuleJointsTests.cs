using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Construction;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The posts the construction kit sets by itself at the ends of its edge parts (ENTSCHEIDUNGEN.md #479).</summary>
    public sealed class ModuleJointsTests
    {
        private static ModuleAddress AlongX(int x, int y, int level = 0) => new ModuleAddress(0, new Vector2Int(x, y), 2, level, 2);
        private static ModuleAddress AlongY(int x, int y, int level = 0) => new ModuleAddress(0, new Vector2Int(x, y), 3, level, 3);

        private static List<ModuleJoint> Joints(ModuleLedger ledger)
        {
            var joints = new List<ModuleJoint>();
            ModuleJoints.Collect(ledger, joints);
            return joints;
        }

        [Test]
        public void PlatesAndStairsNeedNoPostsAndAnEmptyLedgerHasNone()
        {
            var ledger = new ModuleLedger();
            Assert.AreEqual(0, Joints(ledger).Count);
            Assert.AreEqual(0, Joints(null).Count);
            ledger.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(0, 0), 0, 0));
            ledger.Add(ModuleKind.Stairs, new ModuleAddress(0, new Vector2Int(0, 3), 0, 0));
            ledger.Add(ModuleKind.Corner, new ModuleAddress(0, new Vector2Int(0, 0), 0, 0));
            Assert.AreEqual(0, Joints(ledger).Count, "only edge parts end in posts");
        }

        [Test]
        public void EveryEndOfAnEdgePartGetsOnePostAndSharedEndsShareIt()
        {
            var ledger = new ModuleLedger();
            ledger.Add(ModuleKind.Wall, AlongX(0, 0));
            var joints = Joints(ledger);
            Assert.AreEqual(2, joints.Count, "a free wall: one post at each end");
            Assert.Contains(new ModuleJoint(0, new Vector2Int(0, 0), 0, true), joints);
            Assert.Contains(new ModuleJoint(0, new Vector2Int(2, 0), 0, true), joints);

            // A room of one module: four walls, four corners, four posts.
            ledger.Add(ModuleKind.Wall, AlongX(0, 2));
            ledger.Add(ModuleKind.DoorFrame, AlongY(0, 0));
            ledger.Add(ModuleKind.Wall, AlongY(2, 0));
            joints = Joints(ledger);
            Assert.AreEqual(4, joints.Count);
            foreach (var joint in joints) Assert.IsTrue(joint.Tall);

            // A straight run of two walls: the butt joint in the middle gets its post too.
            ledger.Add(ModuleKind.Wall, AlongX(2, 0));
            Assert.AreEqual(5, Joints(ledger).Count);
            Assert.Contains(new ModuleJoint(0, new Vector2Int(4, 0), 0, true), Joints(ledger));
        }

        [Test]
        public void ThePostIsAsHighAsTheHighestPartThatEndsThere()
        {
            var ledger = new ModuleLedger();
            ledger.Add(ModuleKind.Railing, AlongX(0, 0));
            ledger.Add(ModuleKind.Railing, AlongY(0, 0));
            var joints = Joints(ledger);
            Assert.AreEqual(3, joints.Count);
            foreach (var joint in joints) Assert.IsFalse(joint.Tall, "railings only: low posts");

            int wall = ledger.Add(ModuleKind.Wall, AlongX(-2, 0));
            joints = Joints(ledger);
            Assert.AreEqual(4, joints.Count);
            Assert.Contains(new ModuleJoint(0, new Vector2Int(0, 0), 0, true), joints, "wall meets railing: the high post");
            Assert.Contains(new ModuleJoint(0, new Vector2Int(2, 0), 0, false), joints);
            Assert.IsTrue(ledger.Remove(wall));
            Assert.Contains(new ModuleJoint(0, new Vector2Int(0, 0), 0, false), Joints(ledger), "low again once the wall is gone");

            Assert.Greater(ModuleJoints.Height(true), ModuleJoints.Height(false));
            Assert.AreEqual(ConstructionCatalog.Get(ModuleKind.Wall).Height, ModuleJoints.Height(true), 1e-4f);
            Assert.AreEqual(ConstructionCatalog.Get(ModuleKind.Railing).Height, ModuleJoints.Height(false), 1e-4f);
            Assert.Greater(ModuleJoints.Thickness, ConstructionCatalog.WallThickness, "the post covers the ends of the parts");
        }

        [Test]
        public void LevelsAndSitesKeepTheirOwnPostsAndACornerPartReplacesALowOne()
        {
            var ledger = new ModuleLedger();
            ledger.Add(ModuleKind.Wall, AlongX(0, 0));
            ledger.Add(ModuleKind.Railing, AlongX(0, 0, 4));
            ledger.Add(ModuleKind.Railing, new ModuleAddress(1, new Vector2Int(0, 0), 2, 0, 2));
            var joints = Joints(ledger);
            Assert.AreEqual(6, joints.Count, "two per storey and site");
            Assert.Contains(new ModuleJoint(0, new Vector2Int(0, 0), 4, false), joints);
            Assert.Contains(new ModuleJoint(1, new Vector2Int(2, 0), 0, false), joints);
            for (int i = 1; i < joints.Count; i++) Assert.Less(joints[i - 1].CompareTo(joints[i]), 0, "sorted, no doubles");

            // The player's own corner part stands in for the low post, never for a wall post.
            ledger.Add(ModuleKind.Corner, new ModuleAddress(0, new Vector2Int(0, 0), 0, 4));
            ledger.Add(ModuleKind.Corner, new ModuleAddress(0, new Vector2Int(0, 0), 0, 0));
            joints = Joints(ledger);
            Assert.AreEqual(5, joints.Count);
            Assert.IsFalse(joints.Contains(new ModuleJoint(0, new Vector2Int(0, 0), 4, false)));
            Assert.Contains(new ModuleJoint(0, new Vector2Int(0, 0), 0, true), joints);
        }

        [Test]
        public void APostStandsUprightOnItsRasterNode()
        {
            var sites = new BuildSites(BuildingFixture.PlanetRadius);
            Assert.IsTrue(sites.Reset(Vector3.up * BuildingFixture.PlanetRadius, Vector3.forward));
            var site = BuildingFixture.Site(sites);
            var joint = new ModuleJoint(0, new Vector2Int(2, 4), 4, true);
            ModuleJoints.Pose(site, joint, out Vector3 position, out Quaternion rotation);
            Vector2 plane = SurfaceGrid.PlanePoint(site, position);
            Assert.AreEqual(2 * SurfaceGrid.CellSize, plane.x, 1e-3f);
            Assert.AreEqual(4 * SurfaceGrid.CellSize, plane.y, 1e-3f);
            Assert.AreEqual(4f, SurfaceGrid.HeightAbovePlane(site, position), 1e-3f, "foot at the level of its parts");
            Assert.Less(Vector3.Angle(rotation * Vector3.up, site.Up), .01f);

            // The same point as the end of the wall that makes it.
            var wall = ConstructionCatalog.Get(ModuleKind.Wall);
            ModuleRules.Pose(site, new ModuleAddress(0, new Vector2Int(2, 4), 2, 4, 2), wall, out Vector3 middle, out Quaternion turn);
            Vector3 end = middle + turn * Vector3.right * (wall.Cells.x * SurfaceGrid.CellSize * .5f);
            Vector3 other = middle - turn * Vector3.right * (wall.Cells.x * SurfaceGrid.CellSize * .5f);
            Assert.Less(Mathf.Min(Vector3.Distance(end, position), Vector3.Distance(other, position)), 1e-3f);
        }
    }
}
