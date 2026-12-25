using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Vehicles;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>What is heard of a vehicle's body: struts, landings, bumps, a full hold, moving workshop machines (pure).</summary>
    public sealed class VehicleWatchTests
    {
        private const float Frame = 1 / 60f;

        // ------------------------------------------------------------------ struts

        private static float Push(ThumpWatch watch, float[] travel, float to, float seconds)
        {
            float hardest = 0, from = travel[0];
            int frames = Mathf.Max(1, Mathf.RoundToInt(seconds / Frame));
            // Two frames at rest: the knock comes when the push has ended.
            for (int i = 1; i <= frames + 2; i++)
            {
                travel[0] = Mathf.Lerp(from, to, i / (float)frames);
                hardest = Mathf.Max(hardest, watch.Step(travel, travel.Length, Frame));
            }
            return hardest;
        }

        [Test]
        public void AStrutKnocksWhenItIsPushedInFast()
        {
            var watch = new ThumpWatch();
            var travel = new float[4];
            Assert.AreEqual(0, watch.Step(travel, 4, Frame), "the first look only notes the travel");
            Assert.AreEqual(0, Push(watch, travel, .9f, 1), "slowly over a hill");
            Push(watch, travel, 0, 1);
            float soft = Push(watch, travel, .6f, .05f);
            Assert.Greater(soft, 0);
            Push(watch, travel, -.2f, 3);
            Assert.Greater(Push(watch, travel, 1, .05f), soft, "harder is louder");
        }

        [Test]
        public void AStrutThatFallsOutIsSilent()
        {
            var watch = new ThumpWatch();
            var travel = new[] { .8f };
            watch.Step(travel, 1, Frame);
            Assert.AreEqual(0, Push(watch, travel, -1, .03f));
        }

        [Test]
        public void RoughGroundDoesNotDrum()
        {
            var watch = new ThumpWatch();
            var travel = new float[1];
            watch.Step(travel, 1, Frame);
            int knocks = 0;
            for (int i = 0; i < 600; i++)
            {
                travel[0] = i / 6 % 2 == 0 ? .7f : 0;
                if (watch.Step(travel, 1, Frame) > 0) knocks++;
            }
            Assert.That(knocks, Is.InRange(1, 28), "in ten seconds");
        }

        [Test]
        public void AResetStrutDoesNotKnock()
        {
            var watch = new ThumpWatch();
            var travel = new float[1];
            watch.Step(travel, 1, Frame);
            watch.Reset();
            travel[0] = 1;
            Assert.AreEqual(0, watch.Step(travel, 1, Frame));
        }

        // ------------------------------------------------------------------ landing

        private static float Fall(ref FallWatch watch, float gravity, float seconds, float most = 1000)
        {
            float landed = 0, sink = 0;
            for (float t = 0; t < seconds; t += Frame)
            {
                sink = Mathf.Min(most, sink + gravity * Frame);
                landed += watch.Step(sink, Frame);
            }
            return landed;
        }

        [Test]
        public void AFallEndsWithALanding()
        {
            var watch = new FallWatch();
            Assert.AreEqual(0, Fall(ref watch, 9.81f, 1), "in the air");
            float speed = watch.Step(.5f, Frame);
            Assert.AreEqual(9.8f, speed, .3f);
            Assert.AreEqual(0, watch.Step(0, Frame), "only once");
            Assert.Greater(FallWatch.Volume(12), FallWatch.Volume(5));
            Assert.AreEqual(0, FallWatch.Volume(3));
        }

        [Test]
        public void ALongFallAtItsTopSpeedLandsAsWell()
        {
            var watch = new FallWatch();
            Fall(ref watch, 9.81f, 4, 14);
            Assert.AreEqual(14, watch.Step(0, Frame), .1f);
        }

        [Test]
        public void ALandingOnSpringsCounts()
        {
            var watch = new FallWatch();
            Fall(ref watch, 9.81f, .8f);
            float landed = 0, sink = 7.8f;
            for (int i = 0; i < 30; i++)
            {
                sink *= Mathf.Exp(-Frame / .1f);
                landed = Mathf.Max(landed, watch.Step(sink, Frame));
            }
            Assert.Greater(landed, 6);
        }

        [Test]
        public void ASlopeIsNoFall()
        {
            var watch = new FallWatch();
            float landed = 0;
            for (int i = 0; i < 120; i++) landed += watch.Step(7, Frame);
            Assert.AreEqual(0, landed + watch.Step(0, Frame));
        }

        [Test]
        public void AHopAndAGentleDescentAreSilent()
        {
            var hop = new FallWatch();
            Fall(ref hop, 9.81f, .3f);
            Assert.AreEqual(0, hop.Step(0, Frame));

            var thrusters = new FallWatch();
            Fall(ref thrusters, 9.81f, .8f);
            float landed = 0;
            for (float sink = 7.8f; sink > 0; sink -= 4 * Frame) landed += thrusters.Step(sink, Frame);
            Assert.AreEqual(0, landed);
        }

        // ------------------------------------------------------------------ bumps

        [TestCase(VehicleKind.HoverBike, 14f)]
        [TestCase(VehicleKind.HoverHauler, 9f)]
        [TestCase(VehicleKind.DriftCollector, 11f)]
        public void OnlyAnObstacleStopsAVehicleFasterThanItsBrakes(VehicleKind kind, float speed)
        {
            float brake = VehicleBay.Handling(kind), least = ImpactWatch.Least(brake);
            var watch = new ImpactWatch();
            float bump = 0;
            for (int i = 0; i < 60; i++) bump += watch.Step(speed, brake, least, Frame);
            for (float now = speed; now > 0; now -= brake * Frame) bump += watch.Step(now, brake, least, Frame);
            for (int i = 0; i < 60; i++) bump += watch.Step(0, brake, least, Frame);
            Assert.AreEqual(0, bump, "braking");

            for (int i = 0; i < 60; i++) bump += watch.Step(speed, brake, least, Frame);
            Assert.AreEqual(0, bump, "pulling away");
            int bumps = 0;
            for (int i = 0; i < 60; i++)
                if (watch.Step(0, brake, least, Frame) > 0) bumps++;
            Assert.AreEqual(1, bumps, "against a rock");
        }

        // ------------------------------------------------------------------ hold

        [Test]
        public void AHoldTellsOnceThatItIsFull()
        {
            var watch = new FullWatch();
            Assert.IsFalse(watch.Step(false, .9f, 1));
            Assert.IsTrue(watch.Step(true, 1, 1));
            Assert.IsFalse(watch.Step(true, 1, 1));
            Assert.IsFalse(watch.Step(false, .98f, 1), "still at the brim");
            Assert.IsFalse(watch.Step(true, 1, 10));
            Assert.IsFalse(watch.Step(false, .2f, 1), "emptied");
            Assert.IsTrue(watch.Step(true, 1, 1));
        }

        [Test]
        public void AHoldThatWasFullBeforeIsSilent()
        {
            var watch = new FullWatch();
            Assert.IsFalse(watch.Step(true, 1, 1));
            Assert.IsFalse(watch.Step(true, 1, 1));
        }

        // ------------------------------------------------------------------ workshop machines

        [Test]
        public void AMachineIsHeardWhileItMoves()
        {
            var watch = new RateWatch();
            watch.Step(5, 1, .5f, Frame);
            Assert.AreEqual(0, watch.Level, "the first look only notes the place");
            float place = 5;
            for (int i = 0; i < 60; i++) watch.Step(place += .5f * Frame, 1, .5f, Frame);
            Assert.AreEqual(.5f, watch.Rate, .02f);
            Assert.Greater(watch.Level, .5f);
            for (int i = 0; i < 60; i++) watch.Step(place, 1, .5f, Frame);
            Assert.AreEqual(0, watch.Level);
            watch.Step(place + 3, 1, .5f, Frame);
            Assert.AreEqual(0, watch.Level, "a jump is no movement");
        }

        /// <summary>The arms of the bay reach out and leave for every load, the drones outside only for the seams of what they carry.</summary>
        [TestCase(VehicleKind.HoverBike, "Assets/_Game/Art/Models/Vehicles/HoverBike.fbx")]
        [TestCase(VehicleKind.GiantDrill, "Assets/_Game/Art/Models/Vehicles/DrillTank.fbx")]
        public void TheArmsMoveOnWithTheAssembly(VehicleKind kind, string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            var holder = new GameObject("Bausatz " + kind);
            try
            {
                var model = Object.Instantiate(asset, holder.transform).transform;
                var parts = AssemblyParts.Read(model, holder.transform, VehicleMotions.Of(kind), out _);
                var spec = VehicleBay.Spec(kind);
                bool bay = VehicleOrders.BuiltInBay(kind);
                var plan = new AssemblyPlan(parts, bay ? AssemblySite.InBay() : AssemblySite.Outside(spec.Footprint, spec.Size,
                    AssemblyPhases.DroneCount(spec.Footprint), VehicleOrders.AssemblyDuration(kind), AssemblySite.DefaultSource(spec.Footprint)));
                int before = plan.ArmMoves(0);
                Assert.AreEqual(0, before);
                for (int i = 1; i <= 2000; i++)
                {
                    int moves = plan.ArmMoves(i / 2000f);
                    Assert.GreaterOrEqual(moves, before, "never back");
                    before = moves;
                }
                if (bay) Assert.AreEqual(2 * plan.Loads, before);
                else Assert.That(before, Is.InRange(1, plan.Loads));
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void HeavierSoundsLouderAndDeeper()
        {
            Assert.Greater(VehicleWeight.Of(VehicleKind.BucketWheel), VehicleWeight.Of(VehicleKind.HoverBike));
            Assert.Less(VehicleWeight.Pitch(VehicleKind.BucketWheel), VehicleWeight.Pitch(VehicleKind.HoverBike));
        }
    }
}
