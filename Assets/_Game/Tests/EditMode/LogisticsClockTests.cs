using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>Time rules of the logistics: a hitch never makes the network run more than a few steps in one frame.</summary>
    public class LogisticsClockTests
    {
        [Test]
        public void NormalFramesPassUnchangedAndAHitchIsCut()
        {
            Assert.AreEqual(.016f, LogisticsClock.Limit(.016f, .5f));
            Assert.AreEqual(2f, LogisticsClock.Limit(2f, .5f));
            Assert.AreEqual(2f, LogisticsClock.Limit(30f, .5f));
            Assert.AreEqual(0f, LogisticsClock.Limit(0, .5f));
            Assert.AreEqual(0f, LogisticsClock.Limit(float.NaN, .5f));
        }

        [Test]
        public void AChainStepsAtMostFourTimesAfterAHitch()
        {
            var chain = new BeamChain(6, 4, .5f);
            chain.AddSegment();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 6 * HarvestInventory.CubicMetre));
            int before = chain.Revision;
            chain.Advance(LogisticsClock.Limit(60, chain.StepSeconds), null);
            Assert.AreEqual(LogisticsClock.MaxStepsPerFrame, chain.Revision - before);
        }
    }
}
