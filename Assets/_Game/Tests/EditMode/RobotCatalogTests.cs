using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression.Balancing;
using UnityEditor;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Tests
{
    /// <summary>The robot catalog (Plan 5.1): stable ids, the table values, zone options, limits and hardness by depot level.</summary>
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
            Assert.AreEqual(0, (int)RobotClass.Precision, "the precision robot");
            Assert.AreEqual(1, (int)RobotClass.Giant);
            Assert.AreEqual(2, (int)RobotClass.Sweeper);
            Assert.AreEqual(3, RobotCatalog.Count);
            Assert.AreSame(RobotCatalog.Precision, RobotCatalog.Spec(RobotClass.Precision));
            Assert.AreSame(RobotCatalog.Sweeper, RobotCatalog.Spec(RobotClass.Sweeper));
            Assert.AreSame(RobotCatalog.Giant, RobotCatalog.Spec(RobotClass.Giant));
        }

        [Test]
        public void PrecisionValuesMatchTheDrillRobotAsset()
        {
            var asset = Asset();
            var precision = RobotCatalog.Precision;
            Assert.AreEqual(asset.Price, precision.Price);
            Assert.AreEqual(asset.UnlockAfterContracts, precision.UnlockAfterContracts);
            Assert.AreEqual(asset.HopperCubicMetres, precision.HopperCubicMetres);
            Assert.AreEqual(asset.UnloadRange, precision.UnloadRange, 1e-4f);
            Assert.AreEqual(asset.CubicMetresPerMinute, precision.CubicMetresPerMinute, .01f);
            Assert.AreEqual(240, precision.CubicMetresPerMinute, .01f);

            // At runtime the fleet reads the asset: same values as the table.
            var read = RobotCatalog.From(asset);
            Assert.AreEqual(precision.Price, read.Price);
            Assert.AreEqual(precision.HopperCubicMetres, read.HopperCubicMetres);
            Assert.AreEqual(precision.CubicMetresPerMinute, read.CubicMetresPerMinute, .01f);
            Assert.AreEqual(precision.SecondsPerCubicMetre, read.SecondsPerCubicMetre, 1e-5f);
            Assert.AreEqual(RobotClass.Precision, read.Class);
            Assert.AreSame(RobotCatalog.Precision, RobotCatalog.From(null));
        }

        [Test]
        public void TableOfTheThreeTypes()
        {
            var p = RobotCatalog.Precision;
            var s = RobotCatalog.Sweeper;
            var g = RobotCatalog.Giant;
            Assert.AreEqual((2, 16), (p.DefaultSide, p.DefaultDepth));
            Assert.AreEqual((8, 8), (s.DefaultSide, s.DefaultDepth));
            Assert.AreEqual((16, 32), (g.DefaultSide, g.DefaultDepth));
            Assert.AreEqual((8, 31, 61), (p.SurfaceMetres(2), s.SurfaceMetres(8), g.SurfaceMetres(16)), "typical widths at the surface");
            Assert.AreEqual((1, 2, 4), (p.Plan.Thickness, s.Plan.Thickness, g.Plan.Thickness));
            Assert.AreEqual((240f, 900f, 6100f), (p.CubicMetresPerMinute, s.CubicMetresPerMinute, g.CubicMetresPerMinute));
            Assert.AreEqual((48, 80, 600), (p.HopperCubicMetres, s.HopperCubicMetres, g.HopperCubicMetres));
            Assert.AreEqual((7f, 12f, 16f), (p.UnloadRange, s.UnloadRange, g.UnloadRange));
            Assert.AreEqual((2, 4), (p.Hardness, p.DepotHardness));
            Assert.AreEqual((2, 4), (s.Hardness, s.DepotHardness));
            Assert.AreEqual((3, 4), (g.Hardness, g.DepotHardness));
            Assert.AreEqual((true, false, false), (p.Filter, s.Filter, g.Filter));
            Assert.AreEqual((300, Gate.RobotWorks), (p.Price, p.UnlockAfterContracts));
            Assert.AreEqual((600, Gate.RobotWorks), (s.Price, s.UnlockAfterContracts));
            Assert.AreEqual((3000, Gate.RobotWorks), (g.Price, g.UnlockAfterContracts));
            Assert.AreEqual((false, true, false), (p.NeedsDepot, s.NeedsDepot, g.NeedsDepot));
            Assert.AreEqual(60f / 900, s.SecondsPerCubicMetre, 1e-6f);
        }

        [Test]
        public void ZoneSizesAndDepthsStepThroughTheCatalog()
        {
            foreach (var spec in new[] { RobotCatalog.Precision, RobotCatalog.Sweeper, RobotCatalog.Giant })
            {
                Assert.IsTrue(spec.IsValidSide(spec.DefaultSide) && spec.IsValidDepth(spec.DefaultDepth), spec.Class.ToString());
                Assert.AreEqual(RobotSpec.Unlimited, spec.Depths[spec.Depths.Count - 1], "down to the core is the last choice");
                foreach (int side in spec.Sides)
                {
                    Assert.AreEqual(0, side & (side - 1), "tiles of any two sizes nest: powers of two");
                    Assert.AreEqual(0, side % spec.Plan.PieceFields, "a zone divides into whole pieces");
                }
                foreach (int depth in spec.Depths) Assert.AreEqual(0, depth % spec.Plan.Thickness, "a depth ends on a whole shell");
            }
            var sweeper = RobotCatalog.Sweeper;
            Assert.AreEqual(4, sweeper.StepSide(8, -1));
            Assert.AreEqual(4, sweeper.StepSide(4, -1), "stops at the end of the list");
            Assert.AreEqual(8, sweeper.StepSide(8, 1));
            Assert.AreEqual(8, sweeper.StepSide(5, 1), "an unknown size falls back to the default");
            Assert.AreEqual(RobotSpec.Unlimited, sweeper.StepDepth(16, 1));
            Assert.AreEqual(16, sweeper.StepDepth(RobotSpec.Unlimited, -1));
            Assert.AreEqual(4, sweeper.StepDepth(4, -1));

            // Depth below the stand on a whole shell; unlimited ends at the core shell.
            Assert.AreEqual(308, RobotCatalog.Giant.FloorFor(340.6f, 32));
            Assert.AreEqual(325, RobotCatalog.Precision.FloorFor(340.6f, 16));
            Assert.AreEqual(0, RobotCatalog.Giant.FloorFor(340, RobotSpec.Unlimited));
            Assert.AreEqual(0, RobotCatalog.Giant.FloorFor(40, 64));
        }

        [Test]
        public void LimitsFollowTheDepotLevel()
        {
            Assert.AreEqual(new[] { 1, 3, 5 }, new[] { RobotCatalog.LimitFor(RobotClass.Precision, 0), RobotCatalog.LimitFor(RobotClass.Precision, 1),
                RobotCatalog.LimitFor(RobotClass.Precision, 2) });
            Assert.AreEqual(new[] { 0, 2, 4 }, new[] { RobotCatalog.LimitFor(RobotClass.Sweeper, 0), RobotCatalog.LimitFor(RobotClass.Sweeper, 1),
                RobotCatalog.LimitFor(RobotClass.Sweeper, 2) });
            Assert.AreEqual(new[] { 6, 6, 6 }, new[] { RobotCatalog.LimitFor(RobotClass.Giant, 0), RobotCatalog.LimitFor(RobotClass.Giant, 1),
                RobotCatalog.LimitFor(RobotClass.Giant, 2) });
            Assert.AreEqual(1, RobotCatalog.LimitFor(RobotClass.Precision, -3), "levels are clamped");
            Assert.AreEqual(5, RobotCatalog.LimitFor(RobotClass.Precision, 9));
            Assert.AreEqual(5, RobotCatalog.Precision.MaxLimit);
            Assert.AreEqual(4, RobotCatalog.Sweeper.MaxLimit);
            Assert.AreEqual(RobotCatalog.GiantLimit, RobotCatalog.Giant.MaxLimit);
        }

        [Test]
        public void HardnessFollowsDepotAndContractFloors()
        {
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Precision, 0, 20));
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Sweeper, 0, 20));
            Assert.AreEqual(3, RobotCatalog.HardnessFor(RobotClass.Giant, 0, 20));
            // Depot stage 2 opens every layer above the core shell, never before the floors (H3 with the resonator, H4 with the open pit).
            Assert.AreEqual(4, RobotCatalog.HardnessFor(RobotClass.Precision, 2, Gate.OpenPit));
            Assert.AreEqual((2, 3, 4), (RobotCatalog.HardnessFor(RobotClass.Sweeper, 2, Gate.Resonator - 1),
                RobotCatalog.HardnessFor(RobotClass.Sweeper, 2, Gate.Resonator), RobotCatalog.HardnessFor(RobotClass.Sweeper, 2, Gate.OpenPit)));
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Precision, 2, Gate.Resonator - 1));
            Assert.AreEqual(3, RobotCatalog.HardnessFor(RobotClass.Precision, 2, Gate.Resonator));
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Precision, 1, 20), "depot stage 1 gives no class");
            Assert.AreEqual(3, RobotCatalog.HardnessFor(RobotClass.Giant, 2, Gate.Resonator));
            Assert.AreEqual(4, RobotCatalog.HardnessFor(RobotClass.Giant, 2, Gate.OpenPit));
            Assert.AreEqual(2, RobotCatalog.HardnessFor(RobotClass.Giant, 0, Gate.RobotWorks), "the giant robot digs H2 until the resonator is up");
            Assert.AreEqual(3, RobotCatalog.HardnessFor(RobotClass.Giant, 0, Gate.Resonator));
            for (int contracts = 0; contracts <= 16; contracts++)
            for (int depot = 0; depot <= 2; depot++)
            foreach (var type in new[] { RobotClass.Precision, RobotClass.Sweeper, RobotClass.Giant })
            {
                int hardness = RobotCatalog.HardnessFor(type, depot, contracts);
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
