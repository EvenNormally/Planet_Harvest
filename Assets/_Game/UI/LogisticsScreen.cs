using System.Globalization;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Logistics overview (FieldMenu.Logistics, ENTSCHEIDUNGEN.md #301, plan 7.2): the networks with their worst state,
    /// delivery and problems; the chains of the chosen network with measured and possible rate; the problem list; and the
    /// totals (mined, transported, into orbit, in transit, store filling). Every state carries its symbol, so it reads
    /// without the colour. A chain or problem row opens the one device window (#246). Opened by Tab in the logistics mode,
    /// from the inventory and from the shipping terminal; Esc/B/Tab close it. Rows are a fixed pool; texts are rebuilt only
    /// when the statistic, the choice or the language changed.
    /// </summary>
    public sealed class LogisticsScreen : MonoBehaviour
    {
        public const string ObjectName = "Logistikübersicht";
        /// <summary>Button names (test contract): <c>LogistikNetz:i</c>, <c>LogistikKette:i</c>, <c>LogistikProblem:i</c>, <c>Logistik:Welt</c>.</summary>
        public const string NetworkPrefix = "LogistikNetz:", ChainPrefix = "LogistikKette:", ProblemPrefix = "LogistikProblem:", WorldButton = "Logistik:Welt",
            MapButton = "Logistik:Karte", FilterButton = "Logistik:Material", MarkButton = "Logistik:Markieren";
        public const int Rows = 7;
        public const float Width = 1220, Height = 660;
        private const float BodyY = 84, PanelHeight = 468, RowHeight = 46, RowGap = 6, ListY = 52;
        private const float NetX = 20, NetW = 340, ChainX = 372, ChainW = 500, ProblemX = 884, ProblemW = 316;

        private sealed class Row
        {
            public Button Button;
            public Image Symbol;
            public TextMeshProUGUI Label, State;
            public int Value;
            /// <summary>Narrow panel: the value goes under the name instead of beside it.</summary>
            public bool TwoLines;
        }

        private EarthMining mining;
        private RectTransform veil, card;
        private readonly Row[] networkRows = new Row[Rows], chainRows = new Row[Rows], problemRows = new Row[Rows];
        private readonly int[] order = new int[256];
        private TextMeshProUGUI title, subtitle, networkHeading, chainHeading, problemHeading, networkMore, chainMore, problemMore, totals, footer, empty;
        private Button worldButton, mapButton, filterButton, markButton;
        private TextMeshProUGUI worldLabel, mapLabel, filterLabel, markLabel;
        private LogisticsMap map;
        private bool open, showMap;
        private MaterialId filter = MaterialId.None;
        private int shownSignature = int.MinValue, chosenNetwork = -1;

        /// <summary>Rows shown now (tests).</summary>
        public int NetworkCount { get; private set; }
        public int ChainCount { get; private set; }
        public int ProblemCount { get; private set; }
        /// <summary>Id of the chosen network (its smallest chain id), -1 = none.</summary>
        public int ChosenNetwork => chosenNetwork;
        /// <summary>The chain panel shows the map instead of the list (#304).</summary>
        public bool ShowsMap => showMap;
        public LogisticsMap Map => map;
        /// <summary>Material whose path is shown, None = all.</summary>
        public MaterialId Filter => filter;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = new Color32(18, 26, 52, 240);
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            var logo = UiKit.Box(card, 26, 16, 48, 48, Color.white);
            logo.name = "Logo";
            logo.sprite = IconKit.Get(Icon.StateTick, UiKit.Orange);
            title = UiKit.Label(card, UiKit.Font, 86, 12, 240, 38, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            subtitle = UiKit.Label(card, UiKit.Font, 88, 51, 240, 18, 12, UiKit.Muted, TextRole.Caption, true);
            subtitle.name = "Untertitel";
            (worldButton, worldLabel) = ScreenKit.Pill(card, Width - 300, 20, 280, 40, 15, ToggleWorld);
            worldButton.name = WorldButton;
            (filterButton, filterLabel) = ScreenKit.Pill(card, 340, 20, 260, 40, 15, NextFilter);
            filterButton.name = FilterButton;
            (markButton, markLabel) = ScreenKit.Pill(card, 612, 20, 296, 40, 15, Mark);
            markButton.name = MarkButton;

            networkHeading = Panel("Netze", NetX, NetW, networkRows, ChooseNetwork, true, out networkMore, out _);
            chainHeading = Panel("Ketten", ChainX, ChainW, chainRows, OpenChain, false, out chainMore, out var chainPanel);
            problemHeading = Panel("Probleme", ProblemX, ProblemW, problemRows, OpenProblem, true, out problemMore, out _);
            empty = UiKit.Label(chainPanel, UiKit.Font, 20, ListY + 8, ChainW - 40, 60, 16, UiKit.Muted, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);
            empty.name = "Leer";
            (mapButton, mapLabel) = ScreenKit.Pill(chainPanel, ChainW - 150, 10, 134, 32, 14, ToggleMap);
            mapButton.name = MapButton;
            chainHeading.rectTransform.sizeDelta = new Vector2(ChainW - 32 - 150, chainHeading.rectTransform.sizeDelta.y);
            map = new LogisticsMap(chainPanel, 12, ListY, ChainW - 24, PanelHeight - ListY - 36);
            empty.textWrappingMode = TextWrappingModes.Normal;
            totals = UiKit.Label(card, UiKit.Font, 28, BodyY + PanelHeight + 12, Width - 56, 32, 17, UiKit.Paper, TextRole.Value, true,
                TextAlignmentOptions.Center);
            totals.name = "Summen";
            footer = ScreenKit.KeyHint(card, 28, Height - 40, Width - 56, TextAlignmentOptions.Center);
            footer.name = "Fußzeile";
        }

        private TextMeshProUGUI Panel(string name, float x, float w, Row[] rows, System.Action<Row> action, bool twoLines, out TextMeshProUGUI more, out RectTransform body)
        {
            var panel = ScreenKit.Panel(card, name, x, BodyY, w, PanelHeight);
            body = panel.rectTransform;
            var heading = ScreenKit.Heading(panel.rectTransform, null, 16, 12, w - 32);
            for (int i = 0; i < rows.Length; i++) rows[i] = MakeRow(panel.rectTransform, w, ListY + i * (RowHeight + RowGap), action, twoLines);
            more = UiKit.Label(panel.rectTransform, UiKit.Font, 16, PanelHeight - 30, w - 32, 22, 13, UiKit.Muted, TextRole.Caption, false,
                TextAlignmentOptions.Center);
            more.name = "Weitere";
            return heading;
        }

        private static Row MakeRow(RectTransform parent, float panelWidth, float y, System.Action<Row> action, bool twoLines)
        {
            var row = new Row { TwoLines = twoLines };
            float w = panelWidth - 24;
            TextMeshProUGUI label;
            (row.Button, label) = ScreenKit.Pill(parent, 12, y, w, RowHeight, 14, () => action(row));
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.margin = new Vector4(36, 0, twoLines ? 8 : w * .5f, 0);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = 14;
            label.lineSpacing = twoLines ? -18 : 0;
            row.Label = label;
            row.Symbol = UiKit.Box((RectTransform)row.Button.transform, 12, 10, 26, 26, Color.white);
            row.Symbol.name = "Zustandssymbol";
            row.Symbol.preserveAspect = true;
            row.Symbol.raycastTarget = false;
            row.State = UiKit.Label((RectTransform)row.Button.transform, UiKit.Font, w * .5f, 3, w * .5f - 14, RowHeight - 6, 12, UiKit.Muted,
                TextRole.Body, false, TextAlignmentOptions.MidlineRight);
            row.State.name = "Zustand";
            row.State.raycastTarget = false;
            row.Button.gameObject.SetActive(false);
            return row;
        }

        private void ToggleWorld()
        {
            if (!mining) return;
            mining.SetLogisticsMode(!mining.LogisticsMode);
            shownSignature = int.MinValue;
        }

        private void ToggleMap()
        {
            showMap = !showMap;
            shownSignature = int.MinValue;
        }

        /// <summary>Cycles the material path: all, then every material of the program.</summary>
        private void NextFilter()
        {
            var program = mining.Elevator ? mining.Elevator.Freight.Program : null;
            if (program == null || program.Materials.Count == 0) { filter = MaterialId.None; return; }
            int at = -1;
            for (int i = 0; i < program.Materials.Count; i++) if (program.Materials[i].Id == filter) at = i;
            filter = at + 1 < program.Materials.Count ? program.Materials[at + 1].Id : MaterialId.None;
            shownSignature = int.MinValue;
        }

        private void Mark()
        {
            if (chosenNetwork >= 0) mining.MarkNetwork(chosenNetwork);
        }

        private void ChooseNetwork(Row row)
        {
            chosenNetwork = row.Value;
            shownSignature = int.MinValue;
        }

        private void OpenChain(Row row)
        {
            var line = mining.Beams ? mining.Beams.FindLine(row.Value) : null;
            if (line != null) mining.OpenDevice(DeviceTarget.Of(line, 0));
        }

        private void OpenProblem(Row row)
        {
            var problems = mining.LogisticsStatus.Problems;
            if (row.Value < 0 || row.Value >= problems.Count) return;
            var problem = problems[row.Value];
            switch (problem.Kind)
            {
                case ProblemKind.RobotFull:
                    mining.OpenDevice(DeviceTarget.Robot((RobotFleet)problem.Fleet, problem.Id));
                    break;
                case ProblemKind.StoreFull:
                    mining.OpenDevice(DeviceTarget.Building(problem.Id));
                    break;
                default:
                    var line = mining.Beams ? mining.Beams.FindLine(problem.Id) : null;
                    if (line != null) mining.OpenDevice(DeviceTarget.Of(line, 0));
                    break;
            }
        }

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Logistics;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                if (open)
                {
                    veil.SetAsLastSibling();
                    mining.RefreshLogistics();
                }
            }
            if (!open) return;
            if (Signature() != shownSignature) Refresh();
            if (EventSystem.current && (!EventSystem.current.currentSelectedGameObject ||
                    !EventSystem.current.currentSelectedGameObject.activeInHierarchy))
                EventSystem.current.SetSelectedGameObject(networkRows[0].Button.gameObject.activeSelf ? networkRows[0].Button.gameObject : worldButton.gameObject);
        }

        private int Signature() => unchecked(((((mining.LogisticsStatus.Revision * 31 + Localization.Revision) * 31 + chosenNetwork) * 31 +
            (mining.LogisticsMode ? 1 : 0) * 7 + InputHints.Revision) * 31 + (int)filter) * 2 + (showMap ? 1 : 0));

        private void Refresh()
        {
            shownSignature = Signature();
            var stats = mining.LogisticsStatus;
            title.text = Localization.Text("logistics.title").ToUpperInvariant();
            subtitle.text = Localization.Format("logistics.subtitle", stats.Count, stats.Networks.Count);
            worldLabel.text = Localization.Text(mining.LogisticsMode ? "logistics.worldOff" : "logistics.worldOn");
            ScreenKit.SetActive(worldButton, worldLabel, mining.LogisticsMode);
            mapLabel.text = Localization.Text(showMap ? "logistics.list" : "logistics.map");
            filterLabel.text = filter == MaterialId.None ? Localization.Text("logistics.filterAll") : Localization.Format("logistics.filter", filter.Name());
            ScreenKit.SetActive(filterButton, filterLabel, filter != MaterialId.None);
            markLabel.text = Localization.Text("logistics.mark");
            networkHeading.text = Localization.Text("logistics.networks");
            problemHeading.text = Localization.Format("logistics.problems", stats.Problems.Count + stats.MoreProblems);
            footer.text = UiText.Keys(Localization.Text("logistics.footer"));
            var t = stats.Totals;
            totals.text = Localization.Format("logistics.totals", t.Mined, t.Transport, t.Orbit, t.InTransit / HarvestInventory.CubicMetre, t.StoreFill * 100);

            // Networks: worst state first, then by id.
            int count = Mathf.Min(stats.Networks.Count, order.Length);
            for (int i = 0; i < count; i++) order[i] = i;
            for (int i = 1; i < count; i++)
            {
                int value = order[i], at = i;
                while (at > 0 && Before(stats, value, order[at - 1])) { order[at] = order[at - 1]; at--; }
                order[at] = value;
            }
            int chosen = -1;
            for (int i = 0; i < count; i++) if (stats.Networks[order[i]].Id == chosenNetwork) chosen = order[i];
            if (chosen < 0 && count > 0) { chosen = order[0]; chosenNetwork = stats.Networks[chosen].Id; }
            NetworkCount = Mathf.Min(count, Rows);
            for (int i = 0; i < Rows; i++)
            {
                if (i >= NetworkCount) { networkRows[i].Button.gameObject.SetActive(false); continue; }
                var network = stats.Networks[order[i]];
                var row = networkRows[i];
                Show(row, NetworkPrefix, i, network.Id, network.Worst, NetworkName(stats, network),
                    network.Problems > 0 ? Localization.Format("logistics.networkProblems", network.Delivered, network.Problems)
                        : Localization.Format("logistics.networkRate", network.Delivered, network.Load * 100));
                ScreenKit.SetActive(row.Button, row.Label, order[i] == chosen);
            }
            networkMore.text = count > Rows ? Localization.Format("logistics.more", count - Rows) : string.Empty;

            // Chains of the chosen network.
            int chains = 0, shownChains = 0;
            for (int i = 0; i < stats.Count && chosen >= 0; i++)
            {
                if (stats.NetworkOf(i) != chosen) continue;
                var line = mining.Beams ? mining.Beams.FindLine(stats.Facts(i).Id) : null;
                if (line == null || (filter != MaterialId.None && !mining.ChainCarries(line, filter))) continue;
                chains++;
                if (shownChains >= Rows || showMap) continue;
                ref readonly var facts = ref stats.Facts(i);
                Show(chainRows[shownChains++], ChainPrefix, shownChains - 1, facts.Id, stats.State(i), DeviceLinks.LineName(mining, line),
                    Localization.Format("logistics.rate", facts.Rate, facts.Capacity) + "  ·  " + Localization.Text("logistics.state." + (int)stats.State(i)));
            }
            for (int i = shownChains; i < Rows; i++) chainRows[i].Button.gameObject.SetActive(false);
            ChainCount = shownChains;
            chainHeading.text = chosen >= 0 ? Localization.Format("logistics.chainsOf", NetworkName(stats, stats.Networks[chosen])) : Localization.Text("logistics.chains");
            chainMore.text = showMap ? Localization.Text("logistics.mapLegend")
                : chains > shownChains ? Localization.Format("logistics.more", chains - shownChains) : string.Empty;
            empty.text = stats.Count == 0 ? Localization.Text("logistics.empty")
                : !showMap && chains == 0 && filter != MaterialId.None ? Localization.Format("logistics.noPath", filter.Name()) : string.Empty;
            map.Show(showMap);
            if (showMap) map.Draw(mining, stats, chosen, filter);
            ScreenKit.SetActive(mapButton, mapLabel, showMap);
            ScreenKit.SetActive(markButton, markLabel, mining.MarkedNetwork >= 0 && mining.MarkedNetwork == chosenNetwork);

            // Problems with a jump to the device.
            var problems = stats.Problems;
            ProblemCount = Mathf.Min(problems.Count, Rows);
            for (int i = 0; i < Rows; i++)
            {
                if (i >= ProblemCount) { problemRows[i].Button.gameObject.SetActive(false); continue; }
                var problem = problems[i];
                Show(problemRows[i], ProblemPrefix, i, i, ProblemState(problem.Kind), ProblemName(problem), Localization.Text("logistics.problem." + (int)problem.Kind));
            }
            problemMore.text = problems.Count + stats.MoreProblems > Rows ? Localization.Format("logistics.more", problems.Count + stats.MoreProblems - Rows)
                : problems.Count == 0 ? Localization.Text("logistics.noProblems") : string.Empty;
        }

        private static bool Before(LogisticsStats stats, int a, int b)
        {
            var x = stats.Networks[a];
            var y = stats.Networks[b];
            int severity = LogisticsStats.Severity(x.Worst) - LogisticsStats.Severity(y.Worst);
            return severity != 0 ? severity > 0 : x.Id < y.Id;
        }

        private string NetworkName(LogisticsStats stats, in NetworkSummary network)
        {
            if (network.Named >= 0 && mining.Beams && mining.Beams.FindLine(stats.Facts(network.Named).Id) is BeamLine named)
                return Localization.Format("logistics.networkNamed", named.Name, network.Lines);
            return Localization.Format("logistics.network", network.Id, network.Lines);
        }

        private static LineState ProblemState(ProblemKind kind) => kind switch
        {
            ProblemKind.LineBroken => LineState.Broken, ProblemKind.LineNoTaker => LineState.NoTaker, _ => LineState.Backlog
        };

        private string ProblemName(in LogisticsProblem problem)
        {
            switch (problem.Kind)
            {
                case ProblemKind.RobotFull:
                {
                    var fleet = mining.FleetOf((RobotFleet)problem.Fleet);
                    if (fleet)
                        for (int i = 0; i < fleet.Count; i++)
                            if (fleet.Robot(i).Id == problem.Id) return Localization.Text(fleet.Robot(i).Spec.NameKey);
                    return Localization.Text("logistics.robot");
                }
                case ProblemKind.StoreFull:
                {
                    var hint = mining.Buildings ? mining.Buildings.Hint(problem.Id) : default;
                    return hint.Id > 0 ? Localization.Text(hint.NameKey) : string.Empty;
                }
                default:
                {
                    var line = mining.Beams ? mining.Beams.FindLine(problem.Id) : null;
                    return line != null ? DeviceLinks.LineName(mining, line) : string.Empty;
                }
            }
        }

        private static void Show(Row row, string prefix, int slot, int value, LineState state, string label, string text)
        {
            row.Value = value;
            row.Button.name = prefix + slot.ToString(CultureInfo.InvariantCulture);
            row.Button.gameObject.SetActive(true);
            row.Symbol.sprite = IconKit.State(state);
            row.Label.text = row.TwoLines ? label + "\n<size=80%>" + text + "</size>" : label;
            row.State.text = row.TwoLines ? string.Empty : text;
        }
    }
}
