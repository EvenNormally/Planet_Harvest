using UnityEngine;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// Climbing rock by hand (#570), from the first minute and without any skill, fuel or limit: the way out of a pit one
    /// dug oneself with a full backpack. Walk against a rock face and hold jump; release to let go. Pure rules without
    /// physics: <see cref="RadialPlayer"/> probes the rock and applies the velocity along the up of its gravity provider.
    /// </summary>
    public static class WallClimb
    {
        /// <summary>Climb rate (m/s): slower than the weakest thrusters, so these stay worth buying.</summary>
        public const float Rate = 2;
        /// <summary>Speed sideways and along a ceiling (m/s), and the pull that keeps the body at the rock (m/s).</summary>
        public const float SideSpeed = 1.5f, Pull = .8f;
        /// <summary>Change of the velocity (m/s²): a fall is caught within a moment, not at once.</summary>
        public const float Acceleration = 45;
        /// <summary>The rock may be this far from the body (m).</summary>
        public const float Reach = .5f;
        /// <summary>Share of the input that must point at the rock to take hold.</summary>
        public const float Intent = .3f;
        /// <summary>
        /// Rock is a face up to this upward part of its normal: ground one can stand on is walked, not climbed. A climber
        /// already holding on also accepts the rounded edge at the top, until the feet are over it.
        /// </summary>
        public const float SteepUp = .5f, EdgeUp = .85f;
        /// <summary>Rock overhead counts as a ceiling from this downward part of its normal.</summary>
        public const float CeilingDown = .3f;
        /// <summary>Metres climbed from one grip to the next (sound): half a cycle of the clip Climb (16 frames at 24 a second).</summary>
        public const float GripWay = Rate * 8 / 24;

        /// <summary>Can rock with this normal be climbed?</summary>
        public static bool IsFace(Vector3 normal, Vector3 up, bool holding) => Vector3.Dot(normal, up) < (holding ? EdgeUp : SteepUp);

        /// <summary>Does the input ask to take hold of the rock in the direction <paramref name="toward"/>?</summary>
        public static bool Wants(Vector3 wish, Vector3 toward) => Vector3.Dot(wish, toward) > Intent;

        /// <summary>
        /// A climber is quicker than this only while a jump still carries upwards: taking hold then would shorten it.
        /// </summary>
        public static bool MayGrip(float rising) => rising <= Rate + .5f;

        /// <summary>
        /// Velocity (m/s, relative to the ground) of a climber. <paramref name="toward"/>: unit direction to the rock face,
        /// tangential; <paramref name="wish"/>: tangential movement input, at most 1 long. Under a ceiling the climber
        /// follows the rock: going on towards the face leads outwards round the overhang, any other input steers freely.
        /// </summary>
        public static Vector3 Velocity(Vector3 up, Vector3 toward, Vector3 wish, bool ceiling)
        {
            float along = Vector3.Dot(wish, toward);
            Vector3 side = wish - toward * along;
            if (!ceiling) return up * Rate + toward * Pull + side * SideSpeed;
            Vector3 way = wish.sqrMagnitude < .01f ? -toward : along > Intent ? side - toward * along : wish;
            return up * Pull + way * SideSpeed;
        }
    }
}
