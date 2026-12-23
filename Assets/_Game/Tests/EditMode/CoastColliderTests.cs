using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Collision bodies of the coast cities (Editor/CoastModelImport): every proxy COL_* has exactly one collider, plain boxes
    /// are BoxColliders, and no mesh collider is left that a box could replace.
    /// </summary>
    public class CoastColliderTests
    {
        [Test]
        public void PlainBoxesAreBoxCollidersAndEveryProxyIsSolid()
        {
            var set = AssetDatabase.LoadAssetAtPath<CoastModelSet>("Assets/_Game/ScriptableObjects/CoastModels.asset");
            Assert.NotNull(set);
            int boxes = 0, meshes = 0;
            foreach (var spec in StructureSpecs.All)
            {
                var prefab = set.Find(spec.Model);
                Assert.NotNull(prefab, spec.Model);
                int solid = 0;
                foreach (var part in prefab.GetComponentsInChildren<Transform>(true))
                {
                    var colliders = part.GetComponents<Collider>();
                    if (!part.name.StartsWith("COL_"))
                    {
                        Assert.IsEmpty(colliders, $"{spec.Model}/{part.name}: only proxies collide");
                        continue;
                    }
                    Assert.AreEqual(1, colliders.Length, $"{spec.Model}/{part.name}: one collider");
                    Assert.IsNull(part.GetComponent<Renderer>(), $"{spec.Model}/{part.name}: never drawn");
                    solid++;
                    if (colliders[0] is BoxCollider box)
                    {
                        boxes++;
                        Assert.Greater(Mathf.Min(box.size.x, box.size.y, box.size.z), 0, $"{spec.Model}/{part.name}: a body with volume");
                        continue;
                    }
                    meshes++;
                    var mesh = ((MeshCollider)colliders[0]).sharedMesh;
                    Assert.IsTrue(mesh, $"{spec.Model}/{part.name}: mesh");
                    Assert.IsFalse(OnlyCorners(mesh), $"{spec.Model}/{part.name}: a plain box (Planet Harvest/Modelle/Küstenstädte importieren)");
                }
                Assert.Greater(solid, 0, spec.Model + " is solid");
            }
            Assert.Greater(boxes, meshes, "most proxies are boxes (171 of 252 in the export of 23.12.2026)");
        }

        /// <summary>Twelve triangles whose vertices all lie on the eight corners of the bounds.</summary>
        private static bool OnlyCorners(Mesh mesh)
        {
            if (mesh.triangles.Length != 36) return false;
            Vector3 min = mesh.bounds.min, max = mesh.bounds.max;
            foreach (var v in mesh.vertices)
                for (int axis = 0; axis < 3; axis++)
                    if (Mathf.Min(Mathf.Abs(v[axis] - min[axis]), Mathf.Abs(v[axis] - max[axis])) > .002f) return false;
            return true;
        }
    }
}
