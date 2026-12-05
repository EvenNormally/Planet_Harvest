using NUnit.Framework;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Side dash and thrusters as pure rules: distances, charges, tangential direction, climb height.</summary>
    public class MovementBoostTests
    {
        private const float Dt = .02f;

        /// <summary>Runs one dash from a press until it ends and returns the covered distance.</summary>
        private static float DashDistance(ref DashState dash, int level, float dt, bool grounded = true)
        {
            float distance = 0;
            Vector3 velocity = dash.Step(dt, true, grounded, level, Vector3.forward);
            for (int i = 0; i < 1000 && velocity.sqrMagnitude > 0; i++)
            {
                distance += velocity.magnitude * dt;
                velocity = dash.Step(dt, false, grounded, level, Vector3.zero);
            }
            return distance;
        }

        /// <summary>Steps without a press for the given time.</summary>
        private static void Wait(ref DashState dash, int level, float seconds, bool grounded = true)
        {
            for (float t = 0; t < seconds; t += Dt) dash.Step(Dt, false, grounded, level, Vector3.zero);
        }

        [TestCase(1, 4f, .02f)]
        [TestCase(2, 5f, .02f)]
        [TestCase(3, 6f, .02f)]
        [TestCase(3, 6f, 1f / 60)]
        [TestCase(1, 4f, .05f)]
        public void DashCoversItsDistance(int level, float metres, float dt)
        {
            var dash = new DashState();
            Assert.AreEqual(metres, DashDistance(ref dash, level, dt), .1f);
            Assert.AreEqual(metres, MovementBoost.DashDistance(level), 1e-5f);
            Assert.IsFalse(dash.Active);
        }

        [Test]
        public void DashChargesAndCooldownPerLevel()
        {
            // Stage 1: one charge, 2.5 s.
            var one = new DashState();
            Assert.AreEqual(1, one.Charges(1));
            Assert.Greater(DashDistance(ref one, 1, Dt), 3.9f);
            Assert.AreEqual(0, one.Charges(1));
            Wait(ref one, 1, 2.0f);
            Assert.AreEqual(0, DashDistance(ref one, 1, Dt), "still cooling down after 2.2 s");
            Wait(ref one, 1, .4f);
            Assert.Greater(DashDistance(ref one, 1, Dt), 3.9f, "ready again after 2.5 s");

            // Stage 2: two charges back to back, 1.8 s each.
            var two = new DashState();
            Assert.AreEqual(2, two.Charges(2));
            Assert.Greater(DashDistance(ref two, 2, Dt), 4.9f);
            Assert.Greater(DashDistance(ref two, 2, Dt), 4.9f, "second charge");
            Assert.AreEqual(0, DashDistance(ref two, 2, Dt), "both charges spent");
            Wait(ref two, 2, 1.5f);
            Assert.AreEqual(1, two.Charges(2), "one charge back after 1.8 s");
            Wait(ref two, 2, 1.9f);
            Assert.AreEqual(2, two.Charges(2));
            Assert.AreEqual(1f, two.RechargeShare(2));

            // Stage 3: 1.2 s.
            var three = new DashState();
            DashDistance(ref three, 3, Dt);
            DashDistance(ref three, 3, Dt);
            Wait(ref three, 3, 1.0f);
            Assert.AreEqual(1, three.Charges(3));
        }

        [Test]
        public void StageOneDashesOnlyOnTheGroundStageTwoOnceInTheAir()
        {
            var ground = new DashState();
            Assert.AreEqual(0, DashDistance(ref ground, 1, Dt, false), "stage 1: ground only");
            Assert.Greater(DashDistance(ref ground, 1, Dt, true), 3.9f);

            var air = new DashState();
            Assert.Greater(DashDistance(ref air, 2, Dt, false), 4.9f, "stage 2: one dash in the air");
            Assert.AreEqual(1, air.Charges(2));
            Assert.AreEqual(0, DashDistance(ref air, 2, Dt, false), "only once per stay in the air");
            air.Step(Dt, false, true, 2, Vector3.zero); // landing
            Assert.Greater(DashDistance(ref air, 2, Dt, false), 4.9f, "landing allows the next air dash");
        }

        [Test]
        public void NoDashWithoutTheSkill()
        {
            var dash = new DashState();
            Assert.AreEqual(Vector3.zero, dash.Step(Dt, true, true, 0, Vector3.forward));
            Assert.AreEqual(0, dash.Charges(0));
        }

        private static readonly Vector3[] Ups =
        {
            Vector3.up, Vector3.down, Vector3.right, Vector3.back, new Vector3(1, 1, 1).normalized, new Vector3(-.3f, -.9f, .3f).normalized
        };

        [Test]
        public void Dash_DirectionIsTangential()
        {
            for (int i = 0; i < Ups.Length; i++)
            {
                Vector3 up = Ups[i];
                // View only (no movement input), looking slightly up.
                Vector3 look = (Vector3.Cross(up, new Vector3(.2f, .7f, .1f)).normalized + up * .4f).normalized;
                Vector3 viewDash = MovementBoost.DashDirection(up, Vector3.zero, look, Vector3.zero);
                Assert.AreEqual(0, Vector3.Dot(viewDash, up), 1e-4f, $"up {up}: view dash");
                Assert.AreEqual(1, viewDash.magnitude, 1e-4f);
                Assert.Greater(Vector3.Dot(viewDash, look), 0, "follows the view");
                // Movement input wins over the view.
                Vector3 wish = Vector3.Cross(look, up).normalized;
                Vector3 moveDash = MovementBoost.DashDirection(up, wish + up * .3f, look, Vector3.zero);
                Assert.AreEqual(0, Vector3.Dot(moveDash, up), 1e-4f, $"up {up}: input dash");
                Assert.AreEqual(1, Vector3.Dot(moveDash, wish), 1e-3f);
                // Looking straight along up (or down) falls back to the body forward, never along up.
                Vector3 fallback = Vector3.Cross(up, wish).normalized;
                Vector3 straight = MovementBoost.DashDirection(up, Vector3.zero, -up, fallback);
                Assert.AreEqual(0, Vector3.Dot(straight, up), 1e-4f, $"up {up}: straight view");
                Assert.AreEqual(1, Vector3.Dot(straight, fallback), 1e-3f);
                Vector3 nothing = MovementBoost.DashDirection(up, Vector3.zero, up, up);
                Assert.AreEqual(0, Vector3.Dot(nothing, up), 1e-4f);
                Assert.AreEqual(1, nothing.magnitude, 1e-4f);
            }
        }

        /// <summary>
        /// Radial 1D flight: jump at 6 m/s against g = 12, jump held all the time (the thrusters fire after the hold
        /// delay). Returns the highest point above the take-off.
        /// </summary>
        private static float ThrustApex(int level, float dt)
        {
            const float gravity = 12, jump = 6;
            var thrust = new ThrustState();
            float velocity = jump, height = 0, apex = 0;
            for (int i = 0; i < 20 / dt; i++)
            {
                float acceleration = thrust.Step(dt, true, false, false, level, velocity, gravity);
                Assert.LessOrEqual(acceleration, MovementBoost.ThrustMaxAcceleration + 1e-4f);
                velocity += (acceleration - gravity) * dt;
                height += velocity * dt;
                apex = Mathf.Max(apex, height);
                if (height < 0) break;
            }
            return apex;
        }

        [TestCase(1, 5.0f)]
        [TestCase(2, 9.8f)]
        [TestCase(3, 17f)]
        public void Thrust_MaxHeightPerLevel(int level, float expected)
        {
            float apex = ThrustApex(level, .01f);
            Assert.AreEqual(expected, apex, expected * .05f, $"stage {level}: {apex:F2} m");
            Assert.AreEqual(expected, ThrustApex(level, .02f), expected * .05f, "physics step 0.02 s");
            Assert.Less(ThrustApex(0, .01f), 1.6f, "without thrusters only the jump (1.5 m)");
        }

        [Test]
        public void NoThrustInWaterOnASeatOrAfterATap()
        {
            var blocked = new ThrustState();
            for (int i = 0; i < 100; i++)
                Assert.AreEqual(0, blocked.Step(Dt, true, false, true, 3, 0, 12), "water / seat / build mode");
            Assert.IsFalse(blocked.Firing);
            Assert.AreEqual(1f, blocked.FuelShare(3));

            var tap = new ThrustState();
            for (int i = 0; i < 5; i++) Assert.AreEqual(0, tap.Step(Dt, true, false, false, 3, 0, 12), "a tap is a jump");
            for (int i = 0; i < 50; i++) Assert.AreEqual(0, tap.Step(Dt, false, false, false, 3, 0, 12));

            var ground = new ThrustState();
            for (int i = 0; i < 50; i++) Assert.AreEqual(0, ground.Step(Dt, true, true, false, 3, 0, 12), "never on the ground");
        }

        [Test]
        public void FuelEmptiesInTheAirAndRefillsOnTheGround()
        {
            var thrust = new ThrustState();
            for (int i = 0; i < 300; i++) thrust.Step(Dt, true, false, false, 1, 0, 12);
            Assert.AreEqual(0, thrust.FuelShare(1), 1e-4f, "1.2 s of fuel are spent");
            Assert.AreEqual(0, thrust.Step(Dt, true, false, false, 1, 0, 12), "an empty tank does not fire");
            for (float t = 0; t < 1.0f; t += Dt) thrust.Step(Dt, false, true, false, 1, 0, 12);
            Assert.AreEqual(.8f / 1.2f, thrust.FuelShare(1), .03f, "0.8 s of fuel per second on the ground");
            for (float t = 0; t < 1.0f; t += Dt) thrust.Step(Dt, false, true, false, 1, 0, 12);
            Assert.AreEqual(1, thrust.FuelShare(1), 1e-4f);
            // Falling fast: the thrusters brake with at most 30 m/s².
            var falling = new ThrustState();
            for (int i = 0; i < 10; i++) falling.Step(Dt, true, false, false, 3, 5, 12);
            Assert.AreEqual(MovementBoost.ThrustMaxAcceleration, falling.Step(Dt, true, false, false, 3, -20, 12), 1e-4f);
            Assert.IsTrue(falling.Firing);
        }
    }
}
