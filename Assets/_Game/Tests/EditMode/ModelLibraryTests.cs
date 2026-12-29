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
        public void OrbitalCannonHasPlotsPortsLegsLodsAndColliders()
        {
            var prefab = Library().Prefab(GameModel.SpaceElevator);
            Assert.That(AssetDatabase.GetAssetPath(prefab), Does.Contain(Logistics.SpaceElevatorModel.AssetName));
            Assert.AreEqual("OrbitalCannon_v1", Logistics.SpaceElevatorModel.AssetName);
            var lods = prefab.GetComponent<LODGroup>();
            Assert.NotNull(lods, "LODGroup");
            Assert.AreEqual(3, lods.lodCount);
            foreach (var lod in lods.GetLODs()) Assert.Greater(lod.renderers.Length, 20);
            Transform Part(string name)
            {
                foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
                Assert.Fail(name + " missing");
                return null;
            }
            // The elevator's interface (scale 1): 35 m platform with 13.6 m plot ring, narrow keep-out r 3 m; the carriage of
            // the loader runs round the breech on the ring rail and rides 71.1 m up the upright rail.
            Assert.AreEqual(1f, Logistics.SpaceElevatorModel.Scale);
            var platform = Part("SE_Platform").GetComponent<ModelPart>();
            Assert.AreEqual(17.5f, platform.PlatformRadius, .01f);
            Assert.AreEqual(35f, platform.Bounds.size.x, .2f);
            Assert.AreEqual(13.6f, platform.RingRadius, .01f);
            Assert.AreEqual(71.1f, Part("SE_Cabin").GetComponent<ModelPart>().TravelMax, .01f);
            Assert.NotNull(Part("SE_Ring_Rail"));
            var keepout = Part("COL_CoreAnchor_Keepout");
            Assert.IsTrue(keepout.GetComponent<ModelPart>().Keepout);
            Assert.IsNull(keepout.GetComponent<Collider>(), "Keep-out is a volume, not a collider");
            Assert.AreEqual(3f, keepout.GetComponent<ModelPart>().Bounds.extents.x, .1f);
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("COL_")) continue;
                Assert.IsNull(t.GetComponent<Renderer>(), $"{t.name} is never rendered");
                if (t != keepout) Assert.NotNull(t.GetComponent<Collider>(), $"{t.name} has a collider");
            }
            // 12 container plots + intake plot, one port per container plot, two ramps; no legs (#532).
            int plots = 0, ports = 0, legs = 0, pinions = 0, clamps = 0;
            foreach (var part in prefab.GetComponentsInChildren<ModelPart>(true))
            {
                if (part.name.StartsWith("SE_Slot_") && part.Slot > 0) plots++;
                if (part.name.StartsWith("SE_Port_") && part.Port > 0 && !part.name.Contains("_Ring") && !part.name.Contains("_Light")
                    && !part.name.Contains("_Sign")) ports++;
                if (part.name.StartsWith("SE_Leg_")) legs++;
                if (part.name.StartsWith("SE_Shaft_Pinion_") && !part.name.Contains("_LOD"))
                {
                    pinions++;
                    Assert.Greater(part.Length, .1f, part.name + " names its pitch radius");
                    Assert.AreEqual(Part("SE_Shaft_Drive"), part.transform.parent, part.name + " rides on the drive");
                }
                if (part.name.StartsWith("SE_Shaft_Clamp_") && !part.name.Contains("_LOD"))
                {
                    clamps++;
                    Assert.Greater(part.TravelMax, .05f, part.name + " names its way");
                    Assert.AreEqual(Part("SE_Shaft_Drive"), part.transform.parent, part.name + " rides on the drive");
                }
            }
            int kinds = Enum.GetValues(typeof(ContainerKind)).Length;
            Assert.AreEqual(12, kinds);
            Assert.AreEqual(kinds, plots);
            Assert.AreEqual(kinds, ports);
            // #532: the cannon stands on a shaft with a climbing gear instead of legs.
            Assert.AreEqual(0, legs, "the legs are gone");
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(t.name.StartsWith("SE_CoreAnchor"), "the shaft replaces the anchor pillar");
            Assert.AreEqual(6, pinions);
            Assert.AreEqual(6, clamps);
            var piece = Part("SE_Shaft_Segment");
            Assert.NotNull(piece);
            var pieceInfo = piece.GetComponent<ModelPart>();
            Assert.AreEqual(8f, pieceInfo.Length, .01f, "one piece of the shaft");
            Assert.AreEqual(0, pieceInfo.Bounds.min.y, .02f, "pivot at its bottom");
            Assert.AreEqual(pieceInfo.Length, pieceInfo.Bounds.max.y, .02f);
            Assert.Less(Mathf.Max(pieceInfo.Bounds.extents.x, pieceInfo.Bounds.extents.z), keepout.GetComponent<ModelPart>().Bounds.extents.x,
                "the slab clears the ground round the whole shaft");
            Assert.AreEqual(0, new Vector2(piece.localPosition.x, piece.localPosition.z).magnitude, .01f, "on the axis");
            float slab = Part("SE_Platform").localPosition.y + Part("SE_Platform").GetComponent<ModelPart>().Bounds.min.y;
            Assert.Greater(piece.localPosition.y + pieceInfo.Length, slab + 1, "its top ends inside the hub");
            Assert.Less(piece.localPosition.y + pieceInfo.Length, Part("SE_Platform").localPosition.y, "below the deck");
            var anchorFoot = Part("SE_Shaft_Foot");
            Assert.NotNull(anchorFoot);
            Assert.LessOrEqual(anchorFoot.GetComponent<ModelPart>().Bounds.max.y, 0, "the anchor stays below the plane the slab rests on");
            Assert.NotNull(Part("SE_Shaft_Signal"));
            foreach (string name in new[] { "SE_Shaft_Segment", "SE_Shaft_Foot", "SE_Shaft_Pinion_01", "SE_Shaft_Clamp_01" })
            {
                Assert.AreEqual(Part(name), Part(name + "_LOD1").parent, name + " carries its coarser levels");
                Assert.AreEqual(Part(name), Part(name + "_LOD2").parent, name);
            }
            Assert.AreEqual(0, Part("SE_Slot_Intake").GetComponent<ModelPart>().Slot);
            Assert.NotNull(Part("SE_BridgeB_Ramp"));
            // Moving parts carry their followers and every LOD.
            Assert.AreEqual(Part("SE_Cabin"), Part("SE_Arm_Turret").parent);
            Assert.AreEqual(Part("SE_Arm_Turret"), Part("SE_Arm_Upper").parent);
            Assert.AreEqual(Part("SE_Arm_Upper"), Part("SE_Arm_Fore").parent);
            Assert.AreEqual(Part("SE_Arm_Fore"), Part("SE_Arm_Wrist").parent);
            Assert.AreEqual(Part("SE_Arm_Wrist"), Part("SE_Arm_Tip").parent);
            for (int claw = 1; claw <= 3; claw++) Assert.AreEqual(Part("SE_Arm_Wrist"), Part($"SE_Arm_Claw_{claw:00}").parent);
            Assert.AreEqual(Part("SE_Tower_Crown"), Part("SE_Rail_Crown").parent);
            Assert.AreEqual(Part("SE_Tower_Segment_01"), Part("SE_Rail_01").parent);
            Assert.AreEqual(Part("SE_FireConsole"), Part("SE_FireLever").parent);
            Assert.AreEqual(Part("SE_FireConsole"), Part("COL_FireConsole").parent);
            Assert.AreEqual(Part("SE_Cabin"), Part("COL_Cabin_Floor").parent);
            Assert.AreEqual(Part("SE_Bridge_Straight"), Part("COL_Bridge_Rail_L").parent);
            Assert.AreEqual(Part("SE_BridgeB_Straight"), Part("COL_BridgeB_Rail_L").parent);
            Assert.AreEqual(Part("SE_Port_01"), Part("SE_Port_01_Ring").parent);
            // The single water connection (#239): receiver with ring, light, sign and collider, a riser to the tower.
            Assert.AreEqual(Part("SE_WaterPort"), Part("SE_WaterPort_Ring").parent);
            Assert.AreEqual(Part("SE_WaterPort"), Part("SE_WaterPort_Light").parent);
            Assert.AreEqual(Part("SE_WaterPort"), Part("SE_WaterPort_Sign").parent);
            Assert.NotNull(Part("COL_WaterPort").GetComponent<Collider>());
            Assert.NotNull(Part("SE_WaterRiser"));
            Assert.AreEqual(Logistics.SpaceElevatorRig.WaterPortName, Part("SE_WaterPort").name);
            Assert.AreEqual(18.55f, new Vector2(Part("SE_WaterPort").localPosition.x, Part("SE_WaterPort").localPosition.z).magnitude, .05f,
                "on the rim like the material ports");
            Assert.AreEqual(Part("SE_Cabin"), Part("SE_Cabin_LOD1").parent);
            // The cannon's own parts: a pedestal per material in reach of the arm, a container template per kind with its fill
            // on the inner floor, eight barrel segments with their rail, four chamber lamps and recoil rods, console and hatch.
            int bays = 0, segments = 0, rails = 0, lamps = 0, rods = 0;
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("_LOD")) continue;
                if (t.name.StartsWith("SE_Bay_") && t.name.Length == "SE_Bay_01".Length) bays++;
                if (t.name.StartsWith("SE_Tower_Segment_")) segments++;
                if (t.name.StartsWith("SE_Rail_") && char.IsDigit(t.name[t.name.Length - 1])) rails++;
                if (t.name.StartsWith("SE_Chamber_Light_")) lamps++;
                if (t.name.StartsWith("SE_Recoil_")) rods++;
            }
            Assert.AreEqual(kinds, bays, "one pedestal per material");
            Assert.AreEqual(8, segments);
            Assert.AreEqual(segments, rails, "a rail piece per barrel segment");
            Assert.AreEqual(Progression.ContractSpec.MaxRequirements, lamps);
            Assert.AreEqual(4, rods);
            Assert.NotNull(Part("SE_Buyer"));
            Assert.NotNull(Part("SE_FireConsole_Light"));
            var upper = Part("SE_Arm_Upper").GetComponent<ModelPart>();
            var fore = Part("SE_Arm_Fore").GetComponent<ModelPart>();
            float reach = upper.Length + fore.Length;
            Vector3 shoulder = prefab.transform.InverseTransformPoint(Part("SE_Arm_Upper").position);
            float Azimuth(Vector3 p) => Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
            float shoulderOut = new Vector2(shoulder.x, shoulder.z).magnitude;
            Assert.AreEqual(0, Mathf.DeltaAngle(Logistics.LoaderMotion.HomeAzimuth, Azimuth(shoulder)), .5f, "the arm is modelled at the upright rail");
            for (int bay = 1; bay <= bays; bay++)
            {
                Vector3 foot = prefab.transform.InverseTransformPoint(Part($"SE_Bay_{bay:00}").position);
                Vector3 slot = prefab.transform.InverseTransformPoint(Part($"SE_Slot_{bay:00}").position);
                float out2d = new Vector2(foot.x, foot.z).magnitude;
                Assert.AreEqual(platform.RingRadius, out2d, .1f, $"pedestal {bay} stands in the ring");
                Assert.Less(new Vector2(foot.x - slot.x, foot.z - slot.z).magnitude, .1f, $"pedestal {bay} stands on plot {bay}");
                // The carriage runs round to the pedestal: the arm only has to bridge the way outwards.
                Assert.Less(out2d - shoulderOut, reach * .75f, $"pedestal {bay} lies well inside the reach of the arm");
                for (int other = 1; other < bay; other++)
                {
                    Vector3 beside = prefab.transform.InverseTransformPoint(Part($"SE_Bay_{other:00}").position);
                    Assert.Greater(Vector3.Distance(foot, beside), Logistics.StageCapsule.TemplateDiameter * Logistics.StageCapsule.LargestScale + .5f,
                        $"the largest containers fit side by side on {other} and {bay}");
                }
            }
            foreach (ContainerKind kind in Enum.GetValues(typeof(ContainerKind)))
            {
                string name = Logistics.SpaceElevatorRig.CapsulePrefix + "_" + kind;
                var capsule = Part(name).GetComponent<ModelPart>();
                Assert.AreEqual(Logistics.StageCapsule.TemplateHeight, capsule.Bounds.max.y, .02f, name);
                Assert.AreEqual(0, capsule.Bounds.min.y, .02f, $"{name}: pivot at the foot");
                Assert.LessOrEqual(Mathf.Max(capsule.Bounds.extents.x, capsule.Bounds.extents.z), Logistics.StageCapsule.TemplateDiameter * .5f + .05f, $"{name}: width");
                var fill = Part(name + Logistics.StageCapsule.FillSuffix);
                Assert.AreEqual(Part(name), fill.parent, name);
                Assert.AreEqual(0, fill.GetComponent<ModelPart>().Bounds.min.y, .02f, $"{name}: the fill grows from its pivot");
                var lamp = Part(name + Logistics.StageCapsule.LampSuffix);
                Assert.AreEqual(Part(name), lamp.parent, name);
                Assert.IsTrue(Array.Exists(lamp.GetComponent<Renderer>().sharedMaterials, ModelLibrary.IsGlow), $"{name}: the lamp glows");
                Assert.NotNull(Part(name + "_LOD1"), name);
                Assert.NotNull(Part(name + "_LOD2"), name);
            }
            // The muzzle of the full barrel stays far below the station orbit (900 m above the landing ground).
            float top = Part("SE_Tower_Crown").localPosition.y + Part("SE_Tower_Crown").GetComponent<ModelPart>().Bounds.max.y;
            Assert.AreEqual(84f, top, .1f);
            Assert.Less(top, Station.SpaceStationHub.OrbitAltitude - 20);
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
            Assert.NotNull(ModelLibrary.Find(library.Prefab(GameModel.Pump).transform, "Pumpenkopf"));
        }

        /// <summary>The joints <see cref="Machines.RobotRig"/> moves (contract: Tools/Blender/roboter/robot_kit.py), three levels of detail.</summary>
        [TestCase(GameModel.DrillRobot, 6)]
        [TestCase(GameModel.MiningMech, 4)]
        [TestCase(GameModel.AreaSweeper, 0)]
        public void RobotsCarryTheirJointsLevelsAndRealSize(GameModel model, int legs)
        {
            var robot = Library().Prefab(model).transform;
            var parts = new System.Collections.Generic.List<string> { "Rumpf", "Statusleuchte", "Sensorkopf", "Klappe", "Luefter0", "Antenne0", "Spitze", "Auswurf" };
            for (int i = 0; i < legs; i++) parts.AddRange(new[] { "Huefte" + i, "Oberschenkel" + i, "Unterschenkel" + i, "Fuss" + i });
            if (legs > 0) parts.AddRange(new[] { "Drehkranz", "Arm0", "Arm1", "Kopf", "Bohrkopf", "Zylinder0", "Stange0" });
            else
                foreach (string side in new[] { "L", "R" })
                    parts.AddRange(new[] { "Rad_" + side + "0", "Rad_" + side + "4", "KetteUnten_" + side, "KetteOben_" + side, "KetteVorn_" + side, "KetteHinten_" + side });
            if (legs == 0) parts.AddRange(new[] { "Schild", "Walzenarm", "Walze" });
            foreach (string name in parts)
            {
                var part = ModelLibrary.Find(robot, name);
                Assert.NotNull(part, $"{model}/{name}");
                Assert.Less(Quaternion.Angle(Quaternion.Inverse(robot.rotation) * part.rotation, Quaternion.identity), .1f, $"{model}/{name}: no turn at rest");
            }
            for (int i = 0; i < legs; i++) Assert.AreEqual("Unterschenkel" + i, ModelLibrary.Find(robot, "Fuss" + i).parent.name);
            var lods = robot.GetComponent<LODGroup>();
            Assert.NotNull(lods, $"{model}: LODGroup (Planet Harvest/Modelle/Roboter importieren)");
            Assert.AreEqual(3, lods.lodCount);
            var body = ModelLibrary.Find(robot, "Rumpf");
            Assert.AreEqual(body, ModelLibrary.Find(robot, "Rumpf__L1").parent, "Simpler parts move with their part.");
            int renderers = 0;
            foreach (var lod in lods.GetLODs()) renderers += lod.renderers.Length;
            Assert.AreEqual(robot.GetComponentsInChildren<Renderer>(true).Length, renderers, "Every renderer belongs to one level.");
            Assert.IsNull(robot.GetComponent<Animator>(), "Robots move by code.");
            var bounds = Bounds(robot.gameObject);
            Vector3 size = Machines.RobotCatalog.Spec(model == GameModel.MiningMech ? Machines.RobotClass.Giant
                : model == GameModel.AreaSweeper ? Machines.RobotClass.Sweeper : Machines.RobotClass.Precision).BodySize;
            Assert.That(bounds.min.y, Is.InRange(-.15f, .1f), "Origin on the ground.");
            Assert.AreEqual(size.x, bounds.size.x, size.x * .12f, "Real width, not scaled in the game.");
            Assert.AreEqual(size.z, bounds.size.z, size.z * .12f, "Real length, not scaled in the game.");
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
                int glow = 0, worn = 0;
                foreach (var renderer in bench.GetComponentsInChildren<Renderer>())
                    foreach (var slot in renderer.sharedMaterials)
                        if (slot == ModelLibrary.Glow) glow++; else if (slot == IndustrialPalette.Worn) worn++;
                Assert.Greater(glow, 0, "Workbench keeps its glowing status light and hologram.");
                Assert.Greater(worn, 0, "its body takes the shared worn metal (equipment, ENTSCHEIDUNGEN #276)");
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

        /// <summary>#562: the railings of the cannon stop a body where they are seen, and every way through them is free.</summary>
        [Test]
        public void TheCannonsRailingsStandWhereTheyAreSeen()
        {
            var cannon = UnityEngine.Object.Instantiate(Library().Prefab(GameModel.SpaceElevator), new Vector3(0, 5000, 0), Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                Vector3 origin = cannon.transform.position;
                bool IsRail(Collider c) => c.name.StartsWith("COL_") && (c.name.Contains("Rail") || c.name.Contains("_Post_"));
                // Distance along a ray to the first railing, or infinity.
                float Rail(Vector3 from, Vector3 direction, float reach)
                {
                    float best = float.PositiveInfinity;
                    foreach (var hit in Physics.RaycastAll(origin + from, direction, reach, ~0, QueryTriggerInteraction.Ignore))
                        if (IsRail(hit.collider)) best = Mathf.Min(best, hit.distance);
                    return best;
                }
                const float deck = 3.05f, railRadius = 17.22f, inside = 15.5f;
                // Platform: closed right up to the ramps (0 and 180 degrees) and the teleporter's walkway (90 degrees).
                for (float a = 0; a < 360; a += 1)
                {
                    float ramp = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(a, 0)), Mathf.Abs(Mathf.DeltaAngle(a, 180)));
                    if (ramp < 11 || Mathf.Abs(Mathf.DeltaAngle(a, 90)) < 8) continue;
                    Vector3 outward = Quaternion.Euler(0, a, 0) * Vector3.forward;
                    float hit = Rail(outward * inside + Vector3.up * (deck + .8f), outward, 2.5f);
                    Assert.That(inside + hit, Is.InRange(railRadius - .2f, railRadius + .1f), $"railing at {a} degrees");
                }
                // Bridges: both sides from the platform to the foot of the slope, the way between them free.
                foreach (float side in new[] { 1f, -1f })
                    for (float z = 17.6f; z < 39; z += .4f)
                    {
                        float floor = float.NegativeInfinity;
                        foreach (var hit in Physics.RaycastAll(origin + new Vector3(0, 6, z * side), Vector3.down, 7, ~0, QueryTriggerInteraction.Ignore))
                            if (hit.collider.name.StartsWith("COL_Bridge")) floor = Mathf.Max(floor, hit.point.y - origin.y);
                        Assert.Greater(floor, -1, $"floor at z {z * side}");
                        var middle = new Vector3(0, floor + .7f, z * side);
                        Assert.AreEqual(2.9f, Rail(middle, Vector3.right, 4), .06f, $"right railing at z {z * side}");
                        Assert.AreEqual(2.9f, Rail(middle, Vector3.left, 4), .06f, $"left railing at z {z * side}");
                    }
                foreach (float side in new[] { 1f, -1f })
                    foreach (float x in new[] { -2.5f, 0, 2.5f })
                        Assert.AreEqual(float.PositiveInfinity, Rail(new Vector3(x, deck + .7f, 15 * side), Vector3.forward * side, 14), $"way onto the bridge at x {x}");
                foreach (float z in new[] { -1.6f, 0, 1.6f })
                    Assert.AreEqual(float.PositiveInfinity, Rail(new Vector3(15.5f, deck + .7f, z), Vector3.right, 3), $"way to the teleporter at z {z}");
            }
            finally { UnityEngine.Object.DestroyImmediate(cannon); }
        }
    }
}
