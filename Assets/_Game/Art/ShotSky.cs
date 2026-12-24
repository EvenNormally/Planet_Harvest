using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// What a big shot does to the sky (<c>Resources/EarthSky.shader</c>): a hole torn into the clouds where the shell went
    /// through, a ring of light that runs across the sky, a flash, and open space for the finale. Global shader values, no
    /// objects; <see cref="Clear"/> puts the plain sky back.
    /// </summary>
    public static class ShotSky
    {
        private static readonly int HoleId = Shader.PropertyToID("_PH_ShotSky"), MoreId = Shader.PropertyToID("_PH_ShotSkyMore"),
            TintId = Shader.PropertyToID("_PH_ShotSkyTint");
        private static bool shown;

        /// <param name="towards">Direction from the viewer to where the shot went.</param>
        /// <param name="hole">Radius of the hole in the clouds (radians, 0 = none).</param>
        /// <param name="ring">Radius of the ring of light (radians).</param>
        /// <param name="glow">Brightness of the ring.</param>
        /// <param name="flash">Light over the whole sky.</param>
        /// <param name="space">0 = the planet's sky, 1 = black space with stars.</param>
        /// <param name="tint">Colour of ring and flash.</param>
        public static void Show(Vector3 towards, float hole, float ring, float glow, float flash, float space, Color tint)
        {
            shown = true;
            Vector3 way = towards.sqrMagnitude > 1e-6f ? towards.normalized : Vector3.zero;
            Shader.SetGlobalVector(HoleId, new Vector4(way.x, way.y, way.z, hole));
            Shader.SetGlobalVector(MoreId, new Vector4(ring, glow, flash, space));
            Color light = tint.linear;
            Shader.SetGlobalVector(TintId, new Vector4(light.r, light.g, light.b, 1));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            shown = true;
            Clear();
        }

        public static void Clear()
        {
            if (!shown) return;
            shown = false;
            Shader.SetGlobalVector(HoleId, Vector4.zero);
            Shader.SetGlobalVector(MoreId, Vector4.zero);
            Shader.SetGlobalVector(TintId, Vector4.zero);
        }
    }
}
