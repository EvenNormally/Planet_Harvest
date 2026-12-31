using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>What the signal lamps of a sliding door say.</summary>
    public enum DoorSign { Shut = 0, Moving = 1, Open = 2 }

    /// <summary>
    /// Small signs of life of the station (pure): the lamp of a door changes before its leaves move, the screens of a desk wake for
    /// whoever steps up to it, a shipment that reaches the dock rises as a light beside the hologram. Only pictures.
    /// </summary>
    public static class StationLifeRules
    {
        /// <summary>Seconds a door takes to unlock before it slides, and a desk to wake.</summary>
        public const float DoorUnlock = .08f, DeskWake = .4f;
        /// <summary>Glow of the screens of a desk at rest (1 = awake).</summary>
        public const float DeskRest = .2f;
        /// <summary>Seconds the light of a shipment rises, and how often the status board blinks meanwhile.</summary>
        public const float CargoSeconds = 2.4f;
        public const int CargoBlinks = 3;

        public static DoorSign Sign(float shut, float wanted) => shut != wanted ? DoorSign.Moving : wanted > 0 ? DoorSign.Shut : DoorSign.Open;

        /// <summary>Glow of the screens of a desk while it is <paramref name="awake"/> (0 … 1): they flicker once as they come on.</summary>
        public static float DeskGlow(float awake)
        {
            awake = Mathf.Clamp01(awake);
            float dip = Mathf.Clamp01(1 - Mathf.Abs(awake - .55f) / .12f);
            return Mathf.Lerp(DeskRest, 1, RobotIk.Ease(0, 1, awake)) * (1 - .45f * dip);
        }

        /// <summary>Height (0 … 1 of its way) and size (0 … 1) of the light of a shipment, <paramref name="seconds"/> after it arrived.</summary>
        public static float CargoRise(float seconds) => RobotIk.Ease(0, CargoSeconds, seconds);
        public static float CargoSize(float seconds) => RobotIk.Ease(0, .3f, seconds) * (1 - RobotIk.Ease(CargoSeconds - .4f, CargoSeconds, seconds));

        /// <summary>True while the status board shows its accent colour for a shipment.</summary>
        public static bool CargoBlink(float seconds) =>
            seconds >= 0 && seconds < CargoSeconds && Mathf.Repeat(seconds / CargoSeconds * CargoBlinks, 1) < .5f;
    }
}
