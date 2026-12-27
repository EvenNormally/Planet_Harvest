using System;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Planets.Placement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The Blender models of the buildings and of the construction kit (Tools/Blender/buildings): every catalogue
    /// kind has one, it stays inside its footprint, carries its named points and colliders, and the workshop is a
    /// hall one can walk and drive into.
    /// </summary>
    public class BuildingModelTests
    {
        private const float Margin = .1f;
        private GameObject host;

        private static ModelLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            Assert.NotNull(library);
            Assert.NotNull(library.Buildings, "Planet Harvest > Modelle > Gebäudemodelle importieren");
            return library;
        }

        private static Material Finish()
        {
            var finish = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/FieldFinish.mat");
            Assert.NotNull(finish);
            return finish;
        }

        [SetUp]
        public void SetUp() => host = new GameObject("BuildingModelTests");

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
        }

        private static Bounds Visible(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Assert.IsNotEmpty(renderers, root.name);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        /// <summary>True if any collider below <paramref name="root"/> is hit by the ray within <paramref name="distance"/>.</summary>
        private static bool Blocked(Transform root, Vector3 from, Vector3 direction, float distance)
        {
            Physics.SyncTransforms();
            var ray = new Ray(from, direction.normalized);
            foreach (var collider in root.GetComponentsInChildren<Collider>())
                if (collider.Raycast(ray, out _, distance)) return true;
            return false;
        }

        [Test]
        public void EveryGridBuildingHasAModelInsideItsFootprintWithPointsAndColliders()
        {
            var library = Library();
            foreach (BuildingKind kind in Enum.GetValues(typeof(BuildingKind)))
            {
                if (kind == BuildingKind.None) continue;
                string name = BuildingModels.ModelName(kind);
                Assert.NotNull(name, kind.ToString());
                // A kind still waiting for its Blender model must really lack it (its primitives are checked below).
                Assert.AreEqual(!BuildingModels.AwaitsModel(kind), library.Buildings.Find(name) != null, name);

                var root = BuildingModels.Build(kind, 0, host.transform, Finish(), library, "Test.", true, out BuildingPoints points);
                Vector2 size = BuildingModels.Size(kind);
                Bounds bounds = Visible(root);
                Assert.LessOrEqual(bounds.max.x, size.x * .5f + Margin, kind + " +x");
                Assert.GreaterOrEqual(bounds.min.x, -size.x * .5f - Margin, kind + " -x");
                Assert.LessOrEqual(bounds.max.z, size.y * .5f + Margin, kind + " +z");
                Assert.GreaterOrEqual(bounds.min.z, -size.y * .5f - Margin, kind + " -z");
                Assert.GreaterOrEqual(bounds.min.y, -.05f, kind + " stands on its origin");
                Assert.LessOrEqual(bounds.max.y, BuildingModels.BodyHeight(kind) + Margin, kind + " is as tall as the rules assume");
                // Furniture (#545) is a prop: no lamp, no console, no ports; its own anchors are checked in FunModelTests.
                bool furniture = PlanetHarvest.Fun.Furnishings.Is(kind);
                if (!furniture) Assert.Greater(bounds.max.y, 2.5f, kind + " is a building, not a prop");

                // Primitives get the box collider of the registry; Blender models bring their own.
                Assert.AreEqual(!BuildingModels.AwaitsModel(kind), points.OwnColliders, kind + " brings its colliders");
                Assert.AreEqual(!furniture, points.Lamp != null, kind + " status lamp");
                Assert.AreEqual(!furniture, points.Console != null, kind + " console");
                if (!furniture) Assert.AreEqual("Test." + BuildingModels.ConsoleName, points.Console.name);
                foreach (var part in root.GetComponentsInChildren<Transform>(true))
                    if (part.name.StartsWith(BuildingModelSet.ColliderPrefix, StringComparison.Ordinal))
                    {
                        Assert.IsNull(part.GetComponent<Renderer>(), part.name + " is never drawn");
                        Assert.NotNull(part.GetComponent<Collider>(), part.name + " is a collider");
                    }
                Assert.AreEqual(kind == BuildingKind.Workshop, points.Exit != null, kind + " exit");
                Assert.AreEqual(kind == BuildingKind.Workshop, points.Bay != null, kind + " bay");
                Assert.AreEqual(StorageRules.IsStore(kind) || kind == BuildingKind.Sorter || kind == BuildingKind.Merger || kind == BuildingKind.BallTank ||
                    kind == BuildingKind.DroneSender || kind == BuildingKind.CargoDock, points.PortIn != null, kind + " inlet");
                Assert.AreEqual(StorageRules.IsStore(kind) || kind == BuildingKind.Sorter || kind == BuildingKind.Merger || PumpRules.HoldsWater(kind) ||
                    kind == BuildingKind.DroneReceiver || kind == BuildingKind.CargoDock || kind == BuildingKind.CollectorStation, points.PortOut != null, kind + " outlet");
                Assert.AreEqual(kind == BuildingKind.Sorter || kind == BuildingKind.GreatStore || kind == BuildingKind.CargoDock, points.PortOutB != null && points.PortOutC != null, kind + " outlets B and C (#238)");
                Assert.AreEqual(kind == BuildingKind.Teleporter, points.Arrival != null, kind + " arrival");
                Assert.AreEqual(kind == BuildingKind.Hangar || kind == BuildingKind.DroneSender || kind == BuildingKind.DroneReceiver ||
                    kind == BuildingKind.CollectorStation, points.Launch != null, kind + " launch");
                Object.DestroyImmediate(root.gameObject);
            }
        }

        /// <summary>The parts the pump rig moves (contract: Tools/Blender/pumpen/pump_kit.py), in three levels of detail.</summary>
        [TestCase(BuildingKind.ShorePump, "Schwungrad0,Kolben0,Kolben1,Pleuel0,Pleuel1,Ventilrad0,Zeiger0,Fuellstand,Saugarm")]
        [TestCase(BuildingKind.FloatPump, "Turbine0,Kolben0,Kolben1,Kolben2,Schlauchtrommel,Warnleuchte,Stelze0,Stelze1,Stelze2,Stelze3,Zeiger0,Ventilrad0,Fuellstand,Emitter")]
        [TestCase(BuildingKind.SuctionTower, "Schwungrad0,Kolben0,Kolben3,Pleuel0,Pleuel3,Turbine0,Kuehlluefter0,Ventilrad0,Ventilrad1,Zeiger0,Zeiger1,Fuellstand,Ausleger,Saugrohr0,Saugrohr1,Saugrohr2,Saugkopf")]
        [TestCase(BuildingKind.BallTank, "Fuellstand,Schwimmer,Zeiger0,Ventilrad0")]
        [TestCase(BuildingKind.PumpHub, "Schwungrad0,Kolben0,Kolben3,Pleuel0,Pleuel3,Regler,Reglerarm0,Reglerarm1,Ventilrad0,Zeiger0,Zeiger1,Zeiger2")]
        public void WaterBuildingsCarryTheirMovingPartsAndThreeLevelsOfDetail(BuildingKind kind, string parts)
        {
            var prefab = Library().Buildings.Find(BuildingModels.ModelName(kind));
            Assert.NotNull(prefab, kind.ToString());
            var levels = prefab.GetComponent<LODGroup>();
            Assert.NotNull(levels, kind + " has a LODGroup (Planet Harvest > Modelle > Roboter importieren)");
            Assert.AreEqual(3, levels.lodCount);
            foreach (string part in parts.Split(','))
            {
                var found = ModelLibrary.Find(prefab.transform, part);
                Assert.NotNull(found, kind + " part " + part);
                Assert.AreEqual(Quaternion.identity, found.localRotation, kind + " " + part + " rests without rotation, so the rig can set angles directly");
            }
            for (int i = 0; ModelLibrary.Find(prefab.transform, "Pleuel" + i); i++)
                Assert.AreEqual("Kolben" + i, ModelLibrary.Find(prefab.transform, "Pleuel" + i).parent.name, "a rod hangs below its piston");
        }

        [Test]
        public void TheGhostOfABuildingHasNoColliders()
        {
            var root = BuildingModels.Build(BuildingKind.Workshop, 0, host.transform, Finish(), Library(), string.Empty, out BuildingPoints points);
            Assert.IsFalse(points.OwnColliders);
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "the preview never blocks anything");
            foreach (var part in root.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(part.name.StartsWith(BuildingModelSet.ColliderPrefix, StringComparison.Ordinal), part.name);
            Assert.IsNotEmpty(root.GetComponentsInChildren<Renderer>(true));
        }

        [Test]
        public void LevelMarksFollowTheLevel()
        {
            var library = Library();
            for (int level = 0; level < 3; level++)
            {
                var root = BuildingModels.Build(BuildingKind.Buffer, level, host.transform, Finish(), library, string.Empty, out _);
                for (int mark = 1; mark <= BuildingModels.LevelMarks; mark++)
                {
                    var part = ModelLibrary.Find(root, BuildingModels.LevelMarkPrefix + mark);
                    Assert.NotNull(part, "Stufe" + mark);
                    Assert.AreEqual(mark - 1 <= level, part.gameObject.activeSelf, $"level {level}, mark {mark}");
                }
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void TheWorkshopIsAHallOneCanWalkAndDriveInto()
        {
            var root = BuildingModels.Build(BuildingKind.Workshop, 0, host.transform, Finish(), Library(), string.Empty, true, out BuildingPoints points);
            Vector2 size = BuildingModels.Size(BuildingKind.Workshop);
            Assert.AreEqual(new Vector2(14, 12), size, "catalogue footprint of the hall");
            float gateZ = (WorkshopLayout.GateZMin + WorkshopLayout.GateZMax) * .5f;

            // The bay and the console are where the layout rules expect them.
            Assert.Less(Vector3.Distance(points.Bay.position, WorkshopLayout.BaySocket), .15f, "bay socket");
            Assert.Less(Vector3.Distance(points.Console.position, WorkshopLayout.ConsoleSocket), .15f, "console socket");
            Assert.Less(Vector3.Angle(points.Bay.forward, Vector3.left), 1f, "vehicles face the gate");
            Assert.Less(points.Exit.position.x, -size.x * .5f - 1, "the exit lies on the apron in front of the gate");

            // Gate: free over its whole width up to the clear height, closed above and beside it.
            var outside = new Vector3(-size.x * .5f - 2, 0, 0);
            foreach (float z in new[] { WorkshopLayout.GateZMin + .4f, gateZ, WorkshopLayout.GateZMax - .4f })
            foreach (float y in new[] { .6f, 1.8f, WorkshopLayout.GateHeight - .3f })
                Assert.IsFalse(Blocked(root, outside + new Vector3(0, y, z), Vector3.right, 8), $"gate free at y {y}, z {z}");
            Assert.IsTrue(Blocked(root, outside + new Vector3(0, WorkshopLayout.GateHeight + .4f, gateZ), Vector3.right, 4), "lintel above the gate");
            Assert.IsTrue(Blocked(root, outside + new Vector3(0, 1.5f, WorkshopLayout.GateZMin - .8f), Vector3.right, 4), "wall beside the gate");
            Assert.IsTrue(Blocked(root, outside + new Vector3(0, 1.5f, WorkshopLayout.GateZMax + .8f), Vector3.right, 4), "wall beside the gate");

            // Door in the front wall: a walker of 2.2 m passes, the wall beside it blocks.
            var front = new Vector3(WorkshopLayout.DoorX, 0, size.y * .5f + 2);
            foreach (float y in new[] { .5f, 1.2f, 2.3f })
            foreach (float dx in new[] { -.4f, 0, .4f })
                Assert.IsFalse(Blocked(root, front + new Vector3(dx, y, 0), Vector3.back, 4), $"door free at y {y}, x {dx}");
            Assert.IsTrue(Blocked(root, front + new Vector3(0, WorkshopLayout.DoorHeight + .4f, 0), Vector3.back, 4), "lintel above the door");
            Assert.IsTrue(Blocked(root, front + new Vector3(-2f, 1.2f, 0), Vector3.back, 4), "wall beside the door");

            // Inside: head room over bay and footpath, a floor to stand on, a roof above.
            foreach (var spot in new[] { WorkshopLayout.BaySocket, new Vector3(0, 0, (WorkshopLayout.FootpathZMin + WorkshopLayout.FootpathZMax) * .5f) })
            {
                Assert.IsFalse(Blocked(root, spot + Vector3.up * .4f, Vector3.up, 3.4f), "head room at " + spot);
                Assert.IsTrue(Blocked(root, spot + Vector3.up * .4f, Vector3.up, 6), "roof above " + spot);
                Assert.IsTrue(Blocked(root, spot + Vector3.up * .4f, Vector3.down, 1), "floor below " + spot);
            }
            // The way from the door along the footpath into the bay is free at knee and head height.
            var door = new Vector3(WorkshopLayout.DoorX, 0, size.y * .5f - 1);
            var path = new Vector3(WorkshopLayout.DoorX, 0, (WorkshopLayout.FootpathZMin + WorkshopLayout.FootpathZMax) * .5f);
            var bay = new Vector3(WorkshopLayout.BaySocket.x, 0, path.z);
            foreach (float y in new[] { .5f, 2f })
            {
                Assert.IsFalse(Blocked(root, door + Vector3.up * y, path - door, (path - door).magnitude), "door to footpath");
                Assert.IsFalse(Blocked(root, path + Vector3.up * y, bay - path, (bay - path).magnitude), "along the footpath");
                Assert.IsFalse(Blocked(root, bay + Vector3.up * y, WorkshopLayout.BaySocket - bay, (WorkshopLayout.BaySocket - bay).magnitude), "into the bay");
            }
        }

        [Test]
        public void EveryKitPartHasAModelInsideItsRuleVolume()
        {
            var library = Library();
            foreach (var entry in ConstructionCatalog.Entries)
            {
                string name = ModuleModels.ModelName(entry.Kind);
                Assert.NotNull(name, entry.Id);
                Assert.NotNull(library.Buildings.Find(name), name);
                var root = ModuleModels.Build(entry.Kind, host.transform, Finish(), library, true);
                ModuleRules.Bounds(entry, out Vector3 min, out Vector3 max);
                Bounds bounds = Visible(root);
                const float e = .02f;
                Assert.LessOrEqual(bounds.max.x, max.x + e, entry.Id + " +x");
                Assert.GreaterOrEqual(bounds.min.x, min.x - e, entry.Id + " -x");
                // The leaf of a sliding door hangs in front of the outside of its frame (k11, k12): 11 cm, where nothing is built.
                Assert.LessOrEqual(bounds.max.z, max.z + (DoorRule.Moves(entry.Kind) && !DoorRule.IsGate(entry.Kind) ? .12f : e), entry.Id + " +z");
                Assert.GreaterOrEqual(bounds.min.z, min.z - e, entry.Id + " -z");
                Assert.GreaterOrEqual(bounds.min.y, min.y - e, entry.Id + " below");
                // Hand rails of stairs and the curb of the ramp stand above the walking surface, at most a rail's height.
                Assert.LessOrEqual(bounds.max.y, max.y + (entry.Rise > 0 ? 1.1f : e), entry.Id + " above");
                Assert.IsNotEmpty(root.GetComponentsInChildren<Collider>(true), entry.Id + " blocks and carries");
                Object.DestroyImmediate(root.gameObject);

                var ghost = ModuleModels.Build(entry.Kind, host.transform, Finish(), library, false);
                Assert.IsEmpty(ghost.GetComponentsInChildren<Collider>(true), entry.Id + " ghost");
                Object.DestroyImmediate(ghost.gameObject);
            }
        }

        /// <summary>
        /// The joint contract of the kit (Tools/Blender/konstruktion, #480): every part fills its module to the millimetre
        /// and never reaches past it, so parts set next to each other in the raster meet without gap or overlap.
        /// </summary>
        [Test]
        public void KitPartsFillTheirModuleExactly()
        {
            var library = Library();
            const float e = .003f;
            foreach (var entry in ConstructionCatalog.Entries)
            {
                var root = ModuleModels.Build(entry.Kind, host.transform, Finish(), library, false);
                Bounds bounds = Visible(root);
                float cell = SurfaceGrid.CellSize;
                if (entry.Slot == ModuleSlot.Floor)
                {
                    Assert.AreEqual(entry.Cells.x * cell, bounds.size.x, e, entry.Id + " width");
                    Assert.AreEqual(entry.Cells.y * cell, bounds.size.z, e, entry.Id + " depth");
                    Assert.AreEqual(0, bounds.center.x, e, entry.Id + " centred across");
                    Assert.AreEqual(0, bounds.center.z, e, entry.Id + " centred along");
                    if (!entry.Sloped) Assert.AreEqual(0, bounds.max.y, e, entry.Id + " top at the level");
                }
                else if (entry.Slot == ModuleSlot.Edge)
                {
                    Assert.AreEqual(entry.Cells.x * cell, bounds.size.x, e, entry.Id + " exactly one module side long");
                    Assert.AreEqual(0, bounds.center.x, e, entry.Id + " centred on its edge");
                    Assert.LessOrEqual(bounds.size.z, ConstructionCatalog.WallThickness + (DoorRule.Moves(entry.Kind) && !DoorRule.IsGate(entry.Kind) ? .12f : e),
                        entry.Id + " thickness");
                }
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void ThePostsOfTheKitCoverTheEndsOfWallsAndRailings()
        {
            var library = Library();
            foreach (bool tall in new[] { true, false })
            {
                string name = ModuleJoints.ModelName(tall);
                Assert.NotNull(library.Buildings.Find(name), name);
                var root = ModuleModels.BuildPost(tall, host.transform, Finish(), library);
                Bounds bounds = Visible(root);
                Assert.AreEqual(ModuleJoints.Thickness, bounds.size.x, .01f, name + " thickness");
                Assert.AreEqual(ModuleJoints.Thickness, bounds.size.z, .01f, name + " thickness");
                Assert.AreEqual(0, bounds.center.x, .005f, name);
                Assert.AreEqual(0, bounds.center.z, .005f, name);
                Assert.AreEqual(ModuleJoints.Height(tall), bounds.max.y, .02f, name + " height");
                Assert.LessOrEqual(Mathf.Abs(bounds.min.y), .02f, name + " foot at the level");
                Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), name + " is only shown");
                // As high as the part it closes, and thicker: the end of the part disappears in it.
                var part = ModuleModels.Build(tall ? ModuleKind.Wall : ModuleKind.Railing, host.transform, Finish(), library, false);
                Bounds partBounds = Visible(part);
                Assert.GreaterOrEqual(bounds.max.y, partBounds.max.y - .001f, name + " not lower than its part");
                Assert.Greater(bounds.size.z, partBounds.size.z, name + " thicker than its part");
                Object.DestroyImmediate(part.gameObject);
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void PlatesCarryAtTheirLevelAndStairsLeadUpOneStorey()
        {
            var library = Library();
            var plate = ModuleModels.Build(ModuleKind.Floor, host.transform, Finish(), library, true);
            Physics.SyncTransforms();
            foreach (var collider in plate.GetComponentsInChildren<Collider>())
            {
                Assert.AreEqual(0, collider.bounds.max.y, .01f, "the plate top is the level");
                Assert.AreEqual(-ConstructionCatalog.PlateThickness, collider.bounds.min.y, .01f);
            }
            Object.DestroyImmediate(plate.gameObject);

            var stairs = ModuleModels.Build(ModuleKind.Stairs, host.transform, Finish(), library, true);
            var entry = ConstructionCatalog.Get(ModuleKind.Stairs);
            float run = entry.Cells.y * SurfaceGrid.CellSize;
            // Walking surface: a ray straight down hits the run at the height of the slope, from the foot to the top.
            Physics.SyncTransforms();
            foreach (float t in new[] { .1f, .5f, .9f })
            {
                var ray = new Ray(new Vector3(0, 10, -run * .5f + t * run), Vector3.down);
                float best = float.MaxValue;
                foreach (var collider in stairs.GetComponentsInChildren<Collider>())
                    if (collider.Raycast(ray, out RaycastHit hit, 20)) best = Mathf.Min(best, hit.distance);
                Assert.AreEqual(t * entry.Rise, 10 - best, .15f, $"stairs height at {t:0.0} of the run");
            }
        }
    }
}
