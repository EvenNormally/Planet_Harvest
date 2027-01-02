using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace PlanetHarvest.Tests
{
    public class StationTests
    {
        [Test]
        public void VersionFiveSavesLoadWithEveryoneOnThePlanet()
        {
            var state = new ExpeditionSnapshot
            {
                version = 5, host = new MinerSnapshot { location = 1 }, guest = new MinerSnapshot { location = 1 }, stationPhase = .7f
            };
            state.Upgrade(null);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual((int)CrewLocation.Planet, state.host.location);
            Assert.AreEqual((int)CrewLocation.Planet, state.GuestAt(1).location, "the guest became seat 1 (version 23)");
            Assert.AreEqual(0, state.stationPhase);
        }

        [Test]
        public void VersionSixMastChainsLoadWithoutPosesAndPoseArraysAreChecked()
        {
            var state = new ExpeditionSnapshot
            {
                version = 6, logistics = new Logistics.BeamNetworkSnapshot { nodes = new[] { Vector3.up * 48 }, yaws = new[] { 30f } }
            };
            state.Upgrade(null);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.IsNull(state.logistics.yaws, "Version 6 carries aimed points only; poses are settled on load");
            Assert.IsNull(state.logistics.foundations);
            var settings = UnityEngine.ScriptableObject.CreateInstance<Logistics.BeamSettings>();
            var broken = new Logistics.BeamNetworkSnapshot
            {
                nodes = new[] { Vector3.up * 48 }, yaws = new[] { 0f, 15f }, foundations = new[] { .5f },
                chain = new Logistics.BeamChainSnapshot()
            };
            Assert.Throws<System.IO.InvalidDataException>(() => Logistics.BeamNetwork.Validate(broken, settings, 54));
            UnityEngine.Object.DestroyImmediate(settings);
        }

        [Test]
        public void CrewLocationValuesAreStable()
        {
            Assert.AreEqual(0, (int)CrewLocation.Planet);
            Assert.AreEqual(1, (int)CrewLocation.Station);
        }

        [Test]
        public void DeskAndPadChecksUseStationLocalCoordinates()
        {
            // Without a model the hub answers from the stand-in places: the rules are the same.
            var hub = new GameObject("Hub").AddComponent<SpaceStationHub>();
            try
            {
                var layout = hub.Layout;
                foreach (StationDesk desk in System.Enum.GetValues(typeof(StationDesk)))
                {
                    Assert.IsTrue(hub.NearDesk(desk, layout.StandAt(desk)), desk.ToString());
                    Assert.IsFalse(hub.NearDesk(desk, layout.Arrival), desk + ": the teleporter is no desk");
                }
                // The two rooms lie apart: nobody buys a licence from the tool wall or a tool from the upgrade room.
                Assert.IsFalse(hub.NearDesk(StationDesk.Machines, layout.StandAt(StationDesk.Tools, StationLayout.ToolPlaces - 1)));
                Assert.IsFalse(hub.NearDesk(StationDesk.Tools, layout.StandAt(StationDesk.Beam)));
                Assert.IsTrue(hub.OnPad(layout.Arrival));
                Assert.IsFalse(hub.OnPad(layout.StandAt(StationDesk.Pack)));
            }
            finally { Object.DestroyImmediate(hub.gameObject); }
        }

        [Test]
        public void EveryMountOfTheToolWallIsWithinReachOfItsOwnPlaceInTheAisle()
        {
            var layout = StationLayout.Fallback();
            for (int i = 0; i < StationLayout.ToolPlaces; i++)
            {
                Vector3 stand = layout.StandAt(StationDesk.Tools, i);
                Assert.AreEqual(i, layout.ToolNear(stand + (layout.Tools[i].position - stand) * .4f), $"mount {i + 1}");
                Assert.IsTrue(layout.NearDesk(StationDesk.Tools, stand), $"mount {i + 1}");
            }
            Assert.AreEqual(MiningTools.Count, ToolRoom.ScannerPlace, "tools first, then scanner and explosives");
            Assert.AreEqual(StationLayout.ToolPlaces, ToolRoom.ExplosivePlace + 1, "one mount for each thing and none empty");
        }

        [Test]
        public void TheToolWallShowsEveryToolFromTheStartAndOpensItWithItsStage()
        {
            var program = new FreightProgram(
                new[] { new MaterialSpec(MaterialId.Stone, "Stein", 2600, 2.5f, 12, ContainerKind.Barrel, Color.white) },
                new[]
                {
                    new ContractSpec("a", "A", "Akt", 0, new MaterialRequirement(MaterialId.Stone, 1)),
                    new ContractSpec("b", "B", "Akt", 0, new MaterialRequirement(MaterialId.Stone, 1))
                });
            var wallet = new EarthFreight(program);
            var tools = new MiningTools();
            for (int place = 0; place < StationLayout.ToolPlaces; place++)
            {
                var state = ToolRoom.State(place, tools, wallet, out int gate, out _);
                Assert.IsFalse(string.IsNullOrEmpty(ToolRoom.NameOf(place)), $"mount {place + 1} has a name");
                if (place == (int)MiningTool.Pick) Assert.AreEqual(MountState.Owned, state, "the hand drill comes with the landing");
                else Assert.AreEqual(gate <= 0 ? MountState.Offered : MountState.Locked, state, $"mount {place + 1}");
                Assert.LessOrEqual(gate, StageGate.CoreBore, $"mount {place + 1} opens within the campaign");
            }
        }

        [Test]
        public void TheStationModelCarriesEveryPlaceAndMovingPartTheGameReads()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Station/OrbitalStation.fbx");
            Assert.IsNotNull(asset, "the station model is imported");
            var model = Object.Instantiate(asset);
            try
            {
                var layout = StationLayout.Read(model.transform);
                Assert.IsNotNull(layout, "every anchor of the contract is there");
                Assert.Less(layout.Pad.position.magnitude, .01f, "the pad is the origin of the station");
                Assert.Less(Vector3.Angle(layout.Pad.rotation * Vector3.forward, Vector3.back), 1f, "arrival looks to the cupola and the planet");
                for (int i = 0; i < StationLayout.ToolPlaces; i++)
                {
                    Assert.IsNotNull(layout.Clamps[i], $"bar {i + 1}");
                    Assert.IsNotNull(layout.Lamps[i], $"lamp {i + 1}");
                    // Mounts stand in pairs across the aisle and look into it.
                    Vector3 across = layout.Tools[i ^ 1].position - layout.Tools[i].position;
                    Assert.Greater(Vector3.Dot(layout.Tools[i].rotation * Vector3.forward, across.normalized), .99f, $"mount {i + 1} looks into the aisle");
                    Assert.IsTrue(layout.NearDesk(StationDesk.Tools, layout.StandAt(StationDesk.Tools, i)), $"mount {i + 1} is in reach of its place");
                }
                foreach (StationDesk desk in System.Enum.GetValues(typeof(StationDesk)))
                {
                    Assert.IsTrue(layout.NearDesk(desk, layout.StandAt(desk)), desk.ToString());
                    Assert.IsFalse(layout.NearDesk(desk, layout.Arrival), desk + ": not from the teleporter");
                }
                Assert.IsFalse(layout.NearDesk(StationDesk.Beam, layout.StandAt(StationDesk.Tools, 6)), "the rooms lie apart");
                Assert.IsNotNull(layout.TurntableTop);
                Assert.IsNotNull(layout.BeamEmitter);
                Assert.IsNotNull(layout.ArmA.Base);
                Assert.IsNotNull(layout.ArmB.Head);
                foreach (var wing in layout.Wings) Assert.IsNotNull(wing);
                Assert.AreEqual(1, model.GetComponentsInChildren<LODGroup>(true).Length, "three detail stages in one group");
                Assert.Greater(model.GetComponentsInChildren<Collider>(true).Length, 40, "walls, floors and desks are solid");
                // Every moving part rests unturned, so its local axes are the axes of the contract.
                foreach (var part in new[] { layout.TurntableTop, layout.BeamEmitter, layout.ArmA.Shoulder, layout.ArmB.Elbow, layout.Clamps[0], layout.Wings[0] })
                    Assert.Less(Quaternion.Angle(Quaternion.identity, part.localRotation), .05f, part.name);
            }
            finally { Object.DestroyImmediate(model); }
        }

        /// <summary>Tools, jaws, pinion, shutters, door lamps and desk screens; and the joints of the model turn as the rules reckon.</summary>
        [Test]
        public void TheStationModelMovesAsTheRulesReckon()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Station/OrbitalStation.fbx");
            var model = Object.Instantiate(asset);
            try
            {
                var layout = StationLayout.Read(model.transform);
                foreach (var tip in layout.ArmA.Tips) Assert.IsNotNull(tip, "three tools on the revolver");
                Assert.IsNotNull(layout.ArmB.Tips[0], "nozzle");
                foreach (var finger in layout.ArmA.Fingers) Assert.IsNotNull(finger, "finger");
                foreach (var jaw in layout.Jaws) Assert.IsNotNull(jaw, "jaw");
                Assert.AreEqual(10, layout.PinionRatio, .05f, "120 teeth on the rim, 12 on the pinion");
                for (int i = 0; i < StationLayout.WindowCount; i++)
                {
                    Assert.IsNotNull(layout.Shutters[i], "shutter " + (i + 1));
                    Assert.IsNotNull(layout.ShutterEdges[i], "edge of shutter " + (i + 1));
                }
                Assert.IsTrue(layout.HasSwitch, "red switch of the shutters");
                Assert.IsNotNull(layout.SwitchLever, "its lever");
                Assert.IsTrue(PlanetRevealRules.Inside(layout.Switch.position), "it stands in the cupola");
                Assert.Greater(layout.Switch.forward.z, .99f, "and looks into the room");
                Assert.IsTrue(layout.NearSwitch(layout.Switch.position + new Vector3(0, .1f, 1.2f)));
                Assert.IsFalse(layout.NearSwitch(layout.Arrival), "not from the teleporter");
                Vector3 eye = layout.Switch.position + new Vector3(-.3f, .8f, 1), look = (layout.Switch.position - eye).normalized;
                Assert.IsTrue(layout.LooksAtSwitch(eye, look));
                Assert.IsFalse(layout.LooksAtSwitch(eye, -look), "not with the back to it");
                Assert.IsFalse(layout.LooksAtSwitch(eye - look * 3, look), "not from afar");
                Assert.IsFalse(layout.LooksAtSwitch(eye, Vector3.back), "not when looking out of the window");
                foreach (var door in layout.Doors) Assert.IsNotEmpty(door.Lamp, door.Room + ": lamp");
                for (int i = 1; i < layout.DeskScreens.Length; i++) Assert.IsNotEmpty(layout.DeskScreens[i], "screens of desk " + i);

                foreach (var arm in new[] { layout.ArmA, layout.ArmB })
                {
                    var ik = StationArmIk.Of(arm, model.transform, layout.Turntable.position);
                    for (int tool = 0; tool < ik.Tools; tool++)
                    {
                        var pose = ik.Solve(new StationArmPlace(.9f, layout.Turntable.position.y + 1, 50), tool);
                        Assert.IsTrue(pose.Reached, $"{arm.Base.name}, tool {tool + 1}");
                        arm.Base.localRotation = Quaternion.AngleAxis(pose.Base, Vector3.up);
                        arm.Shoulder.localRotation = Quaternion.AngleAxis(pose.Shoulder, Vector3.right);
                        arm.Elbow.localRotation = Quaternion.AngleAxis(pose.Elbow, Vector3.right);
                        arm.Wrist.localRotation = Quaternion.AngleAxis(pose.Wrist, Vector3.right);
                        arm.Head.localRotation = Quaternion.AngleAxis(pose.Head, Vector3.up);
                        Vector3 tip = model.transform.InverseTransformPoint(arm.Tips[tool].position);
                        Assert.Less(Vector3.Distance(ik.Tip(pose, tool), tip), .01f, $"{arm.Base.name}, tool {tool + 1}: the model stands where the rules reckon");
                        Assert.AreEqual(.9f, ik.FromAxis(tip), .01f);
                    }
                }
            }
            finally { Object.DestroyImmediate(model); }
        }

        [Test]
        public void TheOrbitLiesFarAboveEveryTreeAndTheCameraSeesTheWholePlanetFromThere()
        {
            float trees = 0;
            for (int i = 0; i < Planets.Flora.FloraRange.Count; i++)
                trees = Mathf.Max(trees, Planets.Flora.FloraRange.Of((Planets.Flora.FloraReach)i).Trees);
            Assert.Greater(SpaceStationHub.OrbitAltitude, trees * 2.5f, "no tree is drawn from the windows, at any setting");
            // Far side of the coast planet (r = 340 m) seen from height h above it: h + 2r at most.
            const float radius = 340;
            Assert.Greater(SpaceStationHub.FarClip, SpaceStationHub.OrbitAltitude + 2 * radius + 200, "the far plane aboard holds the whole planet");
            float horizon = Mathf.Sqrt((radius + SpaceStationHub.OrbitAltitude) * (radius + SpaceStationHub.OrbitAltitude) - radius * radius);
            Assert.Greater(SpaceStationHub.GroundFarClip, horizon + 55, "from the ground the station does not pop in below the far plane");
        }

        [Test]
        public void TheUpgradeRoomRestsBeforeAndAfterEveryFitting()
        {
            foreach (StationDesk desk in System.Enum.GetValues(typeof(StationDesk)))
                for (int level = 0; level <= 5; level++)
                {
                    float seconds = UpgradeBayRules.Duration(desk, level);
                    Assert.That(seconds, Is.InRange(5f, 8.75f), $"{desk} {level}");
                    Assert.GreaterOrEqual(seconds, UpgradeBayRules.Duration(desk, Mathf.Max(0, level - 1)), "a larger stage never plays shorter");
                }
            for (int step = 0; step <= 500; step++)
            {
                float t = step / 500f;
                for (int side = -1; side <= 1; side += 2) Assert.That(UpgradeBayRules.Reach(side, t), Is.InRange(0f, 1f));
                Assert.LessOrEqual(t < .5f ? UpgradeBayRules.Reach(-1, t) : UpgradeBayRules.Reach(1, t), t < .5f ? UpgradeBayRules.Reach(1, t) : UpgradeBayRules.Reach(-1, t), "arm B follows arm A");
                Assert.That(UpgradeBayRules.Emitter(t), Is.InRange(-18f, 18f));
                for (int level = 0; level <= 5; level++)
                {
                    Assert.That(UpgradeBayRules.Fingers(t, level), Is.InRange(0f, 26f), "the fingers stay in the range of the model");
                    Assert.That(UpgradeBayRules.Part(t, level), Is.InRange(0f, 1f));
                }
                Assert.That(UpgradeBayRules.Touch(t), Is.InRange(0f, 1f));
                Assert.That(UpgradeBayRules.Push(t), Is.InRange(0f, UpgradeBayPlan.DriverGap - .004f), "no tool is pushed into the piece");
                Assert.That(Mathf.Abs(UpgradeBayRules.Settle(t * 2)), Is.LessThanOrEqualTo(1.5f));
            }
            foreach (float end in new[] { 0f, 1f })
            {
                Assert.AreEqual(0, UpgradeBayRules.Reach(1, end));
                Assert.AreEqual(0, UpgradeBayRules.Reach(-1, end));
                Assert.AreEqual(0, UpgradeBayRules.Fingers(end, 3), 1e-4f);
                Assert.AreEqual(0, UpgradeBayRules.Part(end, 3));
                Assert.AreEqual(0, UpgradeBayRules.Emitter(end), 1e-3f);
                Assert.IsFalse(UpgradeBayRules.BeamOn(end));
            }
            Assert.AreEqual(0, UpgradeBayRules.Settle(0));
            Assert.AreEqual(0, UpgradeBayRules.Settle(1.2f));
            Assert.AreEqual(0, UpgradeBayRules.Jaws(0));
            Assert.AreEqual(1, UpgradeBayRules.Jaws(UpgradeBayRules.ReachEnd), "the piece is held before an arm touches it");
            Assert.Greater(UpgradeBayRules.BeamWidth(4), UpgradeBayRules.BeamWidth(1), "the beam test grows with the licence");
        }

        [Test]
        public void AFittingWeldsOnceAndLightsOneLampForEveryStage()
        {
            for (int level = 0; level <= 7; level++)
            {
                int expected = Mathf.Clamp(level, 1, UpgradeBayRules.HighestLevel), stages = Mathf.Min(level, UpgradeBayRules.HighestLevel);
                Assert.AreEqual(expected, UpgradeBayRules.Bursts(level));
                int seen = 0, last = -1, lit = 0;
                bool paused = true;
                float solid = 0, table = 0;
                Assert.AreEqual(0, UpgradeBayRules.Lit(0, level));
                Assert.AreEqual(0, UpgradeBayRules.Solid(0, level));
                Assert.AreEqual(0, UpgradeBayRules.Appear(0));
                Assert.AreEqual(0, UpgradeBayRules.Flash(0));
                for (int step = 0; step <= 4000; step++)
                {
                    float t = step / 4000f, turned = UpgradeBayRules.Table(t, level);
                    int burst = UpgradeBayRules.Burst(t, level);
                    Assert.GreaterOrEqual(turned, table - 1e-3f, "the table never turns back");
                    if (UpgradeBayRules.Welding(t))
                    {
                        UpgradeBayRules.Step(t, level, out float share);
                        if (burst < 0) Assert.AreEqual(table, turned, .05f, "the table stands while a part is set");
                        else Assert.AreEqual(0, UpgradeBayRules.Touch(share), 1e-4f, "arm A is away while the table turns");
                    }
                    table = turned;
                    if (burst >= 0)
                    {
                        Assert.IsTrue(UpgradeBayRules.Welding(t), "bursts lie inside the window of the steps");
                        Assert.AreEqual(1, UpgradeBayRules.Reach(-1, t), "arm B welds only when it stands at the piece");
                        if (paused) { seen++; Assert.AreEqual(last + 1, burst, "one after the other, a pause between"); }
                        else Assert.AreEqual(last, burst);
                        last = burst;
                    }
                    paused = burst < 0;
                    int now = UpgradeBayRules.Lit(t, level);
                    Assert.GreaterOrEqual(now, lit, "a lamp that is lit stays lit");
                    lit = now;
                    float real = UpgradeBayRules.Solid(t, level);
                    Assert.GreaterOrEqual(real, solid - 1e-5f);
                    solid = real;
                    Assert.That(UpgradeBayRules.Scan(t), Is.EqualTo(-1).Or.InRange(0f, 1f));
                }
                Assert.AreEqual(expected, seen, $"stage {level}");
                Assert.AreEqual(stages, lit, $"stage {level}");
                Assert.AreEqual(stages, UpgradeBayRules.Lit(1, level));
                Assert.AreEqual(1, solid);
                Assert.AreEqual(0, UpgradeBayRules.Flash(1));
                Assert.AreEqual(-1, UpgradeBayRules.Scan(1));
                Assert.AreEqual(0, UpgradeBayRules.Table(0, level), 1e-3f);
                Assert.AreEqual(0, Mathf.DeltaAngle(0, UpgradeBayRules.Table(1, level)), 1e-2f, "the table ends on a whole turn");
            }
            Assert.AreEqual(1, UpgradeBayRules.Appear(1));
        }

        [Test]
        public void ABarLetsGoOfItsLatchSwingsOverAndRestsExactlyAtItsEnd()
        {
            foreach (var (from, to) in new[] { (ToolMountRules.Shut, ToolMountRules.Open), (ToolMountRules.Open, ToolMountRules.Shut), (40f, ToolMountRules.Open) })
            {
                float last = from;
                for (int step = 0; step <= 300; step++)
                {
                    float seconds = step / 200f, angle = ToolMountRules.Bar(from, to, seconds);
                    Assert.That(angle, Is.InRange(ToolMountRules.Shut - ToolMountRules.Slack, ToolMountRules.Open + ToolMountRules.Slack), "checked in the kit");
                    Assert.Less(Mathf.Abs(angle - last), 2, "no jump");
                    last = angle;
                }
                Assert.AreEqual(from, ToolMountRules.Bar(from, to, 0));
                Assert.AreEqual(to, ToolMountRules.Bar(from, to, ToolMountRules.BarSeconds));
            }
            Assert.Less(ToolMountRules.Bar(ToolMountRules.Shut, ToolMountRules.Open, ToolMountRules.Latch * .5f), -2, "it gives against its way first");
            Assert.AreEqual(0, ToolMountRules.Bought(0));
            Assert.AreEqual(1, ToolMountRules.Bought(ToolMountRules.BoughtRise + ToolMountRules.BoughtHold * .5f));
            Assert.AreEqual(0, ToolMountRules.Bought(ToolMountRules.BoughtSeconds));
        }

        [Test]
        public void TheBarOfANewThingWaitsForTheCrewMemberAndItsLampBreathes()
        {
            Assert.IsTrue(ToolMountRules.Held(MountState.Offered, true, false), "new and not seen yet");
            Assert.IsFalse(ToolMountRules.Held(MountState.Offered, true, true), "seen: it swings open and stays open");
            Assert.IsFalse(ToolMountRules.Held(MountState.Offered, false, false), "without a mark the wall is as ever");
            Assert.IsFalse(ToolMountRules.Held(MountState.Owned, true, false), "a purchase never waits");

            var layout = StationLayout.Fallback();
            for (int i = 0; i < StationLayout.ToolPlaces; i++)
            {
                var mount = layout.Tools[i];
                Vector3 eye = layout.StandAt(StationDesk.Tools, i) + Vector3.up * .8f, gaze = (mount.position - eye).normalized;
                Assert.IsTrue(ToolMountRules.InSight(eye, gaze, mount), $"mount {i + 1} from its place");
                Assert.IsFalse(ToolMountRules.InSight(eye, -gaze, mount), "behind the back");
                Assert.IsFalse(ToolMountRules.InSight(layout.Pad.position + Vector3.up * 1.9f, Vector3.forward, mount), "not from the teleporter");
                Vector3 behind = mount.position - mount.rotation * Vector3.forward;
                Assert.IsFalse(ToolMountRules.InSight(behind, mount.rotation * Vector3.forward, mount), "not through the wall");
            }

            Assert.AreEqual(ToolMountRules.BreathLow, ToolMountRules.Breath(0, false), 1e-4f);
            Assert.AreEqual(ToolMountRules.BreathHigh, ToolMountRules.Breath(ToolMountRules.BreathSeconds * .5f, false), 1e-4f);
            Assert.AreEqual(ToolMountRules.Breath(.3f, true), ToolMountRules.Breath(1.1f, true), "reduce motion: steady");
        }

        [Test]
        public void TheShuttersOpenOneAfterAnotherAndDesksDoorsAndCargoRestWhenNothingHappens()
        {
            for (int i = 0; i < StationLayout.WindowCount; i++)
            {
                Assert.AreEqual(0, StationShutterRules.Share(i, 0));
                Assert.AreEqual(1, StationShutterRules.Share(i, 1), 1e-4f, "all are open at the end");
                Assert.AreEqual(1, StationShutterRules.Share(i, float.NaN));
                for (int step = 1; step <= 100; step++)
                    Assert.GreaterOrEqual(StationShutterRules.Share(i, step / 100f), StationShutterRules.Share(i, (step - 1) / 100f));
            }
            Assert.Greater(StationShutterRules.Share(2, .3f), StationShutterRules.Share(5, .3f), "the top opens before the bottom");
            Assert.AreEqual(DoorSign.Moving, StationLifeRules.Sign(1, 0));
            Assert.AreEqual(DoorSign.Open, StationLifeRules.Sign(0, 0));
            Assert.AreEqual(DoorSign.Shut, StationLifeRules.Sign(1, 1));
            Assert.AreEqual(StationLifeRules.DeskRest, StationLifeRules.DeskGlow(0), 1e-4f);
            Assert.AreEqual(1, StationLifeRules.DeskGlow(1), 1e-4f);
            Assert.AreEqual(0, StationLifeRules.CargoSize(0));
            Assert.AreEqual(0, StationLifeRules.CargoSize(StationLifeRules.CargoSeconds), 1e-4f);
            Assert.IsFalse(StationLifeRules.CargoBlink(float.PositiveInfinity));
            Assert.IsFalse(StationLifeRules.CargoBlink(-1));
        }

        [Test]
        public void EveryThingOfTheUpgradeRoomHasItsOwnName()
        {
            foreach (StationDesk desk in System.Enum.GetValues(typeof(StationDesk)))
            {
                int count = UpgradeBay.Subjects(desk);
                if (desk == StationDesk.Tools) Assert.AreEqual(0, count, "the tool wall shows its own mounts");
                else Assert.Greater(count, 0, desk.ToString());
                var names = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < count; i++)
                {
                    string name = UpgradeBay.SubjectName(desk, i);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(name), $"{desk} {i}");
                    Assert.IsTrue(names.Add(name), $"{desk} {i}: {name}");
                }
                Assert.IsFalse(string.IsNullOrWhiteSpace(UpgradeBay.SubjectName(desk, -1)));
            }
            var lines = Buildings.BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++) Assert.AreEqual(i, UpgradeBay.LineIndex(lines[i]));
            Assert.AreEqual(-1, UpgradeBay.LineIndex("nothing"));
            Assert.AreEqual(3, UpgradeBay.StageOf(StationDesk.Machines, 2), "the bare device is stage 1");
            Assert.AreEqual(2, UpgradeBay.StageOf(StationDesk.Vehicles, 2));
        }

        [Test]
        public void EveryLicenceHasItsDesk()
        {
            Assert.AreEqual(StationDesks.Count, System.Enum.GetValues(typeof(StationDesk)).Length);
            foreach (var line in Buildings.BuildingCatalog.UpgradeLines)
                Assert.AreEqual(line == "beam" ? StationDesk.Beam : StationDesk.Machines, StationDesks.ForLicence(line), line);
        }

        [Test]
        public void StationGravityPullsTowardsTheDeckAndCarriesRidersWithTheFrame()
        {
            var frame = new GameObject("Station").transform;
            try
            {
                frame.SetPositionAndRotation(new Vector3(0, 150, 0), Quaternion.Euler(90, 0, 0));
                var gravity = new StationGravity(frame);
                gravity.Record(frame.position, frame.rotation, .02f);
                Assert.That(gravity.Up(Vector3.zero), Is.EqualTo(frame.up).Using(Vector3EqualityComparer.Instance));
                Assert.That(gravity.Acceleration(Vector3.zero, 9.81f), Is.EqualTo(-frame.up * 9.81f).Using(Vector3EqualityComparer.Instance));
                // The frame moves 0.1 m along +X in one 0.02 s step: a rider gets 5 m/s.
                gravity.Record(frame.position + Vector3.right * .1f, frame.rotation, .02f);
                Assert.That(gravity.FrameVelocity(frame.position + frame.up), Is.EqualTo(Vector3.right * 5).Using(new Vector3EqualityComparer(1e-3f)));
                var planet = new PlanetGravity(frame);
                Assert.AreEqual(Vector3.zero, planet.FrameVelocity(Vector3.one));
                Assert.AreEqual(Quaternion.identity, planet.FrameTurn);
            }
            finally { Object.DestroyImmediate(frame.gameObject); }
        }

        [Test]
        public void TheTeleporterRestsBeforeAndAfterAJumpAndItsRingsStayUnderTheCeiling()
        {
            float column = 0;
            for (int step = 0; step <= 200; step++)
            {
                float t = step / 200f;
                for (int ring = 0; ring < TeleportPadRules.RingCount; ring++)
                {
                    float lift = TeleportPadRules.RingLift(ring, t);
                    Assert.That(lift, Is.InRange(0f, TeleportPadRules.MaxLift + 1e-4f), $"ring {ring + 1} at {t}");
                    if (ring > 0) Assert.LessOrEqual(lift, TeleportPadRules.RingLift(ring - 1, t) + 1e-4f, $"ring {ring + 1} never passes the one before it at {t}");
                }
                Assert.That(TeleportPadRules.Iris(t), Is.InRange(-60f, 60f));
                Assert.That(TeleportPadRules.Column(t), Is.InRange(0f, 1f));
                Assert.That(TeleportPadRules.Flash(t), Is.InRange(0f, 1f));
                Assert.GreaterOrEqual(TeleportPadRules.Lamp(step * .1f, t), 0);
                column = Mathf.Max(column, TeleportPadRules.Column(t));
            }
            Assert.LessOrEqual(TeleportPadRules.MaxLift, 1.9f);
            Assert.Greater(column, .9f, "the column stands");
            Assert.AreEqual(TeleportPadRules.MaxLift, TeleportPadRules.RingLift(0, TeleportPadRules.HoldStart), 1e-3f, "all rings hang when the hold begins");
            foreach (float end in new[] { 0f, 1f })
            {
                for (int ring = 0; ring < TeleportPadRules.RingCount; ring++)
                {
                    Assert.AreEqual(0, TeleportPadRules.RingLift(ring, end), 1e-5f);
                    Assert.AreEqual(0, TeleportPadRules.RingSpin(ring, end), 1e-3f);
                }
                Assert.AreEqual(0, TeleportPadRules.Iris(end), 1e-4f);
                Assert.AreEqual(0, TeleportPadRules.Column(end), 1e-5f);
                Assert.AreEqual(0, TeleportPadRules.Flash(end), 1e-5f);
                Assert.IsFalse(TeleportPadRules.Sparks(end));
            }
        }

        [Test]
        public void TheStandInHasNoneOfTheOptionalPartsAndStillWorks()
        {
            var layout = StationLayout.Fallback();
            Assert.IsFalse(layout.FromModel);
            Assert.IsFalse(layout.HasPadRings);
            Assert.AreEqual(TeleportPadRules.RingCount, layout.PadRings.Length);
            Assert.IsTrue(layout.PadIris == null);
            Assert.IsEmpty(layout.PadLamp);
            Assert.IsFalse(layout.HasPadTop);
            Assert.AreEqual(TeleportPadRules.StationColumn, layout.PadTop.position.y - layout.Pad.position.y, 1e-4f);
            Assert.AreEqual(5, layout.Levels.Length);
            foreach (var level in layout.Levels) Assert.IsTrue(level == null);
            Assert.IsEmpty(layout.Fans);
            Assert.IsEmpty(layout.Doors);
            foreach (var jaw in layout.Jaws) Assert.IsTrue(jaw == null);
            foreach (var shutter in layout.Shutters) Assert.IsTrue(shutter == null);
            Assert.IsFalse(layout.HasSwitch || layout.NearSwitch(Vector3.zero), "no switch without shutters");
            foreach (var screen in layout.DeskScreens) Assert.IsEmpty(screen);
            foreach (var tip in layout.ArmA.Tips) Assert.IsTrue(tip == null);
            Assert.AreEqual(0, layout.PinionRatio);
            var needed = new System.Collections.Generic.HashSet<string>(StationLayout.AnchorNames());
            needed.UnionWith(StationLayout.PartNames());
            foreach (string name in StationLayout.OptionalPartNames()) Assert.IsFalse(needed.Contains(name), name + " must not be asked for by the import");
        }

        [Test]
        public void DoorsShutToTheMiddleAndOpenAgain()
        {
            var model = new GameObject("Station").transform;
            try
            {
                model.SetPositionAndRotation(new Vector3(30, 5, -8), Quaternion.Euler(20, 70, 0));
                Transform Leaf(float x)
                {
                    var leaf = new GameObject("Leaf").transform;
                    leaf.SetParent(model, false);
                    leaf.localPosition = new Vector3(x, 0, 3.4f);
                    return leaf;
                }
                Transform left = Leaf(-1.35f), right = Leaf(1.35f);
                var door = StationDoor.Read(model, left, right);
                Assert.That(door.Centre, Is.EqualTo(new Vector3(0, 0, 3.4f)).Using(new Vector3EqualityComparer(1e-3f)));
                door.Move(1);
                Assert.That(left.localPosition, Is.EqualTo(new Vector3(-1.35f + StationDoor.Slide, 0, 3.4f)).Using(new Vector3EqualityComparer(1e-3f)));
                Assert.That(right.localPosition, Is.EqualTo(new Vector3(1.35f - StationDoor.Slide, 0, 3.4f)).Using(new Vector3EqualityComparer(1e-3f)));
                door.Move(0);
                Assert.That(left.localPosition, Is.EqualTo(new Vector3(-1.35f, 0, 3.4f)).Using(new Vector3EqualityComparer(1e-3f)));
                Assert.IsNull(StationDoor.Read(model, left, null), "a single leaf is no door");
            }
            finally { Object.DestroyImmediate(model.gameObject); }
        }

        [Test]
        public void ADoorUnlocksBeforeItsLeavesPartAndLocksAfterTheyMeet()
        {
            Assert.AreEqual(1, StationDoorRules.Lock(0), 1e-4f);
            Assert.AreEqual(1, StationDoorRules.Bolt(0), 1e-4f);
            Assert.AreEqual(0, StationDoorRules.Leaf(0), 1e-4f);
            Assert.AreEqual(1, StationDoorRules.Leaf(1), 1e-4f);
            float before = 0;
            for (int i = 1; i <= 200; i++)
            {
                float run = i / 200f, leaf = StationDoorRules.Leaf(run);
                Assert.GreaterOrEqual(leaf, before - 1e-5f, "a leaf never goes back");
                Assert.Less(leaf - before, .03f, "nor jumps");
                if (leaf > 1e-4f) Assert.AreEqual(0, StationDoorRules.Bolt(run), 1e-4f, "no leaf moves while a bolt stands across the seam, run " + run);
                before = leaf;
            }
            Assert.AreEqual(StationDoorRules.Crack, StationDoorRules.Leaf(.44f), 1e-3f, "they spring apart and hold");
            Assert.AreEqual(0, StationDoorRules.Leaf(float.NaN));
        }

        [Test]
        public void DoorsOpenInTimeForWhoeverComesAndStayShutForWhoeverStandsOnTheTeleporter()
        {
            const float pad = 2.75f;
            Assert.IsFalse(StationDoorRules.Wanted(pad, 0, false), "nobody moves on the teleporter: shut");
            Assert.IsFalse(StationDoorRules.Wanted(pad, 0, true), "and a door left open shuts");
            Assert.IsTrue(StationDoorRules.Wanted(StationDoorRules.Reach - .1f, 0, false));
            Assert.IsTrue(StationDoorRules.Wanted(StationDoorRules.Reach + .1f, 0, true), "no flutter at the edge");
            Assert.IsFalse(StationDoorRules.Wanted(20, 12, false), "not through the whole station");
            foreach (float speed in new[] { 2f, 4f, 6f, 8f })
            {
                float distance = 6, last = distance, approach = 0, run = 0, pace = StationDoorRules.OpenSeconds;
                bool open = false;
                while (distance > .15f)
                {
                    distance -= speed / 60;
                    approach = StationDoorRules.Approach(approach, last, distance, 1 / 60f);
                    last = distance;
                    bool wanted = StationDoorRules.Wanted(distance, approach, open);
                    float needed = StationDoorRules.SecondsFor(distance, approach);
                    if (wanted) pace = open ? Mathf.Min(pace, needed) : needed;
                    open = wanted;
                    run = StationDoorRules.Step(run, wanted, 1 / 60f, pace);
                }
                Assert.Greater(StationDoorRules.Leaf(run), .85f, $"out of the way at {speed} m/s");
            }
            Assert.AreEqual(0, StationDoorRules.Approach(3, 20, 2, 1 / 60f), "a jump is no run");
        }

        [Test]
        public void LocksAndBoltsOfADoorFollowItsRun()
        {
            var model = new GameObject("Station").transform;
            try
            {
                model.SetPositionAndRotation(new Vector3(30, 5, -8), Quaternion.Euler(20, 70, 0));
                Transform Part(Transform parent, Vector3 at)
                {
                    var part = new GameObject("Part").transform;
                    part.SetParent(parent, false);
                    part.localPosition = at;
                    return part;
                }
                Transform left = Part(model, new Vector3(-1.35f, 0, 2.75f)), right = Part(model, new Vector3(1.35f, 0, 2.75f));
                Transform lockL = Part(left, new Vector3(.1f, 1.2f, 0)), lockR = Part(right, new Vector3(-.1f, 1.2f, 0)), boltL = Part(left, Vector3.up), boltR = Part(right, Vector3.up);
                var door = StationDoor.Read(model, left, right);
                door.Fit(model, lockL, lockR, boltL, boltR);
                var near = new Vector3EqualityComparer(1e-3f);
                door.Pose(0);
                Assert.That(boltL.localPosition, Is.EqualTo(new Vector3(StationDoor.BoltSlide, 1, 0)).Using(near), "the left bolt shoots to the right");
                Assert.That(boltR.localPosition, Is.EqualTo(new Vector3(-StationDoor.BoltSlide, 1, 0)).Using(near), "the right one to the left");
                Assert.AreEqual(StationDoor.LockTurn, Quaternion.Angle(Quaternion.identity, lockL.localRotation), .1f);
                Assert.AreEqual(0, Vector3.Angle(Vector3.forward, lockL.localRotation * Vector3.forward), .1f, "a disc turns in the plane of its leaf");
                Assert.AreEqual(0, Quaternion.Angle(lockL.localRotation, Quaternion.Inverse(lockR.localRotation)), .1f, "the discs turn against each other");
                door.Pose(1);
                Assert.That(boltL.localPosition, Is.EqualTo(Vector3.up).Using(near));
                Assert.AreEqual(0, Quaternion.Angle(Quaternion.identity, lockR.localRotation), .1f);
                Assert.That(right.localPosition, Is.EqualTo(new Vector3(1.35f, 0, 2.75f)).Using(near));
            }
            finally { Object.DestroyImmediate(model.gameObject); }
        }

        [Test]
        public void SolarWingsTurnTheirCellsToTheSunWithinTheirRange()
        {
            Assert.AreEqual(0, StationLayout.WingAngle(Vector3.forward), 1e-3f);
            Assert.AreEqual(0, StationLayout.WingAngle(Vector3.back), 1e-3f, "cells on both sides");
            Assert.AreEqual(0, StationLayout.WingAngle(Vector3.right), 1e-3f, "along the axis no angle is better");
            for (int degrees = 0; degrees < 360; degrees += 5)
            {
                Vector3 sun = Quaternion.AngleAxis(degrees, Vector3.right) * Vector3.forward + Vector3.right * .4f;
                float angle = StationLayout.WingAngle(sun);
                Assert.That(angle, Is.InRange(-60f, 60f));
                Vector3 cells = Quaternion.AngleAxis(angle, Vector3.right) * Vector3.forward;
                if (Mathf.Abs(angle) < 59.9f) Assert.Greater(Mathf.Abs(Vector3.Dot(cells, new Vector3(0, sun.y, sun.z))), .999f, $"sun at {degrees}°");
            }
        }
    }
}
