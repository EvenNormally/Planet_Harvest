using System.Collections;
using System.Globalization;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// How smoothly the vehicles ride (QA-031): every vehicle drives the same stretch of natural ground with real keys, at a
    /// fixed 60 frames a second, and the pose of the rider's camera and of the vehicle body is taken every frame. A ride
    /// that jitters shows as acceleration from frame to frame: 2 cm up and down again within two frames are 140 m/s².
    /// The limits are far above what following the ground needs and far below what the ride measured before the fix.
    /// </summary>
    public class VehicleSmoothnessPlayTests
    {
        private const int Rate = 60;
        private const float Frame = 1f / Rate;
        /// <summary>Frames left out at the start of a stretch: pulling away is judged on its own.</summary>
        private const int Settle = 45;

        [TearDown]
        public void TearDown()
        {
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
            /// <summary>Changes between rising and falling per second.</summary>
            public float Flips;
            /// <summary>Largest acceleration while pulling away (m/s²).</summary>
            public float Start;
            public float Distance;

            public override string ToString()
            {
                var c = CultureInfo.InvariantCulture;
                return string.Format(c, "up {0:0.0}/{1:0.0} m/s² · side {2:0.0}/{3:0.0} m/s² · turn {4:0}/{5:0} °/s² · flips {6:0.0}/s · start {7:0.0} m/s² · {8:0.0} m",
                    UpRms, UpMax, SideRms, SideMax, TurnRms, TurnMax, Flips, Start, Distance);
            }
        }

        /// <summary>
        /// Measures poses taken every <paramref name="frame"/> seconds about a planet at <paramref name="centre"/>; the
        /// first <paramref name="settle"/> frames only count for <see cref="Ride.Start"/>.
        /// </summary>
        internal static Ride Measure(Vector3[] positions, Quaternion[] rotations, int count, Vector3 centre, float frame, int settle)
        {
            var ride = new Ride();
            double up2 = 0, side2 = 0, turn2 = 0;
            int samples = 0, turns = 0, flips = 0;
            float lastRise = 0;
            Vector3 lastSpin = Vector3.zero;
            bool spinSet = false;
            for (int i = 1; i < count - 1; i++)
            {
                Vector3 acceleration = (positions[i + 1] - 2 * positions[i] + positions[i - 1]) / (frame * frame);
                Vector3 up = (positions[i] - centre).normalized;
                float along = Vector3.Dot(acceleration, up);
                float across = (acceleration - up * along).magnitude;
                (Quaternion.Inverse(rotations[i - 1]) * rotations[i]).ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180) angle -= 360;
                Vector3 spin = float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle / frame);
                if (i < settle)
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
                if (spinSet)
                {
                    float turn = (spin - lastSpin).magnitude / frame;
                    turn2 += turn * turn;
                    ride.TurnMax = Mathf.Max(ride.TurnMax, turn);
                    turns++;
                }
                lastSpin = spin;
                spinSet = true;
                float rise = Vector3.Dot(positions[i] - positions[i - 1], up) / frame;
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
                ride.Flips = flips / (samples * frame);
            }
            if (turns > 0) ride.TurnRms = Mathf.Sqrt((float)(turn2 / turns));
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

        [UnityTest, Timeout(240000)]
        public IEnumerator Smo01_TheRideIsSmooth([Values(VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.DriftCollector,
            VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler)] VehicleKind kind)
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Board(game, kind);
            var miner = game.Miner;
            var body = miner.Vehicles.Body(kind);
            var camera = miner.GetComponentInChildren<Camera>().transform;
            Vector3 centre = miner.Planet.transform.position;
            // Tracks steer with A / D; hover vehicles and the walker turn to the view.
            bool heavy = VehicleBay.Spec(kind).Heavy && kind != VehicleKind.CrystalCrawler;
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return new WaitForSeconds(.5f);
            // Away from the cannon and what stands round it: every vehicle gets open ground for its stretch.
            Vector3 Away()
            {
                Vector3 up = (body.position - centre).normalized;
                return Vector3.ProjectOnPlane(body.position - miner.Elevator.transform.position, up).normalized;
            }
            float Off() => Vector3.SignedAngle(Vector3.ProjectOnPlane(body.forward, (body.position - centre).normalized), Away(), (body.position - centre).normalized);
            for (int i = 0; i < 600 && Mathf.Abs(Off()) > 4; i++)
            {
                if (heavy) game.Hold(Off() > 0 ? Key.D : Key.A);
                else InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(Mathf.Clamp(Off() / .12f, -30, 30), 0) });
                yield return null;
            }
            game.Release();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            Assert.Less(Mathf.Abs(Off()), 8, "turned away from the cannon");
            yield return new WaitForSeconds(1);

            const int straight = 6 * Rate, turning = 4 * Rate;
            var eye = new Vector3[straight + turning];
            var eyeTurn = new Quaternion[straight + turning];
            var hull = new Vector3[straight + turning];
            var hullTurn = new Quaternion[straight + turning];
            Time.captureFramerate = Rate;
            try
            {
                // Straight ahead from a standstill, then on in a curve (tracks and legs steer with D, hover vehicles follow the view).
                game.Hold(Key.W);
                for (int i = 0; i < straight; i++)
                {
                    yield return null;
                    eye[i] = camera.position;
                    eyeTurn[i] = camera.rotation;
                    hull[i] = body.position;
                    hullTurn[i] = body.rotation;
                }
                if (heavy) game.Hold(Key.W, Key.D);
                for (int i = straight; i < straight + turning; i++)
                {
                    if (!heavy) InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(5, 0) });
                    yield return null;
                    eye[i] = camera.position;
                    eyeTurn[i] = camera.rotation;
                    hull[i] = body.position;
                    hullTurn[i] = body.rotation;
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                game.Release();
                InputSystem.RemoveDevice(mouse);
            }
            yield return null;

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
    }
}
