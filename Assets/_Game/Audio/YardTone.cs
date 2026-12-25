using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>What a container in the ring of the cannon just did.</summary>
    public enum ContainerCue
    {
        None = 0,
        /// <summary>The stage asks for it: it unlocks.</summary>
        Opened = 1,
        /// <summary>It has all it needs: it is sealed.</summary>
        Filled = 2
    }

    /// <summary>
    /// The pure rules of the yard round the cannon: what a container's change of state means, how its filling rises, how the
    /// sinking platform sounds, and when a moment of a timeline was passed.
    /// </summary>
    public static class YardTone
    {
        /// <summary>Distance (m) up to which a filling container is heard.</summary>
        public const float FillReach = 40;
        /// <summary>A container still counts as filling this long after the last load arrived (s): beams deliver in packets.</summary>
        public const float FillHold = 1.2f;

        /// <summary>
        /// What a change of state is heard as. With the loader free a full container leaves the filling state for its lift in
        /// the same step, so every way out of filling but the one to nothing is a full container.
        /// </summary>
        public static ContainerCue Cue(CapsuleState before, CapsuleState now)
        {
            if (before == now) return ContainerCue.None;
            if (now == CapsuleState.Filling) return ContainerCue.Opened;
            return before == CapsuleState.Filling && now != CapsuleState.None ? ContainerCue.Filled : ContainerCue.None;
        }

        /// <summary>The flow into a container rises as it fills up (share 0 … 1).</summary>
        public static float FillPitch(float share) => Mathf.Lerp(.88f, 1.18f, Mathf.Clamp01(share));

        /// <summary>Level of the sinking platform by its speed as a share of full speed.</summary>
        public static float SinkLevel(float share) => Mathf.Sqrt(Mathf.Clamp01(share));

        /// <summary>Pitch of the sinking platform by its speed as a share of full speed.</summary>
        public static float SinkPitch(float share) => Mathf.Lerp(.6f, 1, Mathf.Clamp01(share));

        /// <summary>A moment of a timeline lies between the last frame and this one.</summary>
        public static bool Crossed(float before, float now, float at) => before < at && now >= at;
    }
}
