using System.Collections.Generic;
using PlanetHarvest.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Light, beams, sparks and simple meshes of the assembly pictures (<see cref="AssemblyView"/>). Materials and meshes are
    /// made once and shared by all pictures; nothing is allocated while a picture runs.
    /// </summary>
    internal sealed class AssemblyEffects
    {
        public static readonly Color BlueprintColor = new Color(.35f, .85f, 1f, .3f);
        private static readonly int ColorId = Shader.PropertyToID("_Color"), TintId = Shader.PropertyToID("_Tint"),
            LookId = Shader.PropertyToID("_Look"), GlowId = Shader.PropertyToID("_Glow");
        private static readonly Color32 Steel = new Color32(92, 98, 104, 255), Dark = new Color32(52, 57, 62, 255),
            Orange = new Color32(245, 140, 40, 255), Cyan = new Color32(70, 220, 255, 255), Deep = new Color32(10, 62, 80, 255);

        /// <summary>Beams: carries a load, holds the chassis, welds.</summary>
        public readonly Material Tow, Hold, Weld;
        /// <summary>Weld flash (billboard), glowing surfaces with vertex colours, plain painted metal.</summary>
        public readonly Material Flash, Light;
        private readonly Material finish, sparkLight;
        private readonly Mesh cylinder, quad, field, bar, streak;
        private readonly ParticleSystem sparks;
        private float due;

        public AssemblyEffects(Transform parent, Material finish)
        {
            this.finish = finish;
            Tow = Beam(new Color(.3f, .85f, 1f), 5, 1.5f);
            Hold = Beam(new Color(.45f, .7f, 1f), 2, .8f);
            Weld = Beam(new Color(1f, .72f, .35f), 14, 2.6f);
            Flash = new Material(Resources.Load<Shader>("CannonGlow")) { name = "Schweißlicht" };
            Flash.SetColor(TintId, new Color(2.6f, 2.1f, 1.5f, 1));
            Light = FieldProps.Finish();
            Light.name = "Montagelicht";
            Light.SetFloat(GlowId, 1.6f);
            sparkLight = FieldProps.Finish();
            sparkLight.SetFloat(GlowId, 2.2f);

            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder = part.GetComponent<MeshFilter>().sharedMesh;
            part.SetActive(false);
            if (Application.isPlaying) Object.Destroy(part);
            else Object.DestroyImmediate(part);
            quad = new Mesh
            {
                name = "Lichtfläche",
                vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            quad.RecalculateBounds();
            field = FieldMesh();
            bar = Prism("Lichtleiste", 4, new Vector2(.5f, .5f), 1, 0, Cyan);
            streak = Prism("Funke", 4, new Vector2(.18f, .18f), 2.4f, .1f, new Color32(255, 255, 255, 255));

            sparks = new GameObject("Schweißfunken").AddComponent<ParticleSystem>();
            sparks.transform.SetParent(parent, false);
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = streak;
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = sparkLight;
        }

        private static Material Beam(Color colour, float flow, float power)
        {
            var beam = new Material(Resources.Load<Shader>("TractorBeam")) { name = "Montagestrahl" };
            beam.SetColor(TintId, colour);
            beam.SetVector(LookId, new Vector4(flow, power, 0, .6f));
            return beam;
        }

        /// <summary>See-through copy material of one picture (its strength changes over the build).</summary>
        public static Material Blueprint()
        {
            var shader = Resources.Load<Shader>("PlacementGhost");
            return new Material(shader ? shader : Shader.Find("Sprites/Default")) { name = "Blaupause (Laufzeit)" };
        }

        public static void Strength(Material blueprint, float alpha)
        {
            Color colour = BlueprintColor;
            colour.a = alpha;
            blueprint.SetColor(ColorId, colour);
        }

        /// <summary>Lights of one picture: off until the test run.</summary>
        public static Material Lamps() => new Material(ModelLibrary.Glow) { name = "FieldGlow (Montage)" };
        public static void Glow(Material lamps, float share) => lamps.SetFloat(GlowId, ModelLibrary.GlowStrength * share);

        public Renderer Part(Transform parent, string name, Mesh mesh, Material material, bool shadow)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = shadow;
            return renderer;
        }

        /// <summary>Renderers that are taken anew every frame; what is not taken is hidden.</summary>
        public sealed class Pool
        {
            private readonly Renderer[] items;
            private int used;

            public Pool(Renderer[] items)
            {
                this.items = items;
                foreach (var item in items) item.enabled = false;
            }

            public Renderer Take()
            {
                if (used >= items.Length) return null;
                var item = items[used++];
                if (!item.enabled) item.enabled = true;
                return item;
            }

            public void Close()
            {
                for (int i = used; i < items.Length; i++) if (items[i].enabled) items[i].enabled = false;
                used = 0;
            }
        }

        private Pool Row(Transform parent, string name, Mesh mesh, Material material, int count)
        {
            var items = new Renderer[count];
            for (int i = 0; i < count; i++) items[i] = Part(parent, name, mesh, material, false);
            return new Pool(items);
        }

        public Pool Beams(Transform parent, Material material, int count) => Row(parent, "Strahl", cylinder, material, count);
        public Pool Flashes(Transform parent, int count) => Row(parent, "Schweißblitz", quad, Flash, count);
        public Pool FieldPlates(Transform parent, int count) => Row(parent, "Bauteilfeld", field, Light, count);
        public Pool Bars(Transform parent) => Row(parent, "Abtastlicht", bar, Light, 4);

        /// <summary>A beam of a width between two world points.</summary>
        public static void Span(Pool beams, Vector3 from, Vector3 to, float width)
        {
            float length = Vector3.Distance(from, to);
            if (!(length > .02f) || !(width > .002f)) return;
            var beam = beams.Take();
            if (!beam) return;
            beam.transform.SetPositionAndRotation((from + to) * .5f, Quaternion.FromToRotation(Vector3.up, to - from));
            beam.transform.localScale = new Vector3(width, length * .5f, width);
        }

        /// <summary>Light rectangle of the scan at a height of the parent frame.</summary>
        public static void Frame(Pool bars, Vector3 centre, Vector2 half, float thick)
        {
            for (int i = 0; i < 4; i++)
            {
                var item = bars.Take();
                if (!item) return;
                bool across = i < 2;
                float sign = (i & 1) == 0 ? 1 : -1;
                item.transform.localPosition = centre + (across ? new Vector3(0, 0, sign * half.y) : new Vector3(sign * half.x, 0, 0));
                // The long bars end at the short ones: no overlapping corners.
                item.transform.localScale = across ? new Vector3(2 * half.x + thick, thick, thick) : new Vector3(thick, thick, 2 * half.y - thick);
            }
        }

        /// <summary>Flash that faces the camera, a little in front of the seam.</summary>
        public static void Flare(Pool flashes, Camera eye, Vector3 at, float size)
        {
            if (!eye || !(size > .01f)) return;
            var flash = flashes.Take();
            if (!flash) return;
            Vector3 view = eye.transform.position - at;
            flash.transform.SetPositionAndRotation(at + Vector3.ClampMagnitude(view, .25f), eye.transform.rotation);
            flash.transform.localScale = Vector3.one * size;
        }

        /// <summary>Sparks from a seam (world), falling along -<paramref name="up"/>.</summary>
        public void Sparks(Vector3 at, Vector3 normal, Vector3 up, float amount, float scale)
        {
            due += amount;
            if (due < 1) return;
            var force = sparks.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = -up.x * 9; force.y = -up.y * 9; force.z = -up.z * 9;
            for (int count = 0; due >= 1 && count < 12; count++)
            {
                due -= 1;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = (normal * .7f + up * .3f + Random.insideUnitSphere).normalized * (Random.Range(1.5f, 4.5f) * scale),
                    startSize = Random.Range(.02f, .045f) * scale,
                    startLifetime = Random.Range(.2f, .55f),
                    startColor = Color.Lerp(new Color(1f, .5f, .12f), new Color(1f, .92f, .6f), Random.value)
                }, 1);
            }
            due = Mathf.Min(due, 1);
            if (!sparks.isPlaying) sparks.Play();
        }

        public void Dispose()
        {
            foreach (var material in new[] { Tow, Hold, Weld, Flash, Light, sparkLight }) Object.Destroy(material);
            foreach (var mesh in new[] { quad, field, bar, streak }) Object.Destroy(mesh);
        }

        // ------------------------------------------------------------------ scaffold of the zone outside

        /// <summary>Kerb round the zone and four telescopic posts with lamps that rise out of their feet.</summary>
        public sealed class Scaffold
        {
            private const int Stages = 3;
            private const float FootTop = .16f, Overlap = .25f;
            private readonly Transform[] stages = new Transform[4 * Stages];
            private readonly Vector2[] posts = new Vector2[4];
            private readonly float[] heights = new float[4];
            private readonly List<Mesh> meshes = new List<Mesh>();
            private float shown = -1;

            /// <summary><paramref name="height"/>: how high the post at a place (x, z) may get.</summary>
            public Scaffold(AssemblyEffects effects, Transform zone, Vector2 half, System.Func<Vector2, float> height)
            {
                // Sunk into the ground so that it closes on uneven terrain; the bars end at the feet.
                const float foot = .36f, wide = .13f, deep = .6f;
                var alongX = Keep(Prism("Bordstein x", 4, new Vector2(half.x - foot, wide), deep + .12f, .03f, Orange));
                var alongZ = Keep(Prism("Bordstein z", 4, new Vector2(wide, half.y - foot), deep + .12f, .03f, Orange));
                var base8 = Keep(Prism("Mastfuß", 8, Vector2.one * foot, deep + FootTop, .05f, Dark));
                for (int s = -1; s <= 1; s += 2)
                {
                    effects.Part(zone, "Rand", alongX, effects.finish, true).transform.localPosition = new Vector3(0, -deep, s * half.y);
                    effects.Part(zone, "Rand", alongZ, effects.finish, true).transform.localPosition = new Vector3(s * half.x, -deep, 0);
                }
                var lamp = Keep(Prism("Mastlampe", 8, Vector2.one * .13f, .16f, .03f, Orange));
                for (int p = 0; p < 4; p++)
                {
                    posts[p] = new Vector2((p & 1) == 0 ? -half.x : half.x, p < 2 ? -half.y : half.y);
                    heights[p] = Mathf.Max(.6f, height(posts[p]));
                    var at = new Vector3(posts[p].x, 0, posts[p].y);
                    effects.Part(zone, "Mastfuß", base8, effects.finish, true).transform.localPosition = at - Vector3.up * deep;
                    float step = heights[p] / Stages;
                    for (int i = 0; i < Stages; i++)
                    {
                        // Thinner from stage to stage: they slide inside each other without touching.
                        float radius = .22f - .055f * i;
                        var mesh = Keep(Prism("Maststufe", 8, Vector2.one * radius, step + Overlap, .025f, i == 1 ? Orange : Steel));
                        var stage = effects.Part(zone, "Maststufe", mesh, effects.finish, true).transform;
                        stages[p * Stages + i] = stage;
                        if (i == Stages - 1) effects.Part(stage, "Mastlampe", lamp, effects.Light, false).transform.localPosition = Vector3.up * (step + Overlap);
                    }
                }
                Pose(0);
            }

            private Mesh Keep(Mesh mesh)
            {
                meshes.Add(mesh);
                return mesh;
            }

            /// <summary>Extends the posts, 0 sunk … 1 up.</summary>
            public void Pose(float rise)
            {
                if (rise == shown) return;
                shown = rise;
                for (int p = 0; p < 4; p++)
                {
                    float step = heights[p] / Stages;
                    for (int i = 0; i < Stages; i++)
                    {
                        // The lowest stage starts first, each next one a little later.
                        float up = 0;
                        for (int k = 0; k <= i; k++) up += AssemblyPlan.Smooth((rise - .2f * k) / .6f);
                        // At rest the whole post with its lamp is below the ground.
                        float top = Mathf.Lerp(-.25f, FootTop, AssemblyPlan.Smooth(rise / .15f)) + up * step;
                        stages[p * Stages + i].localPosition = new Vector3(posts[p].x, top - step - Overlap, posts[p].y);
                    }
                }
            }

            /// <summary>Lamp of a post in the zone frame.</summary>
            public Vector3 Top(int post)
            {
                var stage = stages[(post & 3) * Stages + Stages - 1];
                return stage.localPosition + Vector3.up * (heights[post & 3] / Stages + Overlap + .1f);
            }

            public void Dispose()
            {
                foreach (var mesh in meshes) Object.Destroy(mesh);
                meshes.Clear();
            }
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>
        /// Closed upright prism on y = 0 with bevelled rims and flat shading; four sides give a block with the half sizes
        /// <paramref name="half"/> (x, z), more a round post.
        /// </summary>
        private static Mesh Prism(string name, int sides, Vector2 half, float height, float bevel, Color32 colour)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            bevel = Mathf.Min(bevel, Mathf.Min(height * .5f, Mathf.Min(half.x, half.y)) * .9f);
            var rims = bevel > 0 ? new[] { new Vector2(bevel, 0), new Vector2(0, bevel), new Vector2(0, height - bevel), new Vector2(bevel, height) }
                : new[] { new Vector2(0, 0), new Vector2(0, height) };
            Vector3 middle = Vector3.up * (height * .5f);
            Vector3 At(int rim, int side)
            {
                float angle = (side % sides + .5f) / sides * 2 * Mathf.PI;
                float grow = sides == 4 ? 1.41421356f : 1;
                return new Vector3(Mathf.Cos(angle) * grow * (half.x - rims[rim].x), rims[rim].y, Mathf.Sin(angle) * grow * (half.y - rims[rim].x));
            }
            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                // Convex body: the front looks away from its middle.
                bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3 - middle) < 0;
                int first = vertices.Count;
                vertices.Add(a);
                vertices.Add(turned ? c : b);
                vertices.Add(turned ? b : c);
                for (int i = 0; i < 3; i++) triangles.Add(first + i);
            }
            for (int s = 0; s < sides; s++)
            {
                for (int r = 0; r + 1 < rims.Length; r++)
                {
                    Triangle(At(r, s), At(r + 1, s), At(r + 1, s + 1));
                    Triangle(At(r, s), At(r + 1, s + 1), At(r, s + 1));
                }
                Triangle(At(0, s), At(0, s + 1), Vector3.zero);
                Triangle(At(rims.Length - 1, s), At(rims.Length - 1, s + 1), Vector3.up * height);
            }
            var colours = new Color32[vertices.Count];
            for (int i = 0; i < colours.Length; i++) colours[i] = colour;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Flat plate of 1 × 1 m on y = 0, facing up: dark glow with a bright rim.</summary>
        private static Mesh FieldMesh()
        {
            const float inner = .46f, outer = .5f;
            var vertices = new List<Vector3>();
            var colours = new List<Color32>();
            var triangles = new List<int>();
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 near, Color32 far)
            {
                int first = vertices.Count;
                vertices.Add(new Vector3(a.x, 0, a.y)); vertices.Add(new Vector3(b.x, 0, b.y));
                vertices.Add(new Vector3(c.x, 0, c.y)); vertices.Add(new Vector3(d.x, 0, d.y));
                colours.Add(near); colours.Add(near); colours.Add(far); colours.Add(far);
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
            }
            var corners = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
            Quad(corners[0] * inner, corners[1] * inner, corners[2] * inner, corners[3] * inner, Deep, Deep);
            for (int i = 0; i < 4; i++)
            {
                Vector2 from = corners[i], to = corners[(i + 1) % 4];
                Quad(from * outer, to * outer, to * inner, from * inner, Cyan, Cyan);
            }
            var mesh = new Mesh { name = "Bauteilfeld" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
