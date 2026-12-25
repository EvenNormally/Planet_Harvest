using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Vehicles;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The assembly of a vehicle as a pure function of the progress (<see cref="AssemblyPlan"/>), checked on the part lists
    /// of the real models of all seven types.
    /// </summary>
    public class AssemblyPlanTests
    {
        private const int Steps = 400;

        private static readonly VehicleKind[] Kinds =
        {
            VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.DriftCollector, VehicleKind.GiantDrill,
            VehicleKind.BucketWheel, VehicleKind.CrystalCrawler, VehicleKind.Leviathan
        };

        private static string PathOf(VehicleKind kind)
        {
            const string models = "Assets/_Game/Art/Models/";
            switch (kind)
            {
                case VehicleKind.HoverBike: return models + "Vehicles/HoverBike.fbx";
                case VehicleKind.HoverHauler: return models + "Vehicles/HoverHauler.fbx";
                case VehicleKind.DriftCollector: return models + "AlienTech/AlienVehicle_DriftCollector.fbx";
                case VehicleKind.GiantDrill: return models + "Vehicles/DrillTank.fbx";
                case VehicleKind.BucketWheel: return models + "Machines/BucketWheelDrill.fbx";
                case VehicleKind.CrystalCrawler: return models + "AlienTech/AlienVehicle_CrystalCrawler.fbx";
                default: return models + "AlienTech/AlienVehicle_Leviathan.fbx";
            }
        }

        private static AssemblyPart[] PartsOf(VehicleKind kind)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(kind));
            Assert.IsNotNull(asset, PathOf(kind));
            var holder = new GameObject("Bausatz " + kind);
            try
            {
                var model = Object.Instantiate(asset, holder.transform).transform;
                var parts = AssemblyParts.Read(model, holder.transform, VehicleMotions.Of(kind), out var nodes);
                Assert.AreEqual(parts.Length, nodes.Length);
                return parts;
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        private static AssemblySite SiteOf(VehicleKind kind)
        {
            if (VehicleOrders.BuiltInBay(kind)) return AssemblySite.InBay();
            var spec = VehicleBay.Spec(kind);
            return AssemblySite.Outside(spec.Footprint, spec.Size, AssemblyPhases.DroneCount(spec.Footprint),
                VehicleOrders.AssemblyDuration(kind), AssemblySite.DefaultSource(spec.Footprint));
        }

        private static AssemblyPlan PlanOf(VehicleKind kind) => new AssemblyPlan(PartsOf(kind), SiteOf(kind));

        private static float SizeOf(AssemblyPlan plan) => plan.Box.size.magnitude;

        [TestCaseSource(nameof(Kinds))]
        public void NoPartArrivesBeforeTheOneItHangsOnIsFitted(VehicleKind kind)
        {
            var plan = PlanOf(kind);
            Assert.GreaterOrEqual(plan.Root, 0, "chassis");
            Assert.Greater(plan.Loads, 5, "a real sequence, not one step");
            for (int i = 0; i < plan.Parts; i++)
            {
                if (plan.Style(i) == AssemblyStyle.Never || i == plan.Root) continue;
                int on = plan.Part(i).Parent >= 0 ? plan.Part(i).Parent : plan.Root;
                Assert.GreaterOrEqual(plan.Start(i), plan.End(on) - 1e-4f, plan.Part(i).Name + " after " + plan.Part(on).Name);
                Assert.Greater(plan.End(i), plan.Start(i), plan.Part(i).Name);
            }
        }

        [TestCaseSource(nameof(Kinds))]
        public void EveryPartIsInItsPlaceAtDepartAndUpgradePartsNeverAppear(VehicleKind kind)
        {
            var plan = PlanOf(kind);
            int upgrades = 0;
            for (int i = 0; i < plan.Parts; i++)
            {
                string name = plan.Part(i).Name;
                if (plan.Part(i).Stage)
                {
                    upgrades++;
                    Assert.AreEqual(AssemblyStyle.Never, plan.Style(i), name);
                    for (int s = 0; s <= Steps; s++) Assert.IsFalse(plan.Pose(i, s / (float)Steps).Shown, name);
                    continue;
                }
                Assert.IsFalse(plan.Pose(i, AssemblyPhases.ChassisStart * .5f).Shown, name + " is only a blueprint at first");
                foreach (float p in new[] { AssemblyPhases.DepartStart, AssemblyPhases.ReleaseStart, 1f })
                {
                    var pose = plan.Pose(i, p);
                    Assert.IsTrue(pose.Shown, name);
                    Assert.AreEqual(0, pose.Offset.magnitude, 1e-5f, name);
                    Assert.AreEqual(0, pose.Yaw, 1e-5f, name);
                    Assert.AreEqual(1, pose.Scale, 1e-5f, name);
                    Assert.IsFalse(plan.Ghosted(i, p), name + ": no blueprint left");
                }
            }
            Assert.Greater(upgrades, 0, "the model has upgrade parts");
        }

        [TestCaseSource(nameof(Kinds))]
        public void SomethingIsAlwaysBeingFitted(VehicleKind kind)
        {
            var plan = PlanOf(kind);
            var windows = new List<Vector2> { new Vector2(plan.Start(plan.Root), plan.End(plan.Root)) };
            for (int k = 0; k < plan.Loads; k++) windows.Add(new Vector2(plan.LoadStart(k), plan.LoadEnd(k)));
            windows.Sort((a, b) => a.x.CompareTo(b.x));
            Assert.AreEqual(AssemblyPlan.BaseStart, windows[0].x, 1e-5f);
            float covered = windows[0].y;
            foreach (var window in windows)
            {
                Assert.LessOrEqual(window.x, covered + 1e-4f, "gap in the work");
                covered = Mathf.Max(covered, window.y);
            }
            Assert.AreEqual(AssemblyPlan.FitEnd, covered, 1e-4f, "the loads end where the test run starts");
        }

        /// <summary>No jump: neither forwards nor when a correction of the host takes the progress back a little.</summary>
        [TestCaseSource(nameof(Kinds))]
        public void PosesAreContinuousInBothDirections(VehicleKind kind)
        {
            var plan = PlanOf(kind);
            const float step = 1e-4f;
            // Way of a part in a ten thousandth of the build, in vehicle sizes.
            float most = SizeOf(plan) * .02f;
            for (int i = 0; i < plan.Parts; i++)
            {
                if (plan.Style(i) == AssemblyStyle.Never) continue;
                float from = plan.Start(i), to = plan.End(i);
                Vector3 corner = plan.Part(i).Bounds.max;
                var last = plan.Pose(i, from + 1e-5f);
                for (float p = from + 1e-5f + step; p < to + 2 * step; p += step)
                {
                    var pose = plan.Pose(i, p);
                    Assert.Less(Vector3.Distance(last.Apply(corner), pose.Apply(corner)), most, plan.Part(i).Name + " jumps at " + p);
                    Assert.IsTrue(pose.Shown);
                    last = pose;
                }
                var back = plan.Pose(i, to - 1e-5f);
                Assert.Less(Vector3.Distance(back.Apply(corner), corner), most, plan.Part(i).Name + " pops out when the progress goes back");
            }
        }

        [Test]
        public void TheSameInputGivesTheSamePlan()
        {
            foreach (var kind in new[] { VehicleKind.HoverHauler, VehicleKind.CrystalCrawler })
            {
                var list = PartsOf(kind);
                AssemblyPlan a = new AssemblyPlan(list, SiteOf(kind)), b = new AssemblyPlan(list, SiteOf(kind));
                Assert.AreEqual(a.Loads, b.Loads);
                for (int i = 0; i < a.Parts; i++)
                {
                    Assert.AreEqual(a.Start(i), b.Start(i));
                    Assert.AreEqual(a.End(i), b.End(i));
                    Assert.AreEqual(a.Style(i), b.Style(i));
                    AssemblyPose first = a.Pose(i, .43f), second = b.Pose(i, .43f);
                    Assert.AreEqual(first.Offset, second.Offset);
                    Assert.AreEqual(first.Yaw, second.Yaw);
                }
            }
        }

        [Test]
        public void BuildDronesFlyContinuouslyAboveTheMinimumAndCarryTheLoads()
        {
            foreach (var kind in Kinds)
            {
                if (VehicleOrders.BuiltInBay(kind)) continue;
                var plan = PlanOf(kind);
                Assert.GreaterOrEqual(plan.Drones, 2, kind.ToString());
                const int steps = 10000;
                for (int d = 0; d < plan.Drones; d++)
                {
                    bool carried = false;
                    Vector3 last = plan.Drone(d, 0);
                    for (int s = 0; s <= steps; s++)
                    {
                        float p = s / (float)steps;
                        Vector3 at = plan.Drone(d, p);
                        Assert.GreaterOrEqual(at.y, AssemblyPhases.MinHeight, $"{kind} drone {d} at {p}");
                        Assert.Less(Vector3.Distance(last, at), .5f, $"{kind} drone {d} jumps at {p}");
                        carried |= p > AssemblyPlan.BaseEnd && plan.DroneLoaded(d, p);
                        last = at;
                    }
                    Assert.IsTrue(carried, $"{kind} drone {d} brings something");
                }
            }
        }

        [Test]
        public void TheWorkshopMachinesRestBeforeAndAfterTheWork()
        {
            foreach (var kind in Kinds)
            {
                if (!VehicleOrders.BuiltInBay(kind)) continue;
                var plan = PlanOf(kind);
                Assert.AreEqual(0, plan.Drones);
                bool arms = false, crane = false, lift = false;
                for (int s = 0; s <= Steps; s++)
                {
                    float p = s / (float)Steps;
                    plan.Hook(p, out float travel, out float hoist);
                    plan.Arm(0, p, out _, out float first);
                    plan.Arm(1, p, out _, out float second);
                    Assert.That(travel, Is.InRange(0f, 1f));
                    Assert.That(hoist, Is.InRange(0f, 1f));
                    Assert.LessOrEqual(Mathf.Abs(plan.Turn(p)), AssemblyPlan.MaxTurn);
                    arms |= first > .5f || second > .5f;
                    crane |= hoist > .5f;
                    lift |= plan.Lift(p) > .5f;
                    if (p > 0 && p < .88f) continue;
                    Assert.AreEqual(0, travel + hoist + first + second + plan.Lift(p) + AssemblyPlan.Scan(p) + Mathf.Abs(plan.Turn(p)), 1e-3f, $"{kind} at {p}");
                }
                Assert.IsTrue(arms && crane && lift, kind + ": arms, crane and lift work");
            }
        }

        [Test]
        public void TheTestRunEndsInTheParkedPose()
        {
            const float seconds = 20;
            var signals = new float[2 * VehicleRig.Count];
            var tools = new float[2 * VehicleRig.Count];
            AssemblyTest.Signals(AssemblyTest.ParkStart, seconds, tools);
            Assert.Greater(tools[VehicleRig.Count + VehicleRig.Dig], .1f, "the tools have run");
            AssemblyTest.Signals(AssemblyTest.Start, seconds, signals);
            foreach (float signal in signals) Assert.AreEqual(0, signal, 1e-4f, "starts from rest");
            foreach (float p in new[] { AssemblyTest.End, 1f })
            {
                AssemblyTest.Signals(p, seconds, signals);
                for (int i = 0; i < VehicleRig.Count; i++)
                    Assert.AreEqual(i == VehicleRig.Parked || i == VehicleRig.Always ? 1 : 0, signals[i], 1e-3f, "signal " + i);
                // The seconds run so far set the angles of what spins: only the idling goes on after the tools have stopped.
                for (int i = 0; i < VehicleRig.Count; i++)
                {
                    float run = i == VehicleRig.Always ? (p - AssemblyTest.Start) * seconds
                        : i == VehicleRig.Parked ? (p - AssemblyTest.ParkStart) * seconds : tools[VehicleRig.Count + i];
                    Assert.AreEqual(run, signals[VehicleRig.Count + i], 1e-3f, "seconds of signal " + i);
                }
                Assert.AreEqual(0, AssemblyTest.Hover(p), 1e-4f, "stands again");
                Assert.AreEqual(1, AssemblyTest.Lamps(p), 1e-4f, "lights stay on");
            }
        }

        /// <summary>
        /// The delivered vehicle takes over the pose the assembly ended with, part by part, and its first frames go on from there.
        /// The boom of the excavator is left out: <see cref="AssemblyView"/> and <see cref="BucketWheelRig"/> luff it alike.
        /// </summary>
        [TestCaseSource(nameof(Kinds))]
        public void TheDeliveredVehicleStartsInThePoseTheAssemblyEndsWith(VehicleKind kind)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(kind));
            Assert.IsNotNull(asset, PathOf(kind));
            var table = VehicleMotions.Of(kind);
            var dig = VehicleBay.Spec(kind).Dig;
            GameObject built = new GameObject("Bausatz"), delivered = new GameObject("Karosse");
            try
            {
                Transform kit = Object.Instantiate(asset, built.transform).transform, model = Object.Instantiate(asset, delivered.transform).transform;
                // An order of an older save has its own whole time.
                foreach (float seconds in new[] { VehicleOrders.AssemblyDuration(kind), 5.3f })
                {
                    // As AssemblyView does: the struts of the kit are bound at rest and aimed after its parts have moved (#527).
                    var struts = StrutPairs.Create(kit);
                    var end = new PartMotion(kit, AssemblyView.TestMoves(table));
                    var legs = WalkerLegs.Create(kit, table.Stroke, table.StepHeight, VehicleRig.PivotArm);
                    var signals = new float[2 * VehicleRig.Count];
                    AssemblyTest.Signals(1, seconds, signals, AssemblyTest.PeakOf(dig));
                    end.Step(AssemblyView.Settle, signals);
                    legs?.Step(0, 0, 0, 0, 0);
                    struts?.Aim();

                    var rig = VehicleRig.Create(kind, delivered.transform, model);
                    Assert.IsNotNull(rig);
                    rig.Settle(dig, seconds, 0);
                    Assert.AreEqual(0, rig.Lift, "stands on the ground");
                    Transform[] a = kit.GetComponentsInChildren<Transform>(true), b = model.GetComponentsInChildren<Transform>(true);
                    Assert.AreEqual(a.Length, b.Length);
                    var places = new Vector3[b.Length];
                    for (int i = 0; i < a.Length; i++)
                    {
                        string name = $"{b[i].name} after {seconds} s";
                        Assert.AreEqual(a[i].name, b[i].name);
                        Assert.Less(Vector3.Distance(a[i].localPosition, b[i].localPosition), 1e-3f, name + ": place");
                        Assert.Less(Quaternion.Angle(a[i].localRotation, b[i].localRotation), .2f, name + ": turn");
                        Assert.Less(Vector3.Distance(a[i].localScale, b[i].localScale), 1e-3f, name + ": size");
                        places[i] = b[i].localPosition;
                    }

                    // Nothing pops in the first frames: the hull of the leviathan breathes by 0.28 m, but not at once.
                    for (int frame = 0; frame < 6; frame++) rig.Step(1 / 60f, Vector3.up, false, 6, 0);
                    for (int i = 0; i < b.Length; i++)
                        Assert.Less(Vector3.Distance(places[i], b[i].localPosition), .01f, b[i].name + " stays in its place");
                    // Back to rest for the next round: the rigs read the rest pose of the model they get.
                    Object.DestroyImmediate(kit.gameObject);
                    Object.DestroyImmediate(model.gameObject);
                    kit = Object.Instantiate(asset, built.transform).transform;
                    model = Object.Instantiate(asset, delivered.transform).transform;
                }
            }
            finally
            {
                Object.DestroyImmediate(built);
                Object.DestroyImmediate(delivered);
            }
        }

        /// <summary>The tracks run ahead and back, the belt only ahead: where its time goes back, it does so by whole cleats.</summary>
        [Test]
        public void TheTracksRunAheadAndBackAndTheBeltByWholeCleats()
        {
            var signals = new float[2 * VehicleRig.Count];
            const float seconds = 200, step = 1e-4f;
            float farthest = 0, last = 0, belt = 0;
            for (float p = AssemblyTest.Start; p <= AssemblyTest.End; p += step)
            {
                AssemblyTest.Signals(p, seconds, signals);
                float way = signals[VehicleRig.WayL], time = signals[VehicleRig.DigTime];
                Assert.AreEqual(way, signals[VehicleRig.WayR], "both sides alike");
                Assert.That(way, Is.InRange(0f, AssemblyTest.TrackWay));
                farthest = Mathf.Max(farthest, way);
                float moved = time - last;
                if (moved < -.1f)
                {
                    float cleats = -moved / VehicleMotions.BeltPitch;
                    Assert.AreEqual(Mathf.Round(cleats), cleats, .1f, "goes back by whole cleats");
                    moved += Mathf.Round(cleats) * VehicleMotions.BeltPitch;
                }
                Assert.GreaterOrEqual(moved, -1e-4f, "never backwards");
                belt += moved;
                last = time;
            }
            Assert.AreEqual(AssemblyTest.TrackWay, farthest, 1e-3f);
            Assert.Greater(belt, VehicleMotions.BeltPitch, "the belt runs");
        }

        [Test]
        public void AnEmptyPartListIsHarmless()
        {
            var plan = new AssemblyPlan(new AssemblyPart[0], AssemblySite.InBay());
            Assert.AreEqual(-1, plan.Root);
            Assert.AreEqual(0, plan.Loads);
            Assert.AreEqual(0, plan.Fields(.2f, new AssemblyField[3]));
        }
    }
}
