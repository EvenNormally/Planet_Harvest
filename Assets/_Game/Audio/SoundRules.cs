using System;

namespace PlanetHarvest.Audio
{
    /// <summary>The pure rules of playing sounds: which take, how loud over distance, when a play is skipped.</summary>
    public static class SoundRules
    {
        /// <summary>Loudness of the eight mix groups against each other (index = <see cref="SoundBus"/>).</summary>
        public static readonly float[] BusLevels = { .9f, 1, 1, 1, .85f, 1, 1, .8f };
        /// <summary>Whether a group stands still while the game is paused (index = <see cref="SoundBus"/>). The interface
        /// and the air of the place run on.</summary>
        public static readonly bool[] BusPauses = { false, true, true, true, true, true, true, false };
        /// <summary>Who keeps a real voice when Unity runs out (0 = first; index = <see cref="SoundBus"/>).</summary>
        public static readonly int[] BusPriority = { 0, 24, 48, 120, 160, 96, 32, 72 };

        /// <summary>Volume that brings a take of measured loudness to the target of its class (both dB), never above 1.</summary>
        public static float Gain(float target, float measured)
        {
            float gain = (float)Math.Pow(10, (target - measured) / 20);
            return gain > 1 ? 1 : gain;
        }

        /// <summary>
        /// The next take of <paramref name="count"/>: random, but never the one played last. <paramref name="seed"/> is
        /// the caller's random state (any value; changed here).
        /// </summary>
        public static int NextVariant(int count, int last, ref uint seed)
        {
            if (count <= 1) return 0;
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            if (seed == 0) seed = 2463534242u;
            if ((uint)last >= (uint)count) return (int)(seed % (uint)count);
            int step = 1 + (int)(seed % (uint)(count - 1));
            return (last + step) % count;
        }

        /// <summary>A value in −1…1 from the same random state.</summary>
        public static float Spread(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            if (seed == 0) seed = 2463534242u;
            return (seed & 0xFFFF) / 32767.5f - 1;
        }

        /// <summary>Share of a sound's reach inside which it is at full volume.</summary>
        public const float NearShare = .06f;

        /// <summary>
        /// Volume over distance (0…1): full up to <see cref="NearShare"/> of the reach, then falling steeply at first and
        /// flat towards the end, silent at the reach. The same curve drives Unity's 3D sources (SoundBoard) and every
        /// decision about who is heard.
        /// </summary>
        public static float Rolloff(float distance, float reach)
        {
            if (reach <= 0) return 1;
            float d = distance / reach;
            if (d <= NearShare) return 1;
            if (d >= 1) return 0;
            float u = (d - NearShare) / (1 - NearShare), rest = 1 - u;
            return rest * rest * (NearShare / (NearShare + u * (1 - NearShare)) * .55f + .45f * rest);
        }

        /// <summary>Whether a play is due: <paramref name="gap"/> seconds have passed since the last one.</summary>
        public static bool Due(float now, float last, float gap) => now - last >= gap || now < last;
    }
}
