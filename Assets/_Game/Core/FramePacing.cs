using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// How fast the game presents frames (setting "Bildrate"). Without any limit the game renders as fast as the main
    /// thread allows, with frame times that jump around; on a display with a fixed refresh rate that reads as stutter
    /// although neither the processor nor the graphics card is busy. The default follows the display (VSync).
    /// The choice lives in <see cref="GameSettings.frameLimit"/>; this class only knows the rules.
    /// </summary>
    public static class FramePacing
    {
        /// <summary>Follow the display's refresh rate.</summary>
        public const int VSync = -1;
        /// <summary>No limit at all.</summary>
        public const int Unlimited = 0;
        public const int Default = VSync;

        /// <summary>Choices in the settings, in the order they are stepped through; numbers are frames per second.</summary>
        public static readonly int[] Choices = { VSync, 30, 60, 120, 144, Unlimited };

        /// <summary>
        /// Measurements (frame benchmark, profiling tests) run without any limit whatever the player chose: a capped
        /// frame rate would hide what a frame really costs.
        /// </summary>
        public static bool MeasureUnlimited { get; set; }

        /// <summary>A stored value as a valid choice (unknown values become the default).</summary>
        public static int Sanitize(int limit)
        {
            foreach (int choice in Choices)
                if (choice == limit) return limit;
            return Default;
        }

        /// <summary>Next choice after <paramref name="limit"/> in the given direction, wrapping around.</summary>
        public static int Step(int limit, int direction)
        {
            int index = 0;
            limit = Sanitize(limit);
            for (int i = 0; i < Choices.Length; i++)
                if (Choices[i] == limit) index = i;
            return Choices[((index + (direction < 0 ? -1 : 1)) % Choices.Length + Choices.Length) % Choices.Length];
        }

        /// <summary>The engine values for a choice: VSync interval (0 = off) and target frame rate (-1 = none).</summary>
        public static (int vSyncCount, int targetFrameRate) Resolve(int limit, bool measuring)
        {
            limit = Sanitize(limit);
            if (measuring || limit == Unlimited) return (0, -1);
            return limit == VSync ? (1, -1) : (0, limit);
        }

        /// <summary>
        /// Applies a choice. Call it after <c>QualitySettings.SetQualityLevel</c>, which brings its own VSync value.
        /// </summary>
        public static void Apply(int limit)
        {
            var (vSync, target) = Resolve(limit, MeasureUnlimited);
            QualitySettings.vSyncCount = vSync;
            Application.targetFrameRate = target;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => MeasureUnlimited = false;
    }
}
