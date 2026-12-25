using System.Collections;
using System.Globalization;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Vehicles;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// How smoothly the vehicles ride (QA-031, QA-033): every vehicle drives the same stretch of natural ground with real keys, at a
    /// fixed 60 frames a second, and the pose of the rider's camera and of the vehicle body is taken every frame, after the
    /// last LateUpdate: as the frame is drawn (the suspension sets the body and the view there). A ride
    /// that jitters shows as acceleration from frame to frame: 2 cm up and down again within two frames are 140 m/s².
    /// The limits are far above what following the ground needs and far below what the ride measured before the fix.
    /// </summary>
    public class VehicleSmoothnessPlayTests
    {
        private const int Rate = 60;
        private const float Frame = 1f / Rate;
        /// <summary>Frames left out at the start of a stretch: pulling away is judged on its own.</summary>
        private const int Settle = 45;

        /// <summary>Marks the sampling step in the player loop.</summary>
        private struct SmoothnessSample { }

        /// <summary>Runs <paramref name="sample"/> at the end of every frame, after all LateUpdates (also without a display); null takes it out.</summary>
        private static void AtEndOfFrame(PlayerLoopSystem.UpdateFunction sample)
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type != typeof(PostLateUpdate)) continue;
                var list = new System.Collections.Generic.List<PlayerLoopSystem>(loop.subSystemList[i].subSystemList);
                list.RemoveAll(system => system.type == typeof(SmoothnessSample));
                if (sample != null) list.Add(new PlayerLoopSystem { type = typeof(SmoothnessSample), updateDelegate = sample });
                loop.subSystemList[i].subSystemList = list.ToArray();
            }
            PlayerLoop.SetPlayerLoop(loop);
        }

        [TearDown]
        public void TearDown()
        {
            AtEndOfFrame(null);
            Time.captureFramerate = 0;
            GameDriver.DisposeCurrent();
        }

        /// <summary>What one stretch measured, of the camera or of the body.</summary>
        internal struct Ride
        {
            /// <summary>Acceleration along the radial up (m/s²): root mean square and largest.</summary>
            public float UpRms, UpMax;
            /// <summary>Acceleration across the up (m/s²).</summary>
            public float SideRms, SideMax;
            /// <summary>Angular acceleration (°/s²).</summary>
            public float TurnRms, TurnMax;
            /// <summary>The part of it across the up: nodding and rolling (°/s²). Turning about the up is steering.</summary>
            public float NodRms, NodMax;
            /// <summary>Changes between rising and falling per second.</summary>
            public float Flips;
            /// <summary>Largest acceleration while pulling away (m/s²).</summary>
            public float Start;
            public float Distance;

            public override string ToString()
            {
                var c = CultureInfo.InvariantCulture;
                return string.Format(c, "up {0:0.0}/{1:0.0} m/s² · side {2:0.0}/{3:0.0} m/s² · turn {4:0}/{5:0} °/s² · nod {9:0}/{10:0} °/s² · flips {6:0.0}/s · start {7:0.0} m/s² · {8:0.0} m",
                    UpRms, UpMax, SideRms, SideMax, TurnRms, TurnMax, Flips, Start, Distance, NodRms, NodMax);
            }
        }

        /// <summary>
        /// Measures poses taken every <paramref name="frame"/> seconds about a planet at <paramref name="centre"/>; the
        /// first <paramref name="settle"/> frames only count for <see cref="Ride.Start"/>. With <paramref name="steps"/>
        /// (the time before each pose) the frames may be uneven: a run at the real frame rate.
        /// </summary>
        internal static Ride Measure(Vector3[] positions, Quaternion[] rotations, int count, Vector3 centre, float frame, int settle,
            float[] steps = null)
        {
            var ride = new Ride();
            double up2 = 0, side2 = 0, turn2 = 0, nod2 = 0;
            int samples = 0, turns = 0, flips = 0;
            float lastRise = 0;
            Vector3 lastSpin = Vector3.zero;
            bool spinSet = false;
            float elapsed = 0, judged = 0;
            for (int i = 1; i < count - 1; i++)
            {
                float before = steps != null ? Mathf.Max(steps[i], 1e-4f) : frame, after = steps != null ? Mathf.Max(steps[i + 1], 1e-4f) : frame;
                elapsed += before;
                Vector3 acceleration = ((positions[i + 1] - positions[i]) / after - (positions[i] - positions[i - 1]) / before) / ((before + after) * .5f);
                Vector3 up = (positions[i] - centre).normalized;
                float along = Vector3.Dot(acceleration, up);
                float across = (acceleration - up * along).magnitude;
                (Quaternion.Inverse(rotations[i - 1]) * rotations[i]).ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180) angle -= 360;
                Vector3 spin = float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle / before);
                if (elapsed < (settle - .5f) * frame)
                {
                    ride.Start = Mathf.Max(ride.Start, acceleration.magnitude);
                    lastSpin = spin;
                    spinSet = true;
                    continue;
                }
                ride.Distance += (positions[i] - positions[i - 1]).magnitude;
                up2 += along * along;
                side2 += across * across;
                ride.UpMax = Mathf.Max(ride.UpMax, Mathf.Abs(along));
                ride.SideMax = Mathf.Max(ride.SideMax, across);
                samples++;
                judged += before;
                if (spinSet)
                {
                    // The spin is told in the frame of the pose before: its change across the up is nodding and rolling.
                    Vector3 change = rotations[i - 1] * (spin - lastSpin) / before;
                    float turn = change.magnitude;
                    turn2 += turn * turn;
                    ride.TurnMax = Mathf.Max(ride.TurnMax, turn);
                    float nod = Vector3.ProjectOnPlane(change, up).magnitude;
                    nod2 += nod * nod;
                    ride.NodMax = Mathf.Max(ride.NodMax, nod);
                    turns++;
                }
                lastSpin = spin;
                spinSet = true;
                float rise = Vector3.Dot(positions[i] - positions[i - 1], up) / before;
                if (Mathf.Abs(rise) > .03f)
                {
                    if (lastRise != 0 && Mathf.Sign(rise) != Mathf.Sign(lastRise)) flips++;
                    lastRise = rise;
                }
            }
            if (samples > 0)
            {
                ride.UpRms = Mathf.Sqrt((float)(up2 / samples));
                ride.SideRms = Mathf.Sqrt((float)(side2 / samples));
                ride.Flips = flips / judged;
            }
            if (turns > 0)
            {
                ride.TurnRms = Mathf.Sqrt((float)(turn2 / turns));
                ride.NodRms = Mathf.Sqrt((float)(nod2 / turns));
            }
            return ride;
        }

        private static IEnumerator Board(GameDriver game, VehicleKind kind)
        {
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(kind));
            yield return null;
            var body = game.Miner.Vehicles.Body(kind);
            Assert.NotNull(body);
            game.Miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(kind, game.Miner.Riding, "boarded with E");
        }

        /// <summary>Limits of a ride: acceleration along the up (m/s², root mean square), turning (°/s²) and bobbing (changes per second).</summary>
        private const float UpLimit = 25, TurnLimit = 400, TurnRmsLimit = 100, FlipLimit = 9;

        private static void AssertSmooth(string what, in Ride ride)
        {
            Assert.Less(ride.UpRms, UpLimit, $"{what}: no hunting along the up ({ride})");
            Assert.Less(ride.TurnMax, TurnLimit, $"{what}: the view does not jerk ({ride})");
            Assert.Less(ride.TurnRms, TurnRmsLimit, $"{what}: the view turns evenly ({ride})");
            Assert.Less(ride.Flips, FlipLimit, $"{what}: it does not bob ({ride})");
        }

        /// <summary>One vehicle with its rider, turned to open ground, and what a stretch recorded of it.</summary>
        private sealed class Stage
        {
            public Transform Body, Camera, Shown;
            public Vector3 Centre;
            /// <summary>Tracks steer with A / D; hover vehicles, the walker and the swimmer turn to the view.</summary>
            public bool Steers;
            public Mouse Mouse;
            public Vector3[] Eye, Hull;
            public Quaternion[] EyeTurn, HullTurn;
            public float[] Steps;
            public int Count;

            public Vector3 Up => (Body.position - Centre).normalized;
        }

        /// <summary>Boards <paramref name="kind"/> and turns it away from the cannon and what stands round it: open ground for its stretch.</summary>
        private static IEnumerator Ready(GameDriver game, VehicleKind kind, Stage stage)
        {
            yield return Board(game, kind);
            var miner = game.Miner;
            var body = stage.Body = miner.Vehicles.Body(kind);
            stage.Camera = miner.GetComponentInChildren<Camera>().transform;
            // The body one sees: the hull of the model, which the suspension carries above the running gear.
            stage.Shown = body;
            foreach (var child in body.GetComponentsInChildren<Transform>())
                if (child.name == "Rumpf") { stage.Shown = child; break; }
            Vector3 centre = stage.Centre = miner.Planet.transform.position;
            stage.Steers = VehicleBay.Spec(kind).Heavy && kind != VehicleKind.CrystalCrawler && kind != VehicleKind.Leviathan;
            var mouse = stage.Mouse = InputSystem.AddDevice<Mouse>();
            yield return new WaitForSeconds(.5f);
            Vector3 Away() => Vector3.ProjectOnPlane(body.position - miner.Elevator.transform.position, stage.Up).normalized;
            float Off() => Vector3.SignedAngle(Vector3.ProjectOnPlane(body.forward, stage.Up), Away(), stage.Up);
            for (int i = 0; i < 600 && Mathf.Abs(Off()) > 4; i++)
            {
                if (stage.Steers) game.Hold(Off() > 0 ? Key.D : Key.A);
                else InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(Mathf.Clamp(Off() / .12f, -30, 30), 0) });
                yield return null;
            }
            game.Release();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            Assert.Less(Mathf.Abs(Off()), 8, "turned away from the cannon");
            yield return new WaitForSeconds(1);
        }

        /// <summary>
        /// Drives straight ahead from a standstill for <paramref name="straight"/> seconds, then on in a curve for
        /// <paramref name="turning"/>, and takes the poses at the end of every frame: at a fixed 60 frames a second, or at the
        /// real frame rate (capped at 60, uneven as in the game) with the time of every frame.
        /// </summary>
        private static IEnumerator Record(GameDriver game, Stage stage, float straight, float turning, bool fixedRate)
        {
            int room = Mathf.CeilToInt((straight + turning) * (fixedRate ? Rate : 400)) + 2;
            stage.Eye = new Vector3[room];
            stage.EyeTurn = new Quaternion[room];
            stage.Hull = new Vector3[room];
            stage.HullTurn = new Quaternion[room];
            stage.Steps = new float[room];
            stage.Count = 0;
            float clock = 0;
            int vSync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            if (fixedRate) Time.captureFramerate = Rate;
            else
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = Rate;
            }
            try
            {
                AtEndOfFrame(() =>
                {
                    if (stage.Count >= room || !stage.Camera || !stage.Shown) return;
                    int i = stage.Count++;
                    stage.Eye[i] = stage.Camera.position;
                    stage.EyeTurn[i] = stage.Camera.rotation;
                    stage.Hull[i] = stage.Shown.position;
                    stage.HullTurn[i] = stage.Shown.rotation;
                    stage.Steps[i] = Time.deltaTime;
                    clock += Time.deltaTime;
                });
                game.Hold(Key.W);
                while (clock < straight && stage.Count < room) yield return null;
                if (turning > 0 && stage.Steers) game.Hold(Key.W, Key.D);
                while (clock < straight + turning && stage.Count < room)
                {
                    if (turning > 0 && !stage.Steers) InputSystem.QueueStateEvent(stage.Mouse, new MouseState { delta = new Vector2(5, 0) });
                    yield return null;
                }
            }
            finally
            {
                AtEndOfFrame(null);
                Time.captureFramerate = 0;
                QualitySettings.vSyncCount = vSync;
                Application.targetFrameRate = target;
                game.Release();
            }
            yield return null;
        }

        /// <summary>
        /// Writes what a stretch recorded to Logs/smooth-&lt;name&gt;.csv (not checked in), one row a frame: the time before
        /// it, then camera and hull as metres along the first heading, to its right and above the start. For looking at a
        /// ride frame by frame when a number asks for it.
        /// </summary>
        private static void WriteSeries(string name, Stage stage)
        {
            if (stage.Count < 2) return;
            var c = CultureInfo.InvariantCulture;
            Vector3 origin = stage.Hull[0], up = (origin - stage.Centre).normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(stage.Hull[stage.Count - 1] - origin, up).normalized, right = Vector3.Cross(up, ahead);
            float radius = (origin - stage.Centre).magnitude;
            var text = new System.Text.StringBuilder("step,eyeAhead,eyeRight,eyeUp,hullAhead,hullRight,hullUp,hullNod,hullRoll\n");
            for (int i = 0; i < stage.Count; i++)
            {
                Vector3 eye = stage.Eye[i], hull = stage.Hull[i];
                Vector3 here = (hull - stage.Centre).normalized;
                Vector3 nose = stage.HullTurn[i] * Vector3.forward, side = stage.HullTurn[i] * Vector3.right;
                text.AppendFormat(c, "{0:0.00000},{1:0.0000},{2:0.0000},{3:0.0000},{4:0.0000},{5:0.0000},{6:0.0000},{7:0.000},{8:0.000}\n",
                    stage.Steps[i], Vector3.Dot(eye - origin, ahead), Vector3.Dot(eye - origin, right), (eye - stage.Centre).magnitude - radius,
                    Vector3.Dot(hull - origin, ahead), Vector3.Dot(hull - origin, right), (hull - stage.Centre).magnitude - radius,
                    Mathf.Asin(Mathf.Clamp(Vector3.Dot(nose, here), -1, 1)) * Mathf.Rad2Deg,
                    Mathf.Asin(Mathf.Clamp(Vector3.Dot(side, here), -1, 1)) * Mathf.Rad2Deg);
            }
            System.IO.Directory.CreateDirectory("Logs");
            System.IO.File.WriteAllText(System.IO.Path.Combine("Logs", "smooth-" + name + ".csv"), text.ToString());
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Smo01_TheRideIsSmooth([Values(VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.DriftCollector,
            VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler, VehicleKind.Leviathan)] VehicleKind kind)
        {
            using var game = new GameDriver();
            yield return game.Load();
            var stage = new Stage();
            yield return Ready(game, kind, stage);
            Vector3 centre = stage.Centre;
            const int straight = 6 * Rate, turning = 4 * Rate;
            try
            {
                yield return Record(game, stage, 6, 4, true);
            }
            finally
            {
                InputSystem.RemoveDevice(stage.Mouse);
            }
            Assert.GreaterOrEqual(stage.Count, straight + turning, "every frame was taken");
            WriteSeries(kind + "-ride", stage);
            Vector3[] eye = stage.Eye, hull = stage.Hull;
            Quaternion[] eyeTurn = stage.EyeTurn, hullTurn = stage.HullTurn;

            var view = Measure(eye, eyeTurn, straight, centre, Frame, Settle);
            var shell = Measure(hull, hullTurn, straight, centre, Frame, Settle);
            var curveEye = new Vector3[turning];
            var curveEyeTurn = new Quaternion[turning];
            var curveHull = new Vector3[turning];
            var curveHullTurn = new Quaternion[turning];
            System.Array.Copy(eye, straight, curveEye, 0, turning);
            System.Array.Copy(eyeTurn, straight, curveEyeTurn, 0, turning);
            System.Array.Copy(hull, straight, curveHull, 0, turning);
            System.Array.Copy(hullTurn, straight, curveHullTurn, 0, turning);
            var viewCurve = Measure(curveEye, curveEyeTurn, turning, centre, Frame, Settle);
            var shellCurve = Measure(curveHull, curveHullTurn, turning, centre, Frame, Settle);
            Debug.Log($"[QA] smooth {kind} straight: camera {view} | body {shell}");
            Debug.Log($"[QA] smooth {kind} curve: camera {viewCurve} | body {shellCurve}");
            TestContext.WriteLine($"{kind} straight: camera {view} | body {shell}");
            TestContext.WriteLine($"{kind} curve: camera {viewCurve} | body {shellCurve}");
            Assert.Greater(view.Distance, 3, "it drove");
            // What the fix removed (QA-031): heavy vehicles hunted up and down about 40 times a second (up 320–480 m/s²
            // root mean square), and the view of hover vehicles turned in physics steps (up to 4,300 °/s²). Single hard
            // jolts stay possible on this stretch and are not judged: it leads over a rock and past a tree.
            AssertSmooth($"{kind}, straight, camera", view);
            AssertSmooth($"{kind}, curve, camera", viewCurve);
            if (VehicleBay.Spec(kind).Heavy)
            {
                Assert.Less(shell.UpRms, UpLimit, $"{kind}, straight: the body does not hunt ({shell})");
                Assert.Less(shellCurve.UpRms, UpLimit, $"{kind}, curve: the body does not hunt ({shellCurve})");
            }
        }

        /// <summary>
        /// A dug step across the way (QA-033): a trench one cell deep, three metres long and eleven wide, eight metres ahead.
        /// The vehicle drives in and out of it; springs, cushions and legs take it, the rider's view does not hunt.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Smo02_ADugStepDoesNotShakeTheView([Values(VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.DriftCollector,
            VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler)] VehicleKind kind)
        {
            using var game = new GameDriver();
            yield return game.Load();
            var stage = new Stage();
            yield return Ready(game, kind, stage);
            var planet = game.Miner.Planet;
            Vector3 up = stage.Up, ahead = Vector3.ProjectOnPlane(stage.Body.forward, up).normalized, right = Vector3.Cross(up, ahead);
            var pack = new PlanetHarvest.Mining.HarvestInventory(400000 * GameDriver.Unit);
            int dug = 0;
            for (int along = 8; along < 11; along++)
                for (int across = -5; across <= 5; across++)
                {
                    Vector3 above = stage.Body.position + ahead * along + right * across + up * 8;
                    if (!Physics.Raycast(above, -up, out var hit, 20, PlanetHarvest.Planets.Placement.GroundLayer.GroundMask)) continue;
                    var cell = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(hit.point - up * .4f));
                    if (planet.TryMine(pack, cell, out _)) dug++;
                }
            Assert.Greater(dug, 15, "the trench is dug");
            yield return new WaitForSeconds(1.5f);
            try
            {
                yield return Record(game, stage, 8, 0, true);
            }
            finally
            {
                InputSystem.RemoveDevice(stage.Mouse);
            }
            WriteSeries(kind + "-step", stage);
            var view = Measure(stage.Eye, stage.EyeTurn, stage.Count, stage.Centre, Frame, Settle);
            var shell = Measure(stage.Hull, stage.HullTurn, stage.Count, stage.Centre, Frame, Settle);
            Debug.Log($"[QA] smooth {kind} step: camera {view} | body {shell}");
            TestContext.WriteLine($"{kind} step: camera {view} | body {shell}");
            Assert.Greater(view.Distance, 3, "it drove");
            AssertSmooth($"{kind}, step, camera", view);
        }

        /// <summary>
        /// The same straight stretch at the real frame rate (QA-033), frames as uneven as they come: a measurement, no limits.
        /// Uneven frames must not reach the view through the suspension (it works with the time of every frame).
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Smo03_TheRideAtTheRealFrameRateIsMeasured([Values(VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.DriftCollector,
            VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler, VehicleKind.Leviathan)] VehicleKind kind)
        {
            using var game = new GameDriver();
            yield return game.Load();
            var stage = new Stage();
            yield return Ready(game, kind, stage);
            // What the suspension itself costs each frame (all vehicles that stand in the world together).
            var cost = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, VehicleRig.SpringCostName, 1024);
            double spent = 0, most = 0;
            try
            {
                yield return Record(game, stage, 6, 0, false);
            }
            finally
            {
                InputSystem.RemoveDevice(stage.Mouse);
                for (int i = 0; i < cost.Count; i++)
                {
                    double ms = cost.GetSample(i).Value * 1e-6;
                    spent += ms;
                    most = System.Math.Max(most, ms);
                }
                if (cost.Count > 0) spent /= cost.Count;
                cost.Dispose();
            }
            WriteSeries(kind + "-real", stage);
            var view = Measure(stage.Eye, stage.EyeTurn, stage.Count, stage.Centre, Frame, Settle, stage.Steps);
            var shell = Measure(stage.Hull, stage.HullTurn, stage.Count, stage.Centre, Frame, Settle, stage.Steps);
            float longest = 0;
            for (int i = 1; i < stage.Count; i++) longest = Mathf.Max(longest, stage.Steps[i]);
            string frames = string.Format(CultureInfo.InvariantCulture, "{0} frames, longest {1:0.0} ms, suspension {2:0.000}/{3:0.000} ms",
                stage.Count, longest * 1000, spent, most);
            Debug.Log($"[QA] smooth {kind} real rate ({frames}): camera {view} | body {shell}");
            TestContext.WriteLine($"{kind} real rate ({frames}): camera {view} | body {shell}");
            Assert.Greater(view.Distance, 3, "it drove");
        }
    }
}
