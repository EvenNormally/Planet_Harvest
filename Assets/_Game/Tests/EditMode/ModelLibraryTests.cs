using System;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class ModelLibraryTests
    {
        private static ModelLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            Assert.NotNull(library);
            return library;
        }

        private static Bounds Bounds(GameObject model)
        {
            var filters = model.GetComponentsInChildren<MeshFilter>();
            Assert.IsNotEmpty(filters, model.name);
            var bounds = new Bounds(model.transform.InverseTransformPoint(filters[0].transform.TransformPoint(filters[0].sharedMesh.bounds.center)), Vector3.zero);
            foreach (var filter in filters)
            {
                var b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one);
                    bounds.Encapsulate(model.transform.InverseTransformPoint(filter.transform.TransformPoint(corner)));
                }
            }
            return bounds;
        }

        [Test]
        public void EveryModelIsAssignedAndCarriesVertexColours()
        {
            var library = Library();
            foreach (GameModel model in Enum.GetValues(typeof(GameModel)))
            {
                var prefab = library.Prefab(model);
                Assert.NotNull(prefab, model.ToString());
                foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
                    Assert.Greater(filter.sharedMesh.colors32.Length, 0, $"{model}/{filter.name} has no vertex colours");
            }
            foreach (ContainerKind kind in Enum.GetValues(typeof(ContainerKind)))
                Assert.NotNull(library.Container(kind), kind.ToString());
        }

        [Test]
        public void EveryPropIsAssignedStandsOnItsFootAndCarriesVertexColours()
        {
            var library = Library();
            foreach (PropModel model in Enum.GetValues(typeof(PropModel)))
            {
                var mesh = library.PropMesh(model);
                Assert.NotNull(mesh, model.ToString());
                Assert.Greater(mesh.colors32.Length, 0, $"{model} has no vertex colours");
                var bounds = Bounds(library.Prop(model));
                // Origin at ground level; crystal clusters sink their rock socket ~0.37 m into the terrain on purpose.
                // By design: the floating island hangs below its grass top, the pond basin sinks into the ground.
                if (model != PropModel.FloatingIsland && model != PropModel.PondRim)
                    Assert.That(bounds.min.y, Is.InRange(-bounds.size.y / 3, .1f), $"{model}: origin at the foot");
                // From 0.1 m stepping stones to the 8.4 m giant mushroom tree (v2 set).
                Assert.That(bounds.size.y, Is.InRange(.08f, 9f), $"{model}: height in metres");
            }
            foreach (ResourceModel model in Enum.GetValues(typeof(ResourceModel)))
            {
                var prefab = library.Resource(model);
                Assert.NotNull(prefab, model.ToString());
                Assert.That(Bounds(prefab).size.magnitude, Is.InRange(.2f, 1f), $"{model}: hand-sized sample");
            }
        }

        [Test]
        public void ModelsUseMetresYUpAndFaceForward()
        {
            var library = Library();
            var bench = Bounds(library.Prefab(GameModel.Workbench));
            // v2 workbench (BlenderExports manifest): 2.52 m including the hologram.
            Assert.AreEqual(2.51f, bench.max.y, .1f, "Workbench height in metres, Y up.");
            Assert.Greater(bench.min.y, -.1f, "Origin at the foot.");
            var drill = library.Prefab(GameModel.HandDrill).transform;
            var spindle = ModelLibrary.Find(drill, "Spindel");
            Assert.NotNull(spindle);
            Assert.Greater(Bounds(spindle.gameObject).center.z + drill.InverseTransformPoint(spindle.position).z, .1f, "Drill bit points along +Z.");
            var mast = library.Prefab(GameModel.TractorMast).transform;
            Assert.AreEqual(3.2f, mast.InverseTransformPoint(ModelLibrary.Find(mast, "Strahlkern").position).y, .05f);
            var robot = library.Prefab(GameModel.DrillRobot).transform;
            foreach (var part in new[] { "Bein0", "Bein1", "Bein2", "Bein3", "Bohrkopf", "Statusleuchte" })
                Assert.NotNull(ModelLibrary.Find(robot, part), part);
            Assert.NotNull(ModelLibrary.Find(library.Prefab(GameModel.Pump).transform, "Pumpenkopf"));
        }

        [Test]
        public void EverySlotHoldsItsOwnModel()
        {
            var library = Library();
            var seen = new System.Collections.Generic.HashSet<GameObject>();
            foreach (PropModel model in Enum.GetValues(typeof(PropModel)))
                Assert.IsTrue(seen.Add(library.Prop(model)), $"{model} reuses another prop's model");
            seen.Clear();
            foreach (ResourceModel model in Enum.GetValues(typeof(ResourceModel)))
                Assert.IsTrue(seen.Add(library.Resource(model)), $"{model} reuses another sample's model");
            seen.Clear();
            foreach (GameModel model in Enum.GetValues(typeof(GameModel)))
                Assert.IsTrue(seen.Add(library.Prefab(model)), $"{model} reuses another model");
        }

        [Test]
        public void GlowSlotsSurviveTheSharedFinish()
        {
            var library = Library();
            // Crystals glow in the v2 set; the merged decoration mesh keeps them as a second submesh.
            Assert.AreEqual(2, library.PropMesh(PropModel.CrystalCyan).subMeshCount, "Crystal glow submesh");
            Assert.AreEqual(1, library.PropMesh(PropModel.Rock).subMeshCount, "Rocks have no glow");
            var root = new GameObject("Probe").transform;
            var finish = new Material(Shader.Find("Planet Harvest/Field Finish"));
            try
            {
                var bench = ModelLibrary.Spawn(library.Prefab(GameModel.Workbench), root, finish);
                int glow = 0, plain = 0;
                foreach (var renderer in bench.GetComponentsInChildren<Renderer>())
                    foreach (var slot in renderer.sharedMaterials)
                        if (slot == ModelLibrary.Glow) glow++; else if (slot == finish) plain++;
                Assert.Greater(glow, 0, "Workbench keeps its glowing status light and hologram.");
                Assert.Greater(plain, 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root.gameObject);
                UnityEngine.Object.DestroyImmediate(finish);
            }
        }

        [Test]
        public void V2ModelsCarryTheirNamedParts()
        {
            var library = Library();
            (GameModel model, string[] parts)[] expected =
            {
                (GameModel.HoverBike, new[] { "Rumpf", "Schweber0", "Schweber1" }),
                (GameModel.LaserDrillTower, new[] { "Ringe", "Fokuskristall", "Laser", "Statusleuchte" }),
                (GameModel.SeismicHammer, new[] { "Hammer", "Schockwelle", "Statusleuchte" }),
                (GameModel.OrbitalHarvester, new[] { "Untertasse", "Ring", "Strahl" }),
                (GameModel.TowDrone, new[] { "Rotor0", "Rotor3", "Haken" }),
                (GameModel.PlasmaDrill, new[] { "Spindel" }),
                (GameModel.TwinRotorDrill, new[] { "Spindel_L", "Spindel_R" }),
                (GameModel.LaserPick, new[] { "Emitter" }),
                (GameModel.ResidueScanner, new[] { "Antenne" }),
            };
            foreach (var (model, parts) in expected)
            {
                var prefab = library.Prefab(model);
                Assert.NotNull(prefab, model.ToString());
                foreach (var part in parts) Assert.NotNull(ModelLibrary.Find(prefab.transform, part), $"{model}/{part}");
            }
            foreach (var kind in new[] { ContainerKind.GoldVault, ContainerKind.HeavyDuty, ContainerKind.StasisRing, ContainerKind.CoreField })
                Assert.NotNull(library.Container(kind), kind.ToString());
        }
    }
}
