using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Pure rules of the stand-in planet in the windows of the station (<see cref="WindowPlanet"/>): a scaled-down globe on
    /// the line from the station to the planet's centre, nearer than the live planet and larger to the eye. The live planet
    /// lies completely behind it, so nobody aboard ever sees both. Nothing here needs a scene.
    /// </summary>
    public static class WindowPlanetRules
    {
        /// <summary>
        /// Half the angle the stand-in fills for an eye at the station's origin (degrees). The live planet fills 16; the whole
        /// disc with its halo still fits a view of 60 degrees.
        /// </summary>
        public const float AngularRadius = 27;
        /// <summary>
        /// Distance of the stand-in as a share of the way to the planet's centre. Nearer, it would slide off the live planet
        /// when the eye moves along the truss; farther, its back would reach into the live planet.
        /// </summary>
        public const float DistanceShare = .4f;
        /// <summary>Metres from the station's origin within which an eye counts as aboard (the truss is 96 m long).</summary>
        public const float HullReach = 60;
        /// <summary>Metres that stay free between the station's origin and the ground of the stand-in at least.</summary>
        public const float Clearance = 150;
        /// <summary>
        /// Radius of the outer edge of the air, where it has faded out, as a share of the planet's radius. Seen from the
        /// station's origin that is just inside the 30 degrees of a normal view.
        /// </summary>
        public const float HaloReach = 1.09f;
        /// <summary>Radius of the layer of clouds as a share of the planet's radius: 17 m over the sea, high peaks stand out of it.</summary>
        public const float CloudReach = 1.05f;
        /// <summary>
        /// Quads per face edge of the globe: about 4 m each on the 340-m planet, finer than the world map because the disc
        /// fills the window. A face is put together in one frame, so more would be felt as a jolt.
        /// </summary>
        public const int Quads = 128;
        /// <summary>Seconds between the starts of two snapshots at least, and milliseconds a frame one may take.</summary>
        public const float SnapshotSeconds = 6;
        public const double SnapshotMilliseconds = 2;
        /// <summary>Seconds on the ground after which the maps of the planet give their memory back.</summary>
        public const float ReleaseSeconds = 60;
        /// <summary>
        /// Turns per second of the two layers of clouds round the planet's z axis (weather, high streaks). They drift against
        /// each other, slowly enough that a look out of the window shows it only after a while.
        /// </summary>
        public const float WeatherTurn = 1 / 5400f, StreakTurn = -1 / 7800f;
        /// <summary>Saturation left over seen through the air, and how much of the light dark and bright ground and water throw back.</summary>
        public const float Saturation = .62f, DarkGround = .6f, BrightGround = .96f, WaterShare = .5f;

        /// <summary>Metres from the station's origin to the stand-in's centre, for a planet centre <paramref name="orbit"/> metres away.</summary>
        public static float Distance(float orbit) => orbit * DistanceShare;

        /// <summary>Mean radius of the stand-in (m).</summary>
        public static float Radius(float orbit) => Distance(orbit) * Mathf.Sin(AngularRadius * Mathf.Deg2Rad);

        /// <summary>Uniform scale of a globe in planet metres.</summary>
        public static float Scale(float orbit, float planetRadius) => Radius(orbit) / Mathf.Max(1, planetRadius);

        /// <summary>World position of the stand-in's centre.</summary>
        public static Vector3 Position(Vector3 station, Vector3 planet) => Vector3.LerpUnclamped(station, planet, DistanceShare);

        /// <summary>Half the angle (degrees) a ball fills for an eye outside it.</summary>
        public static float AngleOf(float radius, float distance) => Mathf.Asin(Mathf.Clamp01(radius / Mathf.Max(1e-3f, distance))) * Mathf.Rad2Deg;

        /// <summary>True if the near ball covers the whole far ball for an eye: inside its outline and completely behind it.</summary>
        public static bool Hides(Vector3 eye, Vector3 near, float nearRadius, Vector3 far, float farRadius)
        {
            Vector3 toNear = near - eye, toFar = far - eye;
            float nearDistance = toNear.magnitude, farDistance = toFar.magnitude;
            return nearDistance > nearRadius && farDistance - farRadius > nearDistance + nearRadius
                && Vector3.Angle(toNear, toFar) + AngleOf(farRadius, farDistance) <= AngleOf(nearRadius, nearDistance);
        }

        /// <summary>
        /// A colour of the game (sRGB) as a satellite sees it: less saturated, forest and sea clearly darker, sand and the
        /// crystal steppe nearly as bright as they are. Hue and order of brightness stay, so every biome is still itself.
        /// </summary>
        public static Color Satellite(Color colour, bool water)
        {
            float grey = colour.r * .299f + colour.g * .587f + colour.b * .114f;
            float share = water ? WaterShare : Mathf.Lerp(DarkGround, BrightGround, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.45f, .85f, grey)));
            return new Color(Mathf.Clamp01((grey + (colour.r - grey) * Saturation) * share), Mathf.Clamp01((grey + (colour.g - grey) * Saturation) * share),
                Mathf.Clamp01((grey + (colour.b - grey) * Saturation) * share), 1);
        }

        /// <summary>Angle (radians, 0..2π) a layer of clouds has turned after <paramref name="seconds"/>.</summary>
        public static float CloudAngle(double seconds, float turnsPerSecond)
        {
            double turns = seconds * turnsPerSecond;
            return (float)((turns - System.Math.Floor(turns)) * 2 * System.Math.PI);
        }

        /// <summary>
        /// A new snapshot is due: the planet no longer looks like the last one (cells mined, water lines moved) and that one
        /// was started long enough ago. <paramref name="minedShown"/> below 0 = no valid snapshot yet.
        /// </summary>
        public static bool SnapshotDue(int minedShown, int minedNow, int waterShown, int waterNow, float secondsSince) =>
            secondsSince >= SnapshotSeconds && (minedShown != minedNow || waterShown != waterNow);
    }
}
