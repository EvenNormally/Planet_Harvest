using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>BWE-05: the imported bucket-wheel excavator model has its named parts and the 1:1 size of the plan.</summary>
    public class BucketWheelModelTests
    {
        private const string PrefabPath = "Assets/_Game/Prefabs/Models/Machines/BucketWheelDrill.prefab";

        private static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static Bounds RendererBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Assert.IsNotEmpty(renderers, $"{root.name} has no renderers");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        [Test]
        public void Bwe05_BucketWheelModelMatchesTheSpec()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), PrefabPath + " fehlt");
            // Loaded into an isolated preview scene (the open scene is not touched); root at the origin, unrotated.
            var instance = PrefabUtility.LoadPrefabContents(PrefabPath);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try
            {
                foreach (var node in new[] { "Unterwagen", "Oberbau", "Ausleger", "Schaufelrad", "BW_Cam", "BW_Seat" })
                    Assert.IsNotNull(FindDeep(instance.transform, node), $"node '{node}' fehlt");

                // Hull about 12 × 15 × 30 m (±15 %), compared axis-independently (sorted extents).
                var size = RendererBounds(instance.transform).size;
                var measured = new[] { size.x, size.y, size.z }.OrderBy(v => v).ToArray();
                var expected = new[] { 12f, 15f, 30f };
                for (int i = 0; i < 3; i++)
                    Assert.AreEqual(expected[i], measured[i], expected[i] * .15f,
                        $"extent {i}: model {size.x:F1} × {size.y:F1} × {size.z:F1} m, expected about 12 × 15 × 30 m");

                // Wheel diameter about 10 m (±15 %): the largest extent of the wheel's renderers.
                var wheel = RendererBounds(FindDeep(instance.transform, "Schaufelrad")).size;
                float diameter = Mathf.Max(wheel.x, Mathf.Max(wheel.y, wheel.z));
                Assert.AreEqual(10f, diameter, 10f * .15f, $"wheel {wheel.x:F1} × {wheel.y:F1} × {wheel.z:F1} m");
            }
            finally { PrefabUtility.UnloadPrefabContents(instance); }
        }
    }
}
