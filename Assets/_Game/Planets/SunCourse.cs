using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// The way of the sun over a viewer on the ground (pure). The sun always stands at the same height over the local horizon,
    /// so it is day everywhere and at any time. Two things move it, and both move it evenly:
    /// <list type="bullet">
    /// <item><see cref="Carry"/>: the viewer walks over the small planet and the sun is taken along, turned by exactly as much
    /// as the viewer's own "up" turns. In the viewer's sky it stands still. Nothing here asks for north, which has no meaning at
    /// the pole, where the landing base lies: a sun placed by north swung half round the sky within a few metres there.</item>
    /// <item><see cref="Turn"/>: the sun goes round the horizon at a steady pace, one round in <see cref="DayMinutes"/>.</item>
    /// </list>
    /// Only a picture, per machine: nothing of it is saved or sent.
    /// </summary>
    public static class SunCourse
    {
        /// <summary>Minutes the sun takes once round the horizon.</summary>
        public const float DayMinutes = 24;
        /// <summary>Degrees the sun goes round the horizon in a second.</summary>
        public const float DegreesPerSecond = 360 / (DayMinutes * 60);
        /// <summary>Closer to the middle of the planet than this (metres) "up" tips over within a few steps: the sun is held.</summary>
        public const float HoldRadius = 25;

        /// <summary>
        /// The sun of a viewer whose up was <paramref name="fromUp"/> and now is <paramref name="toUp"/> (all unit): turned the
        /// shortest way with the viewer and put back at <paramref name="elevation"/> degrees over the new horizon.
        /// </summary>
        public static Vector3 Carry(Vector3 sun, Vector3 fromUp, Vector3 toUp, float elevation) =>
            Level(Quaternion.FromToRotation(fromUp, toUp) * sun, toUp, elevation);

        /// <summary>The direction of <paramref name="sun"/> round the horizon of <paramref name="up"/>, at <paramref name="elevation"/> degrees over it.</summary>
        public static Vector3 Level(Vector3 sun, Vector3 up, float elevation)
        {
            Vector3 heading = Vector3.ProjectOnPlane(sun, up);
            // A sun right overhead or underfoot has no heading: any one will do, as long as it is always the same.
            if (heading.sqrMagnitude < 1e-8f) heading = Vector3.ProjectOnPlane(Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right, up);
            heading.Normalize();
            float angle = elevation * Mathf.Deg2Rad;
            return heading * Mathf.Cos(angle) + up * Mathf.Sin(angle);
        }

        /// <summary>The sun after it went <paramref name="degrees"/> round the horizon of <paramref name="up"/>: its height stays.</summary>
        public static Vector3 Turn(Vector3 sun, Vector3 up, float degrees) => Quaternion.AngleAxis(degrees, up) * sun;
    }
}
