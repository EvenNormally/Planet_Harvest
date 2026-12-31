using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Timing of the first look at the planet (pure): the cupola is shut until somebody steps in. Then its lamps go down, the
    /// shutters open on the night side, the lights of the own base shine below, and the sun comes up behind the planet. After
    /// that the sun glides on to where it belongs. All times are seconds since the first step into the cupola.
    /// </summary>
    public static class PlanetRevealRules
    {
        /// <summary>The lamps are down; the shutters start and are open.</summary>
        public const float Dark = 1.2f, ShuttersStart = .6f, ShuttersOpen = 3.9f;
        /// <summary>The sun starts to rise and stands clear of the planet; then it glides to its real place.</summary>
        public const float SunStart = 3, SunUp = 12, Settled = SunUp + 60;
        /// <summary>The lamps and the hologram come back.</summary>
        public const float LightStart = 12, LightBack = 16, HologramStart = 14, HologramBack = 16;
        /// <summary>From here on the planet counts as seen, also for somebody who walks away.</summary>
        public const float SeenAfter = 5;
        /// <summary>Sun angles (<see cref="WindowSunRules.Angle"/>) of the start (behind the planet) and at the end of the sunrise.</summary>
        public const float NightAngle = 6, MorningAngle = 70;
        /// <summary>How far the sun may go back at most (degrees) instead of once round to reach its real place.</summary>
        public const float Backwards = 45;

        /// <summary>The cupola in the station's own axes: behind its door (z −2.75) up to the middle pane (z −10.7).</summary>
        public static bool Inside(Vector3 stationLocal) =>
            stationLocal.z < -3.6f && stationLocal.z > -11.5f && Mathf.Abs(stationLocal.x) < 5 && Mathf.Abs(stationLocal.y) < 5;

        private static float Ease(float from, float to, float time) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, time));

        /// <summary>How far the shutters are open (0..1); with reduced motion they are open at once.</summary>
        public static float Shutters(float time, bool reduced) => reduced ? 1 : Mathf.InverseLerp(ShuttersStart, ShuttersOpen, time);

        /// <summary>How dark the lamps of the cupola are (0 = as always, 1 = nearly out).</summary>
        public static float Dim(float time) => time < LightStart ? Ease(0, Dark, time) : 1 - Ease(LightStart, LightBack, time);

        /// <summary>Size of the hologram (0 = off, 1 = as always).</summary>
        public static float Hologram(float time) => Ease(HologramStart, HologramBack, time);

        /// <summary>
        /// The real angle of the sun as the one of its equal values (whole turns apart) that is nearest to
        /// <paramref name="near"/>: a goal that was chosen once does not jump when the orbit begins anew.
        /// </summary>
        public static float Follow(float near, float real) => near + Mathf.DeltaAngle(near, real);

        /// <summary>The first goal after the sunrise: ahead of the morning, or at most <see cref="Backwards"/> behind it.</summary>
        public static float Goal(float real) => MorningAngle - Backwards + Mathf.Repeat(real - (MorningAngle - Backwards), 360);

        /// <summary>Angle of the sun; <paramref name="goal"/> = its real angle by <see cref="Goal"/> and <see cref="Follow"/>.</summary>
        public static float Sun(float time, float goal) => time < SunUp
            ? Mathf.Lerp(NightAngle, MorningAngle, Ease(SunStart, SunUp, time))
            : Mathf.Lerp(MorningAngle, goal, Ease(SunUp, Settled, time));
    }
}
