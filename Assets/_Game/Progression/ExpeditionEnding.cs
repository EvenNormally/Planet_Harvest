namespace PlanetHarvest.Progression
{
    /// <summary>
    /// End condition of the campaign (ENTSCHEIDUNGEN.md #104): 99 % of the minable planet is removed. The
    /// indestructible heart and the protected zones (elevator keep-out, teleporter foundation) are not part of the
    /// minable planet; contracts are not required. The threshold leaves room for crumbs the scanner cannot reach.
    /// The elevator must also rest on the heart (#200), so the rock under its platform has to go.
    /// When it is met the host starts the finale (<see cref="FinaleSequence"/>): the cannon swallows the heart and shoots it away.
    /// </summary>
    public static class ExpeditionEnding
    {
        /// <summary>Mined share that ends the campaign (same value as <see cref="Balancing.CampaignModel.FinaleShare"/>).</summary>
        public const double MinedThreshold = Balancing.CampaignModel.FinaleShare;

        public static bool IsComplete(PlanetProgress progress, double threshold = MinedThreshold) =>
            progress.MinableCells > 0 && progress.MinedFraction >= threshold;

        /// <summary>The finale starts: enough is mined and the elevator stands on the heart.</summary>
        public static bool CanStart(PlanetProgress progress, bool elevatorOnHeart) => elevatorOnHeart && IsComplete(progress);

        /// <summary>Enough is mined, only the elevator still hangs above the heart (HUD hint, scanner target).</summary>
        public static bool WaitsForElevator(double minedFraction, bool elevatorOnHeart) =>
            !elevatorOnHeart && minedFraction >= MinedThreshold;
    }
}
