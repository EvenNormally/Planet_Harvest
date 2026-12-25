using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The orbital cannon draws its fixed parts together (Editor/SpaceElevatorImport, CannonMerge): few renderers, not a
    /// triangle more or less than the export, and every part the game moves, hides or colours still on its own.
    /// </summary>
    public class CannonMergeTests
    {
        /// <summary>
        /// Upper limits per level of detail: 147 renderers with 26 shadow casters (222 and 73 before). 45 of the renderers are
        /// the hidden container templates.
        /// </summary>
        private const int MostRenderers = 150, MostCasters = 28;

        private static GameObject Prefab()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            Assert.NotNull(library);
            var prefab = library.Prefab(GameModel.SpaceElevator);
            Assert.NotNull(prefab);
            return prefab;
        }

        private static GameObject Export(int level) => AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Game/Art/Models/Base/" + SpaceElevatorModel.AssetName + (level > 0 ? "_LOD" + level : "") + ".fbx");

        /// <summary>Triangles, surface (m²) and vertex-exact bounds of a set of renderers in the space of their model root.</summary>
        private static (long triangles, double area, Bounds bounds) Measure(IEnumerable<Renderer> renderers, Transform root)
        {
            long triangles = 0;
            double area = 0;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var renderer in renderers)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                Assert.IsTrue(filter && filter.sharedMesh, $"{renderer.name}: mesh (Planet Harvest/Modelle/Orbitalkanone Prefab bauen)");
                var matrix = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var points = filter.sharedMesh.vertices;
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = matrix.MultiplyPoint3x4(points[i]);
                    min = Vector3.Min(min, points[i]);
                    max = Vector3.Max(max, points[i]);
                }
                var corners = filter.sharedMesh.triangles;
                triangles += corners.Length / 3;
                for (int i = 0; i < corners.Length; i += 3)
                    area += Vector3.Cross(points[corners[i + 1]] - points[corners[i]], points[corners[i + 2]] - points[corners[i]]).magnitude * .5;
            }
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return (triangles, area, bounds);
        }

        [Test]
        public void EveryLevelHasFewRenderersAndExactlyTheTrianglesOfTheExport()
        {
            var prefab = Prefab();
            var levels = prefab.GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(3, levels.Length);
            for (int level = 0; level < levels.Length; level++)
            {
                var renderers = levels[level].renderers;
                Assert.LessOrEqual(renderers.Length, MostRenderers, $"LOD{level}: renderers");
                int casters = 0;
                foreach (var renderer in renderers)
                {
                    Assert.IsTrue(renderer, $"LOD{level}: no empty entry");
                    if (renderer.shadowCastingMode != ShadowCastingMode.Off) casters++;
                }
                Assert.LessOrEqual(casters, MostCasters, $"LOD{level}: shadow casters");
                var export = Export(level);
                Assert.NotNull(export, $"LOD{level}: FBX");
                var wanted = Measure(export.GetComponentsInChildren<MeshRenderer>(true), export.transform);
                var built = Measure(renderers, prefab.transform);
                Assert.AreEqual(wanted.triangles, built.triangles, $"LOD{level}: triangles");
                Assert.AreEqual(wanted.area, built.area, wanted.area * 1e-4, $"LOD{level}: surface");
                Assert.Less(Vector3.Distance(wanted.bounds.min, built.bounds.min), .002f, $"LOD{level}: lower corner");
                Assert.Less(Vector3.Distance(wanted.bounds.max, built.bounds.max), .002f, $"LOD{level}: upper corner");
            }
            Assert.AreEqual(levels[0].renderers.Length + levels[1].renderers.Length + levels[2].renderers.Length,
                prefab.GetComponentsInChildren<Renderer>(true).Length, "every renderer belongs to one level");
        }

        [Test]
        public void MergedMeshesCarryWhatTheFinishShadersRead()
        {
            int merged = 0;
            foreach (var filter in Prefab().GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                Assert.IsTrue(mesh, filter.name);
                if (!mesh.name.StartsWith("Vereint_")) continue;
                merged++;
                Assert.AreEqual(mesh.vertexCount, mesh.normals.Length, $"{filter.name}: normals");
                Assert.AreEqual(mesh.vertexCount, mesh.colors32.Length, $"{filter.name}: vertex colours");
                Assert.AreEqual(mesh.vertexCount, mesh.uv2.Length, $"{filter.name}: class and edge (uv1)");
                Assert.AreEqual(mesh.subMeshCount, filter.GetComponent<MeshRenderer>().sharedMaterials.Length, $"{filter.name}: a material per submesh");
            }
            // Per level: two fixed groups, eight barrel segments, muzzle, carriage, twelve ports and the water port.
            Assert.AreEqual(3 * (2 + 8 + 1 + 1 + 12 + 1), merged);
        }

        [Test]
        public void PartsTheGameTouchesKeepTheirOwnRenderer()
        {
            var prefab = Prefab();
            var parts = new Dictionary<string, Transform>();
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) parts.TryAdd(t.name, t);
            // Moved, hidden, tinted or lit one by one by SpaceElevatorRig, LoaderArm, BeamNetwork and TeleportPad.
            var own = new List<string>
            {
                "SE_Cabin", "SE_Arm_Turret", "SE_Arm_Upper", "SE_Arm_Fore", "SE_Arm_Wrist", "SE_Tower_Crown", "SE_FireLever",
                "SE_FireConsole_Light", "SE_Beacons", "SE_StatusDisplay", "SE_Teleporter_Ring", "SE_Teleporter_Lamp",
                "SE_WaterPort", "SE_WaterPort_Ring", "SE_WaterPort_Light", "SE_Bridge_Straight", "SE_Bridge_Ramp", "SE_Bridge_Support",
                "SE_BridgeB_Straight", "SE_BridgeB_Ramp", "SE_BridgeB_Support",
                // #532: the shaft is stacked on the planet, its drive moves.
                "SE_Shaft_Segment", "SE_Shaft_Foot", "SE_Shaft_Signal"
            };
            for (int i = 1; i <= 6; i++) { own.Add($"SE_Shaft_Pinion_{i:00}"); own.Add($"SE_Shaft_Clamp_{i:00}"); }
            for (int i = 1; i <= 12; i++)
            {
                own.Add($"SE_Port_{i:00}");
                own.Add($"SE_Port_{i:00}_Ring");
                own.Add($"SE_Port_{i:00}_Light");
                if (i <= 8) own.Add($"SE_Tower_Segment_{i:00}");
                if (i <= 4) { own.Add($"SE_Recoil_{i:00}"); own.Add($"SE_Chamber_Light_{i:00}"); }
                if (i <= 3) own.Add($"SE_Arm_Claw_{i:00}");
            }
            foreach (string name in own)
            {
                Assert.IsTrue(parts.TryGetValue(name, out var part), name);
                Assert.NotNull(part.GetComponent<MeshRenderer>(), name + " keeps its renderer");
            }
            // Places the rig only reads: the transform and its measures stay, the merged mesh draws them.
            var read = new List<string> { "SE_Platform", "SE_Tower_Base", "SE_FireConsole", "SE_Buyer", "SE_Teleporter", "SE_Slot_Intake", "SE_Shaft_Drive" };
            for (int i = 1; i <= 12; i++) { read.Add($"SE_Bay_{i:00}"); read.Add($"SE_Slot_{i:00}"); }
            foreach (string name in read)
            {
                Assert.IsTrue(parts.TryGetValue(name, out var part), name);
                Assert.IsNull(part.GetComponent<MeshRenderer>(), name + " is drawn by the merged mesh");
                Assert.Greater(part.GetComponent<ModelPart>().Bounds.size.sqrMagnitude, 0, name + " keeps its measures");
            }
            // A rail piece hides with its segment, a sign with its port: they are drawn by them.
            for (int i = 1; i <= 8; i++) Assert.AreEqual(parts[$"SE_Tower_Segment_{i:00}"], parts[$"SE_Rail_{i:00}"].parent);
            for (int i = 1; i <= 12; i++) Assert.AreEqual(parts[$"SE_Port_{i:00}"], parts[$"SE_Port_{i:00}_Sign"].parent);
        }

        /// <summary>
        /// The shot sinks the barrel with everything mounted on it (rail, lamps) and nothing else: the pipes beside it, ring rail
        /// and switch stand on the breech. Tools/Blender/kanone/k_audit.py checks the meshes against each other in this pose.
        /// </summary>
        [Test]
        public void TheRecoilTakesTheBarrelWithRailAndLampsAndLeavesTheRestStanding()
        {
            var instance = Object.Instantiate(Prefab());
            try
            {
                var root = instance.transform;
                var rig = new SpaceElevatorRig(root);
                rig.SetBuilt(SpaceElevatorRig.SegmentCount);
                rig.Animate(Color.white, 0, 0, false, default);
                var rest = new Dictionary<Transform, Vector3>();
                foreach (var t in instance.GetComponentsInChildren<Transform>(true)) rest[t] = root.InverseTransformPoint(t.position);
                var lamps = new List<(MeshFilter filter, Vector3[] rest)>();
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!filter.name.StartsWith("SE_Beacons")) continue;
                    Assert.IsFalse(AssetDatabase.Contains(filter.sharedMesh), filter.name + ": the imported mesh is never written");
                    lamps.Add((filter, filter.sharedMesh.vertices));
                }
                Assert.AreEqual(3, lamps.Count, "Beacons in every level of detail");
                float crownTop = rig.CrownTop;

                rig.Animate(Color.white, 0, 0, false, FiringSequence.At(FiringSequence.BlastAt + FiringSequence.SlamSeconds, SpaceElevatorRig.SegmentCount));
                int sunk = 0;
                foreach (var pair in rest)
                {
                    bool barrel = false;
                    for (var t = pair.Key; t && !barrel; t = t.parent)
                        barrel = t.name.StartsWith("SE_Tower_Segment_") || t.name.StartsWith("SE_Tower_Crown");
                    if (barrel) sunk++;
                    Vector3 wanted = pair.Value + (barrel ? Vector3.down * SpaceElevatorRig.RecoilTravel : Vector3.zero);
                    Assert.Less(Vector3.Distance(wanted, root.InverseTransformPoint(pair.Key.position)), .02f, pair.Key.name);
                }
                Assert.GreaterOrEqual(sunk, 2 * (SpaceElevatorRig.SegmentCount + 1), "Segments, muzzle and their rails");
                Assert.AreEqual(crownTop, rig.CrownTop, .02f, "The build height limit does not follow the recoil");
                foreach (var (filter, before) in lamps)
                {
                    var now = filter.sharedMesh.vertices;
                    int moved = 0;
                    for (int i = 0; i < now.Length; i++)
                    {
                        bool onBarrel = root.InverseTransformPoint(filter.transform.TransformPoint(before[i])).y > rig.BarrelFoot;
                        if (onBarrel) moved++;
                        Assert.AreEqual(onBarrel ? SpaceElevatorRig.RecoilTravel : 0, before[i].y - now[i].y, .02f, filter.name);
                    }
                    Assert.That(moved, Is.InRange(1, now.Length - 1), filter.name + ": lamps on the barrel and beacons on the deck");
                }

                rig.Animate(Color.white, 0, 0, false, default);
                foreach (var pair in rest) Assert.Less(Vector3.Distance(pair.Value, root.InverseTransformPoint(pair.Key.position)), 1e-3f, pair.Key.name + " is back");
                foreach (var (filter, before) in lamps) Assert.AreEqual(before[0].y, filter.sharedMesh.vertices[0].y, 1e-3f, filter.name + " is back");
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }
}
