using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Building blocks shared by the effects of the orbital cannon (<see cref="CannonBlast"/>, <see cref="WaterShot"/>,
    /// <c>UI/FinaleStage</c>): small meshes, renderers that are only moved and coloured, and particle systems that show
    /// nothing but what is emitted by hand. Everything is built once by its owner, which also destroys meshes and materials.
    /// </summary>
    internal static class ShotParts
    {
        public static readonly int GlowId = Shader.PropertyToID("_Glow"), TintId = Shader.PropertyToID("_Tint"), RingId = Shader.PropertyToID("_Ring"),
            VeilId = Shader.PropertyToID("_Veil"), SizeId = Shader.PropertyToID("_Size"), SpanId = Shader.PropertyToID("_Span"),
            LightId = Shader.PropertyToID("_PH_Blast"), LightColourId = Shader.PropertyToID("_PH_BlastColor");
        /// <summary>Most particles one steady stream emits in a frame (a long frame does not make up for all of them).</summary>
        public const int FrameLimit = 14;

        // ------------------------------------------------------------------ renderers

        public static Renderer Part(Transform parent, string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            part.SetActive(false);
            return renderer;
        }

        /// <summary>Material of an effect shader from Resources.</summary>
        public static Material Light(string shader, string name) => new Material(Resources.Load<Shader>(shader)) { name = name };

        public static Material Glowing(float strength)
        {
            var material = FieldProps.Finish();
            material.SetFloat(GlowId, strength);
            return material;
        }

        public static void Place(Renderer part, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var t = part.transform;
            t.SetPositionAndRotation(position, rotation);
            t.localScale = scale;
            if (!part.gameObject.activeSelf) part.gameObject.SetActive(true);
        }

        public static void Hide(Renderer part)
        {
            if (part && part.gameObject.activeSelf) part.gameObject.SetActive(false);
        }

        /// <summary>Colour and glow of a solid part.</summary>
        public static void Paint(MaterialPropertyBlock block, Renderer part, Color colour, float power)
        {
            block.Clear();
            block.SetColor(TintId, colour);
            block.SetFloat(GlowId, power);
            part.SetPropertyBlock(block);
        }

        /// <summary>Colour times brightness of a light quad.</summary>
        public static void Shine(MaterialPropertyBlock block, Renderer part, Color colour)
        {
            block.Clear();
            block.SetColor(TintId, colour);
            part.SetPropertyBlock(block);
        }

        /// <summary>A shell of light (<paramref name="cover"/> 0) or mist (1) on a ball, see Shot Veil.</summary>
        public static void Veil(MaterialPropertyBlock block, Renderer part, Color colour, float edge, float fill, float churn, float cover)
        {
            block.Clear();
            block.SetColor(TintId, colour);
            block.SetVector(VeilId, new Vector4(edge, fill, churn, cover));
            part.SetPropertyBlock(block);
        }

        /// <summary>The light of a shot on deck and landscape (global, read by every surface).</summary>
        public static void Illuminate(Vector3 at, float reach, Color colour)
        {
            Shader.SetGlobalVector(LightId, new Vector4(at.x, at.y, at.z, reach));
            Shader.SetGlobalVector(LightColourId, new Vector4(colour.r, colour.g, colour.b, 1));
        }

        public static void Darken()
        {
            Shader.SetGlobalVector(LightId, Vector4.zero);
            Shader.SetGlobalVector(LightColourId, Vector4.zero);
        }

        // ------------------------------------------------------------------ directions

        public static Vector3 Perpendicular(Vector3 up)
        {
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) > .9f ? Vector3.right : Vector3.up);
            return side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.forward;
        }

        public static Quaternion Facing(Vector3 direction, Vector3 up) =>
            direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction, up) : Quaternion.identity;

        public static Vector3 Around(Vector3 side, Vector3 other, float angle) => side * Mathf.Cos(angle) + other * Mathf.Sin(angle);

        /// <summary>Free way (m) from one point towards another before solid ground (for borrowed cameras).</summary>
        public static float Reach(VoxelPlanet planet, Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to);
            if (!planet || planet.Data == null || length < .01f) return length;
            Vector3 a = planet.transform.InverseTransformPoint(from) / planet.CellSize, b = planet.transform.InverseTransformPoint(to) / planet.CellSize;
            int steps = Mathf.CeilToInt(length / 1.5f);
            for (int i = 0; i <= steps; i++)
                if (planet.Data.IsSolid(Vector3Int.FloorToInt(Vector3.Lerp(a, b, i / (float)steps)))) return length * Mathf.Max(0, i - 2) / steps;
            return length;
        }

        /// <summary>Pulls a camera spot out of the rock towards what it looks at; <paramref name="skip"/> metres around that are never rock.</summary>
        public static Vector3 Clear(VoxelPlanet planet, Vector3 look, Vector3 eye, float skip)
        {
            Vector3 way = eye - look;
            float length = way.magnitude;
            if (length <= skip) return eye;
            way /= length;
            Vector3 from = look + way * skip;
            return from + way * Reach(planet, from, eye);
        }

        // ------------------------------------------------------------------ particles

        /// <summary>How the particles of a system behave after they left.</summary>
        public enum Drift { Fade, Billow, Fall }

        public static ParticleSystem Particles(Transform parent, string name, Mesh mesh, Material material, int max, Drift drift)
        {
            var system = new GameObject(name).AddComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            // Runs from the button to the last smoke; it only shows what is emitted by hand.
            main.loop = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            if (drift != Drift.Fall)
            {
                var size = system.sizeOverLifetime;
                size.enabled = true;
                size.size = drift == Drift.Billow
                    ? new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .35f), new Keyframe(.35f, 1), new Keyframe(1, 0)))
                    : new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            }
            if (drift == Drift.Billow)
            {
                // Smoke slows down quickly and hangs.
                var drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = .08f;
                drag.limit = 1.5f;
            }
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            // Drops point the way they fall.
            if (drift == Drift.Fall) renderer.alignment = ParticleSystemRenderSpace.Velocity;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            return system;
        }

        /// <summary>Everything the system emits is pulled against <paramref name="up"/> (never along world y).</summary>
        public static void Pull(ParticleSystem system, Vector3 up, float strength)
        {
            var pull = system.forceOverLifetime;
            pull.enabled = true;
            pull.space = ParticleSystemSimulationSpace.World;
            pull.x = new ParticleSystem.MinMaxCurve(-up.x * strength);
            pull.y = new ParticleSystem.MinMaxCurve(-up.y * strength);
            pull.z = new ParticleSystem.MinMaxCurve(-up.z * strength);
        }

        public static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float lifetime, Color colour)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = lifetime, startColor = colour,
                rotation3D = new Vector3(Random.value * 360, Random.value * 360, 0)
            };
            system.Emit(emit, 1);
        }

        /// <summary>A particle that keeps the direction its system gives it (rain).</summary>
        public static void Drop(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float lifetime, Color colour)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = lifetime, startColor = colour
            };
            system.Emit(emit, 1);
        }

        /// <summary>Particles due in this frame at a rate per second.</summary>
        public static int Due(ref float carry, float rate, float seconds, int limit = FrameLimit)
        {
            carry += Mathf.Max(0, rate) * seconds;
            int count = (int)carry;
            carry -= count;
            return Mathf.Min(count, limit);
        }

        // ------------------------------------------------------------------ meshes

        public static Mesh Octahedron(string name, Vector3 size)
        {
            var points = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5 };
            var vertices = new Vector3[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = Vector3.Scale(points[faces[i]] * .5f, size);
                triangles[i] = i;
            }
            return Build(name, vertices, triangles, null);
        }

        /// <summary>Thin ring of radius 1 around local y.</summary>
        public static Mesh Hoop()
        {
            const int around = 48, section = 6;
            const float thickness = .032f;
            var vertices = new Vector3[around * section];
            var triangles = new int[around * section * 6];
            for (int i = 0; i < around; i++)
            for (int j = 0; j < section; j++)
            {
                float a = i * Mathf.PI * 2 / around, b = j * Mathf.PI * 2 / section, r = 1 + Mathf.Cos(b) * thickness;
                vertices[i * section + j] = new Vector3(Mathf.Sin(a) * r, Mathf.Sin(b) * thickness, Mathf.Cos(a) * r);
                int t = (i * section + j) * 6, i1 = (i + 1) % around, j1 = (j + 1) % section;
                triangles[t] = i * section + j;
                triangles[t + 1] = i1 * section + j;
                triangles[t + 2] = i1 * section + j1;
                triangles[t + 3] = i * section + j;
                triangles[t + 4] = i1 * section + j1;
                triangles[t + 5] = i * section + j1;
            }
            return Build("Ladering", vertices, triangles, null);
        }

        /// <summary>Cone with its base (radius 1) at the origin and its tip at y = 1.</summary>
        public static Mesh Cone()
        {
            const int sides = 18;
            var vertices = new Vector3[sides + 1];
            var triangles = new int[sides * 3];
            vertices[sides] = Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                vertices[i] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                triangles[i * 3] = i;
                triangles[i * 3 + 1] = (i + 1) % sides;
                triangles[i * 3 + 2] = sides;
            }
            return Build("Stichflamme", vertices, triangles, null);
        }

        /// <summary>
        /// Open tube of radius 1 along local y (0 … 1). The shader widens it: the bounds leave room for that, so it is not
        /// culled at the edge of the picture.
        /// </summary>
        public static Mesh Tube(int sides, int rows)
        {
            var vertices = new Vector3[sides * (rows + 1)];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[sides * rows * 6];
            for (int row = 0; row <= rows; row++)
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                int v = row * sides + i;
                normals[v] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                vertices[v] = normals[v] + Vector3.up * (row / (float)rows);
                if (row == rows) continue;
                int t = v * 6, next = row * sides + (i + 1) % sides;
                triangles[t] = v;
                triangles[t + 1] = next;
                triangles[t + 2] = next + sides;
                triangles[t + 3] = v;
                triangles[t + 4] = next + sides;
                triangles[t + 5] = v + sides;
            }
            return new Mesh
            {
                name = "Wassersäule", vertices = vertices, normals = normals, triangles = triangles,
                bounds = new Bounds(Vector3.up * .5f, new Vector3(5, 1, 5))
            };
        }

        /// <summary>A round puff of smoke, one metre wide (few triangles: hundreds are in the air).</summary>
        public static Mesh Puff() => Ball(8, 5, .5f);

        /// <summary>Smooth ball of radius 1.</summary>
        public static Mesh Ball(int around = 48, int rows = 24, float radius = 1)
        {
            var vertices = new Vector3[(around + 1) * (rows + 1)];
            var triangles = new int[around * rows * 6];
            var colours = new Color32[vertices.Length];
            for (int row = 0; row <= rows; row++)
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2 / around, b = row * Mathf.PI / rows;
                int v = row * (around + 1) + i;
                vertices[v] = new Vector3(Mathf.Sin(b) * Mathf.Sin(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Cos(a));
                colours[v] = new Color32(255, 255, 255, 255);
                if (row == rows || i == around) continue;
                int t = (row * around + i) * 6, below = v + around + 1;
                triangles[t] = v;
                triangles[t + 1] = below;
                triangles[t + 2] = below + 1;
                triangles[t + 3] = v;
                triangles[t + 4] = below + 1;
                triangles[t + 5] = v + 1;
            }
            var normals = (Vector3[])vertices.Clone();
            for (int i = 0; i < vertices.Length; i++) vertices[i] *= radius;
            return new Mesh { name = "Kugelschale", vertices = vertices, normals = normals, colors32 = colours, triangles = triangles };
        }

        /// <summary>
        /// A bolt of lightning from the origin to y = 1: a jagged ribbon and its twin turned by 90 degrees, so it has width
        /// from every side. <paramref name="seed"/> gives its shape.
        /// </summary>
        public static Mesh Bolt(int seed)
        {
            const int kinks = 11;
            var random = new System.Random(seed);
            var vertices = new Vector3[kinks * 8];
            var triangles = new int[(kinks - 1) * 24];
            var path = new Vector3[kinks];
            for (int i = 0; i < kinks; i++)
            {
                float y = i / (kinks - 1f), room = .16f * Mathf.Sin(y * Mathf.PI);
                path[i] = new Vector3(((float)random.NextDouble() * 2 - 1) * room, y, ((float)random.NextDouble() * 2 - 1) * room);
            }
            for (int blade = 0; blade < 2; blade++)
            for (int i = 0; i < kinks; i++)
            {
                float half = .014f * (1 - .75f * i / (kinks - 1f));
                Vector3 wide = blade == 0 ? Vector3.right * half : Vector3.forward * half;
                int v = (blade * kinks + i) * 4;
                // Both faces have their own corners: the finish draws front faces only.
                vertices[v] = vertices[v + 2] = path[i] - wide;
                vertices[v + 1] = vertices[v + 3] = path[i] + wide;
                if (i == kinks - 1) continue;
                int t = (blade * (kinks - 1) + i) * 12;
                triangles[t] = v;
                triangles[t + 1] = v + 4;
                triangles[t + 2] = v + 5;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 5;
                triangles[t + 5] = v + 1;
                triangles[t + 6] = v + 2;
                triangles[t + 7] = v + 7;
                triangles[t + 8] = v + 6;
                triangles[t + 9] = v + 2;
                triangles[t + 10] = v + 3;
                triangles[t + 11] = v + 7;
            }
            return Build("Blitz", vertices, triangles, null);
        }

        public static Mesh Quad() => Build("Lichtfläche",
            new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) },
            new[] { 0, 1, 2, 0, 2, 3 }, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });

        private static Mesh Build(string name, Vector3[] vertices, int[] triangles, Vector2[] uv)
        {
            var colours = new Color32[vertices.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = new Color32(255, 255, 255, 255);
            var mesh = new Mesh { name = name, vertices = vertices, colors32 = colours, triangles = triangles };
            if (uv != null) mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
