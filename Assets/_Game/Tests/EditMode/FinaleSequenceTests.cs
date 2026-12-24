using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    public class FinaleSequenceTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void PhasesRunInOrderWithTheirDurations()
        {
            var finale = new FinaleSequence();
            Assert.AreEqual(0, finale.PhaseProgress, 1e-6);
            float before = 0;
            for (var phase = FinalePhase.Clamp; phase < FinalePhase.Done; phase++)
            {
                float length = FinaleSequence.Duration(phase);
                Assert.Greater(length, 0, phase.ToString());
                Assert.AreEqual(before, FinaleSequence.StartOf(phase), 1e-3, phase.ToString());
                Assert.IsFalse(finale.Done);
                finale.Advance(length * .5f);
                Assert.AreEqual(phase, finale.Phase);
                Assert.AreEqual(.5f, finale.PhaseProgress, 1e-3);
                Assert.AreEqual(before + length * .5f, finale.TotalElapsed, 1e-3);
                before += length;
                finale.Advance(length * .5f + 1e-4f);
            }
            Assert.IsTrue(finale.Done);
            Assert.AreEqual(1, finale.PhaseProgress);
            Assert.AreEqual(FinaleSequence.TotalSeconds, finale.TotalElapsed, 1e-3);
            Assert.That(FinaleSequence.TotalSeconds, Is.InRange(36, 45), "About forty seconds.");
        }

        [Test]
        public void ALongStepCrossesSeveralPhasesAndBadStepsAreIgnored()
        {
            var finale = new FinaleSequence();
            finale.Advance(-3);
            finale.Advance(float.NaN);
            Assert.AreEqual(FinalePhase.Clamp, finale.Phase);
            Assert.AreEqual(0, finale.TotalElapsed, 1e-6);
            finale.Advance(FinaleSequence.ClampSeconds + FinaleSequence.SwallowSeconds + 1);
            Assert.AreEqual(FinalePhase.Overload, finale.Phase);
            Assert.AreEqual(1 / FinaleSequence.OverloadSeconds, finale.PhaseProgress, 1e-4);
            finale.Advance(1000);
            Assert.IsTrue(finale.Done);
            finale.Advance(1);
            Assert.IsTrue(finale.Done, "Done stays done.");
        }

        [Test]
        public void SkipJumpsToTheFadeAndASecondSkipEnds()
        {
            var finale = new FinaleSequence();
            finale.Advance(1);
            finale.Skip();
            Assert.AreEqual(FinalePhase.Fade, finale.Phase);
            Assert.AreEqual(0, finale.PhaseProgress, 1e-6);
            finale.Skip();
            Assert.IsTrue(finale.Done);
            finale.Restart();
            Assert.AreEqual(FinalePhase.Clamp, finale.Phase);
            finale.Skip();
            finale.Advance(FinaleSequence.FadeSeconds);
            Assert.IsTrue(finale.Done, "The fade still plays out after a skip.");
        }

        [Test]
        public void TheCannonsOwnSequenceFiresWithTheShot()
        {
            var finale = new FinaleSequence();
            Assert.Less(finale.FiringAge, 0, "The cannon rests while it grips the heart.");
            finale.Advance(FinaleSequence.StartOf(FinalePhase.Overload));
            Assert.AreEqual(FiringSequence.LockSeconds, finale.FiringAge, 1e-3, "The breech is locked when the overload begins.");
            finale.Advance(FinaleSequence.OverloadSeconds);
            Assert.AreEqual(FinalePhase.Shot, finale.Phase);
            Assert.AreEqual(FiringSequence.BlastAt, finale.FiringAge, 1e-3);
            Assert.AreEqual(0, finale.SinceShot, 1e-3);
            finale.Advance(FinaleSequence.ShotSeconds + FinaleSequence.FlightSeconds);
            Assert.AreEqual(FinalePhase.Explosion, finale.Phase);
            Assert.AreEqual(0, finale.SinceBurst, 1e-3);
        }

        [Test]
        public void MinedShareExcludesProtectedCellsAndEndsAtTheThreshold()
        {
            // 1000 cells, 20 of them protected: 99 % of the 980 minable cells are 970.2 cells.
            Assert.AreEqual(0, PlanetProgress.Mined(0, 0, 0));
            Assert.AreEqual(1, PlanetProgress.Mined(1000, 980, 20), 1e-12);
            Assert.AreEqual(.5, new PlanetProgress(0, 0, 0, 0, 0, 1000, 490, 20).MinedFraction, 1e-12);
            Assert.IsFalse(ExpeditionEnding.IsComplete(new PlanetProgress(0, 0, 0, 0, 0, 1000, 970, 20)));
            Assert.IsTrue(ExpeditionEnding.IsComplete(new PlanetProgress(0, 0, 0, 0, 0, 1000, 971, 20)));
            Assert.IsFalse(ExpeditionEnding.IsComplete(new PlanetProgress(0, 0, 0, 0, 0, 0, 0, 0)), "An empty measurement never ends the game.");
            // #200: the elevator must rest on the heart as well.
            var enough = new PlanetProgress(0, 0, 0, 0, 0, 1000, 971, 20);
            Assert.IsFalse(ExpeditionEnding.CanStart(enough, false), "the platform still hangs above the heart");
            Assert.IsTrue(ExpeditionEnding.CanStart(enough, true));
            Assert.IsFalse(ExpeditionEnding.CanStart(new PlanetProgress(0, 0, 0, 0, 0, 1000, 900, 20), true));
            Assert.IsTrue(ExpeditionEnding.WaitsForElevator(enough.MinedFraction, false), "the HUD says what is missing");
            Assert.IsFalse(ExpeditionEnding.WaitsForElevator(enough.MinedFraction, true));
            Assert.IsFalse(ExpeditionEnding.WaitsForElevator(.9, false), "not before the share is reached");
        }

        [Test]
        public void TheGoalNeedsNoContractsAndIgnoresTheOrbitShare()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.IsFalse(freight.Contracts.AllComplete);
            var mined = PlanetProgress.Measure(1000, 996, 0, freight, 0);
            Assert.AreEqual(0, mined.OrbitFraction, "Nothing shipped.");
            Assert.IsTrue(ExpeditionEnding.IsComplete(mined), "Mining out the planet ends the campaign without contracts.");
            var shipped = new PlanetProgress(1000 * Unit, 1000 * Unit, 0, 0, 0, 1000, 500, 0);
            Assert.IsFalse(ExpeditionEnding.IsComplete(shipped), "Orbit volume alone is not the goal.");
        }

        [Test]
        public void ScannerUnlocksWithContractsOrLateInTheMining()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.IsFalse(ResidueScanner.Unlocked(freight));
            Assert.IsFalse(ResidueScanner.Unlocked(freight, ResidueScanner.MinedShare - .01));
            Assert.IsTrue(ResidueScanner.Unlocked(freight, ResidueScanner.MinedShare));
        }
    }
}
