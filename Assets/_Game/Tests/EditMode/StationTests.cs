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
            Assert.AreEqual(3, ToolRoom.OfferOf(3));
            Assert.AreEqual(-1, ToolRoom.OfferOf(ToolRoom.ScannerPlace));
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
        public void TheUpgradeRoomRestsBeforeAndAfterEveryFittingAndStaysWithinTheModel()
        {
            foreach (StationDesk desk in System.Enum.GetValues(typeof(StationDesk)))
                for (int level = 0; level <= 5; level++)
                {
                    float seconds = UpgradeBayRules.Duration(desk, level);
                    Assert.That(seconds, Is.InRange(2f, 9f), $"{desk} {level}");
                    Assert.GreaterOrEqual(seconds, UpgradeBayRules.Duration(desk, Mathf.Max(0, level - 1)), "a larger stage never plays shorter");
                }
            for (int step = 0; step <= 100; step++)
            {
                float t = step / 100f;
                for (int side = -1; side <= 1; side += 2)
                {
                    UpgradeBayRules.Arm(side, t, out float turn, out float shoulder, out float elbow, out float wrist, out float head);
                    // Joint ranges of the model; the elbow may go to the checked working pose (73°), nothing beyond it.
                    Assert.That(turn, Is.InRange(-100f, 100f));
                    Assert.That(shoulder, side > 0 ? Is.InRange(0f, 70f) : Is.InRange(-70f, 0f));
                    Assert.That(elbow, side > 0 ? Is.InRange(-73.01f, 0f) : Is.InRange(0f, 73.01f));
                    Assert.That(wrist, Is.InRange(-12f, 12f));
                    Assert.That(head, Is.InRange(-180f, 180f));
                    // Always on the straight way between rest and the working pose.
                    float reach = UpgradeBayRules.Reach(t);
                    Assert.AreEqual(UpgradeBayRules.WorkTurn * reach, turn, 1e-3f);
                    Assert.AreEqual(UpgradeBayRules.WorkShoulder * reach * side, shoulder, 1e-3f);
                    Assert.AreEqual(-UpgradeBayRules.WorkElbow * reach * side, elbow, 1e-3f);
                    if (step == 0 || step == 100)
                    {
                        Assert.AreEqual(0, turn, 1e-3f);
                        Assert.AreEqual(0, shoulder, 1e-3f);
                        Assert.AreEqual(0, elbow, 1e-3f);
                    }
                }
                Assert.That(UpgradeBayRules.Emitter(t), Is.InRange(-18f, 18f));
            }
            Assert.AreEqual(0, UpgradeBayRules.Emitter(0), 1e-3f);
            Assert.AreEqual(0, UpgradeBayRules.Emitter(1), 1e-3f);
            Assert.IsFalse(UpgradeBayRules.BeamOn(0));
            Assert.IsFalse(UpgradeBayRules.BeamOn(1));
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
                float solid = 0;
                Assert.AreEqual(0, UpgradeBayRules.Lit(0, level));
                Assert.AreEqual(0, UpgradeBayRules.Solid(0));
                Assert.AreEqual(0, UpgradeBayRules.Appear(0));
                Assert.AreEqual(0, UpgradeBayRules.Flash(0));
                for (int step = 0; step <= 2000; step++)
                {
                    float t = step / 2000f;
                    int burst = UpgradeBayRules.Burst(t, level);
                    if (burst >= 0)
                    {
                        Assert.IsTrue(UpgradeBayRules.Welding(t), "bursts lie inside the welding window");
                        Assert.AreEqual(1, UpgradeBayRules.Reach(t), 1e-4f, "the arms weld only in the checked pose");
                        if (paused) { seen++; Assert.AreEqual(last + 1, burst, "one after the other, a pause between"); }
                        else Assert.AreEqual(last, burst);
                        last = burst;
                    }
                    paused = burst < 0;
                    int now = UpgradeBayRules.Lit(t, level);
                    Assert.GreaterOrEqual(now, lit, "a lamp that is lit stays lit");
                    lit = now;
                    float real = UpgradeBayRules.Solid(t);
                    Assert.GreaterOrEqual(real, solid);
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
                Assert.That(left.localPosition, Is.EqualTo(new Vector3(-.45f, 0, 3.4f)).Using(new Vector3EqualityComparer(1e-3f)));
                Assert.That(right.localPosition, Is.EqualTo(new Vector3(.45f, 0, 3.4f)).Using(new Vector3EqualityComparer(1e-3f)));
                door.Move(0);
                Assert.That(left.localPosition, Is.EqualTo(new Vector3(-1.35f, 0, 3.4f)).Using(new Vector3EqualityComparer(1e-3f)));
                Assert.IsNull(StationDoor.Read(model, left, null), "a single leaf is no door");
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
