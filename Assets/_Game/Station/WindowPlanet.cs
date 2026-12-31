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
    /// sees, and new snapshots follow what is mined and pumped. Only a picture: drawn by every machine for itself, never
    /// saved or sent. The hub enables it while the camera is aboard; from the ground it would be a giant ball in the sky.
    /// </summary>
    public sealed class WindowPlanet : MonoBehaviour
    {
        /// <summary>Quads per face edge of the halo's shell; its glow is calculated per pixel, the mesh only has to enclose it.</summary>
        private const int HaloQuads = 12;
        private static readonly int RadiiId = Shader.PropertyToID("_Radii");

        private VoxelPlanet planet;
        private EarthMining crew;
        private Mesh haloMesh;
        private Material haloMaterial;
        private bool working;
        private int minedShown = -1, waterShown = -1;
        private float startedAt = float.NegativeInfinity;

        /// <summary>The globe itself, in planet metres under this object's scale; inactive while it is not shown.</summary>
        public PlanetGlobe Globe { get; private set; }
        /// <summary>The first snapshot is complete: from then on there is always a whole globe to show.</summary>
        public bool Complete { get; private set; }
        /// <summary>The stand-in is drawn now.</summary>
        public bool Shown => Globe && Globe.gameObject.activeInHierarchy;

        public void Initialize(VoxelPlanet moon)
        {
            planet = moon;
            Globe = PlanetGlobe.Create(transform, "WindowPlanet");
            Globe.Blend = WindowPlanetRules.BiomeBlend;
            Globe.gameObject.SetActive(false);
            BuildHalo(planet.Earth != null ? planet.Earth.Radius : planet.Data.Radius);
            enabled = false;
        }

        /// <summary>The crew member of this machine: knows the water lines and whether a cutscene has the camera.</summary>
        public void Bind(EarthMining owner) => crew = owner;

        /// <summary>The camera belongs to a cutscene, which may fly past the station: the live planet is its stage.</summary>
        public bool Withheld => crew && crew.Menu == FieldMenu.Cutscene;

        private void OnEnable()
        {
            if (!Globe) return;
            Place();
            Globe.gameObject.SetActive(Complete);
        }

        private void OnDisable()
        {
            if (Globe) Globe.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!planet || !Globe) return;
            Place();
            Follow();
        }

        /// <summary>On the line to the planet's centre, turned like the planet.</summary>
        private void Place()
        {
            Vector3 station = transform.parent.position, centre = planet.transform.position;
            transform.SetPositionAndRotation(WindowPlanetRules.Position(station, centre), planet.transform.rotation);
            float radius = planet.Earth != null ? planet.Earth.Radius : planet.Data.Radius;
            transform.localScale = Vector3.one * WindowPlanetRules.Scale((centre - station).magnitude, radius);
        }

        /// <summary>Goes on with the running snapshot, or starts one once the planet has changed.</summary>
        private void Follow()
        {
            if (working)
            {
                if (!Globe.Step(WindowPlanetRules.SnapshotMilliseconds)) return;
                working = false;
                if (Complete) return;
                // Never half a globe: the live planet stays in the window until all six faces are there.
                Complete = true;
                Globe.gameObject.SetActive(true);
                return;
            }
            var levels = crew && crew.Landscape ? crew.Landscape.Water : null;
            int mined = planet.Data.RemovedCount, water = levels != null ? levels.ShownRevision : 0;
            if (!WindowPlanetRules.SnapshotDue(minedShown, mined, waterShown, water, Time.unscaledTime - startedAt)) return;
            // The globe reads craters from the far view, which works off large changes (loading, a blast) over many frames:
            // what is taken before it is done does not count as the current state.
            minedShown = planet.FarShell && planet.FarShell.PendingTiles > 0 ? -1 : mined;
            waterShown = water;
            startedAt = Time.unscaledTime;
            Globe.Begin(planet.Earth, planet, levels, WindowPlanetRules.Quads);
            working = true;
        }

        /// <summary>A shell round the globe, in planet metres like it: a thin glow of air just outside the limb.</summary>
        private void BuildHalo(float radius)
        {
            int perFace = GlobeMath.VerticesPerFace(HaloQuads), indicesPerFace = GlobeMath.IndicesPerFace(HaloQuads);
            var vertices = new Vector3[perFace * GlobeMath.Faces];
            var indices = new int[indicesPerFace * GlobeMath.Faces];
            var side = new ushort[indicesPerFace];
            // A little larger than the glow: the flat quads must not cut its edge.
            float shell = radius * WindowPlanetRules.HaloReach * 1.01f;
            for (int face = 0; face < GlobeMath.Faces; face++)
            {
                int first = face * perFace;
                for (int j = 0; j <= HaloQuads; j++)
                for (int i = 0; i <= HaloQuads; i++)
                    vertices[first + j * (HaloQuads + 1) + i] = GlobeMath.Direction(face, i, j, HaloQuads) * shell;
                GlobeMath.FillIndices(side, HaloQuads, GlobeMath.RunsOutward(face));
                for (int k = 0; k < side.Length; k++) indices[face * indicesPerFace + k] = first + side[k];
            }
            haloMesh = new Mesh { name = "Lufthülle" };
            haloMesh.SetVertices(vertices);
            haloMesh.SetTriangles(indices, 0);
            haloMesh.RecalculateBounds();
            haloMaterial = new Material(Resources.Load<Shader>("WindowPlanetHalo")) { name = "Lufthülle (Laufzeit)" };
            haloMaterial.SetVector(RadiiId, new Vector4(radius, radius * WindowPlanetRules.HaloReach, 0, 0));
            var halo = new GameObject("Lufthülle", typeof(MeshFilter), typeof(MeshRenderer));
            halo.transform.SetParent(Globe.transform, false);
            halo.GetComponent<MeshFilter>().sharedMesh = haloMesh;
            var renderer = halo.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = haloMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void OnDestroy()
        {
            if (haloMesh) Destroy(haloMesh);
            if (haloMaterial) Destroy(haloMaterial);
        }
    }
}
