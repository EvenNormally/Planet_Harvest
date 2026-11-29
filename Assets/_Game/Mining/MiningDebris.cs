using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    internal sealed class MiningDebris : MonoBehaviour
    {
        private ParticleSystem dust, sparks;
        private Material finish, glow;
        private Mesh facet, streak;

        public void Prepare(Mesh chip)
        {
            // Faceted rock chip and a stretched streak for sparks (reference: orange sparks at the bit).
            facet = Octahedron("Splitter", new Vector3(1, .8f, 1));
            streak = Octahedron("Funke", new Vector3(.35f, .35f, 2.6f));
            chip = facet;
            dust = gameObject.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = chip;
            finish = FieldProps.Finish();
            renderer.sharedMaterial = finish;
            sparks = new GameObject("Funken").AddComponent<ParticleSystem>();
            sparks.transform.SetParent(transform, false);
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sparkMain = sparks.main;
            sparkMain.playOnAwake = false;
            sparkMain.loop = false;
            sparkMain.maxParticles = 120;
            sparkMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var sparkEmission = sparks.emission;
            sparkEmission.enabled = false;
            var sparkShape = sparks.shape;
            sparkShape.enabled = false;
            var sparkRenderer = sparks.GetComponent<ParticleSystemRenderer>();
            sparkRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            sparkRenderer.mesh = streak;
            sparkRenderer.alignment = ParticleSystemRenderSpace.Velocity;
            sparkRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow = FieldProps.Finish();
            glow.SetFloat("_Glow", 1.8f);
            sparkRenderer.sharedMaterial = glow;
        }

        private static Mesh Octahedron(string name, Vector3 scale)
        {
            var points = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 0,2,4, 2,1,4, 1,3,4, 3,0,4, 2,0,5, 1,2,5, 3,1,5, 0,3,5 };
            var vertices = new Vector3[faces.Length];
            var colors = new Color32[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = Vector3.Scale(points[faces[i]], scale) * .5f;
                colors[i] = new Color32(255, 255, 255, 255);
                triangles[i] = i;
            }
            var mesh = new Mesh { name = name, vertices = vertices, colors32 = colors, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Sparks(Vector3 point, Vector3 normal, Vector3 up, int count)
        {
            var force = sparks.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = -up.x * 4; force.y = -up.y * 4; force.z = -up.z * 4;
            for (int i = 0; i < count; i++)
            {
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * .05f,
                    velocity = (normal + Random.insideUnitSphere * .9f).normalized * Random.Range(3f, 6.5f),
                    startSize = Random.Range(.03f, .06f),
                    startLifetime = Random.Range(.12f, .3f),
                    startColor = Color.Lerp(new Color(1f, .55f, .12f), new Color(1f, .9f, .45f), Random.value),
                }, 1);
            }
            sparks.Play();
        }

        public void Burst(Vector3 point, Vector3 normal, Vector3 up, MaterialId material)
        {
            Color tint = material switch
            {
                // Palette of the art bible: terracotta soil, orange iron, turquoise copper, magenta quartz/crystal.
                MaterialId.Soil => new Color(.80f,.47f,.25f), MaterialId.IronOre => new Color(1f,.62f,.14f),
                MaterialId.CopperOre => new Color(.2f,.86f,.88f), MaterialId.Quartz => new Color(.97f,.42f,.86f),
                MaterialId.Water => new Color(.45f,.7f,1f), MaterialId.Biomass => new Color(.45f,.78f,.35f),
                MaterialId.Crystal => new Color(.97f,.42f,.86f),
                MaterialId.Gold => new Color(1f,.80f,.22f), MaterialId.Titanium => new Color(.80f,.86f,.95f),
                MaterialId.AlienAlloy => new Color(.45f,1f,.80f), MaterialId.CoreMaterial => new Color(1f,.45f,.12f),
                _ => new Color(.69f,.57f,.62f)
            };
            var force = dust.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = -up.x * 7; force.y = -up.y * 7; force.z = -up.z * 7;
            for (int i = 0; i < 13; i++)
            {
                var chip = new ParticleSystem.EmitParams
                {
                    position = point + normal * .06f,
                    velocity = normal * Random.Range(.8f,2.4f) + Random.insideUnitSphere * 1.4f,
                    startSize = Random.Range(.05f,.13f),
                    startLifetime = Random.Range(.24f,.52f),
                    startColor = tint * Random.Range(.74f,1f),
                    rotation3D = Random.insideUnitSphere * 180
                };
                dust.Emit(chip, 1);
            }
            dust.Play();
            // Hard material throws more sparks than soft soil.
            Sparks(point, normal, up, material == MaterialId.Soil || material == MaterialId.Biomass || material == MaterialId.Water ? 4 : 12);
        }

        /// <summary>Colourful party burst for the confetti mushroom.</summary>
        public void Confetti(Vector3 point, Vector3 up)
        {
            var force = dust.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = -up.x * 3; force.y = -up.y * 3; force.z = -up.z * 3;
            Color[] colors = { new Color(.98f,.6f,.16f), new Color(.62f,.38f,.95f), new Color(.38f,.84f,.68f), new Color(1f,.85f,.25f), Color.white };
            for (int i = 0; i < 60; i++)
            {
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = up * Random.Range(2.5f, 5f) + Random.insideUnitSphere * 2.2f,
                    startSize = Random.Range(.04f, .09f),
                    startLifetime = Random.Range(.8f, 1.6f),
                    startColor = colors[i % colors.Length],
                    rotation3D = Random.insideUnitSphere * 180
                }, 1);
            }
            dust.Play();
        }

        private void OnDestroy()
        {
            Destroy(finish);
            Destroy(glow);
            Destroy(facet);
            Destroy(streak);
        }
    }
}
