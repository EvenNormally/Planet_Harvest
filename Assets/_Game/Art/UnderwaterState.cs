using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>Where an eye is relative to the water: which body, how deep, and how much of the lens is under.</summary>
    public struct UnderwaterSample
    {
        /// <summary>Water body the eye is in or just above (-1 = none).</summary>
        public int Body;
        /// <summary>Metres of water above the eye (negative: the eye is above the surface).</summary>
        public float Depth;
        /// <summary>Radius of the surface over the eye (shown line plus swell).</summary>
        public float Surface;
        /// <summary>0 = lens above the water, 1 = lens under water; in between the water line crosses the picture.</summary>
        public float Blend;
    }

    /// <summary>
    /// The rule of the underwater look (pure): an eye is under water when it lies in a body's basin below the visible
    /// surface (level plus swell) while the bed there is still under the line. Across <see cref="Band"/> metres
    /// around the surface the lens is half in the water.
    /// </summary>
    public static class UnderwaterState
    {
        /// <summary>Half height (m) of the zone in which the water line crosses the lens.</summary>
        public const float Band = .08f;

        public static float Blend(float depth) => Mathf.Clamp01(depth / (2 * Band) + .5f);

        /// <summary>Evaluates a planet-local eye position. False (Body -1, Blend 0) outside every body and over dry ground.</summary>
        public static bool Evaluate(WaterLevels levels, Vector3 eye, out UnderwaterSample sample)
        {
            sample = new UnderwaterSample { Body = -1 };
            if (levels == null) return false;
            float radius = eye.magnitude;
            if (radius < 1e-3f) return false;
            Vector3 direction = eye / radius;
            int body = levels.BodyAt(direction);
            if (body < 0 || body >= levels.Count || levels.Empty(body)) return false;
            float ground = levels.GroundRadius(direction);
            if (ground >= levels.Shown(body)) return false;
            float surface = levels.Shown(body) + levels.WaveAt(body, direction, ground);
            float depth = surface - radius;
            if (depth <= -Band) return false;
            sample = new UnderwaterSample { Body = body, Depth = depth, Surface = surface, Blend = Blend(depth) };
            return true;
        }
    }
}
