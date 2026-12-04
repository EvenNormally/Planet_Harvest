using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression.Balancing;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>The robot catalog (Plan 5.1): stable ids, the table values, area options, limits and hardness by depot level.</summary>
    public class RobotCatalogTests
    {
        private const string DrillRobotPath = "Assets/_Game/ScriptableObjects/DrillRobot.asset";

        private static RobotSettings Asset()
        {
            var settings = AssetDatabase.LoadAssetAtPath<RobotSettings>(DrillRobotPath);
            Assert.NotNull(settings, DrillRobotPath);
            return settings;
        }

        [Test]
        public void TypeIdsAreStableSaveData()
        {
            Assert.AreEqual(0, (int)RobotClass.Drill, "the precision robot is the former drill robot");
            Assert.AreEqual(1, (int)RobotClass.Giant);
            Assert.AreEqual(2, (int)RobotClass.Sweeper);
            Assert.AreEqual(3, RobotCatalog.Count);
            Assert.AreSame(RobotCatalog.Precision, RobotCatalog.Spec(RobotClass.Drill));
            Assert.AreSame(RobotCatalog.Sweeper, RobotCatalog.Spec(RobotClass.Sweeper));
            Assert.AreSame(RobotCatalog.Giant, RobotCatalog.Spec(RobotClass.Giant));
            Assert.IsTrue(RobotCatalog.IsKnown(2));
            Assert.IsFalse(RobotCatalog.IsKnown(3));
            Assert.IsFalse(RobotCatalog.IsKnown(-1));
        }

        [Test]
        public void PrecisionValuesMatchTheDrillRobotAsset()
        {
            var asset = Asset();
            var precision = RobotCatalog.Precision;
            Assert.AreEqual(asset.Price, precision.Price);
            Assert.AreEqual(asset.UnlockAfterContracts, precision.UnlockAfterContracts);
            Assert.AreEqual(asset.Width, precision.DefaultWidth);
            Assert.AreEqual(asset.Length, precision.DefaultLength);
            Assert.AreEqual(asset.Depth, precision.DefaultDepth);
            Assert.AreEqual(asset.HopperCubicMetres, precision.HopperCubicMetres);
            Assert.AreEqual(asset.UnloadRange, precision.UnloadRange, 1e-4f);
            Assert.AreEqual(asset.CubicMetresPerMinute, precision.CubicMetresPerMinute, .01f, "raw rate = stroke volume / stroke time");
            Assert.AreEqual(240, precision.CubicMetresPerMinute, .01f);
            Assert.LessOrEqual(asset.StrokeCubicMetres, asset.HopperCubicMetres, "a stroke fits the hopper (no wait full between strokes)");
            Assert.AreEqual(DrillRobot.Hardness, precision.Hardness);

            // At runtime the fleet reads the asset: same values as the table.
            var read = RobotCatalog.From(asset);
            Assert.AreEqual(precision.Price, read.Price);
            Assert.AreEqual(precision.HopperCubicMetres, read.HopperCubicMetres);
            Assert.AreEqual(precision.CubicMetresPerMinute, read.CubicMetresPerMinute, .01f);
            Assert.AreEqual(precision.SecondsPerCubicMetre, read.SecondsPerCubicMetre, 1e-5f);
            Assert.AreEqual(RobotClass.Drill, read.Class);
            Assert.AreSame(RobotCatalog.Precision, RobotCatalog.From(null));
        }

        [Test]
        public void GiantValuesComeFromTheGiantSpec()
        {
            var giant = RobotCatalog.Giant;
            Assert.AreEqual(GiantRobotSpec.Price, giant.Price);
            Assert.AreEqual(GiantRobotSpec.UnlockAfterContracts, giant.UnlockAfterContracts);
            Assert.AreEqual(GiantRobotSpec.Width, giant.DefaultWidth);
            Assert.AreEqual(GiantRobotSpec.Length, giant.DefaultLength);
            Assert.AreEqual(GiantRobotSpec.Depth, giant.DefaultDepth);
            Assert.AreEqual(GiantRobotSpec.HopperCubicMetres, giant.HopperCubicMetres);
            Assert.AreEqual(GiantRobotSpec.HopperCapacity, giant.HopperCapacity);
            Assert.AreEqual(GiantRobotSpec.UnloadRange, giant.UnloadRange);
            Assert.AreEqual(GiantRobotSpec.Hardness, giant.Hardness);
            Assert.AreEqual(GiantRobotSpec.StrokePause, giant.StrokePause);
            Assert.AreEqual(0, giant.SecondsPerCubicMetre, "the giant robot keeps its fixed stroke pause");
            Assert.AreEqual(GiantRobotSpec.FleetLimit, giant.LimitAt(0));
            Assert.AreEqual(6100, giant.CubicMetresPerMinute, 1);
        }

        [Test]
        public void TableOfPlanSectionFive()
        {
            var p = RobotCatalog.Precision;
            var s = RobotCatalog.Sweeper;
            var g = RobotCatalog.Giant;
            Assert.AreEqual((8, 8, 4), (p.DefaultWidth, p.DefaultLength, p.DefaultDepth));
            Assert.AreEqual((24, 24, 2), (s.DefaultWidth, s.DefaultLength, s.DefaultDepth));
            Assert.AreEqual((64, 64, 32), (g.DefaultWidth, g.DefaultLength, g.DefaultDepth));
            Assert.AreEqual(900, s.CubicMetresPerMinute, .01f);
            Assert.AreEqual((12, 80, 600), (p.HopperCubicMetres, s.HopperCubicMetres, g.HopperCubicMetres));
            Assert.AreEqual((7f, 12f, 16f), (p.UnloadRange, s.UnloadRange, g.UnloadRange));
            Assert.AreEqual((2, 3), (p.Hardness, p.DepotHardness));
            Assert.AreEqual((2, 2), (s.Hardness, s.DepotHardness));
            Assert.AreEqual((3, 4), (g.Hardness, g.DepotHardness));
            Assert.IsTrue(p.Filter);
            Assert.IsFalse(s.Filter);
            Assert.IsFalse(g.Filter);
            Assert.AreEqual((80, 3), (p.Price, p.UnlockAfterContracts));
            Assert.AreEqual((600, 5), (s.Price, s.UnlockAfterContracts));
            Assert.IsTrue(s.NeedsDepot);
            Assert.IsFalse(p.NeedsDepot);
            Assert.AreEqual((1200, 6), (g.Price, g.UnlockAfterContracts));
            Assert.AreEqual(60f / 900, s.SecondsPerCubicMetre, 1e-6f);
            Assert.AreEqual(60f / 240, p.SecondsPerCubicMetre, 1e-6f);
        }

        [Test]
        public void ChoosableAreasAndClamping()
        {
            Assert.IsTrue(RobotCatalog.IsValidArea(RobotClass.Drill, 4, 4, 2));
            Assert.IsTrue(RobotCatalog.IsValidArea(RobotClass.Drill, 8, 8, 8));
            Assert.IsTrue(RobotCatalog.IsValidArea(RobotClass.Drill, 6, 4, 4));
            Assert.IsFalse(RobotCatalog.IsValidArea(RobotClass.Drill, 10, 8, 4));
            Assert.IsFalse(RobotCatalog.IsValidArea(RobotClass.Drill, 4, 4, 3));
            Assert.IsTrue(RobotCatalog.IsValidArea(RobotClass.Sweeper, 16, 16, 1));
            Assert.IsTrue(RobotCatalog.IsValidArea(RobotClass.Sweeper, 32, 32, 3));
            Assert.IsFalse(RobotCatalog.IsValidArea(RobotClass.Sweeper, 24, 24, 4), "the sweeper digs at most 3 m deep");
            Assert.IsFalse(RobotCatalog.IsValidArea(RobotClass.Sweeper, 8, 8, 2), "no sweeper area below 16 × 16 m");
            Assert.IsTrue(RobotCatalog.IsValidArea(RobotClass.Giant, 32, 32, 16));
            Assert.IsTrue(RobotCatalog.IsValidArea(RobotClass.Giant, 64, 64, 32));
            Assert.IsFalse(RobotCatalog.IsValidArea(RobotClass.Giant, 40, 64, 32));

            int w = 5, l = 9, d = 3;
            RobotCatalog.Clamp(RobotClass.Drill, ref w, ref l, ref d);
            Assert.AreEqual((4, 8, 2), (w, l, d), "nearest option, ties to the smaller one");
            w = 100; l = 0; d = 9;
            RobotCatalog.Clamp(RobotClass.Sweeper, ref w, ref l, ref d);
            Assert.AreEqual((32, 16, 3), (w, l, d));
            w = 50; l = 33; d = 20;
            RobotCatalog.Clamp(RobotClass.Giant, ref w, ref l, ref d);
            Assert.AreEqual((48, 32, 16), (w, l, d));

            // Every option builds a valid work area of its class.
            foreach (var type in new[] { RobotClass.Drill, RobotClass.Sweeper, RobotClass.Giant })
            {
                var spec = RobotCatalog.Spec(type);
                foreach (int side in spec.Sides)
                foreach (int depth in spec.Depths)
                    Assert.DoesNotThrow(() => new RobotWorkArea(new UnityEngine.Vector3Int(0, 100, 0), side, side, depth, type),
                        $"{type} {side}×{side}×{depth}");
            }
        }

        [Test]
        public void LimitsFollowTheDepotLevel()
        {
            Assert.AreEqual(new[] { 1, 3, 5 }, new[] { RobotCatalog.LimitFor(RobotClass.Drill, 0), RobotCatalog.LimitFor(RobotClass.Drill, 1),
                RobotCatalog.LimitFor(RobotClass.Drill, 2) });
            Assert.AreEqual(new[] { 0, 2, 4 }, new[] { RobotCatalog.LimitFor(RobotClass.Sweeper, 0), RobotCatalog.LimitFor(RobotClass.Sweeper, 1),
                RobotCatalog.LimitFor(RobotClass.Sweeper, 2) });
            Assert.AreEqual(new[] { 6, 6, 6 }, new[] { RobotCatalog.LimitFor(RobotClass.Giant, 0), RobotCatalog.LimitFor(RobotClass.Giant, 1),
                RobotCatalog.LimitFor(RobotClass.Giant, 2) });
            Assert.AreEqual(1, RobotCatalog.LimitFor(RobotClass.Drill, -3), "levels are clamped");
            Assert.AreEqual(5, RobotCatalog.LimitFor(RobotClass.Drill, 9));
            Assert.AreEqual(5, RobotCatalog.Precision.MaxLimit);
            Assert.AreEqual(4, RobotCatalog.Sweeper.MaxLimit);
            Assert.AreEqual(GiantRobotSpec.FleetLimit, RobotCatalog.Giant.MaxLimit);
        }

        [Test]
        public void HardnessFollowsDepotAndContractFloors()
        {
            // Depot level 0: today's values.
            Assert.AreEqual(DrillRobot.Hardness, RobotCatalog.HardnessFor(RobotClass.Drill, 0, 20));
            Assert.AreEqual(GiantRobotSpec.Hardness, RobotCatalog.HardnessFor(RobotClass.Giant, 0, 20));
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Sweeper, 2, 20), "the sweeper never cuts more than H2");
            // Depot stage 2 adds a class, never before the floors of decision #143 (H3 from 5, H4 from 9).
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Drill, 2, 4));
            Assert.AreEqual(3, RobotCatalog.HardnessFor(RobotClass.Drill, 2, 5));
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Drill, 1, 20), "depot stage 1 gives no class");
            Assert.AreEqual(3, RobotCatalog.HardnessFor(RobotClass.Giant, 2, 8));
            Assert.AreEqual(4, RobotCatalog.HardnessFor(RobotClass.Giant, 2, 9));
            for (int contracts = 0; contracts <= 16; contracts++)
            for (int depot = 0; depot <= 2; depot++)
            foreach (var type in new[] { RobotClass.Drill, RobotClass.Sweeper, RobotClass.Giant })
            {
                int hardness = RobotCatalog.HardnessFor(type, depot, contracts);
                if (hardness > RobotCatalog.Spec(type).Hardness)
                    Assert.GreaterOrEqual(contracts, ProgressionBalance.MinimumContracts(hardness), $"{type} depot {depot}");
                Assert.Less(hardness, 5, "no robot reaches H5");
            }
        }

        [Test]
        public void MaterialFilterBits()
        {
            int iron = MaterialFilter.Only(MaterialId.IronOre);
            Assert.AreEqual(1 << (int)MaterialId.IronOre, iron);
            Assert.IsTrue(MaterialFilter.Allows(iron, MaterialId.IronOre));
            Assert.IsFalse(MaterialFilter.Allows(iron, MaterialId.Stone));
            Assert.IsTrue(MaterialFilter.Allows(MaterialFilter.All, MaterialId.Stone), "0 mines everything");
            int both = MaterialFilter.With(iron, MaterialId.CopperOre, true);
            Assert.IsTrue(MaterialFilter.Allows(both, MaterialId.CopperOre));
            Assert.AreEqual(iron, MaterialFilter.With(both, MaterialId.CopperOre, false));
            Assert.IsTrue(MaterialFilter.IsValid(both));
            Assert.IsFalse(MaterialFilter.IsValid(MaterialFilter.Bit(MaterialId.Water)), "water is pumped, not mined");
            Assert.IsFalse(MaterialFilter.IsValid(MaterialFilter.Bit(MaterialId.PlanetHeart)));
            Assert.IsFalse(MaterialFilter.IsValid(1), "bit 0 (air) is never a material");
            Assert.IsTrue(RobotCatalog.Precision.IsValidFilter(iron));
            Assert.IsFalse(RobotCatalog.Sweeper.IsValidFilter(iron), "only precision robots filter");
            Assert.IsTrue(RobotCatalog.Sweeper.IsValidFilter(MaterialFilter.All));
        }
    }
}
