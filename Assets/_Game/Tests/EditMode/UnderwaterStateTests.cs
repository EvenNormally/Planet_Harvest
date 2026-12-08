using NUnit.Framework;
using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The rule of the underwater look.</summary>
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
    }
}
