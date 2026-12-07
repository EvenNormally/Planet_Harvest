using NUnit.Framework;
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
            Assert.AreEqual(FinalePhase.Approach, finale.Phase);
            Assert.AreEqual(0, finale.PhaseProgress, 1e-6);
            finale.Advance(FinaleSequence.ApproachSeconds * .5f);
            Assert.AreEqual(FinalePhase.Approach, finale.Phase);
            Assert.AreEqual(.5f, finale.PhaseProgress, 1e-4);
            finale.Advance(FinaleSequence.ApproachSeconds * .5f + .01f);
            Assert.AreEqual(FinalePhase.BeamLock, finale.Phase);
            finale.Advance(FinaleSequence.BeamLockSeconds);
            Assert.AreEqual(FinalePhase.Lift, finale.Phase);
            finale.Advance(FinaleSequence.LiftSeconds);
            Assert.AreEqual(FinalePhase.Depart, finale.Phase);
            finale.Advance(FinaleSequence.DepartSeconds);
            Assert.AreEqual(FinalePhase.Fade, finale.Phase);
            Assert.IsFalse(finale.Done);
            finale.Advance(FinaleSequence.FadeSeconds);
            Assert.IsTrue(finale.Done);
            Assert.AreEqual(1, finale.PhaseProgress);
            Assert.AreEqual(FinaleSequence.TotalSeconds, finale.TotalElapsed, 1e-3);
        }

        [Test]
        public void ALongStepCrossesSeveralPhasesAndBadStepsAreIgnored()
        {
            var finale = new FinaleSequence();
            finale.Advance(-3);
            finale.Advance(float.NaN);
            Assert.AreEqual(FinalePhase.Approach, finale.Phase);
            Assert.AreEqual(0, finale.TotalElapsed, 1e-6);
            finale.Advance(FinaleSequence.ApproachSeconds + FinaleSequence.BeamLockSeconds + 1);
            Assert.AreEqual(FinalePhase.Lift, finale.Phase);
            Assert.AreEqual(1 / FinaleSequence.LiftSeconds, finale.PhaseProgress, 1e-4);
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
            Assert.AreEqual(FinalePhase.Approach, finale.Phase);
            finale.Skip();
            finale.Advance(FinaleSequence.FadeSeconds);
            Assert.IsTrue(finale.Done, "The fade still plays out after a skip.");
        }

        [Test]
        public void MinedShareExcludesProtectedCellsAndEndsAtTheThreshold()
        {
            // 1000 cells, 20 of them protected: 99.5 % of the 980 minable cells are 975.1 cells.
            Assert.AreEqual(0, PlanetProgress.Mined(0, 0, 0));
            Assert.AreEqual(1, PlanetProgress.Mined(1000, 980, 20), 1e-12);
            Assert.AreEqual(.5, new PlanetProgress(0, 0, 0, 0, 0, 1000, 490, 20).MinedFraction, 1e-12);
            Assert.IsFalse(ExpeditionEnding.IsComplete(new PlanetProgress(0, 0, 0, 0, 0, 1000, 975, 20)));
            Assert.IsTrue(ExpeditionEnding.IsComplete(new PlanetProgress(0, 0, 0, 0, 0, 1000, 976, 20)));
            Assert.IsFalse(ExpeditionEnding.IsComplete(new PlanetProgress(0, 0, 0, 0, 0, 0, 0, 0)), "An empty measurement never ends the game.");
            // #200: the elevator must rest on the heart as well.
            var enough = new PlanetProgress(0, 0, 0, 0, 0, 1000, 976, 20);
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
