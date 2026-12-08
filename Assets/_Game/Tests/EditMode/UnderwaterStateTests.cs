using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Tests
{
    /// <summary>The rule of the underwater look and its place in the renderers.</summary>
    public class UnderwaterStateTests
    {
        [Test]
        public void TheLensCrossesTheWaterLineWithinTheBand()
        {
            Assert.AreEqual(0, UnderwaterState.Blend(-UnderwaterState.Band), 1e-5f, "above");
            Assert.AreEqual(.5f, UnderwaterState.Blend(0), 1e-5f, "the line through the middle of the lens");
            Assert.AreEqual(1, UnderwaterState.Blend(UnderwaterState.Band), 1e-5f, "under");
            Assert.AreEqual(1, UnderwaterState.Blend(5));
            Assert.IsFalse(UnderwaterState.Evaluate(null, Vector3.up * 340, out var none));
            Assert.AreEqual(-1, none.Body);
            Assert.AreEqual(0, none.Blend);
        }

        [Test]
        public void EveryRendererHasTheUnderwaterPassExactlyOnce()
        {
            foreach (string path in UnderwaterFeatureSetup.Renderers)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                Assert.NotNull(data, path);
                int count = 0;
                foreach (var feature in data.rendererFeatures) if (feature is UnderwaterFeature) count++;
                Assert.AreEqual(1, count, path + " (Planet Harvest > Grafik > Unterwasser-Pass eintragen)");
            }
            Assert.AreEqual(0, UnderwaterFeatureSetup.Apply(), "applying again changes nothing");
            Assert.NotNull(Resources.Load<Shader>("Underwater"));
            Assert.NotNull(Resources.Load<Shader>("WaterMote"));
        }
    }
}
