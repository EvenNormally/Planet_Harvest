using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// What a shot of the orbital cannon looks like: a flash and a ring of smoke at the muzzle, dust blown across the
    /// deck, and the glowing shell that climbs out of sight with a trail of sparks. One light, one shell and two
    /// particle systems, built once; a shot only emits, so nothing is allocated while it plays. Driven by the observed
    /// state of the freight (the shot's progress), so host and guests see the same.
    /// </summary>
    public sealed class CannonBlast : MonoBehaviour
    {
        /// <summary>The shell is shown this long after the shot (s); after that it is too small to see.</summary>
        public const float ShellSeconds = 3.2f;
        /// <summary>Muzzle speed and acceleration of the shown shell (m/s, m/s²): gone into the sky within seconds.</summary>
        public const float ShellSpeed = 90, ShellPush = 260;
        private const float FlashSeconds = .5f;

        private ParticleSystem sparks, smoke;
        private Material glow, dull;
        private Mesh mote;
        private Light flash;
        private Transform shell;
        private float firedAt = float.NegativeInfinity, nextTrail;
        private Vector3 muzzle;

        /// <summary>The shell of the last shot is still in sight (tests, screenshots).</summary>
        public bool ShellVisible => shell && shell.gameObject.activeSelf;
        /// <summary>Shots shown so far.</summary>
        public int Shots { get; private set; }

        internal void Prepare()
        {
            mote = Octahedron();
            glow = FieldProps.Finish();
            glow.SetFloat("_Glow", 4f);
            dull = FieldProps.Finish();
            sparks = Particles("Mündungsfeuer", glow, 500, false);
            smoke = Particles("Pulverdampf", dull, 400, true);
            flash = new GameObject("Mündungsblitz").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.color = new Color(1f, .78f, .45f);
            flash.range = 140;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
            shell = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            shell.name = "Geschoss";
            shell.SetParent(transform, false);
            Destroy(shell.GetComponent<Collider>());
            var body = shell.GetComponent<Renderer>();
            body.sharedMaterial = glow;
            body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var colour = new MaterialPropertyBlock();
            colour.SetColor("_Tint", new Color(1f, .8f, .5f));
            body.SetPropertyBlock(colour);
            shell.gameObject.SetActive(false);
        }

        private ParticleSystem Particles(string name, Material material, int max, bool grows)
        {
            var system = new GameObject(name).AddComponent<ParticleSystem>();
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
            size.size = grows ? new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .35f), new Keyframe(.35f, 1), new Keyframe(1, 0)))
                : new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            if (grows)
            {
                // Smoke slows down quickly and hangs.
                var drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = .08f;
                drag.limit = 1.5f;
            }
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mote;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            return system;
        }

        /// <summary>
        /// Shows a shot. <paramref name="muzzleWorld"/> is the centre of the mouth, <paramref name="up"/> the barrel axis,
        /// <paramref name="deck"/> the deck centre, <paramref name="age"/> how long ago the shot left (joining late).
        /// </summary>
        public void Fire(Vector3 muzzleWorld, Vector3 up, Vector3 deck, float bore, float deckRadius, float age)
        {
            if (!sparks) return;
            Shots++;
            muzzle = muzzleWorld;
            transform.rotation = Quaternion.LookRotation(Perpendicular(up), up);
            firedAt = Time.time - Mathf.Max(0, age);
            nextTrail = 0;
            shell.gameObject.SetActive(age < ShellSeconds);
            if (age > .4f) return;
            sparks.Play();
            smoke.Play();
            Vector3 side = Perpendicular(up), other = Vector3.Cross(up, side);
            // Flash: a short cone of fire out of the mouth.
            for (int i = 0; i < 90; i++)
            {
                float a = i * 2.39996f, r = Mathf.Sqrt((i + .5f) / 90) * bore;
                Vector3 ring = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(sparks, muzzle + ring * r, up * Random.Range(40f, 120f) + ring * Random.Range(2f, 14f), Random.Range(.8f, 2.2f),
                    Random.Range(.25f, .7f), i % 3 == 0 ? new Color(1f, .95f, .8f) : new Color(1f, .62f, .25f));
            }
            // Smoke ring rolling off the muzzle, and a column following the shell.
            for (int i = 0; i < 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2;
                Vector3 ring = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(smoke, muzzle + ring * bore, ring * Random.Range(9f, 14f) + up * Random.Range(2f, 6f), Random.Range(3.5f, 6f),
                    Random.Range(2.4f, 4f), new Color(.72f, .7f, .66f, 1));
            }
            for (int i = 0; i < 40; i++)
                Emit(smoke, muzzle + Random.insideUnitSphere * bore * .7f, up * Random.Range(6f, 30f) + Random.insideUnitSphere * 2,
                    Random.Range(3f, 5f), Random.Range(2f, 3.6f), new Color(.6f, .58f, .56f, 1));
            // The blast sweeps dust off the deck.
            for (int i = 0; i < 72; i++)
            {
                float a = i / 72f * Mathf.PI * 2 + Random.Range(-.03f, .03f);
                Vector3 ring = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(smoke, deck + ring * Random.Range(deckRadius * .35f, deckRadius * .6f) + up * .4f, ring * Random.Range(8f, 16f) + up * Random.Range(.5f, 2f),
                    Random.Range(1.4f, 2.6f), Random.Range(1.2f, 2.2f), new Color(.66f, .6f, .5f, 1));
            }
        }

        private static Vector3 Perpendicular(Vector3 up)
        {
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) > .9f ? Vector3.right : Vector3.up);
            return side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.forward;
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

        private void LateUpdate()
        {
            float age = Time.time - firedAt;
            if (flash)
            {
                bool lit = age >= 0 && age < FlashSeconds;
                if (flash.enabled != lit) flash.enabled = lit;
                if (lit)
                {
                    flash.transform.position = muzzle + transform.up * 6;
                    float fade = 1 - age / FlashSeconds;
                    flash.intensity = 900 * fade * fade;
                }
            }
            if (!shell || !shell.gameObject.activeSelf) return;
            if (age >= ShellSeconds || age < 0)
            {
                shell.gameObject.SetActive(false);
                return;
            }
            Vector3 up = transform.up;
            Vector3 position = muzzle + up * (ShellSpeed * age + .5f * ShellPush * age * age);
            shell.position = position;
            // It keeps roughly its size on screen for a while, then shrinks to a spark.
            shell.localScale = Vector3.one * Mathf.Lerp(4.5f, 14, Mathf.Clamp01(age / ShellSeconds)) * (1 - Mathf.Clamp01((age - ShellSeconds * .75f) / (ShellSeconds * .25f)));
            if (Time.time < nextTrail) return;
            nextTrail = Time.time + .02f;
            for (int i = 0; i < 3; i++)
                Emit(sparks, position + Random.insideUnitSphere * 1.5f, -up * Random.Range(4f, 20f) + Random.insideUnitSphere * 3,
                    Random.Range(1.2f, 3f) * (1 + age), Random.Range(.5f, 1.3f), new Color(1f, .7f, .35f));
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
            var mesh = new Mesh { name = "Mündungsfunke", vertices = vertices, colors32 = colours, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            Destroy(glow);
            Destroy(dull);
            Destroy(mote);
        }
    }
}
