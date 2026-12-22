using PlanetHarvest.Player;

namespace PlanetHarvest.Progression
{
    /// <summary>Snapshot of what a new player has already done; filled by the HUD from live game state.</summary>
    public readonly struct OnboardingState
    {
        public readonly long CarriedCubicMetres, LoadedAtLiftCubicMetres, DeliveredCubicMetres, Credits, CheapestUpgrade;
        public readonly int CompletedContracts, UpgradesBought;
        /// <summary>HasChain: a chain of masts ends at a target (a port of the elevator, a building).</summary>
        public readonly bool BeamUnlocked, HasChain;
        /// <summary>The first building stands and its window was never opened (#246).</summary>
        public readonly bool NewBuilding;
        /// <summary>Ore of the current contract the player never had (#257, <see cref="OreGuide.Prospect"/>); None if there is none.</summary>
        public readonly Mining.MaterialId Prospect;
        /// <summary>Every container of the running stage is full (in the bay, on the arm or in the barrel): time to fire.</summary>
        public readonly bool StageFull;

        /// <param name="loadedAtLift">Volume in the stage containers, on the loader arm and in the barrel.</param>
        public OnboardingState(long carried, long loadedAtLift, long delivered, int completedContracts, long credits,
            long cheapestUpgrade, int upgradesBought, bool beamUnlocked, bool hasChain, bool newBuilding = false,
            Mining.MaterialId prospect = Mining.MaterialId.None, bool stageFull = false)
        {
            StageFull = stageFull;
            Prospect = prospect;
            CarriedCubicMetres = carried;
            LoadedAtLiftCubicMetres = loadedAtLift;
            DeliveredCubicMetres = delivered;
            CompletedContracts = completedContracts;
            Credits = credits;
            CheapestUpgrade = cheapestUpgrade;
            UpgradesBought = upgradesBought;
            BeamUnlocked = beamUnlocked;
            HasChain = hasChain;
            NewBuilding = newBuilding;
        }
    }

    /// <summary>
    /// Step-by-step guidance through the core loop (mine → fill the stage → fire → credits → upgrade → transport) without a
    /// separate tutorial mode: the next step is derived from what the player has already achieved, so it also works
    /// after loading a save or joining a crew. Returns null once the basics are done.
    /// </summary>
    public static class Onboarding
    {
        public static string NextStep(in OnboardingState s)
        {
            if (s.NewBuilding) return UI.Localization.Text("tip.building");
            if (s.DeliveredCubicMetres == 0 && s.LoadedAtLiftCubicMetres == 0)
                return s.CarriedCubicMetres == 0
                    ? UI.Localization.Text("tip.mine")
                    : UI.Localization.Text("tip.load");
            // The first stage: fill its capsules, then fire (one shot per stage, ENTSCHEIDUNGEN.md #362).
            if (s.CompletedContracts == 0)
                return s.StageFull
                    ? UI.Localization.Text("tip.launch")
                    : UI.Localization.Text("tip.contract");
            // Where the next ore lies (#257): before the shop tips, since without it the contract cannot go on.
            if (s.Prospect != Mining.MaterialId.None) return OreGuide.Hint(s.Prospect);
            if (s.UpgradesBought == 0)
                return s.Credits >= s.CheapestUpgrade
                    ? UI.Localization.Text("tip.teleport")
                    : UI.Localization.Text("tip.save");
            // The first chain: masts from a source (or a funnel filled by hand) to a port. Free masts do not count.
            if (s.BeamUnlocked && !s.HasChain)
                return UI.Localization.Text("tip.beam");
            return null;
        }

        /// <summary>
        /// Price of the cheapest tool stage the player could buy now (owned tool, stage left, contract gate met), the
        /// first purchase the guidance points to (hand drill stage 1 at the start). long.MaxValue if there is none.
        /// </summary>
        public static long CheapestToolStage(MiningTools tools, EarthFreight wallet)
        {
            long cheapest = long.MaxValue;
            if (tools == null) return cheapest;
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                if (!tools.NextUnlocked(tool, wallet)) continue;
                int price = tools.UpgradePrice(tool);
                if (price > 0 && price < cheapest) cheapest = price;
            }
            return cheapest;
        }

        /// <summary>Tool stages bought over all owned tools (counts as "first upgrade bought").</summary>
        public static int ToolStagesBought(MiningTools tools)
        {
            if (tools == null) return 0;
            int bought = 0;
            for (int i = 0; i < MiningTools.Count; i++)
                if (tools.Owns((MiningTool)i)) bought += tools.Level((MiningTool)i);
            return bought;
        }
    }
}
