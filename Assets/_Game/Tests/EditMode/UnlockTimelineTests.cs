using NUnit.Framework;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>Course of the reveal after a stage: pause, title, card by card, next stage, out; never longer than nine seconds.</summary>
    public class UnlockTimelineTests
    {
        [Test]
        public void TheStartWaitsUntilTheShotHadItsMoment()
        {
            var line = new UnlockTimeline();
            Assert.IsFalse(line.Running);
            Assert.IsFalse(line.Advance(1, false));
            line.Start(3);
            Assert.IsTrue(line.Running);
            Assert.IsFalse(line.Visible);
            line.Advance(UnlockTimeline.StartDelay - .1f, false);
            Assert.IsFalse(line.Visible);
            Assert.AreEqual(0, line.Alpha);
            line.Advance(.2f, false);
            Assert.IsTrue(line.Visible);
            Assert.AreEqual(.1f, line.Clock, 1e-3f, "what was left of the frame counts");
        }

        [Test]
        public void CardsComeOneAfterTheOtherAndThenTheNextStage()
        {
            var line = new UnlockTimeline();
            line.Start(3, 0);
            for (int i = 0; i < 3; i++)
            {
                line.Advance(UnlockTimeline.CardAt(i) - line.Clock - .01f, false);
                Assert.AreEqual(i, line.CardsShown);
                line.Advance(.02f, false);
                Assert.AreEqual(i + 1, line.CardsShown);
            }
            Assert.IsFalse(line.NextShown);
            line.Advance(UnlockTimeline.NextLead, false);
            Assert.IsTrue(line.NextShown);
            Assert.AreEqual(3, line.CardsShown);
            Assert.AreEqual(1, line.Alpha);
        }

        [Test]
        public void ItEndsInTime()
        {
            for (int cards = 0; cards <= 20; cards++)
            {
                Assert.LessOrEqual(UnlockTimeline.Duration(cards), UnlockTimeline.Longest, $"{cards} cards");
                var line = new UnlockTimeline();
                line.Start(cards, 0);
                line.Advance(UnlockTimeline.Duration(cards) - .05f, false);
                Assert.IsTrue(line.Running);
                Assert.LessOrEqual(line.CardsShown, UnlockTimeline.MaxCards);
                Assert.Less(line.Alpha, .5f, "it fades at the end");
                Assert.IsFalse(line.Advance(.1f, false));
                Assert.IsFalse(line.Visible);
                Assert.AreEqual(0, line.CardsShown);
            }
            Assert.Greater(UnlockTimeline.Duration(5), UnlockTimeline.Duration(1), "more cards stay longer");
        }

        [Test]
        public void EveryCardHasTimeToBeRead()
        {
            for (int cards = 1; cards <= UnlockTimeline.MaxCards; cards++)
                Assert.Greater(UnlockTimeline.Duration(cards) - UnlockTimeline.CardAt(cards - 1), 2, $"{cards} cards");
        }

        [Test]
        public void TheClockStandsWhileSomebodyElseHasTheScreen()
        {
            var line = new UnlockTimeline();
            line.Start(2);
            for (int i = 0; i < 100; i++) Assert.IsTrue(line.Advance(1, true));
            Assert.IsFalse(line.Visible);
            line.Advance(UnlockTimeline.StartDelay + 1, false);
            float clock = line.Clock;
            line.Advance(5, true);
            Assert.AreEqual(clock, line.Clock);
        }

        [Test]
        public void AnotherStageBeginsAnew()
        {
            var line = new UnlockTimeline();
            line.Start(5, 0);
            line.Advance(2, false);
            Assert.Greater(line.CardsShown, 0);
            line.Start(1);
            Assert.AreEqual(0, line.CardsShown);
            Assert.IsFalse(line.Visible);
            line.Stop();
            Assert.IsFalse(line.Running);
        }

        [Test]
        public void EachCardRingsHigher()
        {
            Assert.AreEqual(1, UnlockTimeline.Pitch(0));
            for (int i = 1; i < UnlockTimeline.MaxCards; i++) Assert.Greater(UnlockTimeline.Pitch(i), UnlockTimeline.Pitch(i - 1));
        }
    }
}
