using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Construction;
using PlanetHarvest.Fun;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The contract between the code of the fun and the Blender models (Tools/Blender/gebaeude g20–g29, konstruktion
    /// k11–k15, charaktere): the anchors and moving parts the code looks up by name are there and lie where the pure rules
    /// expect them, and the figures have the clips of the emotes.
    /// </summary>
    public class FunModelTests
    {
        private GameObject host;

        private static ModelLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            Assert.NotNull(library);
            Assert.NotNull(library.Buildings, "Planet Harvest > Modelle > Gebäudemodelle importieren");
            return library;
        }

        private static Material Finish() => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/FieldFinish.mat");

        [SetUp]
        public void SetUp() => host = new GameObject("FunModelTests");

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
        }

        private Transform Build(BuildingKind kind) =>
            BuildingModels.Build(kind, 0, host.transform, Finish(), Library(), "Test.", true, out _);

        private static Transform Part(Transform root, string name)
        {
            var part = FunParts.Find(root, name);
            Assert.NotNull(part, name);
            return part;
        }

        [Test]
        public void SeatsLieAtSittingHeightAndLookToTheFront()
        {
            foreach (var kind in new[] { BuildingKind.Bench, BuildingKind.Armchair })
            {
                var root = Build(kind);
                for (int i = 0; i < Furnishings.Seats(kind); i++)
                {
                    var seat = Part(root, Furnishings.SeatName(i));
                    Vector3 local = root.InverseTransformPoint(seat.position);
                    Assert.AreEqual(Furnishings.SeatHeight, local.y, .02f, kind + " seat height: the sitting clip is made for it");
                    Assert.Less(Mathf.Abs(local.x), 1f, kind + " inside its cell");
                    Assert.Greater(Vector3.Dot(seat.forward, root.forward), .99f, kind + ": a seat looks to the front of its furniture");
                    Assert.Greater(Vector3.Dot(seat.up, root.up), .99f);
                }
                if (kind == BuildingKind.Bench)
                    Assert.Greater((Part(root, Furnishings.SeatName(0)).position - Part(root, Furnishings.SeatName(1)).position).magnitude, SeatRule.Radius * 2 - .01f,
                        "two on a bench do not take each other's place");
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void TheTrampolineHasAClothThatMovesAlone()
        {
            var root = Build(BuildingKind.Trampoline);
            var cloth = Part(root, Furnishings.Cloth);
            Assert.AreEqual(.45f, root.InverseTransformPoint(cloth.position).y, .02f, "top of the cloth");
            Assert.IsNotEmpty(root.GetComponentsInChildren<Collider>(true), "one can stand on it");
            Assert.IsEmpty(cloth.GetComponentsInChildren<Collider>(true), "the swinging cloth is only a picture; the body stands on the frame's box");
            Object.DestroyImmediate(root.gameObject);
        }

        [Test]
        public void TheAirHockeyTableHasFieldSidesAndPieces()
        {
            var root = Build(BuildingKind.AirHockey);
            var field = Part(root, Furnishings.Field);
            Transform a = Part(root, Furnishings.SideA), b = Part(root, Furnishings.SideB);
            // Side A plays the +y half of the rules: its player stands beyond +y and looks at the field.
            Vector3 localA = field.InverseTransformPoint(a.position), localB = field.InverseTransformPoint(b.position);
            Assert.Greater(localA.z, AirHockeyRules.HalfLength, "side A stands behind its goal");
            Assert.Less(localB.z, -AirHockeyRules.HalfLength);
            Assert.Greater(Vector3.Dot(a.forward, (field.position - a.position).normalized), .5f, "side A looks at the table");
            Assert.Greater(Vector3.Dot(b.forward, (field.position - b.position).normalized), .5f, "side B looks at the table");
            Assert.AreEqual(0, root.InverseTransformPoint(a.position).y, .02f, "the sides lie on the floor");
            // The pieces rest where a new game puts them (x across, z along the table).
            var game = new AirHockeyRules();
            Vector3 mallet = field.InverseTransformPoint(Part(root, Furnishings.MalletA).position);
            Assert.AreEqual(Mathf.Sign(game.MalletA.y), Mathf.Sign(mallet.z), "mallet A lies in the half of side A");
            Assert.AreEqual(0, mallet.y, .02f, "the pieces lie on the field");
            Assert.Less(field.InverseTransformPoint(Part(root, Furnishings.MalletB).position).z, 0);
            Assert.AreEqual(0, field.InverseTransformPoint(Part(root, Furnishings.Puck).position).magnitude, .03f);
            Part(root, Furnishings.Board);
            Object.DestroyImmediate(root.gameObject);
        }

        [Test]
        public void TheFootballTableHasEveryRodWhereTheRulesPutIt()
        {
            var root = Build(BuildingKind.Foosball);
            var field = Part(root, Furnishings.Field);
            for (int rod = 0; rod < FoosballRules.Rods; rod++)
            {
                var part = Part(root, Furnishings.RodName(FoosballRules.RodSide(rod), rod % 4));
                Vector3 local = field.InverseTransformPoint(part.position);
                Assert.AreEqual(FoosballRules.RodX(rod), local.x, .005f, "rod " + rod + " along the table");
                Assert.AreEqual(0, local.z, .005f, "rod " + rod + " rests in the middle of its way");
                Assert.Greater(local.y, 0, "rod " + rod + " hangs above the field");
            }
            Vector3 ball = field.InverseTransformPoint(Part(root, Furnishings.Ball).position);
            Assert.AreEqual(FoosballRules.BallRadius, ball.y, .005f, "the ball lies on the field");
            Transform a = Part(root, Furnishings.SideA), b = Part(root, Furnishings.SideB);
            // The players stand at the long sides, across the table (the rules' Y), and look at it.
            Assert.Greater(field.InverseTransformPoint(a.position).z, FoosballRules.HalfWidth);
            Assert.Less(field.InverseTransformPoint(b.position).z, -FoosballRules.HalfWidth);
            Assert.Greater(Vector3.Dot(a.forward, (field.position - a.position).normalized), .5f);
            Assert.Greater(Vector3.Dot(b.forward, (field.position - b.position).normalized), .5f);
            Part(root, Furnishings.Board);
            Object.DestroyImmediate(root.gameObject);
        }

        [Test]
        public void DoorsAndTheGateCarryTheirLeavesAndWindowAndFrameNone()
        {
            var library = Library();
            foreach (var entry in ConstructionCatalog.Entries)
            {
                var root = ModuleModels.Build(entry.Kind, host.transform, Finish(), library, true);
                var leaf = root.Find(ModuleModels.Leaf);
                var second = root.Find(ModuleModels.SecondLeaf);
                Assert.AreEqual(DoorRule.Moves(entry.Kind), leaf != null, entry.Id + " leaf");
                Assert.AreEqual(DoorRule.IsGate(entry.Kind), second != null, entry.Id + " second leaf");
                if (leaf)
                {
                    Assert.IsNotEmpty(leaf.GetComponentsInChildren<Collider>(true), entry.Id + ": a shut door blocks");
                    // Shut, the leaves stand in the opening; open, a sliding leaf stands beside it and the gate is clear.
                    ModuleModels.PoseLeaves(entry.Kind, leaf, second, 1, 1);
                    if (DoorRule.IsGate(entry.Kind))
                    {
                        Assert.AreEqual(-DoorRule.Hinge, leaf.localPosition.x, 1e-4f);
                        Assert.AreEqual(DoorRule.Hinge, second.localPosition.x, 1e-4f);
                        var bounds = Bounds(leaf);
                        Assert.Less(bounds.max.x, -DoorRule.Hinge + .25f, "an open leaf stands along the side of the passage");
                    }
                    else Assert.AreEqual(DoorRule.Travel, leaf.localPosition.x, 1e-4f);
                }
                Object.DestroyImmediate(root.gameObject);
            }
        }

        private static Bounds Bounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        [Test]
        public void EveryFigureHasTheClipsOfTheEmotes()
        {
            foreach (string colour in new[] { "Orange", "Blue", "Yellow", "Green", "Red" })
            {
                string path = $"Assets/_Game/Art/Models/Characters/CH_Player_{colour}.fbx";
                var clips = new System.Collections.Generic.HashSet<string>();
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__")) clips.Add(clip.name);
                foreach (string name in new[] { "Dance", "SitGround", "SitSeat", "Clap", "Point", "Shrug", "HighFive", "Wave", "Cheer", "Climb", "ClimbHang" })
                    Assert.IsTrue(clips.Contains(name), $"{colour}: clip {name} (Tools/Blender/charaktere, then Charaktere > Assets erzeugen)");
            }
        }
    }
}
