using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Global post-processing of the game scene, built at runtime so the scene file stays untouched: a moderate bloom
    /// (threshold 1) that only catches the HDR glow slots of the Blender models (crystals, displays, status lights).
    /// Can be switched off in the settings; then the camera skips post-processing entirely.
    /// </summary>
    public static class PostEffects
    {
        public const float Threshold = 1f, Intensity = .65f, Scatter = .62f;
        private static Volume volume;
        private static VolumeProfile profile;

        public static Volume Volume => volume;

        public static void Apply(Camera view, bool bloom)
        {
            if (!volume)
            {
                var host = new GameObject("Post-Processing (Bloom)");
                volume = host.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 10;
                if (!profile)
                {
                    profile = ScriptableObject.CreateInstance<VolumeProfile>();
                    profile.name = "Laufzeit-Bloom";
                    var effect = profile.Add<Bloom>(true);
                    effect.threshold.Override(Threshold);
                    effect.intensity.Override(Intensity);
                    effect.scatter.Override(Scatter);
                    effect.highQualityFiltering.Override(false);
                }
                volume.sharedProfile = profile;
            }
            volume.enabled = bloom;
            if (view && view.TryGetComponent(out UniversalAdditionalCameraData data)) data.renderPostProcessing = bloom;
            else if (view) view.GetUniversalAdditionalCameraData().renderPostProcessing = bloom;
        }
    }
}
