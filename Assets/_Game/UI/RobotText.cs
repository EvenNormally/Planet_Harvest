using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>Texts and choices of robot orders shared by the build mode and the depot list.</summary>
    public static class RobotText
    {
        /// <summary>"16 m tief" or "bis zum Kern".</summary>
        public static string Depth(int depth) => depth == RobotSpec.Unlimited ? Localization.Text("robot.depthCore")
            : Localization.Format("robot.depth", depth);

        /// <summary>Depth for a tile: "16 m tief" or "bis Kern".</summary>
        public static string ShortDepth(int depth) => depth == RobotSpec.Unlimited ? Localization.Text("fleet.toCore")
            : Localization.Format("robot.depth", depth);

        /// <summary>The material a filter names, <see cref="MaterialId.None"/> for everything.</summary>
        public static MaterialId FilterMaterial(FreightProgram program, int filter)
        {
            if (filter == MaterialFilter.All) return MaterialId.None;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count; i++)
                if ((filter & MaterialFilter.Bit(materials[i].Id)) != 0) return materials[i].Id;
            return MaterialId.None;
        }

        /// <summary>State of a robot in one or two words (its own window has the whole sentence).</summary>
        public static string State(MiningRobot robot) => robot.Status switch
        {
            RobotStatus.NoTaker => Localization.Format("fleet.robot.NoTaker", robot.Untaken.Name()),
            RobotStatus.FinishedWithRest => Localization.Format("fleet.robot.FinishedWithRest", robot.HardestRefused),
            _ => Localization.Text("fleet.robot." + robot.Status)
        };

        /// <summary>Symbol of a robot state, read without the colour.</summary>
        public static Icon StateIcon(RobotStatus status) => status switch
        {
            RobotStatus.Working => Icon.StateTick,
            RobotStatus.Backlog => Icon.StateHourglass,
            RobotStatus.NoTaker => Icon.StateTriangle,
            RobotStatus.Stopped => Icon.StateCross,
            _ => Icon.StateRing
        };

        public static Color32 StateTone(RobotStatus status) => status switch
        {
            RobotStatus.Working => UiKit.Mint,
            RobotStatus.Backlog => UiKit.Selection,
            RobotStatus.NoTaker => UiKit.Pink,
            RobotStatus.Stopped => UiKit.Steel,
            _ => UiKit.Cyan
        };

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
