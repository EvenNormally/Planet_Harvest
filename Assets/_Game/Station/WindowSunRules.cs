using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The sun as the station sees it (pure): one orbit is one day. The night over the planet is short, full daylight long;
    /// the sun comes up behind the planet just as the crew's base comes over its edge, so the base lies in the dark first,
    /// with its lights on, and then in the long shadows of the morning. Follows from the phase of the orbit alone, which a
    /// guest has anyway: nothing is saved or sent, and the phase itself is never touched. Only the picture knows this sun
    /// (<see cref="Planets.PlanetAtmosphere.SetSpaceSun"/>); on the ground the sun of the ground shines.
    /// </summary>
    public static class WindowSunRules
    {
        /// <summary>Degrees the sun stands over the plane of the orbit: it rises beside the middle of the planet's edge.</summary>
        public const float Inclination = 12;
        /// <summary>Degrees of the orbit between midnight (the sun right behind the planet) and the passage over the base.</summary>
        public const float BaseAfterMidnight = 68;
        /// <summary>How much faster than on average the sun moves at midnight (and slower at noon): 0 = evenly, 1 = it would stand still at noon.</summary>
        public const float NightHaste = .7f;

        /// <summary>
        /// Degrees the sun has gone round the station since midnight, for an orbit phase 0..1: 0 = behind the planet, 180 = behind
        /// the station, the planet fully lit. Grows with the phase without a break.
        /// </summary>
        public static float Angle(float phase)
        {
            float x = Mathf.Repeat(phase * 360 + BaseAfterMidnight, 360);
            return x + NightHaste * Mathf.Rad2Deg * Mathf.Sin(x * Mathf.Deg2Rad);
        }

        /// <summary>Direction to the sun in the station's own axes (y = normal of the orbit, z = away from the planet).</summary>
        public static Vector3 Local(float angle)
        {
            float a = angle * Mathf.Deg2Rad, tilt = Inclination * Mathf.Deg2Rad, flat = Mathf.Cos(tilt);
            return new Vector3(Mathf.Sin(a) * flat, Mathf.Sin(tilt), -Mathf.Cos(a) * flat);
        }

        /// <summary>Degrees between the sun and the middle of the planet, for an eye at the station's origin.</summary>
        public static float FromPlanet(float angle) => Vector3.Angle(Local(angle), Vector3.back);

        /// <summary>The planet hides the sun from an eye at the station's origin.</summary>
        public static bool Eclipsed(float angle) => FromPlanet(angle) < WindowPlanetRules.AngularRadius;
    }
}
