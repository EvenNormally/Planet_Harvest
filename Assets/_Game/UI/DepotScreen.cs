using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Robot list of a robot depot (FieldMenu.Depot, plan §5.3): E at the depot opens it
    /// (<see cref="Buildings.BuildingRegistry.DepotOpened"/>). One row per robot on the planet (drill robot, further
    /// precision robots, area sweepers, giant robots): type, state, progress, work area and filter. "Area" and "Depth" step
    /// through the type's options (<see cref="RobotCatalog"/>), "Filter" through the program's terrain materials (precision
    /// robots only), "Recall" ends its order; changes go through <see cref="EarthMining.ConfigureRobot(RobotFleet,int,int,int,int,int)"/>
    /// and <see cref="EarthMining.RecallRobot(RobotFleet,int)"/> (a guest sends the same intents; area and filter only while
    /// the robot is stopped). Esc/B close it. Rows are a fixed pool; texts are rebuilt only when a robot changed.
    /// </summary>
    public sealed class DepotScreen : MonoBehaviour
    {
        public const string ObjectName = "Roboterdepot";
        public const int MaxRows = 14;
        private const float Width = 1080, Height = 680, RowHeight = 38, RowGap = 4, ListY = 100;

        private sealed class Row
        {
            public RobotFleet Fleet;
            public int Index;
            public RectTransform Root;
            public TextMeshProUGUI Label, Area, Filter;
            public Button Size, Depth, NextFilter, Recall;
        }

        private EarthMining mining;
        private RectTransform veil, card;
        private readonly Row[] rows = new Row[MaxRows];
        private TextMeshProUGUI title, summary, empty, footer;
        private bool open, pending, subscribed;
        private int shownSignature = int.MinValue, shownRows;

        /// <summary>Building id of the depot the list was opened at (0 = none).</summary>
        public int Depot { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            title = UiKit.Label(card, UiKit.Font, 28, 14, 520, 36, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            summary = UiKit.Label(card, UiKit.Font, 28, 56, Width - 56, 26, 14, UiKit.Mint, TextRole.Value, false);
            summary.name = "Depotstufe";
            empty = UiKit.Label(card, UiKit.Font, 28, ListY, Width - 56, 30, 15, UiKit.Muted, TextRole.Body, false);
            empty.name = "Leer";
            for (int i = 0; i < MaxRows; i++) rows[i] = MakeRow(i, ListY + i * (RowHeight + RowGap));
            footer = ScreenKit.KeyHint(card, 28, Height - 36, Width - 56, TextAlignmentOptions.Midline);
            footer.name = "Fußzeile";
            Subscribe();
        }

        private Row MakeRow(int index, float y)
        {
            var row = new Row();
            var panel = ScreenKit.Panel(card, "Roboterzeile", 20, y, Width - 40, RowHeight, 12);
            row.Root = panel.rectTransform;
            row.Label = UiKit.Label(row.Root, UiKit.Font, 12, 2, 400, RowHeight - 4, 13, UiKit.Paper, TextRole.Value, false);
            row.Label.name = "Roboter";
            row.Area = UiKit.Label(row.Root, UiKit.Font, 416, 2, 150, RowHeight - 4, 12, UiKit.Muted, TextRole.Body, false);
            row.Area.name = "Fläche";
            row.Filter = UiKit.Label(row.Root, UiKit.Font, 570, 2, 140, RowHeight - 4, 12, UiKit.Muted, TextRole.Body, false);
            row.Filter.name = "Filter";
            TextMeshProUGUI label;
            (row.Size, label) = ScreenKit.Pill(row.Root, 714, 4, 78, RowHeight - 8, 12, () => ChangeSize(row));
            row.Size.name = "DepotArea:" + index;
            label.name = "depot.size";
            (row.Depth, label) = ScreenKit.Pill(row.Root, 796, 4, 70, RowHeight - 8, 12, () => ChangeDepth(row));
            row.Depth.name = "DepotDepth:" + index;
            label.name = "depot.depth";
            (row.NextFilter, label) = ScreenKit.Pill(row.Root, 870, 4, 70, RowHeight - 8, 12, () => ChangeFilter(row));
            row.NextFilter.name = "DepotFilter:" + index;
            label.name = "depot.nextFilter";
            (row.Recall, label) = ScreenKit.Pill(row.Root, 944, 4, 92, RowHeight - 8, 12, () => Recall(row));
            row.Recall.name = "DepotRecall:" + index;
            label.name = "depot.recall";
            row.Root.gameObject.SetActive(false);
            return row;
        }

        private void Subscribe()
        {
            if (subscribed || !mining || !mining.Buildings) return;
            mining.Buildings.DepotOpened += OnDepotOpened;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (subscribed && mining && mining.Buildings) mining.Buildings.DepotOpened -= OnDepotOpened;
        }

        private void OnDepotOpened(int id)
        {
            Depot = id;
            pending = true;
        }

        // ------------------------------------------------------------------ robots

        private RobotSpec SpecOf(RobotFleet fleet)
        {
            if (fleet == RobotFleet.Drill) return RobotCatalog.From(mining.Robot ? mining.Robot.Settings : null);
            var f = mining.FleetOf(fleet);
            return f ? f.Spec : RobotCatalog.Precision;
        }

        /// <summary>Area, state, progress and filter of a listed robot (false when it is gone).</summary>
        private bool Read(RobotFleet fleet, int index, out RobotWorkArea area, out RobotStatus status, out float progress,
            out int filter, out bool configurable)
        {
            area = null;
            status = RobotStatus.Stopped;
            progress = 0;
            filter = MaterialFilter.All;
            configurable = false;
            if (fleet == RobotFleet.Drill)
            {
                var robot = mining.Robot ? mining.Robot.Robot : null;
                if (robot == null || !robot.Placed) return false;
                area = robot.Area;
                status = robot.Status;
                progress = robot.Progress;
                filter = robot.Filter;
                configurable = robot.Configurable;
                return true;
            }
            var f = mining.FleetOf(fleet);
            var unit = f ? f.RobotOrNull(index) : null;
            if (unit == null) return false;
            area = unit.Area;
            status = unit.Status;
            progress = unit.Progress;
            filter = unit.Filter;
            configurable = unit.Configurable;
            return true;
        }

        private static int Next(System.Collections.Generic.IReadOnlyList<int> options, int value)
        {
            for (int i = 0; i < options.Count; i++)
                if (options[i] > value) return options[i];
            return options[0];
        }

        private void ChangeSize(Row row)
        {
            if (!Usable(row, out var area)) return;
            int side = Next(SpecOf(row.Fleet).Sides, Mathf.Max(area.Width, area.Length));
            mining.ConfigureRobot(row.Fleet, row.Index, side, side, area.Depth, CurrentFilter(row));
            shownSignature = int.MinValue;
        }

        private void ChangeDepth(Row row)
        {
            if (!Usable(row, out var area)) return;
            int depth = Next(SpecOf(row.Fleet).Depths, area.Depth);
            mining.ConfigureRobot(row.Fleet, row.Index, area.Width, area.Length, depth, CurrentFilter(row));
            shownSignature = int.MinValue;
        }

        /// <summary>Precision robots: all materials → each terrain material of the program in turn → all materials.</summary>
        private void ChangeFilter(Row row)
        {
            if (!SpecOf(row.Fleet).Filter || !Usable(row, out var area)) return;
            int filter = CurrentFilter(row);
            var materials = mining.Elevator.Freight.Program.Materials;
            int next = MaterialFilter.All;
            bool passed = filter == MaterialFilter.All;
            for (int i = 0; i < materials.Count; i++)
            {
                int only = MaterialFilter.Only(materials[i].Id);
                if (only == 0) continue;
                if (passed) { next = only; break; }
                if (only == filter) passed = true;
            }
            mining.ConfigureRobot(row.Fleet, row.Index, area.Width, area.Length, area.Depth, next);
            shownSignature = int.MinValue;
        }

        private void Recall(Row row)
        {
            if (!mining || mining.Menu != FieldMenu.Depot) return;
            mining.RecallRobot(row.Fleet, row.Index);
            shownSignature = int.MinValue;
        }

        private bool Usable(Row row, out RobotWorkArea area)
        {
            area = null;
            if (!mining || mining.Menu != FieldMenu.Depot) return false;
            return Read(row.Fleet, row.Index, out area, out _, out _, out _, out _) && area != null;
        }

        private int CurrentFilter(Row row) =>
            Read(row.Fleet, row.Index, out _, out _, out _, out int filter, out _) ? filter : MaterialFilter.All;

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            Subscribe();
            if (pending)
            {
                pending = false;
                if (mining.Menu == FieldMenu.Closed) mining.OpenMenu(FieldMenu.Depot);
            }
            bool wanted = mining.Menu == FieldMenu.Depot;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                if (open)
                {
                    veil.SetAsLastSibling();
                    Refresh();
                    if (shownRows > 0 && EventSystem.current) EventSystem.current.SetSelectedGameObject(rows[0].Recall.gameObject);
                }
            }
            if (!open) return;
            if (Signature() != shownSignature) Refresh();
        }

        /// <summary>Robot revisions, counts, depot level, balance and language. No allocation.</summary>
        private int Signature()
        {
            unchecked
            {
                int hash = Localization.Revision;
                var drill = mining.Robot ? mining.Robot.Robot : null;
                hash = hash * 31 + (drill != null && drill.Placed ? drill.Revision + 1 : 0);
                hash = hash * 31 + (drill != null ? Mathf.RoundToInt(drill.Progress * 100) : 0);
                for (int f = (int)RobotFleet.Precision; f <= (int)RobotFleet.Giant; f++)
                {
                    var fleet = mining.FleetOf((RobotFleet)f);
                    if (!fleet) continue;
                    hash = hash * 31 + fleet.Count;
                    hash = hash * 31 + fleet.Revision;
                    for (int i = 0; i < fleet.Count; i++)
                    {
                        var robot = fleet.Robot(i);
                        hash = hash * 31 + robot.Revision;
                        hash = hash * 31 + Mathf.RoundToInt(robot.Progress * 100);
                    }
                }
                if (mining.Buildings) hash = hash * 31 + mining.Buildings.DepotLevel;
                return hash;
            }
        }

        private void Refresh()
        {
            shownSignature = Signature();
            title.text = Localization.Text("depot.title");
            footer.text = UiText.Keys(Localization.Text("depot.footer"));
            int depotLevel = mining.Buildings ? mining.Buildings.DepotLevel : -1;
            summary.text = Localization.Format("depot.level", Mathf.Max(0, depotLevel + 1),
                mining.RobotCount(RobotFleet.Precision), mining.Precision ? mining.Precision.Limit : 0,
                mining.RobotCount(RobotFleet.Sweeper), mining.Sweepers ? mining.Sweepers.Limit : 0);
            int used = 0;
            if (mining.Robot && mining.Robot.Robot != null && mining.Robot.Robot.Placed) Fill(ref used, RobotFleet.Drill, 0);
            for (int f = (int)RobotFleet.Precision; f <= (int)RobotFleet.Giant; f++)
            {
                var fleet = mining.FleetOf((RobotFleet)f);
                if (!fleet) continue;
                for (int i = 0; i < fleet.Count; i++) Fill(ref used, (RobotFleet)f, i);
            }
            for (int i = used; i < MaxRows; i++) rows[i].Root.gameObject.SetActive(false);
            shownRows = used;
            empty.gameObject.SetActive(used == 0);
            empty.text = Localization.Text("depot.none");
        }

        private void Fill(ref int used, RobotFleet fleet, int index)
        {
            if (used >= MaxRows) return;
            if (!Read(fleet, index, out var area, out var status, out float progress, out int filter, out bool configurable)) return;
            var row = rows[used++];
            row.Fleet = fleet;
            row.Index = index;
            row.Root.gameObject.SetActive(true);
            var spec = SpecOf(fleet);
            row.Label.text = Localization.Format("depot.row", Localization.Text(spec.NameKey), index + 1,
                Localization.Text(MachineStatusText.RobotKey(status)), progress * 100);
            row.Area.text = area != null ? Localization.Format("depot.area", area.Width, area.Length, area.Depth) : string.Empty;
            row.Filter.text = !spec.Filter ? string.Empty
                : filter == MaterialFilter.All ? Localization.Text("depot.filterAll") : Localization.Format("depot.filter", FilterName(filter));
            row.Size.interactable = row.Depth.interactable = configurable;
            row.NextFilter.gameObject.SetActive(spec.Filter);
            row.NextFilter.interactable = configurable;
            SetLabel(row.Size, "depot.size");
            SetLabel(row.Depth, "depot.depth");
            SetLabel(row.NextFilter, "depot.nextFilter");
            SetLabel(row.Recall, "depot.recall");
        }

        private static void SetLabel(Button button, string key)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label) label.text = Localization.Text(key);
        }

        /// <summary>Name of the first material a filter names (filters set here name exactly one).</summary>
        private string FilterName(int filter)
        {
            var materials = mining.Elevator.Freight.Program.Materials;
            for (int i = 0; i < materials.Count; i++)
                if ((filter & MaterialFilter.Bit(materials[i].Id)) != 0) return materials[i].Name;
            return Localization.Text("depot.filterAll");
        }
    }
}
