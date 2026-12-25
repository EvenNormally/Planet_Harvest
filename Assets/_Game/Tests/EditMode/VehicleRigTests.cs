using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Vehicles;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Rebuilt vehicles (ENTSCHEIDUNGEN.md #248): the movement table of a type names parts its model really has, and the
    /// rig reads speed, steering and parking from the way the body moves.
    /// </summary>
    public class VehicleRigTests
    {
        private const string BikePath = "Assets/_Game/Art/Models/Vehicles/HoverBike.fbx";
        private GameObject body;
        private Transform model;

        [SetUp]
        public void Spawn()
        {
            body = new GameObject("Karosse");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(BikePath);
            Assert.IsNotNull(asset, BikePath);
            model = Object.Instantiate(asset, body.transform).transform;
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(body);

        [Test]
        public void TheHoverBikeModelHasEveryPartItsTableMoves()
        {
            var table = VehicleMotions.Of(VehicleKind.HoverBike);
            Assert.IsNotNull(table);
            foreach (var move in table.Moves)
            {
                string name = move.Part.EndsWith("*") ? move.Part.TrimEnd('*') + "0" : move.Part;
                var part = ModelLibrary.Find(model, name);
                Assert.IsNotNull(part, name);
                Assert.Less(Quaternion.Angle(Quaternion.identity, part.localRotation), .1f, name + " rests without rotation");
            }
            foreach (var upgrade in table.Upgrades) Assert.IsNotNull(ModelLibrary.Find(model, upgrade.Part), upgrade.Part);
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            Assert.IsNotNull(rig);
            Assert.GreaterOrEqual(rig.Parts, 43, "moving parts");
            var levels = model.GetComponent<LODGroup>();
            Assert.IsNotNull(levels, "three levels of detail");
            Assert.AreEqual(3, levels.lodCount);
        }

        /// <summary>
        /// Parts that reach farther than the general limit of <see cref="EveryRebuiltModelHasThePartsOfItsTable"/> by design:
        /// type, prefix of the part name and how far it may move (model metres).
        /// </summary>
        private static readonly (VehicleKind kind, string part, float reach)[] LongReach =
        {
            // The feeding arms trail under the belly and roll forward in front of the maw to rake ground into it: 7 to 15 m
            // from the first link to the last in this test run.
            (VehicleKind.Leviathan, "Fangarm_", 17)
        };

        private static float DriftLimit(VehicleKind kind, string part, float distance)
        {
            float limit = Mathf.Max(3, distance * .35f);
            foreach (var arm in LongReach)
                if (arm.kind == kind && part.StartsWith(arm.part, System.StringComparison.Ordinal)) limit = Mathf.Max(limit, arm.reach);
            return limit;
        }

        /// <summary>Every rebuilt type: table parts exist and rest unrotated, upgrades exist, three levels of detail.</summary>
        [TestCase(VehicleKind.HoverHauler, "Assets/_Game/Art/Models/Vehicles/HoverHauler.fbx", 68)]
        [TestCase(VehicleKind.DriftCollector, "Assets/_Game/Art/Models/AlienTech/AlienVehicle_DriftCollector.fbx", 85)]
        [TestCase(VehicleKind.GiantDrill, "Assets/_Game/Art/Models/Vehicles/DrillTank.fbx", 70)]
        [TestCase(VehicleKind.BucketWheel, "Assets/_Game/Art/Models/Machines/BucketWheelDrill.fbx", 90)]
        [TestCase(VehicleKind.CrystalCrawler, "Assets/_Game/Art/Models/AlienTech/AlienVehicle_CrystalCrawler.fbx", 85)]
        [TestCase(VehicleKind.Leviathan, "Assets/_Game/Art/Models/AlienTech/AlienVehicle_Leviathan.fbx", 110)]
        public void EveryRebuiltModelHasThePartsOfItsTable(VehicleKind kind, string path, int moving)
        {
            var holder = new GameObject("Karosse " + kind);
            try
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(asset, path);
                var other = Object.Instantiate(asset, holder.transform).transform;
                var table = VehicleMotions.Of(kind);
                Assert.IsNotNull(table, kind.ToString());
                foreach (var move in table.Moves)
                {
                    string name = move.Part.EndsWith("*") ? move.Part.TrimEnd('*') + "0" : move.Part;
                    var part = ModelLibrary.Find(other, name);
                    Assert.IsNotNull(part, name);
                    Assert.Less(Quaternion.Angle(Quaternion.identity, part.localRotation), .1f, name + " rests without rotation");
                }
                foreach (var upgrade in table.Upgrades) Assert.IsNotNull(ModelLibrary.Find(other, upgrade.Part), upgrade.Part);
                var rig = VehicleRig.Create(kind, holder.transform, other);
                Assert.IsNotNull(rig);
                Assert.GreaterOrEqual(rig.Parts, moving, "moving parts");
                var levels = other.GetComponent<LODGroup>();
                Assert.IsNotNull(levels, "three levels of detail");
                Assert.AreEqual(3, levels.lodCount);
                // Parked, then driven (and digging): no part leaves its place by more than a few metres or a third of its
                // distance from the centre, as a wrong axis or amount would.
                var renderers = other.GetComponentsInChildren<Renderer>();
                var rest = new Vector3[renderers.Length];
                for (int r = 0; r < renderers.Length; r++) rest[r] = other.InverseTransformPoint(renderers[r].bounds.center);
                for (int i = 0; i < 40; i++) rig.Step(.05f, Vector3.up, false, 10, 4);
                for (int i = 0; i < 40; i++)
                {
                    holder.transform.position += Vector3.forward * .5f;
                    rig.Step(.05f, Vector3.up, true, 10, 4, i % 2 == 0);
                }
                for (int r = 0; r < renderers.Length; r++)
                {
                    float drift = Vector3.Distance(other.InverseTransformPoint(renderers[r].bounds.center), rest[r]);
                    Assert.Less(drift, DriftLimit(kind, renderers[r].name, rest[r].magnitude), renderers[r].name + " stays with the vehicle");
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        /// <summary>Tracks: each side runs with its own signed way, the lower run against the upper one; a jump is no way.</summary>
        [Test]
        public void TheTracksOfTheDrillRunWithTheWayOfTheirSide()
        {
            const string path = "Assets/_Game/Art/Models/Vehicles/DrillTank.fbx";
            const float pitch = .27553f;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            var holder = new GameObject("Karosse Bohrer");
            try
            {
                var drill = Object.Instantiate(asset, holder.transform).transform;
                Transform upper = ModelLibrary.Find(drill, "KetteOben_L"), front = ModelLibrary.Find(drill, "KetteVorn_L");
                // The lower run is cut into pieces that follow the road wheels (#526): this one is the link under the rear wheel.
                Transform lower = ModelLibrary.Find(drill, "KetteUnten_L1");
                Assert.IsNotNull(upper);
                Assert.IsNotNull(lower);
                Assert.IsNotNull(front);
                Vector3 upperRest = upper.localPosition, lowerRest = lower.localPosition;
                float scale = drill.lossyScale.x, gauge = VehicleMotions.Of(VehicleKind.GiantDrill).TrackGauge;
                Assert.Greater(gauge, 0);
                var rig = VehicleRig.Create(VehicleKind.GiantDrill, holder.transform, drill);
                Assert.IsNotNull(rig);
                void Go(float metres, float degrees, int steps)
                {
                    for (int i = 0; i < steps; i++)
                    {
                        holder.transform.Rotate(0, degrees / steps, 0);
                        holder.transform.position += holder.transform.forward * (metres / steps);
                        rig.Step(.02f, Vector3.up, true, 6, 0);
                    }
                }
                Go(0, 0, 2);
                Assert.AreEqual(0, rig.Signal(VehicleRig.WayL), 1e-4f, "stands");
                Assert.Less(Vector3.Distance(upperRest, upper.localPosition), 1e-4f, "at rest");

                // A quarter of a link ahead: the upper run goes with the machine, the lower one lies on the ground.
                Go(pitch * .25f * scale, 0, 5);
                Assert.AreEqual(pitch * .25f, rig.Signal(VehicleRig.WayL), 1e-3f);
                Assert.AreEqual(pitch * .25f, rig.Signal(VehicleRig.WayR), 1e-3f);
                Assert.AreEqual(pitch * .25f, upper.localPosition.z - upperRest.z, 1e-3f, "upper run ahead");
                Assert.AreEqual(-pitch * .25f, lower.localPosition.z - lowerRest.z, 1e-3f, "lower run back");
                Assert.Less((front.localRotation * Vector3.forward).y, -.05f, "the front bend rolls down");

                // Back past the start: the other way round.
                Go(-pitch * .5f * scale, 0, 5);
                Assert.AreEqual(-pitch * .25f, rig.Signal(VehicleRig.WayL), 1e-3f);
                Assert.AreEqual(-pitch * .25f, upper.localPosition.z - upperRest.z, 1e-3f, "reverse");

                // A quarter turn to the right on the spot: left ahead, right back, by the arc of half the gauge.
                float before = rig.Signal(VehicleRig.WayL), arc = gauge * .5f * Mathf.PI * .5f;
                Go(0, 90, 45);
                Assert.AreEqual(before + arc, rig.Signal(VehicleRig.WayL), .01f, "left track ahead");
                Assert.AreEqual(before - arc, rig.Signal(VehicleRig.WayR), .01f, "right track back");
                Assert.LessOrEqual(Mathf.Abs(upper.localPosition.z - upperRest.z), pitch * .5f + 1e-3f, "never farther than half a link");

                holder.transform.position += Vector3.right * 500;
                rig.Step(.02f, Vector3.up, true, 6, 0);
                Assert.AreEqual(before + arc, rig.Signal(VehicleRig.WayL), .01f, "a jump is no way");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Wheels of the tracks: every one rolls as far as the way of its side, backwards in reverse, and the two sides against
        /// each other when the machine turns on the spot. Radii (model metres) from the manifests.
        /// </summary>
        [TestCase(VehicleKind.GiantDrill, "Assets/_Game/Art/Models/Vehicles/DrillTank.fbx", "L R", .61392f, .27f, .115f)]
        [TestCase(VehicleKind.BucketWheel, "Assets/_Game/Art/Models/Machines/BucketWheelDrill.fbx", "L R HL HR", .6875f, .36f, .15f)]
        public void TheWheelsRollWithTheWayOfTheirSide(VehicleKind kind, string path, string units, float sprocket, float road, float roller)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            var holder = new GameObject("Karosse " + kind);
            try
            {
                var other = Object.Instantiate(asset, holder.transform).transform;
                var wheels = new System.Collections.Generic.List<(Transform part, float radius, bool left)>();
                foreach (string unit in units.Split(' '))
                {
                    bool left = unit.EndsWith("L", System.StringComparison.Ordinal);
                    wheels.Add((ModelLibrary.Find(other, "Kettenrad_" + unit), sprocket, left));
                    wheels.Add((ModelLibrary.Find(other, "Leitrad_" + unit), sprocket, left));
                    wheels.Add((ModelLibrary.Find(other, "Laufrad_" + unit + "0"), road, left));
                    wheels.Add((ModelLibrary.Find(other, "Stuetzrolle_" + unit + "0"), roller, left));
                }
                foreach (var wheel in wheels) Assert.IsNotNull(wheel.part, "wheel of " + kind);
                float scale = other.lossyScale.x, gauge = VehicleMotions.Of(kind).TrackGauge;
                var rig = VehicleRig.Create(kind, holder.transform, other);
                Assert.IsNotNull(rig);
                var before = new Quaternion[wheels.Count];
                // One step ahead (model metres) and to the right (degrees), and how far each wheel has to roll in it.
                void Roll(float metres, float degrees, string how)
                {
                    for (int i = 0; i < before.Length; i++) before[i] = wheels[i].part.localRotation;
                    holder.transform.Rotate(0, degrees, 0);
                    holder.transform.position += holder.transform.forward * (metres * scale);
                    rig.Step(.02f, Vector3.up, true, 6, 0);
                    float swing = degrees * Mathf.Deg2Rad * gauge * .5f;
                    for (int i = 0; i < before.Length; i++)
                    {
                        float way = metres + (wheels[i].left ? swing : -swing);
                        Assert.AreEqual(way / wheels[i].radius * Mathf.Rad2Deg, Rolled(before[i], wheels[i].part.localRotation), .5f,
                            wheels[i].part.name + " " + how);
                    }
                }
                rig.Step(.02f, Vector3.up, true, 6, 0);
                Roll(.05f, 0, "ahead");
                Roll(-.1f, 0, "in reverse");
                Roll(0, 2, "turning right on the spot");
                Roll(0, -2, "turning left on the spot");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        /// <summary>Degrees a wheel has turned about its axle (x), positive = its top goes ahead.</summary>
        private static float Rolled(Quaternion before, Quaternion now)
        {
            (now * Quaternion.Inverse(before)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180) angle -= 360;
            return axis.x < 0 ? -angle : angle;
        }

        [Test]
        public void UpgradePartsAppearWithTheirStage()
        {
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            for (int stage = 0; stage <= 3; stage++)
            {
                rig.Step(.1f, Vector3.up, false, 10, stage);
                Assert.AreEqual(stage >= 1, ModelLibrary.Find(model, "Turbo").gameObject.activeSelf, "turbo at stage " + stage);
                Assert.AreEqual(stage >= 2, ModelLibrary.Find(model, "Satteltasche_L").gameObject.activeSelf, "bags at stage " + stage);
                Assert.AreEqual(stage >= 3, ModelLibrary.Find(model, "Sprintmodul").gameObject.activeSelf, "sprint module at stage " + stage);
            }
        }

        /// <summary>
        /// Hover hauler: the ore rises with the load, tailgate and grates open to unload, the dish is open while parked and
        /// folds up for the ride. Bike: the lids of the saddlebags open to unload.
        /// </summary>
        [Test]
        public void HoverVehiclesShowTheirHoldAndOpenItToUnload()
        {
            const string path = "Assets/_Game/Art/Models/Vehicles/HoverHauler.fbx";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            var holder = new GameObject("Karosse Transporter");
            try
            {
                var hauler = Object.Instantiate(asset, holder.transform).transform;
                Transform ore = ModelLibrary.Find(hauler, "Ladung"), gate = ModelLibrary.Find(hauler, "Heckklappe"),
                    grate = ModelLibrary.Find(hauler, "Ladeklappe_L"), leaf = ModelLibrary.Find(hauler, "Fangblatt0");
                Assert.IsNotNull(ore);
                Assert.IsNotNull(gate);
                Assert.IsNotNull(grate);
                Assert.IsNotNull(leaf);
                float empty = ore.localPosition.y;
                var rig = VehicleRig.Create(VehicleKind.HoverHauler, holder.transform, hauler);
                Assert.IsNotNull(rig);
                for (int i = 0; i < 300; i++) rig.Step(.02f, Vector3.up, false, 10, 4, load: 1);
                Assert.AreEqual(empty + .52f, ore.localPosition.y, .02f, "a full bunker");
                Assert.Less(Quaternion.Angle(Quaternion.identity, gate.localRotation), 1, "tailgate shut");
                Assert.Less(Quaternion.Angle(Quaternion.identity, leaf.localRotation), 1, "the dish is open while parked");
                for (int i = 0; i < 300; i++) rig.Step(.02f, Vector3.up, true, 10, 4, unloading: true);
                Assert.AreEqual(empty, ore.localPosition.y, .02f, "empty again");
                Assert.Greater(Quaternion.Angle(Quaternion.identity, gate.localRotation), 80, "tailgate down");
                Assert.Greater(Quaternion.Angle(Quaternion.identity, grate.localRotation), 75, "grate open");
                Assert.Greater(Quaternion.Angle(Quaternion.identity, leaf.localRotation), 40, "the dish is folded while ridden");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }

            var lid = ModelLibrary.Find(model, "Taschendeckel_L");
            Assert.IsNotNull(lid);
            var bike = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            for (int i = 0; i < 150; i++) bike.Step(.02f, Vector3.up, true, 10, 2);
            Assert.Less(Quaternion.Angle(Quaternion.identity, lid.localRotation), 1, "bag shut");
            for (int i = 0; i < 150; i++) bike.Step(.02f, Vector3.up, true, 10, 2, unloading: true);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, lid.localRotation), 65, "bag open");
        }

        [Test]
        public void TheRigReadsParkingSpeedSteeringAndSprintFromTheBody()
        {
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            var stand = ModelLibrary.Find(model, "Staender_L");
            for (int i = 0; i < 100; i++) rig.Step(.02f, Vector3.up, false, 10, 0);
            Assert.AreEqual(1, rig.Signal(VehicleRig.Parked), .01f);
            Assert.AreEqual(0, rig.Lift, .01f, "stands on its stand");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, stand.localRotation), 80, "stand down");

            // Straight ahead at cruise speed.
            for (int i = 0; i < 100; i++)
            {
                body.transform.position += body.transform.forward * (10 * .02f);
                rig.Step(.02f, Vector3.up, true, 10, 0);
            }
            Assert.AreEqual(0, rig.Signal(VehicleRig.Parked), .01f);
            Assert.AreEqual(1, rig.Signal(VehicleRig.Speed), .05f);
            Assert.AreEqual(0, rig.Signal(VehicleRig.Steer), .05f);
            Assert.AreEqual(0, rig.Signal(VehicleRig.Boost), .05f);
            Assert.AreEqual(0, rig.Signal(VehicleRig.WayL), "no tracks, no way of a track");
            Assert.AreEqual(1, rig.Lift, .01f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, stand.localRotation), 5, "stand folded");

            // A right curve at sprint speed: steering positive, the machine leans to the right.
            for (int i = 0; i < 60; i++)
            {
                body.transform.Rotate(0, 60 * .02f, 0);
                body.transform.position += body.transform.forward * (18 * .02f);
                rig.Step(.02f, Vector3.up, true, 10, 0);
            }
            Assert.Greater(rig.Signal(VehicleRig.Steer), .3f);
            Assert.Greater(rig.Signal(VehicleRig.Boost), .5f);
            Assert.Greater(Vector3.Dot(model.up, body.transform.right), .03f, "leans into the curve");

            // A jump (call, teleport) is no speed.
            body.transform.position += Vector3.right * 500;
            rig.Step(.02f, Vector3.up, true, 10, 0);
            Assert.Less(rig.Signal(VehicleRig.Speed), .01f);
        }

        /// <summary>Belts count the seconds of digging: the signal grows while the vehicle digs and stands still otherwise.</summary>
        [Test]
        public void TheBeltsRunOnlyWhileTheVehicleDigs()
        {
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            for (int i = 0; i < 50; i++) rig.Step(.02f, Vector3.up, true, 5, 0);
            Assert.AreEqual(0, rig.Signal(VehicleRig.DigTime), 1e-4f, "no digging yet");
            for (int i = 0; i < 200; i++) rig.Step(.02f, Vector3.up, true, 5, 0, true);
            Assert.AreEqual(3.75f, rig.Signal(VehicleRig.DigTime), .05f, "4 s of digging, eased at the start");
            for (int i = 0; i < 200; i++) rig.Step(.02f, Vector3.up, true, 5, 0);
            float still = rig.Signal(VehicleRig.DigTime);
            Assert.AreEqual(4, still, .05f, "runs out");
            for (int i = 0; i < 50; i++) rig.Step(.02f, Vector3.up, true, 5, 0);
            Assert.AreEqual(still, rig.Signal(VehicleRig.DigTime), 1e-3f, "stands");
        }

        /// <summary>Walkers: the shares of the gait are signed, add up to one full gait and vanish when the body stands.</summary>
        [Test]
        public void TheRigSplitsTheGaitIntoWalkingSidlingAndTurning()
        {
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            void Go(Vector3 perSecond, float turn, int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    body.transform.Rotate(0, turn * .02f, 0);
                    body.transform.position += body.transform.TransformDirection(perSecond) * .02f;
                    rig.Step(.02f, Vector3.up, true, 5, 0, false, .5f, .25f, true, -.5f);
                }
            }
            Go(new Vector3(0, 0, -4), 0, 100);
            Assert.AreEqual(-1, rig.Signal(VehicleRig.Walk), .02f, "backwards");
            Assert.AreEqual(1, rig.Signal(VehicleRig.Gait), .02f);
            Go(new Vector3(3, 0, 3), 0, 150);
            Assert.AreEqual(.5f, rig.Signal(VehicleRig.Walk), .02f);
            Assert.AreEqual(.5f, rig.Signal(VehicleRig.Shuffle), .02f, "to the right");
            Assert.AreEqual(.6f, rig.Signal(VehicleRig.Strafe), .02f);
            Go(Vector3.zero, -60, 150);
            Assert.AreEqual(-1, rig.Signal(VehicleRig.Pivot), .02f, "turns to the left on the spot");
            Go(Vector3.zero, 0, 150);
            Assert.AreEqual(0, rig.Signal(VehicleRig.Gait), .02f);
            Assert.AreEqual(.5f, rig.Signal(VehicleRig.Charge));
            Assert.AreEqual(.25f, rig.Signal(VehicleRig.Load));
            Assert.AreEqual(1, rig.Signal(VehicleRig.Unload));
            Assert.AreEqual(-.5f, rig.Signal(VehicleRig.Climb), "sinks");
            rig.Step(.02f, Vector3.up, true, 5, 0);
            Assert.AreEqual(0, rig.Signal(VehicleRig.Climb), "vehicles on the ground neither rise nor sink");
        }

        /// <summary>
        /// Crystal crawler: the hull sinks onto its folded legs and the claws stay where they are (the legs reach that far), the
        /// sound waves are gone at rest, a pulse flashes through the horn, spends the core for the pause, and a full hold shows.
        /// </summary>
        [Test]
        public void TheCrawlerFoldsItsLegsAndShowsItsPulse()
        {
            const string path = "Assets/_Game/Art/Models/AlienTech/AlienVehicle_CrystalCrawler.fbx";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            var holder = new GameObject("Karosse Krabbler");
            try
            {
                var crawler = Object.Instantiate(asset, holder.transform).transform;
                Transform hull = ModelLibrary.Find(crawler, "Rumpf"), wave = ModelLibrary.Find(crawler, "Klangbogen0"),
                    ring = ModelLibrary.Find(crawler, "Pulsring2"), core = ModelLibrary.Find(crawler, "Klangkern");
                Assert.IsNotNull(hull);
                Assert.IsNotNull(wave);
                Assert.IsNotNull(ring);
                Assert.IsNotNull(core);
                float hullRest = hull.localPosition.y, ringRest = ring.localScale.x, coreRest = core.localScale.x;
                var claws = new Transform[8];
                var home = new Vector3[8];
                for (int i = 0; i < claws.Length; i++)
                {
                    claws[i] = ModelLibrary.Find(crawler, "Krallenpunkt" + i);
                    Assert.IsNotNull(claws[i], "claw " + i);
                    home[i] = crawler.InverseTransformPoint(claws[i].position);
                }
                var rig = VehicleRig.Create(VehicleKind.CrystalCrawler, holder.transform, crawler);
                Assert.IsNotNull(rig);
                Assert.AreEqual(8, rig.Legs);
                void Claws(string pose)
                {
                    for (int i = 0; i < claws.Length; i++)
                        Assert.Less(Vector3.Distance(home[i], crawler.InverseTransformPoint(claws[i].position)), .02f, pose + ": claw " + i + " stands");
                }

                for (int i = 0; i < 250; i++) rig.Step(.02f, Vector3.up, false, 6, 3);
                Assert.AreEqual(hullRest - .48f, hull.localPosition.y, .03f, "parked: the hull sinks");
                Assert.Less(wave.localScale.x, 1e-3f, "no sound wave at rest");
                Claws("parked");

                for (int i = 0; i < 150; i++) rig.Step(.02f, Vector3.up, true, 6, 3, charge: 1);
                Assert.AreEqual(1, rig.Signal(VehicleRig.Charge));
                Claws("charging");
                for (int i = 0; i < 150; i++) rig.Step(.02f, Vector3.up, true, 6, 3);
                Assert.AreEqual(1, ring.localScale.x / ringRest, .02f, "the horn is folded again");

                for (int i = 0; i < 15; i++) rig.Step(.02f, Vector3.up, true, 6, 3, discharge: 1, cooldown: 1);
                Assert.Greater(ring.localScale.x / ringRest, 1.5f, "the flash runs through the horn");
                Assert.Less(core.localScale.x / coreRest, .8f, "the core is spent");
                for (int i = 0; i < 150; i++) rig.Step(.02f, Vector3.up, true, 6, 3, load: 1, full: true);
                Assert.AreEqual(0, rig.Signal(VehicleRig.Discharge));
                Assert.AreEqual(0, rig.Signal(VehicleRig.Cooldown));
                Assert.AreEqual(1, rig.Signal(VehicleRig.Full));
                Assert.AreEqual(1, ring.localScale.x / ringRest, .02f, "the flash is over");
                Assert.Greater(core.localScale.x / coreRest, .95f, "the core has grown back");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
