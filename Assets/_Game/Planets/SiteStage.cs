using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Shows the excavation sites in the world: gives every spawned ruin its <see cref="SiteReveal"/>, keeps it asleep or
    /// awake as <see cref="ExcavationSites"/> says, and holds everything the animation needs, built once (line materials,
    /// two lights, two particle systems). Walls, stairs and quays are no sites; their lines wake up with their city.
    /// </summary>
    public sealed class SiteStage : MonoBehaviour
    {
        /// <summary>Animations that can run at the same time; a further one shows its end state at once.</summary>
        public const int Places = 2;
        public const float LightPeak = 260, LightRange = 46;
        private const float DustPerSecond = 130;

        /// <summary>What one running animation uses.</summary>
        internal sealed class Show
        {
            public Material Lines;
            public Light Light;
            public bool Used;
        }

        private readonly Show[] shows = new Show[Places];
        private readonly Dictionary<int, SiteReveal> reveals = new Dictionary<int, SiteReveal>();
        private readonly Dictionary<string, MasonryBox[]> masonry = new Dictionary<string, MasonryBox[]>();
        private ExcavationSites sites;
        private IReadOnlyList<BakedWorld.Structure> structures;
        private CoastSettlements settlements;
        private Material asleep, awake, dustFinish, glintFinish;
        private ParticleSystem dust, glints;
        private Mesh mote;
        private float dustDebt;

        internal void Initialize(VoxelPlanet planet, CoastSettlements cities, ExcavationSites digs)
        {
            sites = digs;
            settlements = cities;
            structures = planet.Earth?.Baked?.Structures;
            if (structures == null || !settlements) return;
            var shader = Resources.Load<Shader>("SiteLines");
            if (shader)
            {
                asleep = new Material(shader) { name = "Wasserlinien schlafend" };
                awake = new Material(shader) { name = "Wasserlinien wach" };
                awake.SetFloat("_Level", 1e6f);
            }
            mote = Octahedron();
            dustFinish = FieldProps.Finish();
            glintFinish = FieldProps.Finish();
            glintFinish.SetFloat("_Glow", 3f);
            dust = Particles("Grabungsstaub", dustFinish, 700, true);
            glints = Particles("Linienfunken", glintFinish, 200, false);
            for (int i = 0; i < Places; i++)
            {
                var light = new GameObject("Weckruf " + i).AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.type = LightType.Point;
                light.color = new Color(.5f, 1f, .92f);
                light.range = LightRange;
                light.shadows = LightShadows.None;
                light.enabled = false;
                shows[i] = new Show { Light = light, Lines = shader ? new Material(shader) { name = "Wasserlinien Weckruf " + i } : null };
            }
            settlements.StructureSpawned += Attach;
            for (int i = 0; i < structures.Count; i++)
            {
                var standing = settlements.InstanceOf(i);
                if (standing) Attach(i, standing.gameObject);
            }
        }

        /// <summary>The ruin of a structure as it stands now, or null (not spawned, no model).</summary>
        public SiteReveal RevealOf(int structure) => reveals.TryGetValue(structure, out var reveal) && reveal ? reveal : null;

        private void Attach(int structure, GameObject instance)
        {
            if (!instance || structure < 0 || structure >= structures.Count || !StructureSpecs.TryGet(structures[structure].Model, out var spec)) return;
            if (!instance.TryGetComponent<SiteReveal>(out var reveal)) reveal = instance.AddComponent<SiteReveal>();
            reveals[structure] = reveal;
            reveal.Initialize(this, spec, ShouldBeAwake(structure));
        }

        private bool ShouldBeAwake(int structure)
        {
            if (sites.IsSite(structure)) return sites.IsDone(structure);
            sites.GroupState(structures[structure].Group, out int done, out int all);
            return all > 0 && done == all;
        }

        /// <summary>Every ruin shows the state of its site at once (load, join, host update); running animations go on.</summary>
        public void Refresh()
        {
            foreach (var pair in reveals)
            {
                if (!pair.Value) continue;
                bool wanted = ShouldBeAwake(pair.Key);
                if (pair.Value.Playing && wanted) continue;
                if (pair.Value.Playing || pair.Value.IsAwake != wanted) pair.Value.Set(wanted);
            }
        }

        /// <summary>A site was finished just now: its ruin plays the change once, everything that wakes with it follows.</summary>
        public void Play(int structure)
        {
            var reveal = RevealOf(structure);
            if (reveal) reveal.Play();
            Refresh();
        }

        // ------------------------------------------------------------------ used by SiteReveal

        internal Material LineMaterial(bool lit) => lit ? awake : asleep;

        internal bool TryBegin(out Show show)
        {
            foreach (var free in shows)
            {
                if (free == null || free.Used || !free.Lines) continue;
                free.Used = true;
                free.Light.intensity = 0;
                free.Light.enabled = true;
                show = free;
                return true;
            }
            show = null;
            return false;
        }

        internal void Finish(Show show)
        {
            show.Used = false;
            if (show.Light) show.Light.enabled = false;
        }

        /// <summary>Earth runs down the hull: the source sinks from the top to the foot while <paramref name="progress"/> goes 0 → 1.</summary>
        internal void Dust(Transform ruin, Vector3 half, float height, float progress, float seconds)
        {
            if (!dust) return;
            if (!dust.isPlaying) dust.Play();
            Vector3 up = ruin.up;
            dustDebt = Mathf.Min(dustDebt + seconds * DustPerSecond * (1 - .5f * progress), 12);
            float top = Mathf.Lerp(height, height * .15f, progress);
            for (; dustDebt >= 1; dustDebt--)
            {
                Vector3 side = Edge(ruin, half, Random.value, out Vector3 outward);
                float shade = Random.Range(.8f, 1.1f);
                Emit(dust, ruin.position + side + up * (top * Random.Range(.55f, 1f)), outward * Random.Range(.3f, 1.4f) - up * Random.Range(1.5f, 5f),
                    Random.Range(.25f, 1.1f), Random.Range(.8f, 1.7f), new Color(.56f * shade, .47f * shade, .38f * shade));
            }
        }

        /// <summary>A ring of sparks at the water line that just lit up.</summary>
        internal void Glints(Transform ruin, Vector3 half, float height)
        {
            if (!glints) return;
            if (!glints.isPlaying) glints.Play();
            Vector3 up = ruin.up;
            for (int i = 0; i < 28; i++)
            {
                Vector3 side = Edge(ruin, half, (i + Random.value) / 28, out Vector3 outward);
                Emit(glints, ruin.position + side + up * (height + Random.Range(-.2f, .2f)), outward * Random.Range(.6f, 2.2f) + up * Random.Range(.2f, 1.2f),
                    Random.Range(.08f, .2f), Random.Range(.5f, 1.2f), new Color(.45f, 1f, .9f));
            }
        }

        /// <summary>Point on the edge of the footprint (world offset from the foot), <paramref name="way"/> 0 … 1 around it.</summary>
        private static Vector3 Edge(Transform ruin, Vector3 half, float way, out Vector3 outward)
        {
            Vector3 x = ruin.right, z = ruin.forward;
            float along = way * 2 * (half.x + half.z) * 2;
            float a = 2 * half.x, b = 2 * half.z;
            if (along < a) { outward = z; return x * (along - half.x) + z * half.z; }
            along -= a;
            if (along < b) { outward = x; return x * half.x + z * (half.z - along); }
            along -= b;
            if (along < a) { outward = -z; return x * (half.x - along) - z * half.z; }
            along -= a;
            outward = -x;
            return -x * half.x + z * (along - half.z);
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float lifetime, Color colour)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = lifetime, startColor = colour,
                rotation3D = new Vector3(Random.value * 360, Random.value * 360, 0)
            };
            system.Emit(emit, 1);
        }

        private ParticleSystem Particles(string label, Material material, int max, bool cloud)
        {
            var system = new GameObject(label).AddComponent<ParticleSystem>();
            system.transform.SetParent(transform, false);
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = cloud
                ? new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .3f), new Keyframe(.3f, 1), new Keyframe(1, 0)))
                : new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mote;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            return system;
        }

        private static Mesh Octahedron()
        {
            var points = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5 };
            var vertices = new Vector3[faces.Length];
            var colours = new Color32[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = points[faces[i]] * .5f;
                colours[i] = new Color32(255, 255, 255, 255);
                triangles[i] = i;
            }
            var mesh = new Mesh { name = "Grabungsstaub", vertices = vertices, colors32 = colours, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ masonry

        /// <summary>
        /// Solid bodies of a model for <see cref="ExcavationSites"/>, from the collision proxies of its prefab
        /// (<c>COL_*</c>): boxes as they are, meshes as their bounds when they fill most of them. Read once per model.
        /// </summary>
        internal MasonryBox[] MasonryOf(CoastModelSet models, string model)
        {
            if (masonry.TryGetValue(model, out var known)) return known;
            var prefab = models ? models.Find(model) : null;
            var list = new List<MasonryBox>();
            if (prefab)
            {
                var root = prefab.transform;
                foreach (var collider in prefab.GetComponentsInChildren<Collider>(true))
                {
                    Bounds bounds;
                    if (collider is BoxCollider box) bounds = new Bounds(box.center, box.size);
                    else if (collider is MeshCollider body && body.sharedMesh && Fills(body.sharedMesh)) bounds = body.sharedMesh.bounds;
                    else continue;
                    var part = collider.transform;
                    Vector3 scale = part.lossyScale, own = root.lossyScale;
                    var half = new Vector3(Mathf.Abs(bounds.extents.x * scale.x / own.x), Mathf.Abs(bounds.extents.y * scale.y / own.y),
                        Mathf.Abs(bounds.extents.z * scale.z / own.z));
                    list.Add(new MasonryBox(root.InverseTransformPoint(part.TransformPoint(bounds.center)),
                        Quaternion.Inverse(root.rotation) * part.rotation, half));
                }
            }
            return masonry[model] = list.ToArray();
        }

        /// <summary>The closed mesh fills most of its bounding box, so the box may stand for it.</summary>
        private static bool Fills(Mesh mesh)
        {
            if (!mesh.isReadable) return false;
            Vector3 size = mesh.bounds.size;
            float box = size.x * size.y * size.z;
            if (!(box > 1e-4f)) return false;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            Vector3 centre = mesh.bounds.center;
            float volume = 0;
            for (int i = 0; i + 2 < triangles.Length; i += 3)
                volume += Vector3.Dot(vertices[triangles[i]] - centre, Vector3.Cross(vertices[triangles[i + 1]] - centre, vertices[triangles[i + 2]] - centre)) / 6;
            return Mathf.Abs(volume) >= box * .7f;
        }

        private void OnDestroy()
        {
            if (settlements) settlements.StructureSpawned -= Attach;
            foreach (var show in shows) if (show != null && show.Lines) Destroy(show.Lines);
            if (asleep) Destroy(asleep);
            if (awake) Destroy(awake);
            if (dustFinish) Destroy(dustFinish);
            if (glintFinish) Destroy(glintFinish);
            if (mote) Destroy(mote);
        }
    }
}
