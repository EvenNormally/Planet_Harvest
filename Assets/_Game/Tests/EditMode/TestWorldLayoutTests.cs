using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.TestWorld;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Ground plan and baked terrain of the test world: plots stay apart, every shape measures what it promises.</summary>
    public class TestWorldLayoutTests
    {
        private const string SettingsPath = "Assets/_Game/ScriptableObjects/TestWorld.asset";
        private const float R = TestWorldLayout.Radius;
        private static EarthPlanetField field;

        private static EarthPlanetField Field
        {
            get
            {
#if UNITY_EDITOR
                field ??= UnityEditor.AssetDatabase.LoadAssetAtPath<EarthPlanetSettings>(SettingsPath).CreateField();
#endif
                return field;
            }
        }

        private static Vector3 At(string plot, float x, float height, float z) => TestWorldLayout.Point(plot, x, z) * (R + height);
        private static float Ground(string plot, float x, float z) => Field.SurfaceRadius(TestWorldLayout.Point(plot, x, z)) - R;
        private static bool Solid(string plot, float x, float height, float z) => Field.Density(At(plot, x, height, z)) > 0;

        [Test]
        public void PlotsDoNotOverlapAndLieInTheCap()
        {
            var plots = TestWorldLayout.Plots;
            Assert.AreEqual(plots.Count, plots.Select(p => p.Id).Distinct().Count(), "plot ids are unique");
            for (int i = 0; i < plots.Count; i++)
            {
                Assert.Less(plots[i].Distance + plots[i].Radius, TestWorldLayout.CapRadius, plots[i].Id + " inside the cap");
                for (int j = 0; j < i; j++)
                {
                    float gap = TestWorldLayout.Arc(TestWorldLayout.Direction(plots[i]), TestWorldLayout.Direction(plots[j])) - plots[i].Radius - plots[j].Radius;
                    Assert.GreaterOrEqual(gap, -.01f, plots[i].Id + " and " + plots[j].Id + " overlap");
                }
            }
        }

        /// <summary>
        /// Every chain that delivers runs straight to a port on its own side of the cannon as it is modelled now: neither under
        /// the deck nor over a ramp, where no mast may stand, and no port gets more chains than it takes.
        /// </summary>
        [Test]
        public void DeliveringStationsLieInFrontOfTheirPort()
        {
#if UNITY_EDITOR
            var library = UnityEditor.AssetDatabase.LoadAssetAtPath<Art.ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            var program = UnityEditor.AssetDatabase.LoadAssetAtPath<Progression.ElevatorContractSet>(
                "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();
            var model = Object.Instantiate(library.Prefab(Art.GameModel.SpaceElevator));
            try
            {
                var rig = new Logistics.SpaceElevatorRig(model.transform);
                rig.UseWaterPort(program.IndexOf(MaterialId.Water) + 1);
                // The elevator stands with its main ramp towards the landing site (EarthElevator.Place).
                Vector3 up = TestWorldLayout.Centre;
                var frame = Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(TestWorldLayout.Spawn - up, up), up));
                static float Bearing(Vector3 local) => Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                Assert.AreEqual(2, rig.Ramps.Count);
                foreach (var (id, material) in TestWorldLayout.Ports)
                {
                    var port = rig.PortOf(program.IndexOf(material) + 1);
                    Assert.IsNotNull(port, material + " has a port");
                    float from = Bearing(frame * TestWorldLayout.Direction(TestWorldLayout.Plot(id))), way = Mathf.DeltaAngle(from, Bearing(port.Receiver));
                    Assert.Less(Mathf.Abs(way), 45, $"{id}: the port of {material} lies on its side of the cannon");
                    foreach (var ramp in rig.Ramps)
                    {
                        float across = Mathf.DeltaAngle(from, Bearing(model.transform.InverseTransformPoint(ramp.Straight.position)));
                        Assert.IsFalse(across * way > 0 && Mathf.Abs(across) < Mathf.Abs(way), $"{id}: a ramp lies between the plot and the port of {material}");
                    }
                }
                int limit = Progression.LogisticsTiers.LinesPerPort(Machines.RobotCatalog.Giant.UnlockAfterContracts);
                foreach (var group in TestWorldLayout.Ports.GroupBy(p => p.material))
                    Assert.LessOrEqual(group.Count(), limit, group.Key + ": chains at one port at the stage of the test world");
            }
            finally { Object.DestroyImmediate(model); }
#endif
        }

        [Test]
        public void PlannedBuildingGridsStayApartAndCoverTheStationsThatBuild()
        {
            var sites = new BuildSites(R);
            Assert.IsTrue(sites.Reset(TestWorldLayout.Centre * R, Vector3.ProjectOnPlane(Vector3.forward, TestWorldLayout.Centre).normalized));
            foreach (var at in TestWorldLayout.Sites)
                Assert.AreEqual(SiteFounding.Founded, sites.Found(TestWorldLayout.Direction(at.x, at.y) * R, Vector3.ProjectOnPlane(Vector3.forward,
                    TestWorldLayout.Direction(at.x, at.y)).normalized, out _), "grid at " + at);
            foreach (var id in new[] { "29", "34", "39", "82", "36", "4Aa", "4B", "51", "52", "53", "54", "55", "61", "62", "66", "67", "71", "4D" })
                Assert.GreaterOrEqual(sites.Find(TestWorldLayout.Direction(TestWorldLayout.Plot(id)) * R), 0, id + " lies on a building grid");
        }

        [Test]
        public void PlotFramesAreRadialAndRoundTrip()
        {
            foreach (var plot in TestWorldLayout.Plots)
            {
                TestWorldLayout.Frame(plot, out var up, out var forward, out var right);
                Assert.AreEqual(plot.Distance, TestWorldLayout.Arc(up, TestWorldLayout.Centre), .02f, plot.Id + " distance");
                Assert.AreEqual(0, Vector3.Dot(up, forward), 1e-4f);
                Assert.Greater(TestWorldLayout.Arc(TestWorldLayout.Point(plot, 0, 5), TestWorldLayout.Centre), plot.Distance, "forward leads outwards");
                Assert.AreEqual(1, right.magnitude, 1e-4f);
                var local = TestWorldLayout.Local(plot, TestWorldLayout.Point(plot, 3, -4));
                Assert.AreEqual(3, local.x, .02f, plot.Id);
                Assert.AreEqual(-4, local.y, .02f, plot.Id);
            }
        }

        [Test]
        public void TheAssetIsTheCurrentBake()
        {
            var fresh = TestWorldGenerator.Generate();
            fresh.Write();
            Assert.AreEqual(fresh.Hash, Field.Baked.Hash, "bake again: Planet Harvest/Welt/Testwelt backen");
            Assert.IsTrue(TestWorldGenerator.Is(Field));
            Assert.IsFalse(TestWorldGenerator.Is(ShippedWorld.Field), "the live planet is not the test world");
            Assert.AreEqual(ShippedWorld.World.Radius, Field.Baked.Radius, "same curvature as the live planet");
        }

        [Test]
        public void RampsHaveTheirAngle()
        {
            foreach (var ramp in TestWorldLayout.Ramps)
            {
                float edge = TestWorldLayout.RampTop * .5f, a = edge + ramp.Run * .25f, b = edge + ramp.Run * .75f;
                foreach (int side in new[] { -1, 1 })
                {
                    float rise = Ground("23", ramp.X, side * a) - Ground("23", ramp.X, side * b);
                    float angle = Mathf.Atan2(rise, b - a) * Mathf.Rad2Deg;
                    Assert.AreEqual(ramp.Degrees, angle, ramp.Degrees > 40 ? 6 : 1.5f, "ramp " + ramp.Degrees);
                }
                Assert.AreEqual(TestWorldLayout.RampHeight, Ground("23", ramp.X, 0), .05f);
            }
        }

        [Test]
        public void StepsTrenchAndStripsAreThere()
        {
            foreach (var step in TestWorldLayout.Steps)
            {
                Assert.IsTrue(Solid("24", step.x, step.y - .1f, TestWorldLayout.StepZ), "step " + step.y);
                Assert.IsFalse(Solid("24", step.x, step.y + .1f, TestWorldLayout.StepZ), "top of step " + step.y);
                Assert.IsFalse(Solid("24", step.x, .15f, TestWorldLayout.StepZ - TestWorldLayout.StepHalfDepth - .3f), "free in front of step " + step.y);
            }
            Assert.IsFalse(Solid("24", 0, -TestWorldLayout.TrenchDepth + .2f, TestWorldLayout.TrenchZ), "trench");
            Assert.IsTrue(Solid("24", 0, -TestWorldLayout.TrenchDepth - .3f, TestWorldLayout.TrenchZ), "trench floor");
            foreach (var strip in TestWorldLayout.Strips)
                Assert.AreEqual(strip.material, Field.MaterialAt(At("24", strip.x, -.4f, TestWorldLayout.StripZ)), "strip");
        }

        [Test]
        public void EveryMinedMaterialHasAShallowDeposit()
        {
            for (int i = 0; i < TestWorldLayout.Garden.Length; i++)
            {
                var material = TestWorldLayout.Garden[i];
                if (material == MaterialId.Biomass) continue;
                Vector2 bed = TestWorldLayout.GardenBed(i);
                Assert.IsTrue(TestWorldLayout.Contains(TestWorldLayout.Plot("31"), TestWorldLayout.Point("31", bed.x, bed.y), -TestWorldLayout.GardenRadius), material + " inside the plot");
                foreach (float depth in new[] { .3f, 1.5f, 3 })
                    Assert.AreEqual(material, Field.MaterialAt(At("31", bed.x, -depth, bed.y)), material + " at " + depth);
            }
            foreach (var patch in TestWorldLayout.RobotPatches)
                Assert.AreEqual(patch.material, Field.MaterialAt(At("36", patch.at.x, -1, patch.at.y)));
            Assert.AreEqual(MaterialId.IronOre, Field.MaterialAt(At("81", TestWorldLayout.MixedField.x - 5, -1, TestWorldLayout.MixedField.y)));
            Assert.AreEqual(MaterialId.CopperOre, Field.MaterialAt(At("81", TestWorldLayout.MixedField.x + 5, -1, TestWorldLayout.MixedField.y)));
        }

        [Test]
        public void QuarryFloorsExposeHardnessOneToFour()
        {
            var strata = new StrataMap(Field);
            for (int i = 0; i < TestWorldLayout.Quarry.Length; i++)
            {
                var (depth, half) = TestWorldLayout.Quarry[i];
                float inner = i + 1 < TestWorldLayout.Quarry.Length ? TestWorldLayout.Quarry[i + 1].half : 0;
                float x = i + 1 < TestWorldLayout.Quarry.Length ? (half + inner) * .5f : 0;
                Assert.IsFalse(Solid("32", x, -depth + .4f, 0), "air above floor " + depth);
                Assert.IsTrue(Solid("32", x, -depth - .6f, 0), "floor " + depth);
                var cell = Vector3Int.FloorToInt(At("32", x, -depth - .8f, 0));
                Assert.AreEqual(i + 1, StrataMap.Hardness(strata.At(cell)), "hardness at " + depth);
            }
        }

        [Test]
        public void WallOverhangTunnelAndShaftAreOpenWhereTheyShould()
        {
            float x = TestWorldLayout.WallX, z = TestWorldLayout.WallZ;
            Assert.IsTrue(Solid("33", x, TestWorldLayout.WallHeight - 1, z + 2), "wall");
            Assert.IsFalse(Solid("33", x, 2, z + 1), "notch under the overhang");
            Assert.IsTrue(Solid("33", x, TestWorldLayout.OverhangHeight + 1.5f, z + 2), "roof of the overhang");
            float rise = Ground("33", TestWorldLayout.SlopeX, TestWorldLayout.SlopeZ + 8) - Ground("33", TestWorldLayout.SlopeX, TestWorldLayout.SlopeZ + 3);
            Assert.AreEqual(TestWorldLayout.SlopeDegrees, Mathf.Atan2(rise, 5) * Mathf.Rad2Deg, 1.5f, "slope");
            for (float s = -TestWorldLayout.MoundRadius; s <= 0; s += .5f)
                Assert.IsFalse(Solid("34", 0, 1.5f, s), "tunnel open at " + s);
            Assert.IsTrue(Solid("34", 0, TestWorldLayout.ChamberHeight + EarthPlanetField.CrystalCaveRadius + 1, 0), "chamber roof");
            Assert.AreEqual(1, Field.CrystalCaverns.Count);
            for (float depth = 0; depth < R - Field.CoreRadius; depth += 5)
                Assert.IsFalse(Solid("38", 0, -depth, 0), "shaft open at " + depth);
            Assert.AreEqual(MaterialId.CoreMaterial, Field.MaterialAt(At("38", 0, Field.CoreRadius - R - 5, 0)), "core shell under the shaft");
        }

        [Test]
        public void TheChunkCornerLiesJustBelowItsPlot()
        {
            Vector3 corner = TestWorldLayout.ChunkCorner;
            for (int axis = 0; axis < 3; axis++) Assert.AreEqual(0, TestWorldLayout.ChunkCorner[axis] % 16, "corner of eight chunks");
            Assert.IsTrue(TestWorldLayout.Contains(TestWorldLayout.Plot("35"), corner, -8), "inside plot 35");
            Assert.That(Field.Depth(corner), Is.InRange(1f, 4f), "reachable from the surface");
        }

        [Test]
        public void PondIsDeepEnoughForEveryPump()
        {
            Assert.AreEqual(1, Field.Lakes.Count);
            var centre = TestWorldLayout.Point("4B", 0, 0);
            Assert.AreEqual(0, Field.WaterBodyAt(centre));
            Assert.AreEqual(TestWorldLayout.PondDepth, Field.LevelOf(0) - Field.SurfaceRadius(centre), .2f);
            Assert.IsTrue(Field.InLakeBasin(TestWorldLayout.Point("4B", 0, TestWorldLayout.PondRadius - 1), out _));
            Assert.IsFalse(Field.InLakeBasin(TestWorldLayout.Point("4B", 0, TestWorldLayout.PondRadius + 1), out _), "dry shore");
        }

        [Test]
        public void TerracesHaveTheirSlopeAndBuildingGroundIsLevel()
        {
            foreach (var t in TestWorldLayout.Terraces)
            {
                float rise = Ground("52", t.x, t.z + 4) - Ground("52", t.x, t.z - 4);
                Assert.AreEqual(t.degrees, Mathf.Atan2(rise, 8) * Mathf.Rad2Deg, 1, "terrace " + t.degrees);
            }
            foreach (var id in new[] { "11", "12", "21", "22", "26", "27", "36", "37", "41", "42a", "43", "44", "45", "46", "48", "49", "4A", "4Aa",
                         "51", "53", "54", "55", "61", "62", "64", "65", "66", "67", "4D", "71", "72", "81", "81a", "91", "101", "111" })
            {
                float radius = TestWorldLayout.Plot(id).Radius;
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8;
                    Assert.AreEqual(0, Ground(id, Mathf.Cos(a) * radius * .9f, Mathf.Sin(a) * radius * .9f), .02f, "level ground at " + id);
                }
            }
            Assert.IsTrue(Solid("53", TestWorldLayout.NicheX, TestWorldLayout.NicheHeight + .7f, 0), "niche roof");
            Assert.IsFalse(Solid("53", TestWorldLayout.NicheX, 1.5f, 0), "niche is open");
        }
    }
}
