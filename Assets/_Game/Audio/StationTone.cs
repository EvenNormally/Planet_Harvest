using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The pure rules of how the space station sounds: when a desk wakes before the player, how fast the arms of the upgrade
    /// room sound, and when a crew member was moved by a teleporter instead of walking.
    /// </summary>
    public static class StationTone
    {
        /// <summary>A desk wakes within this distance (m) and rests again beyond the second one: no chirping on the edge.</summary>
        public const float WakeWithin = 2.6f, RestBeyond = 3.8f;
        /// <summary>A step longer than this in one frame (m) is a jump, and how near to a pad it starts or ends (m).</summary>
        public const float JumpStep = 12, PadReach = 5;
        /// <summary>Seconds the sound of the arms takes at pitch 1.</summary>
        public const float ArmSeconds = 1.05f;

        /// <summary>
        /// The desk that is awake: <paramref name="awake"/> as long as the player is near it, else the nearest one in reach,
        /// -1 for none. Distances in metres, to the desk awake now and to the nearest.
        /// </summary>
        public static int Desk(int awake, float awakeDistance, int nearest, float nearestDistance)
        {
            if (nearest >= 0 && nearest != awake && nearestDistance <= WakeWithin && (awake < 0 || nearestDistance < awakeDistance)) return nearest;
            return awake >= 0 && awakeDistance <= RestBeyond ? awake : -1;
        }

        /// <summary>Pitch of the arms by how long their way takes (s).</summary>
        public static float ArmPitch(float seconds) => seconds <= 0 ? 1 : Mathf.Clamp(ArmSeconds / seconds, .9f, 1.2f);

        /// <summary>A crew member jumped from or to the pad: one step no feet take, with an end at the pad.</summary>
        public static bool Jumped(Vector3 before, Vector3 now, Vector3 pad) =>
            (now - before).sqrMagnitude >= JumpStep * JumpStep &&
            ((before - pad).sqrMagnitude <= PadReach * PadReach || (now - pad).sqrMagnitude <= PadReach * PadReach);
    }
}
