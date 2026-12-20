using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Global post-processing of the game scene, built at runtime so the scene file stays untouched (visual overhaul
    /// 2026-12): neutral tonemapping with a saturated, slightly contrasty grade (cool shadows, warm highlights), a soft
    /// vignette and a moderate bloom (threshold 1) that catches the HDR glow slots (crystals, displays, status lights).
    /// The bloom can be switched off in the settings; the colour grade always stays.
    /// </summary>
    public static class PostEffects
    {
        public const float Threshold = 1f, Intensity = .55f, Scatter = .62f;
        private static Volume volume;
        private static VolumeProfile profile;
        private static Bloom bloomEffect;
        private static ColorAdjustments gradeEffect;

        public static Volume Volume => volume;
        public static bool BloomOn => bloomEffect && bloomEffect.active;

        public static void Apply(Camera view, bool bloom)
        {
            if (!volume)
            {
                var host = new GameObject("Post-Processing (Look)");
                volume = host.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 10;
                if (!profile) profile = BuildProfile();
                volume.sharedProfile = profile;
            }
            volume.enabled = true;
            bloomEffect.active = bloom;
            var data = view ? (view.TryGetComponent(out UniversalAdditionalCameraData found) ? found : view.GetUniversalAdditionalCameraData()) : null;
            if (data) data.renderPostProcessing = true;
            ApplyLook(ShaderLook.Active);
        }

        /// <summary>
        /// The adjustable part of the grade (Art/ShaderLook.cs): saturation, contrast, exposure and bloom intensity.
        /// Whether bloom runs at all stays the player's switch in the settings.
        /// </summary>
        public static void ApplyLook(ShaderLookSettings look)
        {
            if (look == null || !profile) return;
            bloomEffect.intensity.Override(look.bloom);
            gradeEffect.saturation.Override(look.saturation);
            gradeEffect.contrast.Override(look.contrast);
            gradeEffect.postExposure.Override(look.exposure);
        }

        private static VolumeProfile BuildProfile()
        {
            var built = ScriptableObject.CreateInstance<VolumeProfile>();
            built.name = "Laufzeit-Look";
            bloomEffect = built.Add<Bloom>(true);
            bloomEffect.threshold.Override(Threshold);
            bloomEffect.intensity.Override(Intensity);
            bloomEffect.scatter.Override(Scatter);
            bloomEffect.highQualityFiltering.Override(false);
            var tone = built.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            gradeEffect = built.Add<ColorAdjustments>(true);
            gradeEffect.saturation.Override(14);
            gradeEffect.contrast.Override(10);
            gradeEffect.postExposure.Override(.1f);
            var split = built.Add<ShadowsMidtonesHighlights>(true);
            split.shadows.Override(new Vector4(.94f, .96f, 1.08f, 0));
            split.midtones.Override(new Vector4(1f, 1f, 1f, 0));
            split.highlights.Override(new Vector4(1.05f, 1.02f, .96f, 0));
            var vignette = built.Add<Vignette>(true);
            vignette.intensity.Override(.16f);
            vignette.smoothness.Override(.45f);
            vignette.color.Override(new Color(.16f, .12f, .32f));
            return built;
        }
    }
}
