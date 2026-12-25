using PlanetHarvest.Characters;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The rules of a miner's feet: which sound the ground gives, how far one step reaches at a speed, how loud it is, and
    /// what a touchdown sounds like. Pure rules without Unity objects.
    /// </summary>
    public static class StepSound
    {
        /// <summary>
        /// Share of a gait cycle (<see cref="GaitClip.Stride"/>, two steps) between two steps. The figures of the crew are
        /// heard as they are seen, two steps per cycle. The own miner is not seen: longer strides keep walk and sprint calm.
        /// </summary>
        public const float CrewShare = .5f, OwnShare = .65f;
        /// <summary>Never more steps in a second, whatever the skills add to the speed.</summary>
        public const float MostPerSecond = 4;
        /// <summary>Slower than this (m/s) nobody walks: pushed along, sliding out.</summary>
        public const float WalksFrom = .6f;
        /// <summary>Water over the sole (m) from which a step splashes.</summary>
        public const float WadeDepth = .04f;
        /// <summary>Touchdown (m/s): quieter than a step below the first, a hard landing from the second, loudest at the third.</summary>
        public const float LandFrom = 2.2f, HardFrom = 11, HardFull = 20;

        private static readonly GaitSet Gait = GaitSet.Contract;

        /// <summary>Metres one step covers at a speed (m/s).</summary>
        public static float Metres(float speed, float share)
        {
            GaitClip low = Gait.stroll, high = Gait.walk;
            if (speed > Gait.walk.speed)
            {
                low = Gait.walk;
                high = Gait.run;
            }
            float stride = Mathf.Lerp(low.Stride, high.Stride, Mathf.InverseLerp(low.speed, high.speed, speed));
            return Mathf.Max(stride * share, speed / MostPerSecond);
        }

        /// <summary>1 = a walking step; softer at a stroll, a third louder at a run.</summary>
        public static float Volume(float speed) => speed <= Gait.walk.speed
            ? Mathf.Lerp(.7f, 1, Mathf.InverseLerp(Gait.stroll.speed, Gait.walk.speed, speed))
            : Mathf.Lerp(1, 1.3f, Mathf.InverseLerp(Gait.walk.speed, Gait.run.speed, speed));

        public static float Pitch(float speed) => Mathf.Lerp(1, 1.06f, Mathf.InverseLerp(Gait.walk.speed, Gait.run.speed, speed));

        /// <summary>The step on natural ground of a material; loose ground where the material is not known.</summary>
        public static SoundId On(MaterialId material)
        {
            switch (material)
            {
                case MaterialId.Stone: return SoundId.StepStone;
                case MaterialId.Soil: return SoundId.StepSoil;
                case MaterialId.IronOre:
                case MaterialId.CopperOre:
                case MaterialId.Gold:
                case MaterialId.Titanium:
                case MaterialId.AlienAlloy: return SoundId.StepOre;
                case MaterialId.Quartz:
                case MaterialId.Crystal:
                case MaterialId.CoreMaterial:
                case MaterialId.PlanetHeart: return SoundId.StepCrystal;
                case MaterialId.Biomass: return SoundId.StepBiomass;
                default: return SoundId.StepRegolith;
            }
        }

        /// <summary>What a touchdown sounds like, from the speed of the fall (m/s); None for a bump in the ground.</summary>
        public static SoundId Landing(float speed, out float volume)
        {
            volume = 0;
            if (speed < LandFrom) return SoundId.None;
            if (speed < HardFrom)
            {
                volume = Mathf.Lerp(.45f, 1, Mathf.InverseLerp(LandFrom, HardFrom, speed));
                return SoundId.LandSoft;
            }
            volume = Mathf.Lerp(.75f, 1, Mathf.InverseLerp(HardFrom, HardFull, speed));
            return SoundId.LandHard;
        }
    }

    /// <summary>
    /// When a walking miner sets a foot down: metres walked against the length of a step. The first step after standing
    /// comes after half a length; a touchdown is itself the first step (<see cref="Land"/>).
    /// </summary>
    public struct StepCadence
    {
        /// <summary>Standing longer than this (s) starts a new walk; a shorter stop keeps the rhythm.</summary>
        public const float StandSeconds = .12f;

        private float metres, still;
        private bool stood;

        /// <summary>One frame on the ground: metres covered since the last one, speed in m/s. True when a foot comes down.</summary>
        public bool Step(float walked, float speed, float share, float seconds)
        {
            if (speed < StepSound.WalksFrom)
            {
                still += seconds;
                if (still > StandSeconds) Stand();
                return false;
            }
            float length = StepSound.Metres(speed, share);
            if (stood) metres = length * .5f;
            stood = false;
            still = 0;
            metres += walked;
            if (metres < length) return false;
            // A long frame must not bring the next step at once.
            metres = Mathf.Min(metres - length, length * .5f);
            return true;
        }

        /// <summary>Both feet have just come down: the next step is a whole length away.</summary>
        public void Land()
        {
            metres = still = 0;
            stood = false;
        }

        /// <summary>Not walking (in the air, riding, swimming).</summary>
        public void Stand()
        {
            metres = 0;
            stood = true;
        }
    }

    /// <summary>A runner who stops dead slides a little: true once when a sprint ends within a moment.</summary>
    public struct SlideStop
    {
        /// <summary>From this speed (m/s) to this one within so many seconds.</summary>
        public const float RunsFrom = 5.5f, StandsBelow = 1, Within = .3f;

        private bool ran;
        private float since;

        public bool Step(float speed, bool grounded, float seconds)
        {
            if (!grounded)
            {
                ran = false;
                return false;
            }
            if (speed >= RunsFrom)
            {
                ran = true;
                since = 0;
                return false;
            }
            if (!ran) return false;
            since += seconds;
            if (since > Within)
            {
                ran = false;
                return false;
            }
            if (speed > StandsBelow) return false;
            ran = false;
            return true;
        }
    }
}
