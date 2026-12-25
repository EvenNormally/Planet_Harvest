using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The pure rules of how the loader arm sounds: which stage of its way (<see cref="LoaderMotion"/>) has a sound of its
    /// own, and how loud and high its drive runs.
    /// </summary>
    public static class LoaderTone
    {
        /// <summary>Speed of the claw (m/s) at which the drive is at its loudest.</summary>
        public const float FullSpeed = 12;

        /// <summary>The sound a stage begins with, None for a stage that is only motion.</summary>
        public static SoundId CueOf(LoaderStage stage)
        {
            switch (stage)
            {
                case LoaderStage.Grip: return SoundId.LoaderGrip;
                case LoaderStage.Raise: return SoundId.LoaderLift;
                case LoaderStage.Release: return SoundId.LoaderDrop;
                default: return SoundId.None;
            }
        }

        /// <summary>
        /// The sound due now. <paramref name="furthest"/> is the memory of the caller: the latest stage of this way so far. A
        /// guest whose arm is set back a little by the host does not hear a stage twice.
        /// </summary>
        public static SoundId Reach(LoaderStage now, ref LoaderStage furthest)
        {
            if (now <= LoaderStage.Circle)
            {
                furthest = now;
                return SoundId.None;
            }
            if (now <= furthest) return SoundId.None;
            furthest = now;
            return CueOf(now);
        }

        /// <summary>Level of the drive by the speed of the claw: silent at rest, quickly there, full at <see cref="FullSpeed"/>.</summary>
        public static float DriveLevel(float metresPerSecond) => Mathf.Sqrt(Mathf.Clamp01((metresPerSecond - .05f) / FullSpeed));

        /// <summary>Pitch of the drive by the speed of the claw.</summary>
        public static float DrivePitch(float metresPerSecond) => Mathf.Lerp(.65f, 1.5f, Mathf.Clamp01(metresPerSecond / FullSpeed));
    }
}
