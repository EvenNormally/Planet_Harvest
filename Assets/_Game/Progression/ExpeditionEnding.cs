namespace PlanetHarvest.Progression
{
    /// <summary>
    /// End condition of the campaign (ENTSCHEIDUNGEN.md #104): 99.5 % of the minable planet is removed. The
    /// indestructible heart and the protected zones (elevator keep-out, teleporter foundation) are not part of the
    /// minable planet; contracts are not required. The threshold leaves room for crumbs the scanner cannot reach.
    /// When it is met the host starts the finale (<see cref="FinaleSequence"/>): a ship lifts the heart away.
    /// </summary>
    public static class ExpeditionEnding
    {
        /// <summary>Mined share that ends the campaign (same value as <see cref="Balancing.CampaignModel.FinaleShare"/>).</summary>
        public const double MinedThreshold = Balancing.CampaignModel.FinaleShare;

        public static bool IsComplete(PlanetProgress progress, double threshold = MinedThreshold) =>
            progress.MinableCells > 0 && progress.MinedFraction >= threshold;
    }
}
