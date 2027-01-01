using System;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// The marks on the way through the planet in the running game (<see cref="PlanetMarks"/>): host and solo pay the
    /// premium in the moment the mined cells pass a mark. The credits reach a guest with the freight state like every
    /// other payment; its message comes from its own ground (UI/ProgressWatch). A loaded or joined world only takes over
    /// where it stands, so nothing is paid twice.
    /// </summary>
    public sealed partial class EarthMining
    {
        private PlanetMarks marks;
        private int markLevel = -1, markWorld = -1;
        private long nextMark = long.MaxValue;

        /// <summary>Marks of this planet; null before the planet stands.</summary>
        public PlanetMarks Marks
        {
            get
            {
                var data = planet ? planet.Data : null;
                if (data == null) return null;
                if (marks == null || marks.InitialCells != data.InitialCount) marks = new PlanetMarks(data.InitialCount);
                return marks;
            }
        }

        /// <summary>Marks and credits paid by this machine since the start (tests: every mark exactly once).</summary>
        public int MarksPaid { get; private set; }
        public long MarkCreditsPaid { get; private set; }

        /// <summary>
        /// Tests set this (Tests/PlayMode/AutosaveSuspension): dozens of PlayMode tests mine ground and then compare the
        /// credits to the last one, and a premium would land in the middle of their sums. The tests of the marks clear it.
        /// Kept in the process environment like <see cref="Core.ExpeditionCrew.AutosaveSuspended"/>, because entering play
        /// mode reloads the scripting domain; read once per domain.
        /// </summary>
        public static bool MarkPremiumsSuspended
        {
            get => premiumsSuspended ??= Environment.GetEnvironmentVariable(PremiumVariable) == "1";
            set
            {
                Environment.SetEnvironmentVariable(PremiumVariable, value ? "1" : null);
                premiumsSuspended = value;
            }
        }

        private static bool? premiumsSuspended;
        private const string PremiumVariable = "PLANET_HARVEST_NO_MARK_PREMIUMS";

        /// <summary>Every frame: one comparison while no mark is passed.</summary>
        private void StepMarks()
        {
            var data = planet ? planet.Data : null;
            if (data == null) return;
            long removed = data.RemovedCount;
            var list = Marks;
            if (markLevel < 0 || markWorld != WorldLoads)
            {
                markWorld = WorldLoads;
                markLevel = list.Level(removed);
                nextMark = list.NextAt(markLevel);
                return;
            }
            if (removed < nextMark) return;
            int from = markLevel;
            markLevel = list.Level(removed);
            nextMark = list.NextAt(markLevel);
            // The planet is done after the finale; what is left of it pays nothing extra.
            if (Crew == null || Crew.IsGuest || Elevator == null || FinaleDone || MarkPremiumsSuspended) return;
            int credits = list.CreditsBetween(from, markLevel);
            Elevator.Freight.Refund(credits);
            MarksPaid += markLevel - from;
            MarkCreditsPaid += credits;
        }
    }
}
