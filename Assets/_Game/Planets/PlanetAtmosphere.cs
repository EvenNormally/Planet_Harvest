using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Light, ambient and haze of the planet (Docs/Art/ART_BIBLE.md, visual overhaul 2026-12). Applied at runtime so the
    /// scene file stays untouched.
    /// <list type="bullet">
    /// <item>Local sun: on the surface the sun stands at a fixed afternoon elevation over the viewer's own horizon, so every
    /// place looks like the references, no side of the planet lies in permanent shade and it is always day. It begins at a
    /// fixed azimuth from local north, is carried along with the viewer and goes round the horizon at a steady pace
    /// (<see cref="SunCourse"/>). Purely visual, per client. In orbit and aboard the station the scene sun stays.</item>
    /// <item>Radial hemisphere ambient: the toon shaders light normals that face the local sky with a periwinkle fill
    /// and normals facing the ground with a warm bounce (globals below, read by PlanetToon.hlsl).</item>
    /// </list>
    /// </summary>
    public static class PlanetAtmosphere
    {
        public static readonly Color SunColor = new Color(1f, .94f, .82f);
        public const float SunIntensity = 1.4f;
        /// <summary>Fallback flat ambient (station, editor previews).</summary>
        public static readonly Color Ambient = new Color(.50f, .50f, .70f);
        /// <summary>Horizon haze: light periwinkle like the far coast in the harbour reference.</summary>
        public static readonly Color Haze = new Color(.74f, .75f, .96f);
        public const float HazeDensity = .0019f;
        /// <summary>sRGB colours of the radial hemisphere ambient and of the shadow side.</summary>
        public static readonly Color SkyFill = new Color(.66f, .70f, 1f), GroundFill = new Color(.80f, .62f, .50f),
            ShadowTint = new Color(.66f, .66f, .88f);
        /// <summary>Local sun: elevation above the local horizon and azimuth from local north, degrees.</summary>
        public const float SunElevation = 42, SunAzimuth = 125;
        /// <summary>Above this altitude (metres over the radius) the scene's own sun is used (orbit, station).</summary>
        public const float LocalSunAltitude = 120;

        private static Light lookSun;
        private static float hazeScale = 1;

        /// <summary>Haze density of the planet's air with the player's look applied (the station thins it out further).</summary>
        public static float CurrentHazeDensity => HazeDensity * hazeScale;

        /// <summary>
        /// The adjustable part of the light (Art/ShaderLook.cs): sun intensity, shadow tint and haze. Art.ShaderLook.Push
        /// calls it after every change, so the values survive the next frame and every change of scene or camera.
        /// </summary>
        public static void ApplyLook(Art.ShaderLookSettings look)
        {
            if (look == null) return;
            hazeScale = look.haze;
            if (lookSun) lookSun.intensity = look.sunIntensity;
            PushHaze();
            Shader.SetGlobalVector(ShadowTintId, (Vector4)look.shadowTint.linear + new Vector4(0, 0, 0, 1));
        }

        private static float fogThinning = 1;
        private static bool submerged;

        /// <summary>True while the viewer's lens is under water: the air's haze is off, the water has its own.</summary>
        public static bool Submerged => submerged;

        private static void PushHaze() => RenderSettings.fogDensity = submerged ? 0 : CurrentHazeDensity * fogThinning;

        /// <summary>Thins the haze for a place (1 = planet air; aboard the station less) on top of the look.</summary>
        public static void SetHazeThinning(float factor)
        {
            fogThinning = factor;
            PushHaze();
        }

        /// <summary>
        /// Under water the air's haze has no density (Art/UnderwaterView). The fog itself stays on: switching
        /// <c>RenderSettings.fog</c> moves every shader with fog to another variant, which a build compiles with a jolt
        /// and the editor shows as flat cyan until it is compiled (#553).
        /// </summary>
        public static void SetSubmerged(bool under)
        {
            submerged = under;
            PushHaze();
        }

        private static readonly int SkySpaceId = Shader.PropertyToID("_PH_SkySpace");

        /// <summary>
        /// The sky of the viewer's place: 0 = the planet's sky with haze and clouds, 1 = open space with stars (aboard the
        /// station, 900 m up). The sky of a shot (Art/ShotSky) lies on top of either.
        /// </summary>
        public static void SetSpace(float space) => Shader.SetGlobalFloat(SkySpaceId, Mathf.Clamp01(space));

        private static Quaternion sceneSun;
        private static bool hasSceneSun;
        private static Vector3 spaceSun;

        /// <summary>
        /// Direction towards the sun for a viewer in orbit (Station/WindowSunRules): the station has a sun that shows day and
        /// night on the planet below. Only a picture, per machine; without one (<see cref="ClearSpaceSun"/>) the sun of the
        /// scene shines there.
        /// </summary>
        public static void SetSpaceSun(Vector3 toSun) => spaceSun = toSun;

        public static void ClearSpaceSun() => spaceSun = Vector3.zero;
        private static Vector3 lastView, lastUp, carriedSun;
        /// <summary>Degrees the sun has gone round the horizon since the scene began (<see cref="SunCourse.Turn"/>).</summary>
        private static float sunTurn;

        private static readonly int PlanetCenterId = Shader.PropertyToID("_PH_PlanetCenter"),
            SkyAmbientId = Shader.PropertyToID("_PH_SkyAmbient"), GroundAmbientId = Shader.PropertyToID("_PH_GroundAmbient"),
            ShadowTintId = Shader.PropertyToID("_PH_ShadowTint");

        public static void Apply(Light sun)
        {
            if (sun)
            {
                sun.color = SunColor;
                sun.intensity = SunIntensity;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = .8f;
                sun.shadowNormalBias = .6f;
                sun.shadowBias = .04f;
                RenderSettings.sun = sun;
                lookSun = sun;
                sceneSun = sun.transform.rotation;
                hasSceneSun = true;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(Ambient.linear);
            RenderSettings.ambientProbe = probe;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Haze;
            submerged = false;
            RenderSettings.fogDensity = HazeDensity;
            Shader.SetGlobalVector(SkyAmbientId, SkyFill.linear);
            Shader.SetGlobalVector(GroundAmbientId, GroundFill.linear);
            Shader.SetGlobalVector(ShadowTintId, (Vector4)ShadowTint.linear + new Vector4(0, 0, 0, 1));
            Shader.SetGlobalVector(PlanetCenterId, Vector4.zero);
            lastView = new Vector3(float.MaxValue, 0, 0);
            sunTurn = 0;
            fogThinning = 1;
            SetSpace(0);
            ClearSpaceSun();
            // The player's look on top of the scene defaults (sun intensity, shadow tint, haze, shader values).
            Art.ShaderLook.Push();
        }

        /// <summary>Direction towards the local sun at a planet-local up (unit), north from the planet axis.</summary>
        public static Vector3 LocalSunDirection(Vector3 up, Vector3 axis, Vector3 fallbackAxis)
        {
            Vector3 north = Vector3.ProjectOnPlane(axis, up);
            if (north.sqrMagnitude < 1e-3f) north = Vector3.ProjectOnPlane(fallbackAxis, up);
            north.Normalize();
            Vector3 heading = Quaternion.AngleAxis(SunAzimuth, up) * north;
            float elevation = SunElevation * Mathf.Deg2Rad;
            return (heading * Mathf.Cos(elevation) + up * Mathf.Sin(elevation)).normalized;
        }

        /// <summary>
        /// Every frame: places the sun for the viewer and writes the planet globals. Returns the direction towards the
        /// sun (for the sky). On the ground the sun is carried along with the viewer and goes its steady round
        /// (<see cref="SunCourse"/>); after a teleport and back from orbit it begins at its place by local north again.
        /// </summary>
        public static Vector3 UpdateView(Light sun, Transform planet, Vector3 view, float radius)
        {
            Vector3 centre = planet.position;
            Vector3 offset = view - centre;
            float altitude = offset.magnitude - radius;
            bool local = altitude < LocalSunAltitude;
            Shader.SetGlobalVector(PlanetCenterId, new Vector4(centre.x, centre.y, centre.z, local ? 1 : 0));
            if (!sun) return Vector3.up;
            // The day goes on in play only and stands while the game is paused: pictures taken by the editor tools stay the same.
            float step = Application.isPlaying ? Time.deltaTime * SunCourse.DegreesPerSecond : 0;
            sunTurn = Mathf.Repeat(sunTurn + step, 360);
            if (!local)
            {
                if (spaceSun != Vector3.zero) sun.transform.rotation = Quaternion.LookRotation(-spaceSun);
                else if (hasSceneSun) sun.transform.rotation = sceneSun;
                lastView = new Vector3(float.MaxValue, 0, 0);
                return -sun.transform.forward;
            }
            Vector3 up = offset.normalized;
            bool jumped = (view - lastView).sqrMagnitude > 400;
            lastView = view;
            if (jumped)
            {
                carriedSun = SunCourse.Turn(LocalSunDirection(up, planet.up, planet.forward), up, sunTurn);
                lastUp = up;
            }
            else if (offset.sqrMagnitude > SunCourse.HoldRadius * SunCourse.HoldRadius)
            {
                carriedSun = SunCourse.Turn(SunCourse.Carry(carriedSun, lastUp, up, SunElevation), up, step);
                lastUp = up;
            }
            sun.transform.rotation = Quaternion.LookRotation(-carriedSun, up);
            return carriedSun;
        }
    }
}
