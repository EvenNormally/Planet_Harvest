using UnityEngine;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// Values of the movement skills (side dash "move.dash", thrusters "move.thrust") and the tangential dash direction.
    /// Pure rules without physics: <see cref="DashState"/> and <see cref="ThrustState"/> turn input and stage into a
    /// velocity or an acceleration; <see cref="RadialPlayer"/> applies them along the radial up of its gravity provider.
    /// </summary>
    public static class MovementBoost
    {
        public const int MaxDashLevel = 3, MaxThrustLevel = 3;
        /// <summary>Every dash covers its distance in this time.</summary>
        public const float DashSeconds = .22f;
        /// <summary>Thrust acceleration limit (counteracting gravity included).</summary>
        public const float ThrustMaxAcceleration = 30;
        /// <summary>Jump must be held this long in the air before the thrusters fire; a tap stays a jump or air jump.</summary>
        public const float ThrustHoldDelay = .15f;

        // Index = stage (0 = not bought).
        private static readonly float[] DashDistances = { 0, 4, 5, 6 };
        private static readonly float[] DashCooldowns = { 0, 2.5f, 1.8f, 1.2f };
        private static readonly int[] DashChargeCounts = { 0, 1, 2, 2 };
        private static readonly int[] DashAirCounts = { 0, 0, 1, 1 };
        private static readonly float[] ThrustClimbRates = { 0, 3, 4, 5 };
        private static readonly float[] ThrustFuelSeconds = { 0, 1.2f, 2, 3 };
        private static readonly float[] ThrustRechargeRates = { 0, .8f, 1, 1.5f };

        private static int Dash(int level) => level <= 0 ? 0 : Mathf.Min(level, MaxDashLevel);
        private static int Thrust(int level) => level <= 0 ? 0 : Mathf.Min(level, MaxThrustLevel);

        /// <summary>Metres one dash covers.</summary>
        public static float DashDistance(int level) => DashDistances[Dash(level)];
        /// <summary>Dash speed in m/s (distance over <see cref="DashSeconds"/>).</summary>
        public static float DashSpeed(int level) => DashDistances[Dash(level)] / DashSeconds;
        /// <summary>Seconds until one spent charge is back.</summary>
        public static float DashCooldown(int level) => DashCooldowns[Dash(level)];
        public static int DashCharges(int level) => DashChargeCounts[Dash(level)];
        /// <summary>Dashes allowed per stay in the air (0 = ground only).</summary>
        public static int DashesInAir(int level) => DashAirCounts[Dash(level)];
        /// <summary>Climb rate in m/s the thrusters hold.</summary>
        public static float ThrustClimbRate(int level) => ThrustClimbRates[Thrust(level)];
        /// <summary>Fuel in seconds of firing.</summary>
        public static float ThrustFuel(int level) => ThrustFuelSeconds[Thrust(level)];
        /// <summary>Fuel seconds regained per second on the ground.</summary>
        public static float ThrustRecharge(int level) => ThrustRechargeRates[Thrust(level)];

        /// <summary>
        /// Unit dash direction in the tangent plane of <paramref name="up"/> (the radial up of the gravity provider, never
        /// world Y): the movement input if there is one, otherwise the view, otherwise <paramref name="fallback"/> (body
        /// forward); a view straight up or down falls through to the fallback. Zero only for a zero up.
        /// </summary>
        public static Vector3 DashDirection(Vector3 up, Vector3 wish, Vector3 look, Vector3 fallback)
        {
            if (up.sqrMagnitude < 1e-8f) return Vector3.zero;
            up = up.normalized;
            Vector3 direction = Vector3.ProjectOnPlane(wish, up);
            if (direction.sqrMagnitude < 1e-4f) direction = Vector3.ProjectOnPlane(look, up);
            if (direction.sqrMagnitude < 1e-4f) direction = Vector3.ProjectOnPlane(fallback, up);
            if (direction.sqrMagnitude < 1e-4f) direction = Vector3.Cross(up, Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward);
            return direction.normalized;
        }
    }

    /// <summary>
    /// Side dash of one player: charges, cooldown, one dash in the air from stage 2, and the running dash itself. The
    /// default value is "all charges ready". <see cref="Step"/> returns the tangential velocity of this physics step;
    /// over a whole dash the returned velocity × dt adds up to exactly <see cref="MovementBoost.DashDistance"/>.
    /// </summary>
    public struct DashState
    {
        private int used;
        private float recharge, remaining;
        private bool airDashUsed;
        private Vector3 direction;

        /// <summary>True while a dash runs (it still has time left after this step).</summary>
        public bool Active => remaining > 0;
        /// <summary>Dashes begun so far (only compared, never reset).</summary>
        public int Begun { get; private set; }
        /// <summary>Unit direction of the running or last dash.</summary>
        public Vector3 Direction => direction;
        /// <summary>Charges ready now.</summary>
        public int Charges(int level) => Mathf.Max(0, MovementBoost.DashCharges(level) - used);
        /// <summary>Progress of the charge being refilled (1 when all charges are ready).</summary>
        public float RechargeShare(int level)
        {
            float cooldown = MovementBoost.DashCooldown(level);
            return used <= 0 || cooldown <= 0 ? 1 : Mathf.Clamp01(recharge / cooldown);
        }

        /// <summary>Stops a running dash (teleport, water); charges stay spent.</summary>
        public void Cancel() => remaining = 0;

        /// <summary>
        /// One physics step. <paramref name="pressed"/>: a queued dash press (consumed); <paramref name="wanted"/>: the
        /// tangential direction at the press (<see cref="MovementBoost.DashDirection"/>). Returns the dash velocity of this
        /// step, zero when no dash runs.
        /// </summary>
        public Vector3 Step(float dt, bool pressed, bool grounded, int level, Vector3 wanted)
        {
            if (level <= 0)
            {
                used = 0;
                recharge = remaining = 0;
                airDashUsed = false;
                return Vector3.zero;
            }
            if (!(dt > 0)) return Vector3.zero;
            int max = MovementBoost.DashCharges(level);
            if (used > max) used = max;
            if (used > 0)
            {
                float cooldown = MovementBoost.DashCooldown(level);
                recharge += dt;
                while (used > 0 && recharge >= cooldown)
                {
                    used--;
                    recharge -= cooldown;
                }
                if (used == 0) recharge = 0;
            }
            if (grounded) airDashUsed = false;
            bool allowed = grounded || (MovementBoost.DashesInAir(level) > 0 && !airDashUsed);
            if (pressed && remaining <= 0 && used < max && allowed && wanted.sqrMagnitude > 1e-6f)
            {
                if (!grounded) airDashUsed = true;
                used++;
                Begun++;
                remaining = MovementBoost.DashSeconds;
                direction = wanted.normalized;
            }
            if (remaining <= 0) return Vector3.zero;
            // The last step may be partial: scale it so the whole dash covers exactly its distance.
            float share = Mathf.Min(dt, remaining) / dt;
            remaining -= dt;
            if (remaining < 0) remaining = 0;
            return direction * (MovementBoost.DashSpeed(level) * share);
        }
    }

    /// <summary>
    /// Thrusters of one player: hold jump in the air (after <see cref="MovementBoost.ThrustHoldDelay"/>) to climb at the
    /// stage's rate along the radial up until the fuel is spent; the fuel refills on the ground. No thrust while blocked
    /// (water, seat, build mode, menu). The default value is "tank full". <see cref="Step"/> returns the acceleration along
    /// up (m/s², gravity compensation included, at most <see cref="MovementBoost.ThrustMaxAcceleration"/>).
    /// </summary>
    public struct ThrustState
    {
        private float used, held;

        /// <summary>True if the last step fired.</summary>
        public bool Firing { get; private set; }

        /// <summary>Remaining fuel as a share 0 … 1 (HUD arc); 0 without the skill.</summary>
        public float FuelShare(int level)
        {
            float capacity = MovementBoost.ThrustFuel(level);
            return capacity <= 0 ? 0 : Mathf.Clamp01(1 - used / capacity);
        }

        /// <param name="radialSpeed">Velocity along up relative to the gravity frame (m/s, positive = rising).</param>
        /// <param name="gravity">Gravity strength (m/s², positive).</param>
        public float Step(float dt, bool hold, bool grounded, bool blocked, int level, float radialSpeed, float gravity)
        {
            Firing = false;
            if (level <= 0)
            {
                used = held = 0;
                return 0;
            }
            if (!(dt > 0)) return 0;
            float capacity = MovementBoost.ThrustFuel(level);
            if (used > capacity) used = capacity;
            held = hold ? held + dt : 0;
            if (grounded)
            {
                used = Mathf.Max(0, used - MovementBoost.ThrustRecharge(level) * dt);
                return 0;
            }
            if (blocked || !hold || held < MovementBoost.ThrustHoldDelay - 1e-4f || used >= capacity) return 0;
            float acceleration = Mathf.Clamp((MovementBoost.ThrustClimbRate(level) - radialSpeed) / dt + gravity,
                0, MovementBoost.ThrustMaxAcceleration);
            if (acceleration <= 0) return 0;
            // The last drop of fuel may cover only part of the step.
            float burn = Mathf.Min(dt, capacity - used);
            used += burn;
            Firing = true;
            return acceleration * (burn / dt);
        }
    }
}
