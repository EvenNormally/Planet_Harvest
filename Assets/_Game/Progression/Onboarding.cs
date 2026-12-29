using PlanetHarvest.Player;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// What the first purchase of a new player is: figures the tutorial (<see cref="Tutorial"/>) reads for its upgrade
    /// steps. The step list itself, once here as a single line of tips, lives in <see cref="Tutorial"/>.
    /// </summary>
    public static class Onboarding
    {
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
