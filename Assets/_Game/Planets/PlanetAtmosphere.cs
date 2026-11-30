using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Light, ambient and haze of the starter planet (Docs/Art/ART_BIBLE.md). Applied at runtime so the scene
    /// file stays untouched. The ambient is flat on purpose: on a sphere there is no global "up" for a gradient.
    /// </summary>
    public static class PlanetAtmosphere
    {
        public static readonly Color SunColor = new Color(1f, .95f, .86f);
        public const float SunIntensity = 1.25f;
        public static readonly Color Ambient = new Color(.46f, .44f, .66f);
        public static readonly Color Haze = new Color(.80f, .68f, .95f);
        /// <summary>Exponential-squared haze; halved for the 120-m planet so hills stay visible across the larger horizon.</summary>
        public const float HazeDensity = .0022f;

        public static void Apply(Light sun)
        {
            if (sun)
            {
                sun.color = SunColor;
                sun.intensity = SunIntensity;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = .85f;
                sun.shadowNormalBias = .6f;
                sun.shadowBias = .04f;
                RenderSettings.sun = sun;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(Ambient.linear);
            RenderSettings.ambientProbe = probe;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogDensity = HazeDensity;
        }
    }
}
