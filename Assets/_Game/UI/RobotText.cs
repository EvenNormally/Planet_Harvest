using PlanetHarvest.Machines;
using PlanetHarvest.Progression;

namespace PlanetHarvest.UI
{
    /// <summary>Texts and choices of robot orders shared by the build mode and the depot list.</summary>
    public static class RobotText
    {
        /// <summary>"16 m tief" or "bis zum Kern".</summary>
        public static string Depth(int depth) => depth == RobotSpec.Unlimited ? Localization.Text("robot.depthCore")
            : Localization.Format("robot.depth", depth);

        /// <summary>"Filter: alles" or the first material a filter names (filters chosen in the game name exactly one).</summary>
        public static string Filter(FreightProgram program, int filter)
        {
            if (filter == MaterialFilter.All) return Localization.Text("depot.filterAll");
            var materials = program.Materials;
            for (int i = 0; i < materials.Count; i++)
                if ((filter & MaterialFilter.Bit(materials[i].Id)) != 0) return Localization.Format("depot.filter", materials[i].Name);
            return Localization.Text("depot.filterAll");
        }

        /// <summary>All materials → each terrain material of the program in turn → all materials.</summary>
        public static int NextFilter(FreightProgram program, int filter)
        {
            var materials = program.Materials;
            bool passed = filter == MaterialFilter.All;
            for (int i = 0; i < materials.Count; i++)
            {
                int only = MaterialFilter.Only(materials[i].Id);
                if (only == 0) continue;
                if (passed) return only;
                if (only == filter) passed = true;
            }
            return MaterialFilter.All;
        }
    }
}
