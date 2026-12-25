using NUnit.Framework;
using PlanetHarvest.Audio;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The space station: desks wake once, arms fit their way, jumps are told from steps.</summary>
    public sealed class StationToneTests
    {
        [Test]
        public void ADeskWakesNearbyAndRestsOnlyFartherAway()
        {
            float between = (StationTone.WakeWithin + StationTone.RestBeyond) * .5f;
            Assert.AreEqual(-1, StationTone.Desk(-1, float.PositiveInfinity, 2, between));
            Assert.AreEqual(2, StationTone.Desk(-1, float.PositiveInfinity, 2, StationTone.WakeWithin - .1f));
            Assert.AreEqual(2, StationTone.Desk(2, between, 2, between), "on the edge it stays awake");
            Assert.AreEqual(-1, StationTone.Desk(2, StationTone.RestBeyond + .1f, 2, StationTone.RestBeyond + .1f));
        }

        [Test]
        public void TheNearerDeskTakesOver()
        {
            Assert.AreEqual(3, StationTone.Desk(2, 2.2f, 3, 1.4f));
            Assert.AreEqual(2, StationTone.Desk(2, 3, 3, 2.9f), "the next one is not in reach yet");
            Assert.AreEqual(-1, StationTone.Desk(-1, float.PositiveInfinity, -1, float.PositiveInfinity), "no desk at all");
        }

        [Test]
        public void ArmsThatHurryAreHigher()
        {
            Assert.Greater(StationTone.ArmPitch(.7f), StationTone.ArmPitch(1.3f));
            foreach (float seconds in new[] { 0, .1f, .74f, 1, 1.3f, 9 }) Assert.That(StationTone.ArmPitch(seconds), Is.InRange(.9f, 1.2f));
        }

        [Test]
        public void OnlyALongStepWithAnEndAtThePadIsAJump()
        {
            var pad = new Vector3(100, 0, 0);
            Vector3 far = new Vector3(0, 300, 0), beside = pad + new Vector3(1, 1, 0);
            Assert.IsTrue(StationTone.Jumped(far, beside, pad), "somebody arrives");
            Assert.IsTrue(StationTone.Jumped(beside, far, pad), "somebody leaves");
            Assert.IsFalse(StationTone.Jumped(beside, beside + Vector3.right, pad), "a step on the pad");
            Assert.IsFalse(StationTone.Jumped(far, far + Vector3.right * 50, pad), "a jump somewhere else");
        }
    }
}
