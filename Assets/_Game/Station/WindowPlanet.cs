using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The planet as the windows of the station show it: a whole globe (<see cref="PlanetGlobe"/>) in front of the live
    /// planet, of which only the loaded terrain and a coarse far view would be seen from 900 m. Place and size come from
    /// <see cref="WindowPlanetRules"/>; it turns with the real planet, so the ground below the station is the ground one
    /// sees, and new snapshots follow what is mined and pumped. The mesh gives its shape, the maps of
    /// <see cref="PlanetSurfaceMaps"/> what a satellite would see: coasts, biomes, relief, pits, the lights of the crew's own
    /// base; two shells carry the clouds and the air. Only a picture: drawn by every machine for itself, never saved or
    /// sent. The hub enables it while the camera is aboard; from the ground it would be a giant ball in the sky.
    /// </summary>
    public sealed class WindowPlanet : MonoBehaviour
    {
        /// <summary>Quads per face edge of the shells; what they show is calculated per pixel, the mesh only has to be round.</summary>
        private const int ShellQuads = 24;
        /// <summary>Texels per face edge of the level of the night map that thins the clouds: patches of about 8 m.</summary>
        private const int ClearingTexels = 64;
        /// <summary>Metres between two lights of the base at least: closer ones are one light from up here.</summary>
        private const float LampSpacing = 3;
        private static readonly int ShellId = Shader.PropertyToID("_Shell"), AirId = Shader.PropertyToID("_Air"),
            CoverId = Shader.PropertyToID("_Cover"), WeatherId = Shader.PropertyToID("_Weather");

        private VoxelPlanet planet;
        private EarthMining crew;
        private Mesh haloMesh, cloudMesh;
        private Material haloMaterial, cloudMaterial;
        private bool working, shaped, whole;
        private int minedShown = -1, waterShown = -1, baseShown = -1;
        private float startedAt = float.NegativeInfinity;
        private readonly Vector4[] lampAt = new Vector4[PlanetSurfaceMaps.MaxLamps], lampColour = new Vector4[PlanetSurfaceMaps.MaxLamps];
        private int lamps;
        /// <summary>A building had no model yet at the last look (loading): look again then.</summary>
        private float lampsAgain = float.PositiveInfinity;

        /// <summary>The globe itself, in planet metres under this object's scale; inactive while it is not shown.</summary>
        public PlanetGlobe Globe { get; private set; }
        /// <summary>Its colours, relief, lights and clouds; null before the first look out of a window.</summary>
        public PlanetSurfaceMaps Maps { get; private set; }
        /// <summary>A whole globe with its maps is there to be shown.</summary>
        public bool Complete => whole && Maps != null && Maps.Ready;
        /// <summary>The stand-in is drawn now.</summary>
        public bool Shown => Globe && Globe.gameObject.activeInHierarchy;

        public void Initialize(VoxelPlanet moon)
        {
            planet = moon;
            Globe = PlanetGlobe.Create(transform, "WindowPlanet");
            Globe.Dug = TakeDug;
            Globe.gameObject.SetActive(false);
            float radius = planet.Earth != null ? planet.Earth.Radius : planet.Data.Radius;
            // A little larger than the air: the flat quads must not cut its edge.
            haloMaterial = Shell("Lufthülle", "WindowPlanetHalo", radius * WindowPlanetRules.HaloReach * 1.01f, out haloMesh);
            cloudMaterial = Shell("Wolken", "WindowPlanetClouds", radius * WindowPlanetRules.CloudReach, out cloudMesh);
            Vector4 shell = Globe.Look.GetVector(ShellId);
            shell.x = radius;
            shell.y = radius * WindowPlanetRules.HaloReach;
            Globe.Look.SetVector(ShellId, shell);
            enabled = false;
        }

        /// <summary>The crew member of this machine: knows the water lines, the base and whether a cutscene has the camera.</summary>
        public void Bind(EarthMining owner)
        {
            crew = owner;
            baseShown = -1;
        }

        /// <summary>The camera belongs to a cutscene, which may fly past the station: the live planet is its stage.</summary>
        public bool Withheld => crew && crew.Menu == FieldMenu.Cutscene;

        private void OnEnable()
        {
            if (!Globe) return;
            CancelInvoke(nameof(GiveBack));
            Place();
            Dress();
            Globe.gameObject.SetActive(Complete);
        }

        private void OnDisable()
        {
            if (!Globe) return;
            Globe.gameObject.SetActive(false);
            if (Maps != null) Invoke(nameof(GiveBack), WindowPlanetRules.ReleaseSeconds);
        }

        /// <summary>Nobody has been aboard for a while: the memory of the maps goes back until the next visit.</summary>
        private void GiveBack()
        {
            if (enabled || Maps == null) return;
            Maps.Release();
            working = shaped = false;
            // A snapshot that was under way is started again.
            if (!Globe.Ready) minedShown = -1;
        }

        private void LateUpdate()
        {
            if (!planet || !Globe) return;
            Place();
            Dress();
            Follow();
            // Never half a globe: the live planet stays in the window until all faces and maps are there.
            if (Globe.gameObject.activeSelf != Complete) Globe.gameObject.SetActive(Complete);
        }

        /// <summary>On the line to the planet's centre, turned like the planet.</summary>
        private void Place()
        {
            Vector3 station = transform.parent.position, centre = planet.transform.position;
            transform.SetPositionAndRotation(WindowPlanetRules.Position(station, centre), planet.transform.rotation);
            float radius = planet.Earth != null ? planet.Earth.Radius : planet.Data.Radius;
            transform.localScale = Vector3.one * WindowPlanetRules.Scale((centre - station).magnitude, radius);
        }

        /// <summary>The clouds drift; clouds and air take their values from the material of the planet.</summary>
        private void Dress()
        {
            var look = Globe.Look;
            Vector4 shell = look.GetVector(ShellId);
            float clearing = Maps != null && Maps.Size > 0 ? Mathf.Max(0, Mathf.Log(Maps.Size * .5f / ClearingTexels, 2)) : 0;
            var weather = new Vector4(WindowPlanetRules.CloudAngle(Time.timeAsDouble, WindowPlanetRules.WeatherTurn),
                WindowPlanetRules.CloudAngle(Time.timeAsDouble, WindowPlanetRules.StreakTurn), shell.x * WindowPlanetRules.CloudReach, clearing);
            look.SetVector(WeatherId, weather);
            cloudMaterial.SetVector(WeatherId, weather);
            cloudMaterial.SetVector(CoverId, look.GetVector(CoverId));
            cloudMaterial.SetVector(ShellId, shell);
            haloMaterial.SetVector(ShellId, shell);
            Color air = look.GetColor(AirId);
            cloudMaterial.SetColor(AirId, air);
            haloMaterial.SetColor(AirId, air);
        }

        /// <summary>
        /// Goes on with the running snapshot (first the mesh, then the maps, a little every frame), or starts one once the
        /// planet has changed.
        /// </summary>
        private void Follow()
        {
            Maps ??= new PlanetSurfaceMaps(planet.Earth);
            int size = PlanetSurfaceMaps.FaceSize(QualitySettings.GetQualityLevel(), QualitySettings.count, SystemInfo.graphicsMemorySize);
            var levels = crew && crew.Landscape ? crew.Landscape.Water : null;
            if (working)
            {
                if (!shaped)
                {
                    if (!Globe.Step(WindowPlanetRules.SnapshotMilliseconds)) return;
                    shaped = whole = true;
                    Bake(levels, size);
                    return;
                }
                if (Maps.Step()) working = false;
                return;
            }
            if (Maps.Working)
            {
                Maps.Step();
                return;
            }
            int mined = planet.Data.RemovedCount, water = levels != null ? levels.ShownRevision : 0;
            if (WindowPlanetRules.SnapshotDue(minedShown, mined, waterShown, water, Time.unscaledTime - startedAt))
            {
                // The globe reads craters from the far view, which works off large changes (loading, a blast) over many
                // frames: what is taken before it is done does not count as the current state.
                minedShown = planet.FarShell && planet.FarShell.PendingTiles > 0 ? -1 : mined;
                waterShown = water;
                startedAt = Time.unscaledTime;
                Globe.Begin(planet.Earth, planet, levels, WindowPlanetRules.Quads);
                working = true;
                shaped = false;
            }
            else if (whole && Maps.Lost(size))
            {
                // Same planet, but its maps are gone or the quality level has changed.
                working = shaped = true;
                Bake(levels, size);
            }
            else if (LookForLamps()) Maps.BeginNight();
        }

        private void Bake(Planets.WaterLevels levels, int size)
        {
            LookForLamps();
            Maps.Begin(levels, size);
            Maps.Show(Globe.Look);
            Maps.Show(cloudMaterial);
        }

        private void TakeDug(int face, float[] metres, int width) => Maps?.SetDug(face, metres, width);

        /// <summary>
        /// The lights of the crew's own base: the cannon, the landing pad and every building. True if they have changed since
        /// the last look; asks one counter a frame.
        /// </summary>
        private bool LookForLamps()
        {
            var buildings = crew ? crew.Buildings : null;
            int now = buildings ? buildings.Revision : 0;
            if (Maps == null || (now == baseShown && Time.unscaledTime < lampsAgain)) return false;
            baseShown = now;
            lampsAgain = float.PositiveInfinity;
            lamps = 0;
            if (crew)
            {
                if (crew.Elevator) Lamp(crew.Elevator.transform.position, 3.4f, new Color(1, .93f, .80f), 1);
                if (crew.BasePad) Lamp(crew.BasePad.transform.position, 1.6f, new Color(.62f, .86f, 1), .8f);
            }
            for (int i = 0; buildings && i < buildings.Ledger.Count; i++)
            {
                var root = buildings.RootOf(buildings.Ledger[i].Id);
                if (root) Lamp(root.position, 1.5f, new Color(1, .84f, .62f), .85f);
                else lampsAgain = Time.unscaledTime + 5;
            }
            Maps.SetLamps(lampAt, lampColour, lamps);
            return true;
        }

        private void Lamp(Vector3 world, float reach, Color colour, float strength)
        {
            Vector3 local = planet.transform.InverseTransformPoint(world);
            if (lamps >= lampAt.Length || local.sqrMagnitude < 1) return;
            float apart = LampSpacing / local.magnitude;
            Vector3 at = local.normalized;
            for (int i = 0; i < lamps; i++) if (((Vector3)lampAt[i] - at).sqrMagnitude < apart * apart) return;
            lampAt[lamps] = new Vector4(at.x, at.y, at.z, reach);
            lampColour[lamps++] = (Vector4)colour.linear * strength;
        }

        /// <summary>A round shell about the globe, in planet metres like it.</summary>
        private Material Shell(string label, string shader, float radius, out Mesh mesh)
        {
            int perFace = GlobeMath.VerticesPerFace(ShellQuads), indicesPerFace = GlobeMath.IndicesPerFace(ShellQuads);
            var vertices = new Vector3[perFace * GlobeMath.Faces];
            var indices = new int[indicesPerFace * GlobeMath.Faces];
            var side = new ushort[indicesPerFace];
            for (int face = 0; face < GlobeMath.Faces; face++)
            {
                int first = face * perFace;
                for (int j = 0; j <= ShellQuads; j++)
                for (int i = 0; i <= ShellQuads; i++)
                    vertices[first + j * (ShellQuads + 1) + i] = GlobeMath.Direction(face, i, j, ShellQuads) * radius;
                GlobeMath.FillIndices(side, ShellQuads, GlobeMath.RunsOutward(face));
                for (int k = 0; k < side.Length; k++) indices[face * indicesPerFace + k] = first + side[k];
            }
            mesh = new Mesh { name = label };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            var material = new Material(Resources.Load<Shader>(shader)) { name = label + " (Laufzeit)" };
            var shell = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            shell.transform.SetParent(Globe.transform, false);
            shell.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = shell.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return material;
        }

        private void OnDestroy()
        {
            Maps?.Dispose();
            if (haloMesh) Destroy(haloMesh);
            if (haloMaterial) Destroy(haloMaterial);
            if (cloudMesh) Destroy(cloudMesh);
            if (cloudMaterial) Destroy(cloudMaterial);
        }
    }
}
