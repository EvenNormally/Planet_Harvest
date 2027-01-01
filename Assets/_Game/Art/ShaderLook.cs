using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The stylised look while the game runs: one source for the shaders, the light, the haze and the post-processing.
    /// <list type="bullet">
    /// <item><see cref="Factory"/>: the project default from <see cref="ShaderLookConfig"/> ("Variante B").</item>
    /// <item><see cref="Applied"/>: what the player last applied (loaded from <see cref="ShaderLookStore"/>).</item>
    /// <item><see cref="Current"/>: the runtime copy the shader panel edits; cancelling puts <see cref="Applied"/> back.</item>
    /// </list>
    /// Everything is local to this client: nothing here is saved with an expedition or sent to the crew.
    /// </summary>
    public static class ShaderLook
    {
        private static ShaderLookSettings factory, applied, current;
        private static ShaderLookStore store;
        private static bool comparing;

        private static readonly int LookId = Shader.PropertyToID("_PH_Look"), LookLightId = Shader.PropertyToID("_PH_LookLight"),
            DotsId = Shader.PropertyToID("_PH_Dots"), DotsShadeId = Shader.PropertyToID("_PH_DotsShade"),
            DotsAxisId = Shader.PropertyToID("_PH_DotsAxis"), DotColorId = Shader.PropertyToID("_PH_DotColor"),
            ContourId = Shader.PropertyToID("_PH_Contour"), ContourColorId = Shader.PropertyToID("_PH_ContourColor"),
            ContourMoreId = Shader.PropertyToID("_PH_ContourMore"),
            InkId = Shader.PropertyToID("_PH_Ink"), InkMoreId = Shader.PropertyToID("_PH_InkMore"), InkColorId = Shader.PropertyToID("_PH_InkColor"),
            StationLookId = Shader.PropertyToID("_PH_StationLook"), StationMoreId = Shader.PropertyToID("_PH_StationMore"),
            WearId = Shader.PropertyToID("_PH_Wear"), WearMoreId = Shader.PropertyToID("_PH_WearMore"),
            WearSteelId = Shader.PropertyToID("_PH_WearSteel"), WearRustId = Shader.PropertyToID("_PH_WearRust"),
            PaletteLutId = Shader.PropertyToID("_PH_PaletteLut"), BuildingLutId = Shader.PropertyToID("_PH_BuildingLut"),
            BuildingRustId = Shader.PropertyToID("_PH_BuildingRust"), WearDetailId = Shader.PropertyToID("_PH_WearDetail"),
            TerrainId = Shader.PropertyToID("_PH_Terrain"), TerrainDetailId = Shader.PropertyToID("_PH_TerrainDetail");

        public static ShaderLookSettings Factory { get { Ensure(); return factory; } }
        public static ShaderLookSettings Applied { get { Ensure(); return applied; } }
        public static ShaderLookSettings Current { get { Ensure(); return current; } }
        public static ShaderLookStore Store { get { Ensure(); return store; } }

        /// <summary>A/B comparison: true shows the applied values instead of the ones being edited.</summary>
        public static bool Comparing
        {
            get => comparing;
            set { if (comparing == value) return; comparing = value; Push(); }
        }

        /// <summary>The values on screen right now.</summary>
        public static ShaderLookSettings Active { get { Ensure(); return comparing ? applied : current; } }

        /// <summary>True once the look has been pushed and the contours are switched on (read by the renderer feature).</summary>
        public static bool ContoursActive { get; private set; }

        /// <summary>True once the look has been pushed and the ink lines on the equipment are switched on.</summary>
        public static bool InkActive { get; private set; }

        /// <summary>Counts every push (tests, panels that mirror the values).</summary>
        public static int Revision { get; private set; }

        private static void Ensure()
        {
            if (factory != null) return;
            var config = Resources.Load<ShaderLookConfig>(ShaderLookConfig.ResourceName);
            factory = config ? config.Defaults() : ShaderLookSettings.VariantB();
            store = ShaderLookStore.Load(factory);
            applied = store.Applied ?? factory.Clone();
            current = applied.Clone();
            comparing = false;
        }

        /// <summary>Forgets everything and reads the file again on next use (tests, folder change).</summary>
        public static void Reload()
        {
            factory = null;
            Ensure();
            Push();
        }

        /// <summary>The Inspector changed the project default while the game runs.</summary>
        public static void FactoryChanged(ShaderLookConfig config)
        {
            if (factory == null || !config) return;
            bool followed = store.Applied == null && current.SameAs(factory);
            factory = config.Defaults();
            if (followed) { applied = factory.Clone(); current = factory.Clone(); }
            Push();
        }

        /// <summary>Makes the edited values the applied ones and stores them for the next start.</summary>
        public static bool Apply()
        {
            Ensure();
            current.Sanitize(factory);
            applied = current.Clone();
            comparing = false;
            store.SetApplied(applied.SameAs(factory) ? null : applied);
            bool saved = store.Save();
            Push();
            return saved;
        }

        /// <summary>Drops everything since the last <see cref="Apply"/>.</summary>
        public static void Cancel()
        {
            Ensure();
            current = applied.Clone();
            comparing = false;
            Push();
        }

        public static bool Dirty { get { Ensure(); return !current.SameAs(applied); } }

        public static void ResetGroup(LookGroup group)
        {
            Ensure();
            current.CopyGroup(factory, group);
            Push();
        }

        public static void ResetAll()
        {
            Ensure();
            current = factory.Clone();
            Push();
        }

        /// <summary>Loads a set of values (a preset) into the edited copy.</summary>
        public static void Load(ShaderLookSettings values)
        {
            Ensure();
            if (values == null) return;
            current = values.Clone().Sanitize(factory);
            Push();
        }

        /// <summary>
        /// Writes the active values to the shader globals, the sun, the haze and the post-processing. Pixel lengths go out
        /// as authored (at 1080 lines); the shaders scale them by the height of the camera target. Called after every
        /// change and whenever a scene sets up its light (<see cref="Planets.PlanetAtmosphere"/>, <see cref="PostEffects"/>).
        /// </summary>
        public static void Push()
        {
            var s = Active;
            float angle = s.dotAngle * Mathf.Deg2Rad;
            Shader.SetGlobalVector(LookId, new Vector4(1, s.shadowSoftness, s.shadowIntensity, s.contactShadow));
            Shader.SetGlobalVector(LookLightId, new Vector4(s.ambient, s.specular, 0, 0));
            Shader.SetGlobalVector(DotsId, new Vector4(s.dotSpacing, Mathf.Min(s.dotDiameter, ShaderLookSettings.MaxDotDiameter(s.dotSpacing, s.dotDensity)) * .5f, s.dotSoftness, s.dots ? s.dotOpacity : 0));
            Shader.SetGlobalVector(DotsShadeId, new Vector4(s.dotThreshold, s.dotCast, s.dotForm, s.dotDensity));
            Shader.SetGlobalVector(DotsAxisId, new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), s.dotContact, 0));
            Shader.SetGlobalVector(DotColorId, s.dotColor.linear);
            Color line = s.contourColor.linear;
            line.a = s.contourOpacity;
            Shader.SetGlobalVector(ContourColorId, line);
            Shader.SetGlobalVector(ContourId, new Vector4(s.contourWidth, s.contourSensitivity * .01f, s.contourFadeStart,
                Mathf.Max(s.contourFadeEnd, s.contourFadeStart + ShaderLookSettings.MinFadeSpan)));
            // A crease of 90 degrees or more switches the folds off (cosine below -1 never matches).
            Shader.SetGlobalVector(ContourMoreId, new Vector4(s.contourMinStep, s.contourCrease >= 89.5f ? -2 : Mathf.Cos(s.contourCrease * Mathf.Deg2Rad), 0, 0));
            ContoursActive = s.contours && s.contourOpacity > .001f;

            Color ink = s.inkColor.linear;
            ink.a = s.inkOpacity;
            Shader.SetGlobalVector(InkColorId, ink);
            Shader.SetGlobalVector(InkId, new Vector4(s.inkWidth, s.inkSensitivity * .01f, s.inkFadeStart,
                Mathf.Max(s.inkFadeEnd, s.inkFadeStart + ShaderLookSettings.MinFadeSpan)));
            Shader.SetGlobalVector(InkMoreId, new Vector4(Mathf.Cos(s.inkCrease * Mathf.Deg2Rad), 0, 0, 0));
            InkActive = s.ink && s.inkOpacity > .001f;

            Shader.SetGlobalVector(WearId, new Vector4(1, s.wear, s.rust, s.scratches));
            Shader.SetGlobalVector(WearMoreId, new Vector4(s.roughness, s.relief, 1 / Mathf.Max(s.wearScale, .05f), 0));
            Shader.SetGlobalVector(WearSteelId, s.steelColor.linear);
            Shader.SetGlobalVector(WearRustId, s.rustColor.linear);
            Shader.SetGlobalTexture(PaletteLutId, IndustrialPalette.Lut(IndustrialPalette.Roles.Of(s)));
            PushBuildings();
            Shader.SetGlobalTexture(WearDetailId, WearTextures.Detail);
            float tile = Mathf.Max(s.terrainScale, .5f);
            Shader.SetGlobalVector(TerrainId, new Vector4(s.terrainTexture, s.terrainRelief, 1 / tile, tile));
            Shader.SetGlobalTexture(TerrainDetailId, TerrainTextures.Detail);
            // The rooms of the station and its ink lines follow through Station/RoomLight, which knows the station.
            Shader.SetGlobalVector(StationLookId, new Vector4(s.stationWear, s.stationSoot, s.stationHull, s.stationHaze));
            Shader.SetGlobalVector(StationMoreId, new Vector4(s.stationDots, s.stationScratch, s.stationPanels, 0));
            Planets.PlanetAtmosphere.ApplyLook(s);
            PostEffects.ApplyLook(s);
            Revision++;
        }

        /// <summary>
        /// Writes only the colours of the buildings: the table and rust tone of the player's palette. The works colours share
        /// the table of the look. Called by <see cref="Push"/> and when the player picks another palette.
        /// </summary>
        public static void PushBuildings()
        {
            var roles = BuildingPalette.RolesOf(BuildingPalette.Shown, Active);
            Shader.SetGlobalTexture(BuildingLutId, BuildingPalette.Shown == BuildingColours.Works
                ? IndustrialPalette.Lut(roles) : IndustrialPalette.BuildingLut(roles));
            Shader.SetGlobalVector(BuildingRustId, roles.Rust.linear);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            factory = null;
            comparing = false;
            ContoursActive = false;
            InkActive = false;
        }
    }
}
