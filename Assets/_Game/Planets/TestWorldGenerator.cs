using System;
using PlanetHarvest.Mining;
using PlanetHarvest.TestWorld;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Builds the baked planet of the test world from <see cref="TestWorldLayout"/>: a smooth sphere of the live planet's
    /// radius with ramps, steps, walls, a quarry, a pond, a tunnel and shallow deposits of every material inside the
    /// designed cap. Only the editor bake and tests call this. No noise: the same version always gives the same bytes.
    /// </summary>
    public static class TestWorldGenerator
    {
        public const int Version = 1, Seed = 4711, DefaultFaceSize = 640;
        public const string WorldName = "testwelt", PondName = "Testteich";

        /// <summary>The field is the test world (its cap carries no random decoration).</summary>
        public static bool Is(EarthPlanetField field) => field?.Baked != null && field.Baked.Name == WorldName;

        public static BakedWorld Generate(int faceSize = DefaultFaceSize, bool countSolid = true)
        {
            var world = new BakedWorld
            {
                Name = WorldName, GeneratorVersion = Version, Seed = Seed, Radius = TestWorldLayout.Radius, FaceSize = faceSize
            };
            int perFace = world.SamplesPerFace;
            world.Heights = new ushort[6 * perFace];
            world.Biomes = new byte[6 * perFace];
            world.WaterMap = new byte[6 * perFace];
            var shapes = new Shapes();
            System.Threading.Tasks.Parallel.For(0, 6 * (faceSize + 1), row =>
            {
                int face = row / (faceSize + 1), j = row % (faceSize + 1);
                for (int i = 0; i <= faceSize; i++)
                {
                    Vector3 n = BakedWorld.SampleDirection(face, i, j, faceSize);
                    shapes.Sample(n, out float height, out SurfaceBiome biome, out bool pond);
                    int index = world.Index(face, i, j);
                    world.Heights[index] = BakedWorld.EncodeHeight(height);
                    world.Biomes[index] = (byte)biome;
                    world.WaterMap[index] = (byte)(pond ? 1 : 0);
                }
            });
            shapes.Fill(world);
            if (countSolid) world.SolidCells = Voxel.EarthVoxelGrid.CountSolid(new EarthPlanetField(world), 16);
            return world;
        }

        /// <summary>Height map and bodies of the stations; plots are looked up once, sampling allocates nothing.</summary>
        private sealed class Shapes
        {
            private const float R = TestWorldLayout.Radius;

            private readonly struct Place
            {
                private readonly Vector3 up, forward, right;
                private readonly float reach;

                public Place(string id)
                {
                    var plot = TestWorldLayout.Plot(id);
                    TestWorldLayout.Frame(plot, out up, out forward, out right);
                    reach = plot.Radius + 1;
                }

                public bool Local(Vector3 n, out float x, out float z)
                {
                    x = z = 0;
                    Vector3 t = n - up * Vector3.Dot(n, up);
                    float s = t.magnitude, d = Mathf.Atan2(s, Vector3.Dot(n, up)) * R;
                    if (d > reach) return false;
                    if (s < 1e-7f) return true;
                    t *= d / s;
                    x = Vector3.Dot(t, right);
                    z = Vector3.Dot(t, forward);
                    return true;
                }

                /// <summary>Planet-local point at metres right, forward and above the mean radius.</summary>
                public Vector3 At(float x, float height, float z) => TestWorldLayout.Along(up, forward, right, x, z) * (R + height);

                /// <summary>Upright rotation at a point of the plot (forward = away from the elevator).</summary>
                public Quaternion Turn(float x, float z)
                {
                    Vector3 n = TestWorldLayout.Along(up, forward, right, x, z);
                    return Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, n).normalized, n);
                }
            }

            private readonly Place ramps = new Place("23"), course = new Place("24"), cut = new Place("25"), garden = new Place("31"),
                quarry = new Place("32"), wall = new Place("33"), mound = new Place("34"), robots = new Place("36"),
                shaft = new Place("38"), hill = new Place("42"), pondPlot = new Place("4B"), terraces = new Place("52"),
                invalid = new Place("53"), chain = new Place("81"), corner = new Place("35");

            public void Sample(Vector3 n, out float height, out SurfaceBiome biome, out bool pond)
            {
                height = 0;
                biome = SurfaceBiome.Meadow;
                pond = false;
                if (!TestWorldLayout.InCap(n)) return;
                float x, z;
                if (ramps.Local(n, out x, out z))
                {
                    foreach (var ramp in TestWorldLayout.Ramps)
                        if (Mathf.Abs(x - ramp.X) <= TestWorldLayout.RampHalfWidth)
                            height = Mathf.Clamp((TestWorldLayout.RampTop * .5f + ramp.Run - Mathf.Abs(z)) / ramp.Run, 0, 1) * TestWorldLayout.RampHeight;
                }
                else if (course.Local(n, out x, out z))
                {
                    float dz = z - TestWorldLayout.BumpZ;
                    if (Mathf.Abs(dz) < TestWorldLayout.BumpHalfZ && Mathf.Abs(x) < TestWorldLayout.BumpHalfX)
                        height = TestWorldLayout.BumpHeight * .5f * (1 - Mathf.Cos((dz + TestWorldLayout.BumpHalfZ) / TestWorldLayout.BumpLength * 2 * Mathf.PI));
                }
                else if (cut.Local(n, out x, out z))
                {
                    biome = SurfaceBiome.Highland;
                    float dz = z - TestWorldLayout.VehicleWallZ;
                    if (dz >= 0 && dz <= TestWorldLayout.VehicleWallDepth)
                    {
                        if (Mathf.Abs(x - TestWorldLayout.VehicleWallX) <= TestWorldLayout.VehicleWallHalfWidth) height = TestWorldLayout.VehicleWallHeight;
                        else if (Mathf.Abs(x - TestWorldLayout.VehicleBankX) <= TestWorldLayout.VehicleWallHalfWidth) height = TestWorldLayout.VehicleBankHeight;
                    }
                }
                else if (quarry.Local(n, out x, out z) || robots.Local(n, out x, out z) || corner.Local(n, out x, out z)
                    || garden.Local(n, out x, out z))
                    biome = SurfaceBiome.Highland;
                else if (wall.Local(n, out x, out z))
                {
                    biome = SurfaceBiome.Highland;
                    float dz = z - TestWorldLayout.WallZ;
                    if (Mathf.Abs(x - TestWorldLayout.WallX) <= TestWorldLayout.WallHalfWidth && dz >= 0 && dz <= TestWorldLayout.WallDepth)
                        height = TestWorldLayout.WallHeight;
                    else if (Mathf.Abs(x - TestWorldLayout.SlopeX) <= TestWorldLayout.SlopeHalfWidth && z >= TestWorldLayout.SlopeZ)
                    {
                        float rise = (z - TestWorldLayout.SlopeZ) * Mathf.Tan(TestWorldLayout.SlopeDegrees * Mathf.Deg2Rad);
                        if (rise <= TestWorldLayout.SlopeHeight) height = rise;
                    }
                }
                else if (mound.Local(n, out x, out z))
                {
                    biome = SurfaceBiome.Highland;
                    height = Dome(x, z, TestWorldLayout.MoundRadius, TestWorldLayout.MoundHeight);
                }
                else if (hill.Local(n, out x, out z)) height = Dome(x, z, TestWorldLayout.HillRadius, TestWorldLayout.HillHeight);
                else if (terraces.Local(n, out x, out z))
                {
                    foreach (var t in TestWorldLayout.Terraces)
                    {
                        float dz = z - t.z + TestWorldLayout.TerraceHalfLength;
                        if (Mathf.Abs(x - t.x) <= TestWorldLayout.TerraceHalfWidth && dz >= 0 && dz <= 2 * TestWorldLayout.TerraceHalfLength)
                            height = dz * Mathf.Tan(t.degrees * Mathf.Deg2Rad);
                    }
                }
                else if (pondPlot.Local(n, out x, out z))
                {
                    float d = Mathf.Sqrt(x * x + z * z);
                    float bowl = 1 - d / TestWorldLayout.PondRadius;
                    height = d < TestWorldLayout.PondRadius
                        ? TestWorldLayout.PondLevel - TestWorldLayout.PondDepth * Mathf.SmoothStep(0, 1, bowl)
                        : TestWorldLayout.PondLevel * Mathf.Clamp01((TestWorldLayout.PondBlend - d) / (TestWorldLayout.PondBlend - TestWorldLayout.PondRadius));
                    pond = d < TestWorldLayout.PondBlend;
                    if (pond) biome = SurfaceBiome.Shore;
                }
            }

            private static float Dome(float x, float z, float radius, float height)
            {
                float d = Mathf.Sqrt(x * x + z * z) / radius;
                return d >= 1 ? 0 : height * .5f * (1 + Mathf.Cos(d * Mathf.PI));
            }

            public void Fill(BakedWorld world)
            {
                Site(world, "spawn", TestWorldLayout.Spawn * R, Quaternion.FromToRotation(Vector3.up, TestWorldLayout.Spawn));
                foreach (var plot in TestWorldLayout.Plots)
                {
                    TestWorldLayout.Frame(plot, out var up, out var forward, out _);
                    Site(world, "station." + plot.Id, up * R, Quaternion.LookRotation(forward, up));
                }
                world.Water.Add(new BakedWorld.WaterBody
                {
                    Name = PondName, Kind = WaterKind.Lake, Level = R + TestWorldLayout.PondLevel,
                    Bed = R + TestWorldLayout.PondLevel - TestWorldLayout.PondDepth, Centre = pondPlot.At(0, 0, 0).normalized,
                    Extent = TestWorldLayout.PondRadius
                });

                // 24: vertical steps, trench and ground strips.
                foreach (var step in TestWorldLayout.Steps)
                    Block(world, course, step.x, TestWorldLayout.StepZ, TestWorldLayout.StepHalfWidth, TestWorldLayout.StepHalfDepth, step.y);
                Box(world, course, 0, -TestWorldLayout.TrenchDepth * .5f + .5f, TestWorldLayout.TrenchZ,
                    new Vector3(TestWorldLayout.TrenchHalfLength, TestWorldLayout.TrenchDepth * .5f + .5f, TestWorldLayout.TrenchHalfWidth), BoxKind.Air);
                foreach (var strip in TestWorldLayout.Strips)
                    Vein(world, course, strip.x - TestWorldLayout.StripHalfLength, TestWorldLayout.StripZ, strip.x + TestWorldLayout.StripHalfLength,
                        TestWorldLayout.StripZ, -.8f, 2.2f, strip.material);

                // 31: deposits that break the surface; biomass is a planted bed, not rock.
                for (int i = 0; i < TestWorldLayout.Garden.Length; i++)
                {
                    if (TestWorldLayout.Garden[i] == MaterialId.Biomass) continue;
                    Vector2 bed = TestWorldLayout.GardenBed(i);
                    Vein(world, garden, bed.x, bed.y, bed.x, bed.y, -1, TestWorldLayout.GardenRadius, TestWorldLayout.Garden[i]);
                }

                // 32: open pit; the floors lie below the height map, so the real layers and hardness classes are exposed.
                foreach (var floor in TestWorldLayout.Quarry)
                    Box(world, quarry, 0, (4 - floor.depth) * .5f, 0, new Vector3(floor.half, (4 + floor.depth) * .5f, floor.half), BoxKind.Air);

                // 33: the overhang is a notch at the foot of the wall.
                Box(world, wall, TestWorldLayout.WallX, TestWorldLayout.OverhangHeight * .5f, TestWorldLayout.WallZ + TestWorldLayout.OverhangDepth * .5f - .5f,
                    new Vector3(3, TestWorldLayout.OverhangHeight * .5f, TestWorldLayout.OverhangDepth * .5f + .5f), BoxKind.Air);

                // 34: tunnel from the elevator side into the chamber; the crystal cavern also carries the mushroom.
                Vector3 chamber = mound.At(0, TestWorldLayout.ChamberHeight, 0);
                Carve(world, chamber, chamber, EarthPlanetField.CrystalCaveRadius, EarthPlanetField.CarveKind.CrystalCavern);
                Carve(world, mound.At(0, TestWorldLayout.TunnelRadius - .3f, -TestWorldLayout.MoundRadius - 2),
                    mound.At(0, TestWorldLayout.TunnelRadius - .3f, 0), TestWorldLayout.TunnelRadius, EarthPlanetField.CarveKind.Gallery);
                Site(world, "crystal", chamber, Quaternion.FromToRotation(Vector3.up, chamber.normalized));

                foreach (var patch in TestWorldLayout.RobotPatches)
                    Vein(world, robots, patch.at.x - 3, patch.at.y, patch.at.x + 3, patch.at.y, -2, 3, patch.material);

                // 38: shaft to the core shell.
                float core = EarthPlanetField.CoreRadiusFor(R) - R;
                Carve(world, shaft.At(0, 3, 0), shaft.At(0, core + TestWorldLayout.ShaftChamber, 0), TestWorldLayout.ShaftRadius, EarthPlanetField.CarveKind.Shaft);
                Vector3 end = shaft.At(0, core + TestWorldLayout.ShaftChamber * .5f, 0);
                Carve(world, end, end, TestWorldLayout.ShaftChamber, EarthPlanetField.CarveKind.Gallery);

                // 53: roof slab on two side walls, and a free wall.
                float half = TestWorldLayout.NicheHalf, high = TestWorldLayout.NicheHeight;
                Block(world, invalid, TestWorldLayout.NicheX - half - .5f, 0, 1, half, high + 1.5f);
                Block(world, invalid, TestWorldLayout.NicheX + half + .5f, 0, 1, half, high + 1.5f);
                Box(world, invalid, TestWorldLayout.NicheX, high + .75f, 0, new Vector3(half + 1.5f, .75f, half), BoxKind.Solid);
                Block(world, invalid, TestWorldLayout.FreeWallX, 0, 1, half, TestWorldLayout.FreeWallHeight);

                // 81: iron and copper side by side in stone.
                Vector2 mixed = TestWorldLayout.MixedField;
                Vein(world, chain, mixed.x - 5, mixed.y - 2, mixed.x - 5, mixed.y + 2, -2, 2.6f, MaterialId.IronOre);
                Vein(world, chain, mixed.x + 5, mixed.y - 2, mixed.x + 5, mixed.y + 2, -2, 2.6f, MaterialId.CopperOre);
                Vein(world, chain, mixed.x, mixed.y - 2, mixed.x, mixed.y + 2, -2, 2.6f, MaterialId.Stone);
            }

            private static void Site(BakedWorld world, string name, Vector3 position, Quaternion rotation) =>
                world.Sites.Add(new BakedWorld.Site { Name = name, Position = position, Rotation = rotation });

            private static void Carve(BakedWorld world, Vector3 a, Vector3 b, float radius, EarthPlanetField.CarveKind kind) =>
                world.Carves.Add(new BakedWorld.Carve { A = a, B = b, Radius = radius, Kind = (byte)kind });

            private static void Vein(BakedWorld world, in Place place, float x0, float z0, float x1, float z1, float height, float radius, MaterialId material) =>
                world.Veins.Add(new BakedWorld.Vein { A = place.At(x0, height, z0), B = place.At(x1, height, z1), Radius = radius, Material = material });

            private static void Box(BakedWorld world, in Place place, float x, float height, float z, Vector3 half, BoxKind kind) =>
                world.Boxes.Add(new BakedWorld.Box
                {
                    Centre = place.At(x, height, z), Rotation = place.Turn(x, z), Half = half, Kind = kind, Material = BoxMaterial.Field
                });

            /// <summary>Free-standing block with vertical sides, rooted one metre in the ground.</summary>
            private static void Block(BakedWorld world, in Place place, float x, float z, float halfX, float halfZ, float height) =>
                Box(world, place, x, (height - 1) * .5f, z, new Vector3(halfX, (height + 1) * .5f, halfZ), BoxKind.Solid);
        }
    }
}
