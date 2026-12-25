using NUnit.Framework;
using PlanetHarvest.Audio;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The pure rules of the sound core: takes, loudness, distance, steady voices.</summary>
    public sealed class SoundCoreTests
    {
        [Test]
        public void ATakeIsNeverPlayedTwiceInARow()
        {
            uint seed = 12345;
            int last = -1;
            var seen = new int[4];
            for (int i = 0; i < 400; i++)
            {
                int next = SoundRules.NextVariant(4, last, ref seed);
                Assert.That(next, Is.InRange(0, 3));
                Assert.AreNotEqual(last, next, "play " + i);
                seen[next]++;
                last = next;
            }
            foreach (int count in seen) Assert.Greater(count, 60, "every take comes up");
            Assert.AreEqual(0, SoundRules.NextVariant(1, 0, ref seed), "a single take is all there is");
        }

        [Test]
        public void GainBringsATakeToItsClassAndNeverAmplifies()
        {
            Assert.AreEqual(.5f, SoundRules.Gain(-26, -20), .01f);
            Assert.AreEqual(1, SoundRules.Gain(-20, -20), .001f);
            Assert.AreEqual(1, SoundRules.Gain(-11, -20), .001f, "a quiet file is not pushed past full level");
        }

        [Test]
        public void RolloffIsFullNearFallsSteadilyAndEndsAtTheReach()
        {
            Assert.AreEqual(1, SoundRules.Rolloff(0, 50));
            Assert.AreEqual(1, SoundRules.Rolloff(50 * SoundRules.NearShare, 50), .001f);
            Assert.AreEqual(0, SoundRules.Rolloff(50, 50));
            Assert.AreEqual(0, SoundRules.Rolloff(80, 50));
            float before = 1;
            for (int i = 1; i <= 100; i++)
            {
                float now = SoundRules.Rolloff(i * .5f, 50);
                Assert.LessOrEqual(now, before + 1e-6f, "at " + i * .5f + " m");
                before = now;
            }
            Assert.Less(SoundRules.Rolloff(25, 50), .3f, "half way is clearly quieter");
            Assert.AreEqual(1, SoundRules.Rolloff(1000, 0), "no reach: not in the world");
        }

        [Test]
        public void APlayIsDueAfterItsGap()
        {
            Assert.IsFalse(SoundRules.Due(1.02f, 1, .05f));
            Assert.IsTrue(SoundRules.Due(1.06f, 1, .05f));
            Assert.IsTrue(SoundRules.Due(5, float.NegativeInfinity, .05f), "never played");
        }

        [Test]
        public void BusTablesCoverEveryBus()
        {
            int buses = System.Enum.GetValues(typeof(SoundBus)).Length;
            Assert.AreEqual(buses, SoundRules.BusLevels.Length);
            Assert.AreEqual(buses, SoundRules.BusPauses.Length);
            Assert.AreEqual(buses, SoundRules.BusPriority.Length);
            Assert.IsFalse(SoundRules.BusPauses[(int)SoundBus.Ui], "the interface sounds in the pause menu");
        }

        private static void Offer(VoiceRanks ranks, params (int key, float score)[] things)
        {
            ranks.Begin();
            foreach (var (key, score) in things) ranks.Offer(key, 7, Vector3.right * key, score, 1, score);
            ranks.End();
        }

        private static int SlotOf(VoiceRanks ranks, int key)
        {
            for (int i = 0; i < ranks.Voices; i++)
                if (ranks.Used(i) && ranks.Key(i) == key) return i;
            return -1;
        }

        [Test]
        public void TheLoudestGetTheVoices()
        {
            var ranks = new VoiceRanks(3);
            Offer(ranks, (1, .2f), (2, .9f), (3, .5f), (4, .1f), (5, .7f));
            Assert.AreEqual(3, ranks.Heard);
            Assert.GreaterOrEqual(SlotOf(ranks, 2), 0);
            Assert.GreaterOrEqual(SlotOf(ranks, 5), 0);
            Assert.GreaterOrEqual(SlotOf(ranks, 3), 0);
            Assert.Less(SlotOf(ranks, 1), 0);
            Assert.AreEqual(Vector3.right * 2, ranks.Position(SlotOf(ranks, 2)));
            Assert.AreEqual(7, ranks.Kind(SlotOf(ranks, 2)));
        }

        [Test]
        public void AVoiceStaysWithItsMachineWhileOthersComeAndGo()
        {
            var ranks = new VoiceRanks(2);
            Offer(ranks, (1, .5f), (2, .6f));
            int first = SlotOf(ranks, 1), second = SlotOf(ranks, 2);
            // A third machine of about the same loudness does not push anyone out.
            Offer(ranks, (3, .58f), (1, .5f), (2, .6f));
            Assert.AreEqual(first, SlotOf(ranks, 1));
            Assert.AreEqual(second, SlotOf(ranks, 2));
            Assert.Less(SlotOf(ranks, 3), 0);
            // A clearly louder one takes the quietest voice, the other stays where it is.
            Offer(ranks, (3, .95f), (1, .5f), (2, .6f));
            Assert.AreEqual(first, SlotOf(ranks, 3));
            Assert.AreEqual(second, SlotOf(ranks, 2));
            // What stops sounding frees its voice; the order of the offers does not matter.
            Offer(ranks, (2, .6f));
            Assert.AreEqual(1, ranks.Heard);
            Assert.AreEqual(second, SlotOf(ranks, 2));
            Offer(ranks);
            Assert.AreEqual(0, ranks.Heard);
        }

        [Test]
        public void SilentThingsGetNoVoice()
        {
            var ranks = new VoiceRanks(2);
            Offer(ranks, (1, 0), (2, -1));
            Assert.AreEqual(0, ranks.Heard);
        }

        [Test]
        public void EveryMaterialOfTheGroundHasAnImpactOrIsMeantToBeSilent()
        {
            Assert.AreEqual(SoundId.ImpactStone, ExpeditionAudio.ImpactOf(PlanetHarvest.Mining.MaterialId.Stone));
            Assert.AreEqual(SoundId.ImpactOre, ExpeditionAudio.ImpactOf(PlanetHarvest.Mining.MaterialId.Titanium));
            Assert.AreEqual(SoundId.ImpactHeart, ExpeditionAudio.ImpactOf(PlanetHarvest.Mining.MaterialId.PlanetHeart));
            Assert.AreEqual(SoundId.None, ExpeditionAudio.ImpactOf(PlanetHarvest.Mining.MaterialId.Water));
        }
    }
}
