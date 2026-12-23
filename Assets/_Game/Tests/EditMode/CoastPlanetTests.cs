using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Küstenplanet (AUFTRAG_Kuestenplanet.md): one fixed baked world for every player. Measures the shipped data
    /// (Assets/_Game/World/Kuestenplanet.bytes), not the generator, except for the reproducibility cases.
    /// </summary>
    public class CoastPlanetTests
    {
        private static EarthPlanetField Field => ShippedWorld.Field;
        private static BakedWorld World => ShippedWorld.World;

        /// <summary>Normal walking speed of the starting equipment: HarvestSettings.moveSpeed, all factors 1.</summary>
        private static float WalkSpeed
        {
            get
            {
#if UNITY_EDITOR
                var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<Core.HarvestSettings>("Assets/_Game/ScriptableObjects/MvpSettings.asset");
                return settings.MoveSpeed;
#else
                return 4;
#endif
            }
        }

        private static float Circumference => 2 * Mathf.PI * Field.Radius;

        private static int Lake(string name)
        {
            for (int i = 0; i < Field.Lakes.Count; i++) if (Field.Lakes[i].Name == name) return i;
            Assert.Fail("water body missing: " + name);
            return -1;
        }

        private static BakedWorld.Site Site(string name)
        {
            Assert.IsTrue(World.TryGetSite(name, out var site), "site " + name);
            return site;
        }

        // ------------------------------------------------------------------ one world for everyone

        [Test]
        public void TheShippedSettingsUseTheBakedCoastWorld()
        {
            Assert.IsNotNull(ShippedWorld.Settings.BakedWorldAsset, "StarterEarth references the baked world");
            Assert.IsNotNull(World);
            Assert.AreEqual(CoastWorldGenerator.Version, World.GeneratorVersion);
            Assert.AreEqual(World.Radius, ShippedWorld.Settings.Radius, "settings radius matches the bake");
            StringAssert.StartsWith("kueste-g", World.BaseVersion);
        }

        [Test]
        public void TheBakedFileRoundTripsToTheSameHash()
        {
            var copy = BakedWorld.Read(World.Write());
            Assert.AreEqual(World.Hash, copy.Hash);
            Assert.AreEqual(World.Structures.Count, copy.Structures.Count);
            Assert.AreEqual(World.SolidCells, copy.SolidCells);
        }

        [Test]
        public void TheGeneratorIsDeterministic()
        {
            // Two independent runs (all cores, small cube map) give byte-identical worlds.
            var a = CoastWorldGenerator.Generate(7219, 340, 96, false).Write();
            var b = CoastWorldGenerator.Generate(7219, 340, 96, false).Write();
            CollectionAssert.AreEqual(a, b);
            var other = CoastWorldGenerator.Generate(31, 340, 96, false).Write();
            CollectionAssert.AreNotEqual(a, other, "the seed matters");
        }

        [Test]
        public void ReBakingReproducesTheShippedWorld()
        {
            // The explicit editor bake (WorldBakeTool) with the same generator gives exactly the shipped base.
            var again = CoastWorldGenerator.Generate(World.Seed, World.Radius, World.FaceSize, true);
            again.Write();
            Assert.AreEqual(World.Hash, again.Hash, "a deliberate re-bake reproduces the shipped base world");
        }

        [Test]
        public void TwoFreshFieldsAgreeOnSpawnCoastLakesWorkshopAndOres()
        {
            var a = ShippedWorld.Settings.CreateField();
            var b = new EarthPlanetField(BakedWorld.Read(ShippedWorld.Settings.BakedWorldAsset.bytes));
            Assert.AreEqual(a.SpawnDirection, b.SpawnDirection);
            for (int i = 0; i < 4000; i++)
            {
                var n = ShippedWorld.Fibonacci(i, 4000);
                Assert.AreEqual(a.SurfaceRadius(n), b.SurfaceRadius(n));
                Assert.AreEqual(a.WaterBodyAt(n), b.WaterBodyAt(n));
            }
            var portal = Site("workshop.portal");
            for (int i = 0; i < 400; i++)
            {
                Vector3 p = portal.Position + portal.Rotation * new Vector3(i % 7 - 3, i / 7 % 5, -(i / 35));
                Assert.AreEqual(a.MaterialAt(p), b.MaterialAt(p), "workshop entrance");
            }
            var vein = World.Veins.First(v => v.Material == MaterialId.CopperOre);
            Assert.AreEqual(MaterialId.CopperOre, a.MaterialAt(vein.A));
            Assert.AreEqual(a.MaterialAt(vein.A), b.MaterialAt(vein.A));
        }

        // ------------------------------------------------------------------ geography and travel time

        [Test]
        public void TheRadiusAllowsAtLeastEightMinutesOfWalking()
        {
            float minimum = WalkSpeed * 480 / (2 * Mathf.PI);
            Assert.GreaterOrEqual(Field.Radius, minimum, $"radius {Field.Radius} m for {WalkSpeed} m/s");
            float route = CoastWorldSurvey.RouteLength(Field, out float steepest);
            TestContext.WriteLine($"Radius {Field.Radius} m (minimum {minimum:F1} m), circumference {Circumference:F0} m, route {route:F0} m, " +
                $"{route / WalkSpeed / 60:F2} min at {WalkSpeed} m/s (calculated), steepest step {steepest:F0} degrees");
            Assert.GreaterOrEqual(route, Circumference, "the route takes its length from the circumference");
            Assert.GreaterOrEqual(route / WalkSpeed, 480, "at least eight minutes of walking");
            Assert.Less(route, Circumference * 1.25f, "roughly a great circle");
        }

        [Test]
        public void TheRouteIsDryAndClosedAroundThePlanet()
        {
            var route = World.Route;
            Assert.Greater(route.Count, 300);
            float turn = 0;
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 a = route[i], b = route[(i + 1) % route.Count];
                Assert.Less(Vector3.Angle(a, b), 2, "no jumps in the route");
                turn += Vector3.SignedAngle(Vector3.ProjectOnPlane(a, Vector3.forward), Vector3.ProjectOnPlane(b, Vector3.forward), Vector3.forward);
            }
            Assert.AreEqual(360, Mathf.Abs(turn), 1, "the route goes once round the planet");
            float dry = CoastWorldSurvey.RouteDryMargin(Field);
            TestContext.WriteLine($"Closest water to the route: {dry} m");
            Assert.GreaterOrEqual(dry, 20, "no swimming needed: water stays away from the route");
            foreach (var p in route)
            {
                Assert.IsFalse(ShippedWorld.Wet(p), "route point under water");
                Assert.Less(Field.Steepness(p * Field.SurfaceRadius(p)), 1.0f, "walkable slope on the route");
            }
        }

        [Test]
        public void TheSeaCoversAboutAThirdAndBothLakesHaveTheirOwnBasin()
        {
            var share = CoastWorldSurvey.WaterShare(Field);
            int sea = Lake(CoastWorldGenerator.SeaName), mountain = Lake(CoastWorldGenerator.MountainLakeName), spore = Lake(CoastWorldGenerator.SporeLakeName);
            TestContext.WriteLine($"Sea {share[sea] * 100:F1} %, mountain lake {share[mountain] * 100:F2} %, spore lake {share[spore] * 100:F2} % (measured on 200 000 surface samples)");
            Assert.AreEqual(1f / 3, share[sea], .03f, "sea about a third of the surface");
            Assert.AreEqual(WaterKind.Sea, Field.Lakes[sea].Kind);
            Assert.AreEqual(0, mountain, "the pump lake is index 0");
            Assert.AreNotEqual(Field.LevelOf(mountain), Field.LevelOf(spore), "separate basins with their own levels");
            Assert.Greater(Field.LevelOf(mountain), Field.LevelOf(sea));
            Assert.Greater(Field.LevelOf(spore), Field.LevelOf(sea));
        }

        [Test]
        public void EachLakeSpansATenthOfTheCircumference()
        {
            foreach (var name in new[] { CoastWorldGenerator.MountainLakeName, CoastWorldGenerator.SporeLakeName })
            {
                float length = CoastWorldSurvey.LongestStretch(Field, Lake(name), out _, out _);
                TestContext.WriteLine($"{name}: longest water stretch {length:F0} m (measured on the water surface; tenth of the circumference {Circumference / 10:F0} m)");
                Assert.GreaterOrEqual(length, Circumference / 10, name);
            }
        }

        [Test]
        public void LakesHaveShallowsDeepWaterAndSeveralWaysInAndOut()
        {
            foreach (var name in new[] { CoastWorldGenerator.MountainLakeName, CoastWorldGenerator.SporeLakeName })
            {
                int lake = Lake(name);
                float level = Field.LevelOf(lake);
                int shallow = 0, deep = 0;
                var gentle = new System.Collections.Generic.List<Vector3>();
                var world = World;
                for (int face = 0; face < 6; face++)
                for (int j = 0; j <= world.FaceSize; j += 2)
                for (int i = 0; i <= world.FaceSize; i += 2)
                {
                    Vector3 d = BakedWorld.SampleDirection(face, i, j, world.FaceSize);
                    if (Field.WaterBodyAt(d) != lake) continue;
                    float depth = level - Field.SurfaceRadius(d);
                    if (depth > 0 && depth < 1.2f) shallow++;
                    if (depth > 3) deep++;
                    // Shore points (just dry) with a gentle slope are ways in and out.
                    if (depth < 0 && depth > -.8f && Field.Steepness(d * level) < .45f) gentle.Add(d);
                }
                // Separate places: cluster gentle shore points more than 30 m apart.
                var places = new System.Collections.Generic.List<Vector3>();
                foreach (var g in gentle)
                    if (places.All(p => Vector3.Angle(p, g) * Mathf.Deg2Rad * Field.Radius > 30)) places.Add(g);
                TestContext.WriteLine($"{name}: {shallow} shallow and {deep} deep samples, {places.Count} gentle shore places");
                Assert.Greater(shallow, 200, name + " has recognisable shallows");
                Assert.Greater(deep, 100, name + " has deep water");
                Assert.GreaterOrEqual(places.Count, 3, name + " has several ways in and out");
            }
        }

        [Test]
        public void TheHarbourIsAboutOneMinuteFromTheBaseAndTheSeaIsBelowTheLowerQuay()
        {
            Vector3 spawn = Field.SpawnDirection;
            var towers = Site("harbour.towers");
            float metres = Vector3.Angle(spawn, towers.Position) * Mathf.Deg2Rad * Field.Radius;
            TestContext.WriteLine($"Spawn to the harbour towers: {metres:F0} m = {metres / WalkSpeed:F0} s at {WalkSpeed} m/s (straight line)");
            Assert.That(metres / WalkSpeed, Is.InRange(30f, 75f), "about a minute's walk");
            var quay = Site("harbour.quay");
            Vector3 seaward = (quay.Position + quay.Rotation * new Vector3(0, 0, 12)).normalized;
            Assert.IsTrue(ShippedWorld.Wet(seaward), "open water in front of the quay");
            Assert.AreEqual(Lake(CoastWorldGenerator.SeaName), Field.WaterBodyAt(seaward));
            // The base stays on a flat dry plateau with ores within reach and a first cave entrance.
            for (int i = 0; i < 200; i++)
            {
                var n = Quaternion.AngleAxis(i * 29, spawn) * (Quaternion.AngleAxis(i % 10, Vector3.right) * spawn);
                Assert.Less(Field.Steepness(n * Field.SurfaceRadius(n)), .2f, "flat landing plateau");
            }
            var cave = Site("cave.first");
            Assert.Less(Vector3.Angle(spawn, cave.Position) * Mathf.Deg2Rad * Field.Radius, 80, "first cave entrance near the base");
            Assert.GreaterOrEqual(World.Veins.Count(v => Vector3.Angle(v.A, spawn) * Mathf.Deg2Rad * Field.Radius < 60), 4, "ores near the base");
        }

        [Test]
        public void FromTheLowerQuayTheFarShoreIsBelowTheHorizon()
        {
            var quay = Site("harbour.lowerQuay");
            Vector3 eye = quay.Position.normalized * (Field.LevelOf(Lake(CoastWorldGenerator.SeaName)) + 1.8f);
            Vector3 seaward = quay.Rotation * Vector3.forward;
            // Along the view over the open water: every mainland point that would rise above the eye-line lies farther
            // than the horizon distance of eye and target together (islands are allowed).
            int checkedPoints = 0;
            for (float yaw = -25; yaw <= 25; yaw += 5)
            {
                Vector3 dir = Quaternion.AngleAxis(yaw, eye.normalized) * seaward;
                bool water = false;
                for (float m = 20; m < 2200; m += 10)
                {
                    Vector3 n = Quaternion.AngleAxis(m / Field.Radius * Mathf.Rad2Deg, Vector3.Cross(eye.normalized, dir).normalized) * eye.normalized;
                    if (ShippedWorld.Wet(n)) { water = true; continue; }
                    if (!water) continue;
                    if (IsIsland(n)) continue;
                    // Land closer than 300 m belongs to the harbour's own coast, not to the opposite shore.
                    if (m < 300) break;
                    float target = Field.SurfaceRadius(n) - Field.LevelOf(Lake(CoastWorldGenerator.SeaName));
                    float horizon = Mathf.Sqrt(2 * Field.Radius * 1.8f) + Mathf.Sqrt(2 * Field.Radius * Mathf.Max(0, target));
                    Assert.Greater(m, horizon, $"far shore at {m} m (height {target:F1} m) would be visible");
                    checkedPoints++;
                    break;
                }
            }
            Assert.Greater(checkedPoints, 3, "the far shore was found along the view");
        }

        [Test]
        public void TheCoastHasASickleBayCliffsBeachesAndTwoIslands()
        {
            int sea = Lake(CoastWorldGenerator.SeaName);
            float level = Field.LevelOf(sea);
            int cliffs = 0, beaches = 0;
            var islandSpots = new System.Collections.Generic.List<Vector3>();
            const int count = 120000;
            for (int i = 0; i < count; i++)
            {
                var n = ShippedWorld.Fibonacci(i, count);
                if (Field.WaterBodyAt(n) != sea) continue;
                float h = Field.SurfaceRadius(n) - level;
                // Coast samples: dry land just above the water line next to the sea.
                if (h < 0 || h > 1.5f) continue;
                Vector3 t = Vector3.Cross(n, Vector3.up).normalized;
                bool nextToSea = false;
                for (int k = 0; k < 8 && !nextToSea; k++)
                    nextToSea = ShippedWorld.Wet((n * Field.Radius + (Quaternion.AngleAxis(k * 45, n) * t) * 3).normalized);
                if (!nextToSea) continue;
                float slope = Field.Steepness(n * Field.SurfaceRadius(n));
                if (slope > 1.2f) cliffs++;
                if (slope < .2f) beaches++;
                if (IsIsland(n)) islandSpots.Add(n);
            }
            TestContext.WriteLine($"Coast samples: {cliffs} steep, {beaches} flat");
            Assert.Greater(cliffs, 20, "steep cliffs");
            Assert.Greater(beaches, 50, "flat beaches");
            // Two islands off the harbour: separate dry patches surrounded by sea.
            var islands = new System.Collections.Generic.List<Vector3>();
            foreach (var p in islandSpots)
                if (islands.All(q => Vector3.Angle(p, q) * Mathf.Deg2Rad * Field.Radius > 60)) islands.Add(p);
            Assert.AreEqual(2, islands.Count, "two islands");
            // The sickle bay: a long narrow inlet. Water samples near its mouth whose water is at most 70 m wide (land on
            // two opposite sides) must cover a long strip, not just a notch.
            var bay = Site("sea.beach");
            Vector3 mouth = bay.Position.normalized;
            int narrow = 0;
            float farthest = 0;
            for (int i = 0; i < count; i++)
            {
                var n = ShippedWorld.Fibonacci(i, count);
                float metres = Vector3.Angle(n, mouth) * Mathf.Deg2Rad * Field.Radius;
                if (metres > 260 || Field.WaterBodyAt(n) != sea || !ShippedWorld.Wet(n)) continue;
                Vector3 t = Vector3.Cross(n, Vector3.up).normalized;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 side = Quaternion.AngleAxis(k * 45, n) * t;
                    bool a = false, b = false;
                    for (float w = 3; w <= 35 && !(a && b); w += 2)
                    {
                        a |= !ShippedWorld.Wet((n * Field.Radius + side * w).normalized);
                        b |= !ShippedWorld.Wet((n * Field.Radius - side * w).normalized);
                    }
                    if (a && b) { narrow++; farthest = Mathf.Max(farthest, metres); break; }
                }
            }
            TestContext.WriteLine($"Sickle bay: {narrow} narrow-water samples reaching {farthest:F0} m from the mouth");
            Assert.Greater(narrow, 150, "a narrow inlet");
            Assert.Greater(farthest, 100, "a long inlet");
        }

        private static bool IsIsland(Vector3 n)
        {
            // Islands: small land patches surrounded by sea (all directions 40 m away are wet).
            for (int k = 0; k < 8; k++)
            {
                Vector3 t = Quaternion.AngleAxis(k * 45, n) * Vector3.Cross(n, Vector3.up).normalized;
                if (!ShippedWorld.Wet((n * Field.Radius + t * 40).normalized)) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ cities and secrets

        [Test]
        public void ThreeCitiesAndTheLoneRuinsStandWithTheirPartsAndAllModelsExist()
        {
            var groups = World.Structures.GroupBy(s => s.Group).ToDictionary(g => g.Key, g => g.ToList());
            CollectionAssert.AreEquivalent(new[] { CoastWorldGenerator.HarbourCity, CoastWorldGenerator.LockCity, CoastWorldGenerator.HighTown, CoastWorldGenerator.Wilds }, groups.Keys);
            int Count(string group, string model) => groups[group].Count(s => s.Model == model);
            const string harbour = CoastWorldGenerator.HarbourCity, locks = CoastWorldGenerator.LockCity, high = CoastWorldGenerator.HighTown;
            Assert.AreEqual(1, Count(harbour, "Harbor_Lighthouse"));
            Assert.AreEqual(2, Count(harbour, "Harbor_TowerHouse"), "two related towers");
            Assert.GreaterOrEqual(Count(harbour, "Harbor_Quay"), 4, "a closed row of quays");
            Assert.AreEqual(1, Count(harbour, "Harbor_ShipHull"));
            Assert.AreEqual(3, Count(locks, "Lock_Chamber"), "three lock chambers");
            Assert.AreEqual(3, Count(locks, "Lock_Gate"));
            Assert.AreEqual(3, Count(locks, "Lock_Stairs"));
            Assert.GreaterOrEqual(Count(locks, "Lock_Aqueduct"), 3, "a row of arches");
            Assert.AreEqual(1, World.Structures.Count(s => s.Model == "Harbor_Workshop"), "one secret workshop");
            Assert.AreEqual(1, Count(locks, "Harbor_Workshop"), "at the third lock");
            Assert.AreEqual(1, Count(high, "High_Observatory"));
            Assert.AreEqual(1, Count(high, "High_Plaza"));
            Assert.GreaterOrEqual(Count(high, "High_RingWall"), 8, "a ring wall");
            // Every city has dwellings besides its landmark, and most of what stands there is worth digging out.
            Assert.IsTrue(groups[harbour].Any(s => s.Model.Contains("House_")));
            Assert.IsTrue(groups[locks].Any(s => s.Model.Contains("TerraceHouse_")));
            Assert.IsTrue(groups[high].Any(s => s.Model.Contains("House_")));
            foreach (var city in new[] { harbour, locks, high })
                Assert.GreaterOrEqual(groups[city].Count(s => StructureSpecs.TryGet(s.Model, out var spec) && spec.IsSite), 10, city + ": excavation sites");
            // Every model of the kit is used somewhere, every lone kind at least twice.
            foreach (var spec in StructureSpecs.All)
                Assert.GreaterOrEqual(World.Structures.Count(s => s.Model == spec.Model), spec.Model.StartsWith("Wild_") ? 2 : 1, spec.Model);
#if UNITY_EDITOR
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<Art.CoastModelSet>("Assets/_Game/ScriptableObjects/CoastModels.asset");
            foreach (var model in World.Structures.Select(s => s.Model).Distinct())
            {
                var prefab = set.Find(model);
                Assert.IsNotNull(prefab, "prefab for " + model);
                Assert.Greater(prefab.GetComponentsInChildren<MeshCollider>(true).Length, 0, model + " is solid");
                StructureSpecs.TryGet(model, out var spec);
                if (spec.IsSite) Assert.IsNotNull(Art.ModelLibrary.Find(prefab.transform, model + "_Reveal"), model + " has its moving part");
            }
#endif
            foreach (var s in World.Structures)
                Assert.AreEqual(1, Vector3.Dot(s.Rotation * Vector3.up, s.Position.normalized), .001f, s.Model + " stands upright on the sphere");
        }

        [Test]
        public void TheWorkshopAtTheThirdLockIsClosedByMineableSedimentWithCopperVeins()
        {
            var portal = Site("workshop.portal");
            Vector3 Point(float x, float y, float z) => portal.Position + portal.Rotation * new Vector3(x, y, z);
            int sediment = 0, copper = 0;
            for (float z = 1.5f; z > -1.5f; z -= .5f)
            for (float x = -1.4f; x <= 1.4f; x += .7f)
            for (float y = .4f; y < 3; y += .7f)
            {
                var m = Field.MaterialAt(Point(x, y, z));
                Assert.AreNotEqual(MaterialId.None, m, "the entrance is closed");
                if (m == MaterialId.Soil) sediment++;
                if (m == MaterialId.CopperOre) copper++;
            }
            Assert.Greater(sediment, copper, "sediment plug");
            Assert.Greater(copper, 0, "copper-green streaks in the sediment");
            var workshop = World.Structures.First(s => s.Model == "Harbor_Workshop");
            Assert.IsTrue(StructureSpecs.TryGet(workshop.Model, out var spec));
            int air = 0;
            for (float z = -1.7f; z > -2 * spec.HalfZ; z -= .5f)
                if (Field.MaterialAt(Point(0, 1.5f, z)) == MaterialId.None) air++;
            Assert.GreaterOrEqual(air, 5, "the open room lies behind the plug");
            var boat = Site("workshop.boat");
            Assert.AreEqual(MaterialId.None, Field.MaterialAt(boat.Position), "the patched model boat stands in the open room");
            Assert.Less(StructureSiting.Distance(spec, workshop.Position, workshop.Rotation, boat.Position), 0, "inside the workshop");
            Assert.AreNotEqual(MaterialId.None, Field.MaterialAt(Point(0, -.5f, -spec.HalfZ)), "solid floor");
            Assert.IsFalse(Field.MaterialAt(Point(0, 1.5f, -2 * spec.HalfZ - 1)) == MaterialId.None, "earth behind the building");
            // At the foot of the third lock: next to it and well below its chamber.
            var third = Site("locks.third");
            Assert.Less(portal.Position.magnitude, third.Position.magnitude - 4, "below the third chamber");
            Assert.Less(Vector3.Distance(portal.Position, third.Position), 45, "near the third chamber");
            // Copper veins in the earth round the portal give it away.
            Assert.GreaterOrEqual(World.Veins.Count(v => v.Material == MaterialId.CopperOre && Vector3.Distance(v.A, Point(0, 1.5f, 0)) < 8), 3);
        }

        [Test]
        public void TheObservatorySlitLooksAtTheTongueOfLand()
        {
            var relief = Site("observatory.relief");
            var spit = Site("spit");
            Vector3 up = relief.Position.normalized;
            Vector3 slit = relief.Rotation * Vector3.forward;
            Vector3 toSpit = Vector3.ProjectOnPlane(spit.Position - relief.Position, up).normalized;
            Assert.Less(Vector3.Angle(slit, toSpit), 8, "the slit faces the tongue of land");
            float metres = Vector3.Angle(relief.Position, spit.Position) * Mathf.Deg2Rad * Field.Radius;
            float height = relief.Position.magnitude - Field.LevelOf(Lake(CoastWorldGenerator.SporeLakeName));
            Assert.Less(metres, Mathf.Sqrt(2 * Field.Radius * (height + 1.9f)) + Mathf.Sqrt(2 * Field.Radius * 1.5f), "the tongue is above the horizon");
            Assert.IsFalse(ShippedWorld.Wet(spit.Position.normalized), "the tongue is dry land today");
            // Seen from the footplate eye (1.9 m, 2.6 m behind the relief centre) the tongue lies below the horizon by the
            // curvature: the slit of the model has to open that far down.
            var foot = Site("observatory.footplate");
            Vector3 eye = foot.Position + foot.Position.normalized * 1.9f;
            Vector3 toTongue = spit.Position - eye;
            float below = Mathf.Asin(Mathf.Clamp(Vector3.Dot(toTongue.normalized, -eye.normalized), -1, 1)) * Mathf.Rad2Deg;
            TestContext.WriteLine($"Tongue {below:F1} degrees below the eye-line");
            Assert.Less(below, 12, "the tongue is visible through the slit");
            var observatory = World.Structures.First(s => s.Model == "High_Observatory");
            Assert.IsTrue(StructureSpecs.TryGet(observatory.Model, out var spec));
            Assert.Less(StructureSiting.Distance(spec, observatory.Position, observatory.Rotation, relief.Position), -spec.HalfX * .8f, "the relief lies in the middle of the floor");
            // The dome is buried like every ruin; the place to stand today is on the earth beside it.
            var front = Site("observatory.front");
            Assert.AreEqual(Field.SurfaceRadius(front.Position), front.Position.magnitude, .05f, "on the ground");
        }

        [Test]
        public void ThePumpSiteLiesAtTheMountainLakeAndEveryBodySinksOnItsOwn()
        {
            var pump = Site("pump");
            Vector3 intake = (pump.Position + pump.Rotation * new Vector3(0, 0, 6)).normalized;
            Assert.IsTrue(Field.InLakeBasin(intake, out int basin), "water in front of the pump");
            Assert.AreEqual(CoastWorldGenerator.MountainLakeName, Field.Lakes[basin].Name);
            Assert.AreEqual(0, basin, "the mountain lake (lake 0) is the basin in front of the pump site");
            int sea = Lake(CoastWorldGenerator.SeaName);
            Assert.AreEqual(WaterKind.Sea, Field.Lakes[sea].Kind);
            Assert.AreEqual(Field.Radius, Field.LevelOf(sea), .01f, "full sea level");
            // Every body has its own water line that follows its own fill (ENTSCHEIDUNGEN.md #208).
            var levels = new WaterLevels(Field);
            levels.SetFill(0, .25f);
            Assert.Less(levels.Level(0), Field.LevelOf(0), "the pumped lake sinks");
            Assert.Greater(levels.Level(0), levels.Basins.Bed(0), "towards its bed");
            Assert.AreEqual(Field.LevelOf(sea), levels.Level(sea), "the sea keeps its level while the lake is pumped");
            levels.SetFill(sea, .5f);
            Assert.Less(levels.Level(sea), Field.LevelOf(sea) - 1, "the sea sinks with its own fill");
            Assert.AreEqual(levels.Basins.Level(0, .25f), levels.Level(0), "and leaves the lake alone");
        }

        // ------------------------------------------------------------------ streaming storage

        [Test]
        public void TheGridSamplesLazilyAndUnsampledChunksAnswerLikeSampledOnes()
        {
            var data = new VoxelData(Field, 16);
            Assert.IsTrue(data.Streaming);
            Assert.AreEqual(0, data.SampledChunks, "nothing sampled at start");
            Assert.AreEqual(World.SolidCells, data.InitialCount, "volume from the bake");
            var spawn = Vector3Int.FloorToInt(Field.SpawnDirection * (Field.SurfaceRadius(Field.SpawnDirection) - .5f));
            var probe = new System.Collections.Generic.List<(Vector3Int cell, bool solid, MaterialId material)>();
            for (int x = -3; x <= 3; x++)
            for (int y = -3; y <= 3; y++)
            {
                var cell = spawn + new Vector3Int(x * 3, y, x - y);
                probe.Add((cell, data.IsSolid(cell), data.MaterialAt(cell)));
            }
            Assert.AreEqual(0, data.SampledChunks, "reads do not sample");
            data.Prefetch(probe.Select(p => VoxelData.ChunkOf(p.cell, 16)).Distinct().ToList());
            Assert.Greater(data.SampledChunks, 0);
            foreach (var (cell, solid, material) in probe)
            {
                Assert.AreEqual(solid, data.IsSolid(cell), "same answer sampled and unsampled");
                Assert.AreEqual(material, data.MaterialAt(cell));
            }
        }
    }
}
