using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Flora;
using PlanetHarvest.Voxel;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Everything that makes a trailer picture complete (play mode only): highest quality, every plant and model at its near
    /// mesh, the ground meshed along the whole way of the camera and then frozen, towns and landmarks all standing, sun and
    /// far view pinned for the shot. Nothing may load, unload or change its level while a shot is recorded;
    /// <see cref="Problems"/> names what still does. <see cref="End"/> puts everything back.
    /// </summary>
    public static class TrailerDetail
    {
        public static bool Active { get; private set; }
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static RenderPipelineAsset pipelineBefore;
        private static UniversalRenderPipelineAsset pipeline;
        private static float lodBiasBefore;
        private static FloraRange rangeBefore;
        private static bool rangeKept;
        private static float grassBefore;
        private static readonly float[] rangesBefore = new float[9];

        private static EarthLandscape landscape;
        private static VoxelPlanet Planet => TrailerKit.Miner.Planet;

        public static EarthLandscape Landscape => landscape ? landscape : landscape = Object.FindFirstObjectByType<EarthLandscape>();

        // ------------------------------------------------------------------ session

        public static void Begin(float shadows = 220, float grass = 80)
        {
            if (Active) return;
            Active = true;
            ShaderUtil.allowAsyncCompilation = false;
            pipelineBefore = QualitySettings.renderPipeline;
            var source = (UniversalRenderPipelineAsset)(pipelineBefore ? pipelineBefore : GraphicsSettings.defaultRenderPipeline);
            pipeline = Object.Instantiate(source);
            pipeline.name = "Trailer";
            pipeline.shadowDistance = shadows;
            pipeline.shadowCascadeCount = 4;
            pipeline.mainLightShadowmapResolution = 4096;
            pipeline.msaaSampleCount = 4;
            // The air of the stand-in planet ends its way at the depth of the scene.
            pipeline.supportsCameraDepthTexture = true;
            QualitySettings.renderPipeline = pipeline;
            lodBiasBefore = QualitySettings.lodBias;
            QualitySettings.lodBias = 100;

            grassBefore = GrassRenderer.Radius;
            GrassRenderer.Radius = grass;
            if (Landscape && Landscape.Grass) ((IDictionary)TrailerKit.Get(Landscape.Grass, "blocks")).Clear();
            rangesBefore[0] = Logistics.BeamNetwork.NearRange;
            rangesBefore[1] = Logistics.BeamNetwork.KeepRange;
            rangesBefore[2] = (float)Static(typeof(Logistics.BeamNetwork), "LivingRange").GetValue(null);
            rangesBefore[3] = (float)Static(typeof(Logistics.BeamNetwork), "OrbitRange").GetValue(null);
            rangesBefore[4] = Machines.RobotRig.FullDistance;
            rangesBefore[5] = Machines.RobotRig.ReducedDistance;
            rangesBefore[6] = Buildings.PumpRig.FullDistance;
            rangesBefore[7] = Buildings.PumpRig.ReducedDistance;
            rangesBefore[8] = Mining.GroundBreakRenderer.Reach;
            Logistics.BeamNetwork.NearRange = 900;
            Logistics.BeamNetwork.KeepRange = 950;
            Static(typeof(Logistics.BeamNetwork), "LivingRange").SetValue(null, 900f);
            Static(typeof(Logistics.BeamNetwork), "OrbitRange").SetValue(null, 900f);
            Machines.RobotRig.FullDistance = 900;
            Machines.RobotRig.ReducedDistance = 950;
            Buildings.PumpRig.FullDistance = 900;
            Buildings.PumpRig.ReducedDistance = 950;
            Mining.GroundBreakRenderer.Reach = 450;

            FloraRenderer.FixLevel(0, shadows + 20);
            Flora(700, 320, 520);
            var bloom = Art.PostEffects.Volume ? Art.PostEffects.Volume.profile : null;
            if (bloom && bloom.TryGet(out Bloom effect))
            {
                effect.highQualityFiltering.Override(true);
                // One pixel far above everything the game lights (a glint on a leaf under MSAA) must not grow into a ball of light.
                effect.clamp.Override(Mathf.Min(effect.clamp.value, 10f));
            }
            EditorApplication.playModeStateChanged -= Left;
            EditorApplication.playModeStateChanged += Left;
        }

        /// <summary>
        /// The most a single pixel gives to the bloom. From orbit a glowing plant is smaller than a pixel and is hit in one
        /// picture and missed in the next: with a low limit it stays a pixel instead of flashing up as a ball of light.
        /// </summary>
        public static void BloomLimit(float limit)
        {
            var profile = Art.PostEffects.Volume ? Art.PostEffects.Volume.profile : null;
            if (profile && profile.TryGet(out Bloom effect)) effect.clamp.Override(limit);
        }

        private static void Left(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode) End();
        }

        public static void End()
        {
            if (!Active) return;
            Active = false;
            EditorApplication.playModeStateChanged -= Left;
            // The setting of the project, not the value met at the start: a session that began inside another one met "off".
            ShaderUtil.allowAsyncCompilation = EditorSettings.asyncShaderCompilation;
            QualitySettings.renderPipeline = pipelineBefore;
            if (pipeline) Object.Destroy(pipeline);
            QualitySettings.lodBias = lodBiasBefore;
            GrassRenderer.Radius = grassBefore;
            Logistics.BeamNetwork.NearRange = rangesBefore[0];
            Logistics.BeamNetwork.KeepRange = rangesBefore[1];
            Static(typeof(Logistics.BeamNetwork), "LivingRange").SetValue(null, rangesBefore[2]);
            Static(typeof(Logistics.BeamNetwork), "OrbitRange").SetValue(null, rangesBefore[3]);
            Machines.RobotRig.FullDistance = rangesBefore[4];
            Machines.RobotRig.ReducedDistance = rangesBefore[5];
            Buildings.PumpRig.FullDistance = rangesBefore[6];
            Buildings.PumpRig.ReducedDistance = rangesBefore[7];
            Mining.GroundBreakRenderer.Reach = rangesBefore[8];
            FloraRenderer.FixLevel(-1);
            if (rangeKept) Table()[(int)FloraReach.High] = rangeBefore;
            rangeKept = false;
            FloraQuality.Reset();
            sunPinned = false;
            shellSpheres = -1;
            landscape = null;
        }

        private static FieldInfo Static(System.Type type, string name) => type.GetField(name, Any);

        private static FloraRange[] Table() => (FloraRange[])Static(typeof(FloraRange), "Table").GetValue(null);

        /// <summary>
        /// Drawing limits of the plants for the next shots. A plant is whole up to half of its limit (it thins out and grows
        /// in beyond), so a limit has to be twice the farthest distance at which plants are seen.
        /// </summary>
        public static void Flora(float trees, float under, float props)
        {
            var table = Table();
            if (!rangeKept) { rangeBefore = table[(int)FloraReach.High]; rangeKept = true; }
            var make = typeof(FloraRange).GetConstructor(Any, null, new[] { typeof(float), typeof(float), typeof(float) }, null);
            table[(int)FloraReach.High] = (FloraRange)make.Invoke(new object[] { trees, under, props });
            FloraQuality.Reach = FloraReach.High;
            FloraQuality.Preload = FloraPreload.Planet;
            var panel = Object.FindFirstObjectByType<UI.SettingsPanel>(FindObjectsInactive.Include);
            if (panel && panel.Settings != null) { panel.Settings.floraReach = FloraReach.High; panel.Settings.floraPreload = FloraPreload.Planet; }
            if (Landscape && Landscape.Flora && Landscape.Flora.Renderer) TrailerKit.Call(Landscape.Flora.Renderer, "SetLimits", true);
        }

        /// <summary>Plants at one level for every distance (0 near … 2 far): the far ones for pictures from orbit.</summary>
        public static void FloraLevel(int level) => FloraRenderer.FixLevel(level, pipeline ? pipeline.shadowDistance + 20 : 240);

        // ------------------------------------------------------------------ ground

        /// <summary>The ground neither loads nor unloads by itself while frozen; edits are meshed wherever they are.</summary>
        public static void Freeze(bool on) => typeof(VoxelPlanet).GetProperty("Streaming").SetValue(Planet, !on);

        /// <summary>Meshes the ground inside world spheres (centre, radius) now and leaves it frozen.</summary>
        public static int Load(IList<Vector4> spheres)
        {
            Freeze(false);
            foreach (var sphere in spheres) Planet.EnsureLoadedAround(sphere, sphere.w);
            Planet.FlushAllNow();
            Freeze(true);
            return Planet.MeshedChunks;
        }

        /// <summary>Meshes edits now and keeps the lumps of a break that are still waiting.</summary>
        public static void Flush() => TrailerKit.Call(Planet, "Flush", int.MaxValue, double.MaxValue);

        /// <summary>Removes the meshes farther than <paramref name="keep"/> metres from a world point (memory between shots).</summary>
        public static int Trim(Vector3 world, float keep)
        {
            var chunks = (IDictionary)TrailerKit.Get(Planet, "chunks");
            var gone = new List<Vector3Int>();
            Vector3 local = Planet.transform.InverseTransformPoint(world);
            int size = Planet.Data.CellsPerChunk;
            foreach (Vector3Int key in chunks.Keys)
                if ((((Vector3)key + Vector3.one * .5f) * size - local).sqrMagnitude > keep * keep) gone.Add(key);
            var unload = typeof(VoxelPlanet).GetMethod("Unload", Any, null, new[] { typeof(Vector3Int) }, null);
            foreach (var key in gone) unload.Invoke(Planet, new object[] { key });
            return gone.Count;
        }

        private static readonly Vector4[] shell = new Vector4[8];
        private static int shellSpheres = -1;
        private static readonly int ShellId = Shader.PropertyToID("_PHFarNear"), ShellCountId = Shader.PropertyToID("_PHFarNearCount"),
            CentreId = Shader.PropertyToID("_PH_PlanetCenter"), SunId = Shader.PropertyToID("_SunDirection");

        /// <summary>The far view is cut out inside these world spheres for the whole shot (at most 8); null lets the game decide.</summary>
        public static void PinShell(IList<Vector4> spheres)
        {
            shellSpheres = spheres == null ? -1 : Mathf.Min(8, spheres.Count);
            for (int i = 0; i < shellSpheres; i++)
            {
                Vector3 local = Planet.transform.InverseTransformPoint(spheres[i]);
                shell[i] = new Vector4(local.x, local.y, local.z, spheres[i].w - 2);
            }
        }

        public static void ShowShell(bool on)
        {
            if (Planet.FarShell && Planet.FarShell.gameObject.activeSelf != on) Planet.FarShell.gameObject.SetActive(on);
        }

        // ------------------------------------------------------------------ sun

        private static bool sunPinned, sunLocal;
        private static Vector3 toSun;

        /// <summary>The local afternoon sun of a place on the ground, as the game shows it to somebody standing there.</summary>
        public static Vector3 SunAt(Vector3 world)
        {
            var planet = Landscape.transform;
            return PlanetAtmosphere.LocalSunDirection((world - planet.position).normalized, planet.up, planet.forward);
        }

        /// <summary>One sun for the whole shot. <paramref name="local"/>: ground lighting (sky fill from above) as on the planet.</summary>
        public static void PinSun(Vector3 towardsSun, bool local = true)
        {
            sunPinned = true;
            sunLocal = local;
            toSun = towardsSun.normalized;
        }

        public static void ReleaseSun() => sunPinned = false;

        /// <summary>After every LateUpdate of the game: what the shot pins wins over what the game set for this picture.</summary>
        public static void BeforeRender()
        {
            if (!Application.isPlaying || !Active || !TrailerKit.Miner) return;
            if (shellSpheres >= 0)
            {
                Shader.SetGlobalVectorArray(ShellId, shell);
                Shader.SetGlobalFloat(ShellCountId, shellSpheres);
            }
            if (sunPinned && Landscape)
            {
                var sun = (Light)TrailerKit.Get(Landscape, "sunLight");
                var sky = (Material)TrailerKit.Get(Landscape, "sky");
                Vector3 c = Landscape.transform.position;
                Vector3 up = Vector3.Cross(toSun, Vector3.right).sqrMagnitude > .01f ? Vector3.right : Vector3.up;
                if (sun) sun.transform.rotation = Quaternion.LookRotation(-toSun, up);
                if (sky) sky.SetVector(SunId, toSun);
                Shader.SetGlobalVector(CentreId, new Vector4(c.x, c.y, c.z, sunLocal ? 1 : 0));
            }
        }

        // ------------------------------------------------------------------ things on the ground

        /// <summary>Every town, ruin and landmark of the sea floor stands complete and stays (no switching by distance).</summary>
        public static void Towns()
        {
            var towns = Landscape.Settlements;
            if (towns)
            {
                foreach (var group in (IEnumerable)TrailerKit.Get(towns, "groupList"))
                    ((Transform)TrailerKit.Get(group, "Root")).gameObject.SetActive(true);
                TrailerKit.Call(towns, "SpawnSome", int.MaxValue);
                towns.enabled = false;
            }
            var finds = Landscape.Finds;
            if (finds)
            {
                var instances = (System.Array)TrailerKit.Get(finds, "instances");
                for (int i = 0; i < instances.Length; i++)
                {
                    var instance = instances.GetValue(i) as Component;
                    if (instance) instance.gameObject.SetActive(true);
                    else TrailerKit.Call(finds, "Spawn", i);
                }
                finds.enabled = false;
            }
        }

        /// <summary>Every model with levels of detail shows its near one. Repeat after spawning something.</summary>
        public static int Lods()
        {
            var groups = Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var group in groups) group.ForceLOD(0);
            foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return groups.Length;
        }

        private static FieldInfo grassDirty, grassSource, grassBounds;
        private static MethodInfo grassBuild;

        /// <summary>Before the game's LateUpdate of every picture: plants, grass and props round the eye are complete now.</summary>
        public static void Complete(Vector3 eye)
        {
            var land = Landscape;
            if (!land) return;
            if (land.Flora && land.Flora.Renderer) land.Flora.Renderer.LoadAll(eye);
            if (land.Decoration && land.Decoration.enabled) land.Decoration.RefreshNow();
            var grass = land.Grass;
            if (!grass) return;
            float reach = GrassRenderer.Radius + 14;
            foreach (var chunk in ((IDictionary)TrailerKit.Get(grass, "chunks")).Values)
            {
                if (grassDirty == null)
                {
                    var type = chunk.GetType();
                    grassDirty = type.GetField("Dirty", Any);
                    grassSource = type.GetField("Source", Any);
                    grassBounds = type.GetField("Bounds", Any);
                    grassBuild = typeof(GrassRenderer).GetMethod("Build", Any, null, new[] { type }, null);
                }
                if (!(bool)grassDirty.GetValue(chunk) || !(Object)grassSource.GetValue(chunk)) continue;
                if (((Bounds)grassBounds.GetValue(chunk)).SqrDistance(eye) < reach * reach) grassBuild.Invoke(grass, new[] { chunk });
            }
        }

        // ------------------------------------------------------------------ gate

        private static int lateBefore = -1;

        public static void ResetGate() => lateBefore = Landscape && Landscape.Flora && Landscape.Flora.Renderer ? Landscape.Flora.Renderer.LateSectors : -1;

        /// <summary>What is still loading or changing in this picture, or null if it is complete.</summary>
        public static string Problems()
        {
            var planet = Planet;
            string text = null;
            if (planet.PendingRebuilds > 0) text += $" Gelände {planet.PendingRebuilds}";
            if (planet.CutsPending) text += " Schnitt";
            if (shellSpheres < 0 && planet.FarShell && planet.FarShell.gameObject.activeSelf && planet.FarShell.PendingTiles > 0) text += $" Fernschale {planet.FarShell.PendingTiles}";
            var flora = Landscape && Landscape.Flora ? Landscape.Flora.Renderer : null;
            if (flora)
            {
                if (flora.PendingSectors > 0) text += $" Pflanzen {flora.PendingSectors}";
                if (lateBefore >= 0 && flora.LateSectors != lateBefore) { text += $" Pflanzen spät {flora.LateSectors - lateBefore}"; lateBefore = flora.LateSectors; }
            }
            if (ShaderUtil.anythingCompiling) text += " Shader";
            return text;
        }
    }
}
