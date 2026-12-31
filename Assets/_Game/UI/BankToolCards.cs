using System.Text;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Texts of the tool stages in the upgrade room (Plan 3.3): a short summary of a stage's absolute values, the abilities a stage
    /// adds and the lines of the offer. Pure string work on <see cref="HandToolCatalog"/>; all words come from
    /// <see cref="Localization"/>, units and numbers are language neutral.
    /// </summary>
    public static class BankToolCards
    {
        /// <summary>"H3" or "H3 (spröde H4)": the hardness a stage cuts.</summary>
        public static string Hardness(MiningTool tool, int level)
        {
            var clearance = HandToolCatalog.ClearanceAt(tool, level, 1);
            string text = Localization.Format("tool.hardnessShort", clearance.Max);
            return clearance.BrittleMax > clearance.Max
                ? text + " " + Localization.Format("tool.brittleShort", clearance.BrittleMax) : text;
        }

        /// <summary>Size, reach and hardness of a stage in one line.</summary>
        public static string Summary(MiningTool tool, int level)
        {
            var s = HandToolCatalog.Stage(tool, level);
            string size;
            switch (MiningTools.Spec(tool).Action)
            {
                case ToolAction.Continuous:
                    size = $"{s.Rate:0.#} m³/s";
                    break;
                case ToolAction.Excavate:
                    size = $"{s.Length:0.#} m × {s.RadiusNear:0.#} m";
                    break;
                case ToolAction.Swarm:
                    size = $"{s.Cells} m³ · {s.Rate:0} m³/s";
                    break;
                case ToolAction.Singularity:
                    size = $"r {s.RadiusNear:0} m · {s.RepeatSeconds:0} s";
                    break;
                default:
                    if (tool == MiningTool.PlasmaDrill) size = "1–19 m³";
                    else
                    {
                        HandToolCatalog.PatternFor(tool, level, 0, 1, false, out int length);
                        size = $"{HandToolCatalog.PatternCells(s.Pattern, length)} m³";
                    }
                    break;
            }
            return $"{size} · {s.Reach:0.#} m · {Hardness(tool, level)}";
        }

        /// <summary>Names of the abilities stage <paramref name="level"/> adds over the stage below (empty if none).</summary>
        public static string NewFeatures(MiningTool tool, int level)
        {
            if (level <= 0) return string.Empty;
            var added = HandToolCatalog.Stage(tool, level).Features & ~HandToolCatalog.Stage(tool, level - 1).Features;
            if (added == ToolFeature.None) return string.Empty;
            var text = new StringBuilder();
            for (int bit = 0; bit < 31; bit++)
            {
                var flag = (ToolFeature)(1 << bit);
                if ((added & flag) == 0) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append(Localization.Text("feature." + flag));
            }
            return text.ToString();
        }

        /// <summary>What the stage after <paramref name="level"/> brings: its values and the abilities it adds.</summary>
        public static string Next(MiningTool tool, int level)
        {
            string next = Summary(tool, level + 1), added = NewFeatures(tool, level + 1);
            return string.IsNullOrEmpty(added) ? $"<b>{next}</b>" : $"<b>{next}</b>\n{UiKit.WarnTag}+ {added}{UiKit.EndTag}";
        }

        /// <summary>
        /// Word for a tool's next stage: buying it, or why there is none to buy now (<see cref="BankMenu"/> puts the reason
        /// beside the price and the rest on the key).
        /// </summary>
        public static string Action(MiningTools tools, MiningTool tool, Progression.EarthFreight wallet) =>
            !tools.CanUpgrade(tool) ? Localization.Text("bank.maxed")
                : !tools.NextUnlocked(tool, wallet) ? Localization.Format("bank.lockedAfter", tools.NextRequiredContracts(tool))
                : Localization.Format("bank.stageBuy", tools.Level(tool) + 1);

        /// <summary>Effect line of the residue scanner card.</summary>
        public static string ScannerEffect(int level)
        {
            string now = Localization.Text("scanner.stage" + level);
            return level >= HandToolCatalog.ScannerMaxLevel ? $"{now}\n{UiKit.GoodTag}{Localization.Text("bank.maxed")}{UiKit.EndTag}"
                : $"{now} → <b>{Localization.Text("scanner.stage" + (level + 1))}</b>";
        }
    }
}
