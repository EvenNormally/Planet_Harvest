using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Signature effects of the alien tools (Art Bible "Alien-Tech"): glowing motes in each tool's accent colour that
    /// trace its cut (rings along the fork's cone, the lash's thread, the grapple's plug flying out, the splitter's
    /// stream into the pack, the swarm's cloud) and the singularity's implosion flash. One particle system per miner,
    /// emission only, nothing allocated per frame. Purely local; it also ticks the shared <see cref="ViewShake"/>.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    internal sealed class AlienToolFx : MonoBehaviour
    {
        private ParticleSystem motes;
        private Material glow;
        private Mesh mote;
        private float nextCloud;

        public static Color Accent(MiningTool tool) => tool switch
        {
            MiningTool.ResonanceFork => new Color(.3f, .98f, .94f),
            MiningTool.PlasmaLash => new Color(1f, .3f, .82f),
            MiningTool.GravityGrapple => new Color(.7f, .5f, 1f),
            MiningTool.PhaseSplitter => new Color(.45f, 1f, .74f),
            MiningTool.NaniteSwarm => new Color(.8f, 1f, .3f),
            _ => new Color(.98f, .97f, 1f)
        };

        public void Prepare()
        {
            mote = Octahedron();
            motes = gameObject.AddComponent<ParticleSystem>();
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = motes.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = motes.emission;
            emission.enabled = false;
            var shape = motes.shape;
            shape.enabled = false;
            var size = motes.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var renderer = motes.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mote;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            glow = Art.FieldProps.Finish();
            glow.SetFloat("_Glow", 3f);
            renderer.sharedMaterial = glow;
        }

        /// <summary>
        /// The visible cut of an excavating alien tool: <paramref name="contact"/> and <paramref name="axis"/> in world
        /// space, <paramref name="eye"/> is where the pack is (motes of grapple and splitter fly there).
        /// </summary>
        public void Cut(MiningTool tool, int level, Vector3 contact, Vector3 axis, Vector3 eye)
        {
            if (!motes) return;
            var spec = MiningTools.Spec(tool);
            float scale = MiningTools.SizeFactor(level);
            axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > .9f ? Vector3.right : Vector3.up).normalized;
            Vector3 other = Vector3.Cross(axis, side);
            float length = spec.Length * scale, near = spec.RadiusNear * scale, far = spec.RadiusFar * scale;
            Color colour = Accent(tool);
            switch (tool)
            {
                case MiningTool.ResonanceFork:
                    // Sound rings running down the cone.
                    for (int ring = 0; ring < 5; ring++)
                    {
                        float t = (ring + .5f) / 5;
                        Vector3 centre = contact + axis * (length * t);
                        float radius = Mathf.Lerp(near, far, t);
                        for (int i = 0; i < 16; i++)
                        {
                            float a = i * Mathf.PI * 2 / 16;
                            Vector3 out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                            Emit(centre + out_ * radius, out_ * 1.2f + axis * 2, .09f, .25f + t * .35f, colour);
                        }
                    }
                    break;
                case MiningTool.PlasmaLash:
                    // The plasma thread along the trench.
                    for (int i = 0; i < 48; i++)
                    {
                        float t = i / 47f;
                        Vector3 jitter = (side * Random.Range(-1f, 1f) + other * Random.Range(-1f, 1f)) * (near * .35f);
                        Emit(contact + axis * (length * t) + jitter, Random.insideUnitSphere * .6f, .07f, Random.Range(.2f, .4f), colour);
                    }
                    break;
                case MiningTool.GravityGrapple:
                case MiningTool.PhaseSplitter:
                    // Rock lifted out (grapple) or dissolved into a stream (splitter) flying to the pack.
                    int count = tool == MiningTool.PhaseSplitter ? 90 : 45;
                    for (int i = 0; i < count; i++)
                    {
                        float t = Random.value;
                        float a = Random.value * Mathf.PI * 2, r = Mathf.Sqrt(Random.value) * near;
                        Vector3 at = contact + axis * (length * t) + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * r;
                        Vector3 toEye = eye - at;
                        float lifetime = Random.Range(.45f, .8f);
                        Emit(at, toEye / lifetime, tool == MiningTool.PhaseSplitter ? .07f : .14f, lifetime, colour);
                    }
                    break;
            }
            motes.Play();
        }

        /// <summary>The nanite cloud above the swarm's current cell (called every frame, emits a few motes at 10 Hz).</summary>
        public void SwarmCloud(Vector3 head)
        {
            if (!motes || Time.time < nextCloud) return;
            nextCloud = Time.time + .1f;
            Color colour = Accent(MiningTool.NaniteSwarm);
            for (int i = 0; i < 6; i++)
                Emit(head + Random.insideUnitSphere * 1.2f, Random.insideUnitSphere * 1.5f, .06f, Random.Range(.6f, 1.2f), colour);
            motes.Play();
        }

        /// <summary>The singularity's collapse: a white shell of motes falling into the centre, then a ring flash.</summary>
        public void Implosion(Vector3 centre, Vector3 up, float radius, Camera view)
        {
            if (!motes) return;
            Color colour = Accent(MiningTool.SingularityLauncher);
            for (int i = 0; i < 160; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                Vector3 at = centre + direction * radius * Random.Range(.6f, 1f);
                float lifetime = Random.Range(.35f, .6f);
                Emit(at, (centre - at) / lifetime, .22f, lifetime, i % 4 == 0 ? new Color(.7f, .55f, 1f) : colour);
            }
            Vector3 side = Vector3.Cross(up, Mathf.Abs(Vector3.Dot(up, Vector3.right)) > .9f ? Vector3.forward : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(up, side);
            for (int i = 0; i < 64; i++)
            {
                float a = i * Mathf.PI * 2 / 64;
                Vector3 out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(centre + out_ * 1.5f, out_ * radius * 1.4f, .3f, .7f, colour);
            }
            motes.Play();
            ViewShake.Start(view, centre, radius * 3, .35f, .9f);
        }

        private void Emit(Vector3 position, Vector3 velocity, float size, float lifetime, Color colour)
        {
            motes.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size * Random.Range(.7f, 1.3f),
                startLifetime = lifetime,
                startColor = colour,
                rotation3D = Random.insideUnitSphere * 180
            }, 1);
        }

        // Runs after the camera rigs (DefaultExecutionOrder on the class), so a shake sits on top of this frame's pose.
        private void LateUpdate() => ViewShake.Tick();

        private static Mesh Octahedron()
        {
            var points = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 0,2,4, 2,1,4, 1,3,4, 3,0,4, 2,0,5, 1,2,5, 3,1,5, 0,3,5 };
            var vertices = new Vector3[faces.Length];
            var colours = new Color32[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = points[faces[i]] * .5f;
                colours[i] = new Color32(255, 255, 255, 255);
                triangles[i] = i;
            }
            var mesh = new Mesh { name = "Alienfunke", vertices = vertices, colors32 = colours, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            ViewShake.Restore();
            Destroy(glow);
            Destroy(mote);
        }
    }
}
