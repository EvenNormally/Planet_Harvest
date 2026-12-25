using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// The few plants that are falling right now (pooled, visual only): shake, tip over away from the cutter, a cloud of
    /// leaves on impact, then they shrink away. Small plants shake and burst. When all places are taken the oldest fall
    /// ends early.
    /// </summary>
    internal sealed class FloraFalls : MonoBehaviour
    {
        /// <summary>Plants that can fall at the same time.</summary>
        public const int Places = 8;
        private const int LeavesAlive = 260;
        private const float ShakeSeconds = .28f, TipSeconds = 1.05f, RestSeconds = .35f, FadeSeconds = .5f, SmallSeconds = .32f;
        /// <summary>Where a fallen trunk comes to rest (degrees from upright).</summary>
        private const float LyingAngle = 84;

        private sealed class Fall
        {
            public Transform Body;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public PlantInfo Plant;
            public Quaternion Upright;
            public Vector3 Axis;
            public float Age;
            public bool Active, Tree, Burst;
        }

        private readonly Fall[] falls = new Fall[Places];
        private FloraCatalog catalog;
        private ParticleSystem leaves;
        private Material leafFinish;
        private Mesh leaf;
        private int running;
        /// <summary>Places without a falling plant.</summary>
        public int Free => Places - running;

        public void Prepare(VoxelPlanet planet, FloraCatalog source)
        {
            catalog = source && source.IsReady ? source : null;
            if (!catalog) return;
            for (int i = 0; i < falls.Length; i++)
            {
                var body = new GameObject("Fällt", typeof(MeshFilter), typeof(MeshRenderer));
                body.transform.SetParent(transform, false);
                body.SetActive(false);
                var fall = falls[i] = new Fall
                {
                    Body = body.transform, Filter = body.GetComponent<MeshFilter>(), Renderer = body.GetComponent<MeshRenderer>()
                };
                fall.Renderer.sharedMaterial = catalog.Material;
                fall.Renderer.SetPropertyBlock(FloraRenderer.Properties(true));
            }
            leaf = Leaf();
            leafFinish = FieldProps.Finish();
            var cloud = new GameObject("Blattwolke");
            cloud.transform.SetParent(transform, false);
            leaves = cloud.AddComponent<ParticleSystem>();
            leaves.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = leaves.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = LeavesAlive;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = leaves.emission;
            emission.enabled = false;
            var shape = leaves.shape;
            shape.enabled = false;
            var renderer = cloud.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = leaf;
            renderer.sharedMaterial = leafFinish;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void OnDestroy()
        {
            if (leafFinish) Destroy(leafFinish);
            if (leaf) Destroy(leaf);
        }

        public void Fell(in PlantInfo plant, bool tree, Vector3 worldAway)
        {
            if (!catalog) return;
            var entry = catalog.Find((FloraSpecies)plant.Species);
            var mesh = entry?.MeshOf(plant.Variant, tree ? 1 : 0);
            var near = entry?.MeshOf(plant.Variant, 0);
            var camera = Camera.main;
            if (near && camera && (camera.transform.position - transform.TransformPoint(plant.Position)).sqrMagnitude
                < FloraRenderer.TreeNear * FloraRenderer.TreeNear) mesh = near;
            if (!mesh) return;
            var fall = falls[0];
            foreach (var place in falls)
            {
                if (!place.Active) { fall = place; break; }
                if (place.Age > fall.Age) fall = place;
            }
            if (!fall.Active) running++;
            else if (!fall.Burst) Burst(fall.Plant);
            fall.Active = true;
            fall.Plant = plant;
            fall.Tree = tree;
            fall.Age = 0;
            fall.Burst = false;
            fall.Upright = FloraShape.Rotation(plant);
            Vector3 up = plant.Position.normalized;
            Vector3 away = Vector3.ProjectOnPlane(transform.InverseTransformDirection(worldAway), up);
            if (away.sqrMagnitude < 1e-4f) away = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right);
            fall.Axis = Vector3.Cross(up, away.normalized);
            fall.Filter.sharedMesh = mesh;
            fall.Body.localPosition = plant.Position;
            fall.Body.localRotation = fall.Upright;
            fall.Body.localScale = Vector3.one * plant.Scale;
            fall.Body.gameObject.SetActive(true);
            if (tree) SoundBoard.PlayAt(SoundId.TreeCrack, transform.TransformPoint(plant.Position), 1, Pitch(plant));
        }

        /// <summary>Tall trees break and land deeper (the bank adds a little spread of its own).</summary>
        private static float Pitch(in PlantInfo plant) => Mathf.Lerp(1.12f, .88f, Mathf.InverseLerp(4, 18, plant.Height));

        /// <summary>Leaves and the sound of a small plant that goes at once.</summary>
        public void Vanish(in PlantInfo plant)
        {
            Burst(plant);
            SoundBoard.PlayAt(SoundId.BushPop, transform.TransformPoint(plant.Position));
        }

        private void Update()
        {
            if (running == 0) return;
            float step = Time.deltaTime;
            foreach (var fall in falls)
            {
                if (fall == null || !fall.Active) continue;
                fall.Age += step;
                if (fall.Tree) Tip(fall);
                else Pop(fall);
            }
        }

        private void Pop(Fall fall)
        {
            float t = fall.Age / SmallSeconds;
            if (!fall.Burst && t > .45f) { fall.Burst = true; Vanish(fall.Plant); }
            if (t >= 1) { End(fall); return; }
            float shake = Mathf.Sin(fall.Age * 62) * 9 * (1 - t);
            fall.Body.localRotation = Quaternion.AngleAxis(shake + t * t * 50, fall.Axis) * fall.Upright;
            fall.Body.localScale = Vector3.one * (fall.Plant.Scale * (1 - t * t));
        }

        private void Tip(Fall fall)
        {
            float age = fall.Age;
            if (age < ShakeSeconds)
            {
                fall.Body.localRotation = Quaternion.AngleAxis(Mathf.Sin(age * 55) * 1.6f * (1 - age / ShakeSeconds), fall.Axis) * fall.Upright;
                return;
            }
            age -= ShakeSeconds;
            // Falls like a pendulum: slow at first, then hard; one small bounce.
            float t = Mathf.Clamp01(age / TipSeconds);
            float angle = LyingAngle * t * t * t;
            if (t >= 1)
            {
                if (!fall.Burst)
                {
                    fall.Burst = true;
                    Burst(fall.Plant, fall.Axis);
                    // Where the crown comes down.
                    Vector3 up = fall.Plant.Position.normalized;
                    Vector3 crown = fall.Plant.Position + Quaternion.AngleAxis(LyingAngle, fall.Axis) * up * (fall.Plant.Height * .5f);
                    SoundBoard.PlayAt(SoundId.TreeImpact, transform.TransformPoint(crown), 1, Pitch(fall.Plant));
                }
                float bounce = Mathf.Clamp01((age - TipSeconds) / RestSeconds);
                angle -= Mathf.Sin(bounce * Mathf.PI) * 5 * (1 - bounce);
            }
            fall.Body.localRotation = Quaternion.AngleAxis(angle, fall.Axis) * fall.Upright;
            float fade = (age - TipSeconds - RestSeconds) / FadeSeconds;
            if (fade >= 1) { End(fall); return; }
            if (fade > 0) fall.Body.localScale = Vector3.one * (fall.Plant.Scale * (1 - fade * fade));
        }

        private void End(Fall fall)
        {
            fall.Active = false;
            fall.Body.gameObject.SetActive(false);
            running--;
        }

        /// <summary>Leaves from the whole plant; with a fall axis along the lying crown.</summary>
        public void Burst(in PlantInfo plant, Vector3 axis = default)
        {
            if (!leaves) return;
            var entry = catalog.Find((FloraSpecies)plant.Species);
            if (entry == null) return;
            Vector3 up = plant.Position.normalized;
            Vector3 along = axis == Vector3.zero ? up : Quaternion.AngleAxis(LyingAngle, axis) * up;
            Vector3 upWorld = transform.TransformDirection(up);
            bool tree = FloraSector.IsTree(plant.Species);
            float spread = Mathf.Min(entry.Traits.CrownRadius * plant.Scale, 4) * .7f;
            var pull = leaves.forceOverLifetime;
            pull.enabled = true;
            pull.space = ParticleSystemSimulationSpace.World;
            pull.x = -upWorld.x * 3.2f; pull.y = -upWorld.y * 3.2f; pull.z = -upWorld.z * 3.2f;
            int count = tree ? 42 : 12;
            for (int i = 0; i < count; i++)
            {
                float height = plant.Height * (tree ? Random.Range(.45f, 1f) : Random.Range(.2f, .9f));
                leaves.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.TransformPoint(plant.Position + along * height + up * .3f + Random.insideUnitSphere * spread),
                    velocity = upWorld * Random.Range(.6f, 2.6f) + Random.insideUnitSphere * (tree ? 2.4f : 1.6f),
                    rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                    angularVelocity3D = Random.insideUnitSphere * 260,
                    startSize = Random.Range(.10f, .24f) * (tree ? 1.5f : 1),
                    startLifetime = Random.Range(.7f, 1.5f),
                    startColor = entry.Leaf * Random.Range(.75f, 1.1f),
                }, 1);
            }
            leaves.Play();
        }

        /// <summary>A small folded leaf, closed on both sides (the finish culls back faces).</summary>
        private static Mesh Leaf()
        {
            Vector3 root = new Vector3(0, 0, -.5f), tip = new Vector3(0, .04f, .5f), left = new Vector3(-.28f, .1f, 0), right = new Vector3(.28f, .1f, 0);
            var corners = new[] { root, left, tip, root, tip, right, root, tip, left, root, right, tip };
            var colors = new Color32[corners.Length];
            var triangles = new int[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                colors[i] = new Color32(255, 255, 255, 255);
                triangles[i] = i;
            }
            var mesh = new Mesh { name = "Blatt", vertices = corners, colors32 = colors, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
