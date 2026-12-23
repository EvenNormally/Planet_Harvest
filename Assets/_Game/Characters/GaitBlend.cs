using System;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>One locomotion clip: the ground speed its standing foot keeps still at (m/s, always positive) and its length.</summary>
    [Serializable]
    public struct GaitClip
    {
        public float speed, seconds;

        public GaitClip(float speed, float seconds)
        {
            this.speed = speed;
            this.seconds = seconds;
        }

        /// <summary>Metres per cycle (two steps).</summary>
        public float Stride => speed * seconds;
    }

    /// <summary>
    /// The locomotion clips of one miner, from Tools/Blender/charaktere/manifest (speeds) and the imported clips
    /// (lengths, they differ per build). Written into the prefab by Editor/CharacterAssetBuilder.
    /// </summary>
    [Serializable]
    public struct GaitSet
    {
        /// <summary>Length of the idle clip in seconds.</summary>
        public float idle;
        public GaitClip stroll, walk, run, back, strafe;

        public bool Valid => stroll.Stride > 0 && walk.Stride > 0 && run.Stride > 0 && back.Stride > 0 && strafe.Stride > 0;

        /// <summary>The agreed speeds (KIT_READY.md), used until a prefab carries its own set.</summary>
        public static GaitSet Contract => new GaitSet
        {
            idle = 10, stroll = new GaitClip(1.5f, 1), walk = new GaitClip(4, .583f), run = new GaitClip(7, .5f),
            back = new GaitClip(3, .667f), strafe = new GaitClip(3.5f, .583f)
        };
    }

    /// <summary>Point in the blend tree (m/s, right and ahead) and playback factor of the locomotion state.</summary>
    public readonly struct GaitState
    {
        public readonly float Forward, Side, Pace;

        public GaitState(float forward, float side, float pace)
        {
            Forward = forward;
            Side = side;
            Pace = pace;
        }
    }

    /// <summary>
    /// Turns a real walking speed into the blend tree point and the playback speed at which the feet do not slide. The
    /// tree holds every clip at its own ground speed; the factor is the real speed divided by the speed of the mixed
    /// cycle (mixed stride over mixed length, because the tree keeps all clips in phase). Idle is ten seconds long, so
    /// mixing it into a walk turns the walk into slow motion: it only blends in below <see cref="IdleBelow"/>.
    /// Pure logic without allocations. Straight ahead, back and sideways the mix is exact; on diagonals the share of
    /// the side step follows the angle, which is close to what the tree does.
    /// </summary>
    public static class GaitBlend
    {
        public const float IdleBelow = .3f, MinPace = .6f, MaxPace = 1.4f;
        private const float Still = .01f;
        /// <summary>Climb per metre ahead that still counts as walking on a slope (about 50 degrees).</summary>
        private const float SteepestWalk = 1.2f;
        private const float RiseSpeed = 1.6f, FallSpeed = 2.2f;

        public static GaitState Evaluate(float forward, float side, in GaitSet set)
        {
            float speed = Mathf.Sqrt(forward * forward + side * side);
            if (speed < Still) return new GaitState(0, 0, 1);
            // 0 = straight ahead, 1 = sideways, 2 = straight back
            float angle = Mathf.Atan2(Mathf.Abs(side), forward) / (Mathf.PI * .5f);
            float across = angle <= 1 ? angle : 2 - angle;
            GaitClip low = set.back, high = set.back;
            float t = 0;
            if (angle <= 1)
            {
                bool fast = speed > set.walk.speed;
                low = fast ? set.walk : set.stroll;
                high = fast ? set.run : set.walk;
                t = Mathf.InverseLerp(low.speed, high.speed, speed);
            }
            float moving = Mathf.Clamp01(speed / IdleBelow);
            float level = Mathf.Lerp(Mathf.Lerp(low.speed, high.speed, t), set.strafe.speed, across) * moving;

            // ground covered per cycle of the mix: crossed strides add as vectors, so a diagonal covers less
            float along = Mathf.Lerp(low.Stride, high.Stride, t) * (1 - across), aside = set.strafe.Stride * across;
            float stride = Mathf.Sqrt(along * along + aside * aside) * moving;
            float seconds = Mathf.Lerp(set.idle, Mathf.Lerp(Mathf.Lerp(low.seconds, high.seconds, t), set.strafe.seconds, across), moving);
            float pace = stride > 1e-5f ? Mathf.Clamp(speed * seconds / stride, MinPace, MaxPace) : 1;
            float scale = level / speed;
            return new GaitState(forward * scale, side * scale, Mathf.Lerp(1, pace, moving));
        }

        /// <summary>
        /// Guesses from a measured velocity whether a body is in the air, for poses that carry no ground contact. Climbing
        /// or descending counts as walking while it fits the speed over ground; <paramref name="usual"/> is the body's
        /// recent total speed (a jump adds its lift to it, a slope only redirects it).
        /// </summary>
        public static bool LooksAirborne(float vertical, float level, float usual)
        {
            if (!PastWalking(vertical)) return false;
            float v = Mathf.Abs(vertical);
            if (v > level * SteepestWalk) return true;
            return Mathf.Sqrt(v * v + level * level) > Mathf.Max(usual, 4) * 1.15f;
        }

        /// <summary>Rises or sinks faster than a walk over uneven ground does.</summary>
        public static bool PastWalking(float vertical) => vertical > RiseSpeed || vertical < -FallSpeed;
    }
}
