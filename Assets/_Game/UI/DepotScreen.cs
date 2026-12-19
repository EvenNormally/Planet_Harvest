using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Robot list of a depot, and the single row of a robot in its own window: phase, zone, depth and filter, each with a
    /// button for the next choice, and the recall. Every change goes through <see cref="EarthMining"/> (a guest asks the host).
    /// </summary>
    public sealed class DepotScreen : DevicePart
    {
        public const string PartName = "Roboterdepot";
        public const int MaxRows = 15;
        private const float ListY = 26;

        private sealed class Row
        {
            public RobotFleet Fleet;
            public int Index;
            public RectTransform Root;
            public TextMeshProUGUI Label, Area, Filter, SizeLabel, DepthLabel, FilterLabel, RecallLabel;
            public Button Size, Depth, NextFilter, Recall;
        }

        private readonly Row[] rows = new Row[MaxRows];
        private TextMeshProUGUI summary, empty;

        protected override string ObjectName => PartName;
        public override GameObject First => rows[0].Root.gameObject.activeSelf ? rows[0].Size.gameObject : null;

        protected override void Build(float w, float h)
        {
            summary = Text(root, "Depotstufe", 4, 0, w - 8, 22, 13, UiKit.Mint, TextRole.Value);
            empty = Text(root, "Leer", 4, ListY, w - 8, 30, 15, UiKit.Muted, TextRole.Body);
            float step = (h - ListY) / MaxRows;
            for (int i = 0; i < MaxRows; i++) rows[i] = MakeRow(i, ListY + i * step, w, step - 3);
        }

        private Row MakeRow(int index, float y, float w, float h)
        {
            var row = new Row();
            row.Root = ScreenKit.Panel(root, "Roboterzeile", 0, y, w, h, 10).rectTransform;
            const float button = 60;
            float buttons = w - 4 * (button + 4) - 6, pill = h - 6;
            row.Label = Text(row.Root, "Roboter", 10, 1, 222, h - 2, 12, UiKit.Paper, TextRole.Value);
            row.Area = Text(row.Root, "Fläche", 236, 1, 110, h - 2, 11, UiKit.Muted, TextRole.Body);
            row.Filter = Text(row.Root, "Filter", 350, 1, buttons - 354, h - 2, 11, UiKit.Muted, TextRole.Body);
            foreach (var label in new[] { row.Label, row.Area, row.Filter }) label.overflowMode = TextOverflowModes.Truncate;
            (row.Size, row.SizeLabel) = Pill(row.Root, "DepotArea:" + index, buttons, 3, button, pill, 11, () => ChangeSize(row));
            (row.Depth, row.DepthLabel) = Pill(row.Root, "DepotDepth:" + index, buttons + button + 4, 3, button, pill, 11, () => ChangeDepth(row));
            (row.NextFilter, row.FilterLabel) = Pill(row.Root, "DepotFilter:" + index, buttons + 2 * (button + 4), 3, button, pill, 11, () => ChangeFilter(row));
            (row.Recall, row.RecallLabel) = Pill(row.Root, "DepotRecall:" + index, buttons + 3 * (button + 4), 3, button, pill, 11, () => Recall(row));
            row.Root.gameObject.SetActive(false);
            return row;
        }

        private MiningRobot RobotOf(Row row) => mining.FleetOf(row.Fleet) is MiningRobotFleet f && f ? f.RobotOrNull(row.Index) : null;

        /// <summary>The option after <paramref name="value"/>, from the last one back to the first.</summary>
        private static int Next(System.Collections.Generic.IReadOnlyList<int> options, int value)
        {
            for (int i = 0; i < options.Count - 1; i++)
                if (options[i] == value) return options[i + 1];
            return options[0];
        }

        private void ChangeSize(Row row)
        {
            var robot = RobotOf(row);
            if (robot != null) Configure(row, Next(robot.Spec.Sides, robot.Zone.Side), robot.ChosenDepth, robot.Filter);
        }

        private void ChangeDepth(Row row)
        {
            var robot = RobotOf(row);
            if (robot != null) Configure(row, robot.Zone.Side, Next(robot.Spec.Depths, robot.ChosenDepth), robot.Filter);
        }

        private void ChangeFilter(Row row)
        {
            var robot = RobotOf(row);
            if (robot != null && robot.Spec.Filter)
                Configure(row, robot.Zone.Side, robot.ChosenDepth, RobotText.NextFilter(mining.Elevator.Freight.Program, robot.Filter));
        }

        private void Configure(Row row, int side, int depth, int filter)
        {
            mining.ConfigureRobot(row.Fleet, row.Index, side, depth, filter);
            window.Redraw();
        }

        private void Recall(Row row)
        {
            if (RobotOf(row) == null) return;
            mining.RecallRobot(row.Fleet, row.Index);
            window.Redraw();
        }

        protected override void Fill()
        {
            int used = 0;
            if (target.Kind == DeviceKind.Robot)
            {
                summary.text = Localization.Text("device.robotSettings");
                int index = mining.RobotIndex(target);
                if (index >= 0) Fill(ref used, mining.FleetOf(target.Fleet), target.Fleet, index);
            }
            else
            {
                int level = mining.Buildings ? mining.Buildings.DepotLevel : -1;
                summary.text = Localization.Format("depot.level", Mathf.Max(0, level + 1),
                    mining.RobotCount(RobotFleet.Precision), mining.Precision ? mining.Precision.Limit : 0,
                    mining.RobotCount(RobotFleet.Sweeper), mining.Sweepers ? mining.Sweepers.Limit : 0);
                for (int f = (int)RobotFleet.Precision; f <= (int)RobotFleet.Giant; f++)
                {
                    var fleet = mining.FleetOf((RobotFleet)f);
                    if (!fleet) continue;
                    for (int i = 0; i < fleet.Count; i++) Fill(ref used, fleet, (RobotFleet)f, i);
                }
            }
            for (int i = used; i < MaxRows; i++) rows[i].Root.gameObject.SetActive(false);
            empty.gameObject.SetActive(used == 0);
            empty.text = Localization.Text("depot.none");
        }

        private void Fill(ref int used, MiningRobotFleet robots, RobotFleet fleet, int index)
        {
            if (used >= MaxRows) return;
            var robot = robots.Robot(index);
            var spec = robots.Spec;
            var zone = robot.Zone;
            var row = rows[used++];
            row.Fleet = fleet;
            row.Index = index;
            row.Root.gameObject.SetActive(true);
            row.Label.text = Localization.Format("depot.row", Localization.Text(spec.NameKey), index + 1, MachineStatusText.Robot(robot),
                robot.Progress * 100);
            row.Area.text = Localization.Format("robot.zone", Mathf.RoundToInt(robots.Grid.Width(in zone, robot.Stand.magnitude)),
                RobotText.Depth(robot.ChosenDepth));
            row.Filter.text = spec.Filter ? RobotText.Filter(mining.Elevator.Freight.Program, robot.Filter) : string.Empty;
            row.Size.interactable = spec.Sides.Count > 1;
            row.NextFilter.gameObject.SetActive(spec.Filter);
            row.Recall.interactable = robot.State != RobotState.Finished;
            row.SizeLabel.text = Localization.Text("depot.size");
            row.DepthLabel.text = Localization.Text("depot.depth");
            row.FilterLabel.text = Localization.Text("depot.nextFilter");
            row.RecallLabel.text = Localization.Text("depot.recall");
        }
    }
}
