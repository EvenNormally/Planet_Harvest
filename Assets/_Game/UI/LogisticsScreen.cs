using System.Globalization;
using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Station;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// World map (FieldMenu.Logistics, successor of the logistics overview #301): a snapshot of the whole planet as a globe
    /// that turns with a drag or the right stick and zooms with the wheel or the triggers. Every beam line runs over it in
    /// its state colour and with its flow (<see cref="WorldMapLines"/>), every building, robot, vehicle and crew member has
    /// a marker (<see cref="WorldMapMarkers"/>); pointing at one shows its card, a click opens the device window. The
    /// column beside it holds the totals, the material path, the legend and the problems; a click on a problem turns the
    /// globe there. Opened by Tab in the logistics mode, from the inventory, the shipping terminal and a device window
    /// (<see cref="EarthMining.MapFocus"/>); Esc/B/Tab close it. Texts are rebuilt only when the statistic, the choice or
    /// the language changed.
    /// </summary>
    public sealed class LogisticsScreen : MonoBehaviour
    {
        public const string ObjectName = "Logistikübersicht";
        /// <summary>Button names (test contract); problems: <c>LogistikProblem:i</c>, markers: <see cref="WorldMapMarkers.Prefix"/>.</summary>
        public const string ProblemPrefix = "LogistikProblem:", WorldButton = "Logistik:Welt", FilterButton = "Logistik:Material",
            HomeButton = "Weltkarte:ZuMir", RefreshButton = "Weltkarte:Neu";
        public const int Rows = 7;
        public const float Width = 1220, Height = 660;
        /// <summary>The globe's panel, and the column beside it.</summary>
        private const float GlobeX = 20, GlobeY = 70, GlobeW = 884, GlobeH = 550, SideX = 916, SideW = 284;
        private const float TotalsH = 130, FilterY = GlobeY + TotalsH + 8, FilterH = 36, LegendY = FilterY + FilterH + 8, LegendH = 130,
            ProblemsY = LegendY + LegendH + 8, ProblemsH = GlobeY + GlobeH - ProblemsY;
        private const float RowHeight = 24, RowStep = 25;
        /// <summary>Layout pixels a press may move and still be a click; reach of a beam line around the pointer.</summary>
        private const float ClickSlack = 5, LineReach = 6;
        /// <summary>Zoom per notch of the wheel and per second of a trigger; pixels per second of the right stick.</summary>
        private const float WheelZoom = .075f, TriggerZoom = .7f, StickPixels = 420;
        private const int Totals = 3, States = (int)LineState.Off + 1;

        private sealed class Row
        {
            public Button Button;
            public Image Symbol;
            public TextMeshProUGUI Label, State;
        }

        private EarthMining mining;
        private Canvas canvas;
        private RectTransform veil, card, globe;
        private WorldMapView view;
        private WorldMapLines lines;
        private WorldMapMarkers markers;
        private WorldMapCard info;
        private readonly Row[] problemRows = new Row[Rows];
        private readonly TextMeshProUGUI[] totalNames = new TextMeshProUGUI[Totals], totalValues = new TextMeshProUGUI[Totals], legend = new TextMeshProUGUI[States];
        private readonly Glide[] totalBars = new Glide[Totals];
        private TextMeshProUGUI title, legendHeading, problemHeading, problemMore, footer, empty;
        private Button worldButton, filterButton, homeButton, refreshButton;
        private TextMeshProUGUI worldLabel, filterLabel, homeLabel, refreshLabel;
        private Image problemLamp;
        private bool open, held, dragged, stickHeld;
        private MaterialId filter = MaterialId.None;
        private int shownSignature = int.MinValue, seenFocus, chosenLine;
        /// <summary>Device the globe last turned to: its card stays while nothing else is pointed at.</summary>
        private DeviceTarget chosen;
        private Vector2 pressedAt, lastPointer;
        private GameObject steadyFocus;

        public int ProblemCount { get; private set; }
        /// <summary>Material whose path is shown, None = all.</summary>
        public MaterialId Filter => filter;
        /// <summary>Parts of the map (tests, other screens).</summary>
        public WorldMapView View => view;
        public WorldMapLines Lines => lines;
        public WorldMapMarkers Markers => markers;
        public WorldMapCard Info => info;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            canvas = screen.GetComponentInParent<Canvas>();
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            var logo = UiKit.Box(card, 26, 11, 48, 48, Color.white);
            logo.name = "Logo";
            logo.sprite = IconKit.Get(Icon.ActFlow, UiKit.Orange);
            title = UiKit.Label(card, UiKit.Font, 86, 15, 330, 40, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            (homeButton, homeLabel) = ScreenKit.Pill(card, 486, 16, 120, 38, 15, GoHome);
            homeButton.name = HomeButton;
            (refreshButton, refreshLabel) = ScreenKit.Pill(card, 616, 16, 160, 38, 15, TakeSnapshot);
            refreshButton.name = RefreshButton;
            (worldButton, worldLabel) = ScreenKit.Pill(card, Width - 20 - 284, 16, 284, 38, 15, ToggleWorld, ButtonVoice.None);
            worldButton.name = WorldButton;
            BuildGlobe();
            BuildTotals();
            (filterButton, filterLabel) = ScreenKit.Pill(card, SideX, FilterY, SideW, FilterH, 14, NextFilter, ButtonVoice.Step);
            filterButton.name = FilterButton;
            BuildLegend();
            BuildProblems();
            footer = ScreenKit.KeyHint(card, 28, Height - 36, Width - 56, TextAlignmentOptions.Center);
            footer.name = "Fußzeile";
        }

        // ------------------------------------------------------------------ building

        private void BuildGlobe()
        {
            var panel = ScreenKit.Panel(card, "Globus", GlobeX, GlobeY, GlobeW, GlobeH);
            // Inset, so the square picture stays inside the cut corners.
            const float inset = 6;
            var picture = (RectTransform)new GameObject("Weltbild", typeof(RectTransform)).transform;
            picture.SetParent(panel.rectTransform, false);
            picture.anchorMin = picture.anchorMax = picture.pivot = Vector2.up;
            picture.anchoredPosition = new Vector2(inset, -inset);
            picture.sizeDelta = new Vector2(GlobeW - inset * 2, GlobeH - inset * 2);
            var image = picture.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            globe = picture;
            var layer = (RectTransform)new GameObject("Marken", typeof(RectTransform)).transform;
            layer.SetParent(panel.rectTransform, false);
            layer.anchorMin = layer.anchorMax = layer.pivot = Vector2.up;
            layer.anchoredPosition = picture.anchoredPosition;
            layer.sizeDelta = picture.sizeDelta;
            view = WorldMapView.Create(mining, image);
            lines = WorldMapLines.Create(mining, view.transform);
            markers = new WorldMapMarkers(mining, view, layer, ClickMarker);
            info = new WorldMapCard(mining, panel.rectTransform, 14, GlobeH - WorldMapCard.Height - 14);
        }

        private static readonly Icon[] TotalSymbols = { Icon.ActMine, Icon.ActFlow, Icon.ActUnload };
        private static readonly string[] TotalKeys = { "field.total.mined", "field.total.transport", "field.total.orbit" };

        /// <summary>Mined, transported and delivered per minute; the bars compare the three, so a bottleneck shows at once.</summary>
        private void BuildTotals()
        {
            var panel = ScreenKit.Panel(card, "Summen", SideX, GlobeY, SideW, TotalsH).rectTransform;
            for (int i = 0; i < Totals; i++)
            {
                float y = 9 + i * 38;
                UiKit.Picture(panel, "Symbol", IconKit.Get(TotalSymbols[i], UiKit.Cyan), 14, y + 5, 24, 24);
                totalNames[i] = UiKit.Label(panel, UiKit.Font, 50, y, 96, 20, 13, UiKit.Muted, TextRole.Caption);
                totalNames[i].name = "Name";
                totalValues[i] = UiKit.Label(panel, UiKit.Font, 150, y, SideW - 150 - 16, 20, 15, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
                totalValues[i].name = "Wert";
                totalBars[i] = UiGauges.Segments(panel, "Anteil", 50, y + 23, SideW - 50 - 16, 7, 20, i == Totals - 1 ? UiKit.Orange : UiKit.Mint);
            }
        }

        private void BuildLegend()
        {
            var panel = ScreenKit.Panel(card, "Legende", SideX, LegendY, SideW, LegendH).rectTransform;
            legendHeading = ScreenKit.Heading(panel, null, 14, 4, SideW - 28);
            legendHeading.name = "Überschrift";
            for (int i = 0; i < States; i++)
            {
                var state = (LineState)i;
                float x = i % 2 == 0 ? 14 : 146, y = 34 + i / 2 * 23;
                var ribbon = UiKit.Box(panel, x, y + 8, 10, 4, Tone(state));
                ribbon.name = "Strahl";
                UiKit.Picture(panel, "Zustandssymbol", Symbol(state), x + 13, y + 2, 16, 16);
                legend[i] = UiKit.Label(panel, UiKit.Font, x + 32, y, 98, 20, 12, UiKit.Paper, TextRole.Caption);
                legend[i].fontSizeMin = 9;
                legend[i].name = "Zustand";
            }
        }

        private void BuildProblems()
        {
            var panel = ScreenKit.Panel(card, "Probleme", SideX, ProblemsY, SideW, ProblemsH).rectTransform;
            problemHeading = ScreenKit.Heading(panel, null, 14, 4, SideW - 28 - 24);
            problemHeading.name = "Überschrift";
            problemLamp = UiGauges.Lamp(panel, "Problemlampe", SideW - 32, 12, 14);
            for (int i = 0; i < Rows; i++)
            {
                var row = new Row();
                const float w = SideW - 20;
                (row.Button, row.Label) = ScreenKit.Pill(panel, 10, 35 + i * RowStep, w, RowHeight, 12, () => GoToProblem(row));
                row.Label.alignment = TextAlignmentOptions.MidlineLeft;
                row.Label.rectTransform.anchoredPosition = new Vector2(30, -1);
                row.Label.rectTransform.sizeDelta = new Vector2(134, RowHeight - 2);
                row.Label.fontSizeMin = 9;
                var tile = (RectTransform)row.Button.transform;
                row.Symbol = UiKit.Picture(tile, "Zustandssymbol", null, 8, 3, 18, 18);
                row.State = UiKit.Label(tile, UiKit.Font, 166, 1, w - 166 - 10, RowHeight - 2, 11, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
                row.State.fontSizeMin = 9;
                row.State.name = "Zustand";
                row.Button.name = ProblemPrefix + i.ToString(CultureInfo.InvariantCulture);
                row.Button.gameObject.SetActive(false);
                problemRows[i] = row;
            }
            problemMore = UiKit.Label(panel, UiKit.Font, 14, ProblemsH - 21, SideW - 28, 17, 11, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);
            problemMore.name = "Weitere";
            empty = UiKit.Label(panel, UiKit.Font, 16, 44, SideW - 32, 96, 14, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            empty.name = "Leer";
        }

        // ------------------------------------------------------------------ states

        /// <summary>State colour from the palette of the UI. States that share a colour differ by their symbol.</summary>
        internal static Color32 Tone(LineState state) => state switch
        {
            LineState.Normal => UiKit.Mint, LineState.Busy => UiKit.Selection, LineState.Backlog => UiKit.Orange,
            LineState.Water => IconKit.MaterialColor(MaterialId.Water), LineState.NoTaker => UiKit.Pink, LineState.Broken => UiKit.Pink,
            _ => UiKit.Steel
        };

        internal static Sprite Symbol(LineState state) => IconKit.Get(IconKit.Of(state), Tone(state));

        // ------------------------------------------------------------------ commands

        private void ToggleWorld()
        {
            if (!mining) return;
            mining.SetLogisticsMode(!mining.LogisticsMode);
            shownSignature = int.MinValue;
        }

        private void TakeSnapshot()
        {
            view.Rebuild();
            mining.RefreshLogistics();
        }

        private void GoHome()
        {
            CentreOnPlayer(false);
            view.SetZoom(Mathf.Max(view.TargetZoom, .6f));
        }

        /// <summary>Turns to the player; aboard the station to the foot of the elevator.</summary>
        private void CentreOnPlayer(bool snap)
        {
            if (!mining.Planet) return;
            if (mining.Location == CrewLocation.Planet) view.Centre(mining.Planet.transform.InverseTransformPoint(mining.CrewPosition), snap);
            else if (mining.Elevator) view.Centre(mining.Elevator.FootLocal, snap);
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

        /// <summary>Turns the globe to a device and frames its marker; false when it is gone.</summary>
        public bool Turn(in DeviceTarget target)
        {
            if (!markers.TryPlace(target, out var local)) return false;
            chosenLine = target.Kind == DeviceKind.Node ? target.Line.Id : 0;
            TurnTo(target, local);
            return true;
        }

        private void TurnTo(in DeviceTarget target, Vector3 local)
        {
            chosen = target;
            view.Centre(local);
            view.SetZoom(Mathf.Max(view.TargetZoom, WorldMapView.DeviceZoom));
            markers.Highlight(target, local);
        }

        private void GoToProblem(Row row)
        {
            var problems = mining.LogisticsStatus.Problems;
            int index = System.Array.IndexOf(problemRows, row);
            if (index < 0 || index >= problems.Count) return;
            var problem = problems[index];
            switch (problem.Kind)
            {
                case ProblemKind.RobotFull:
                    Turn(DeviceTarget.Robot((RobotFleet)problem.Fleet, problem.Id));
                    break;
                case ProblemKind.StoreFull:
                    Turn(DeviceTarget.Building(problem.Id));
                    break;
                default:
                    var line = mining.Beams ? mining.Beams.FindLine(problem.Id) : null;
                    if (line == null || line.NodeCount == 0) break;
                    if (lines.TryMiddle(problem.Id, out var middle))
                    {
                        chosenLine = problem.Id;
                        TurnTo(default, middle);
                    }
                    else Turn(DeviceTarget.Of(line, 0));
                    break;
            }
        }

        private void ClickMarker(int index)
        {
            // The release at the end of a drag is no click.
            if (dragged || !markers.Leads(index)) return;
            var target = markers.TargetOf(index);
            if (markers.GroupOf(index) > 1)
            {
                if (view.TargetZoom < .995f)
                {
                    view.Centre(markers.LocalOf(index));
                    view.Zoom(.3f);
                    return;
                }
                // As close as it gets: the one that needs attention most.
                target = markers.TargetOf(markers.WorstOf(index));
            }
            if (target.Kind != DeviceKind.None) mining.OpenDevice(target);
            else
            {
                view.Centre(markers.LocalOf(index));
                view.SetZoom(Mathf.Max(view.TargetZoom, WorldMapView.DeviceZoom));
            }
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Logistics;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                if (open) Begin();
                else End();
                return;
            }
            if (!open) return;
            // Not in the frame it opened: the same press brought the player here from the backpack.
            if (MenuKeys.TabPressed) { mining.OpenMenu(FieldMenu.Inventory); return; }
            if (seenFocus != mining.MapFocusRevision)
            {
                seenFocus = mining.MapFocusRevision;
                Turn(mining.MapFocus);
            }
            if (Signature() != shownSignature) Refresh();
            if (EventSystem.current && (!EventSystem.current.currentSelectedGameObject ||
                    !EventSystem.current.currentSelectedGameObject.activeInHierarchy))
                EventSystem.current.SetSelectedGameObject(homeButton.gameObject);
        }

        private void Begin()
        {
            veil.SetAsLastSibling();
            mining.RefreshLogistics();
            held = dragged = false;
            chosenLine = 0;
            chosen = default;
            markers.ClearHighlight();
            view.Show(true);
            CentreOnPlayer(true);
        }

        private void End()
        {
            ReleaseFocus();
            info.Hide();
            lines.Mark(0);
            markers.ClearHighlight();
            view.Show(false);
        }

        private void LateUpdate()
        {
            // A click in this frame may already have opened a device window.
            if (!open || !mining || mining.Menu != FieldMenu.Logistics) return;
            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, .05f);
            bool inside = ReadPointer(out var at);
            ReadGamepad(deltaTime);
            view.Step(deltaTime);
            lines.Step(view, filter, deltaTime);
            markers.Step();
            // With the gamepad in hand the resting mouse points at nothing.
            Point(inside && InputHints.Scheme == InputScheme.KeyboardMouse, at);
        }

        private void OnDisable() => ReleaseFocus();

        private void OnDestroy()
        {
            if (view) Destroy(view.gameObject);
        }

        // ------------------------------------------------------------------ input

        /// <summary>Drag turns, the wheel zooms. Gives the pointer's place on the map, false when it is elsewhere.</summary>
        private bool ReadPointer(out Vector2 at)
        {
            at = default;
            var mouse = Mouse.current;
            if (mouse == null) { held = false; return false; }
            var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            bool known = RectTransformUtility.ScreenPointToLocalPointInRectangle(globe, mouse.position.ReadValue(), camera, out var local);
            bool inside = known && globe.rect.Contains(local);
            at = new Vector2(local.x, -local.y);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                held = inside;
                dragged = false;
                pressedAt = lastPointer = at;
            }
            if (held && known)
            {
                if (!dragged && (at - pressedAt).sqrMagnitude > ClickSlack * ClickSlack)
                {
                    dragged = true;
                    lastPointer = pressedAt;
                }
                if (dragged && at != lastPointer)
                {
                    view.Drag(new Vector2(at.x - lastPointer.x, lastPointer.y - at.y));
                    lastPointer = at;
                }
            }
            if (inside)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > .01f) view.Zoom(Mathf.Sign(wheel) * WheelZoom);
            }
            return inside;
        }

        /// <summary>Right stick turns, the triggers zoom.</summary>
        private void ReadGamepad(float deltaTime)
        {
            var pad = Gamepad.current;
            Vector2 stick = pad != null ? pad.rightStick.ReadValue() : default;
            bool turning = stick.sqrMagnitude > .04f;
            HoldFocus(turning);
            if (pad == null) return;
            if (turning) view.Drag(-stick * (StickPixels * deltaTime));
            float zoom = pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            if (Mathf.Abs(zoom) > .1f) view.Zoom(zoom * TriggerZoom * deltaTime);
        }

        /// <summary>The menu's own navigation also listens to the right stick: while it turns the globe the focus stays put.</summary>
        private void HoldFocus(bool hold)
        {
            var events = EventSystem.current;
            if (!events) return;
            if (!hold)
            {
                ReleaseFocus();
                steadyFocus = events.currentSelectedGameObject;
                return;
            }
            if (!stickHeld)
            {
                if (steadyFocus && steadyFocus.activeInHierarchy) events.SetSelectedGameObject(steadyFocus);
                events.sendNavigationEvents = false;
                stickHeld = true;
            }
        }

        private void ReleaseFocus()
        {
            if (!stickHeld) return;
            stickHeld = false;
            if (EventSystem.current) EventSystem.current.sendNavigationEvents = true;
        }

        /// <summary>Card and mark of the thing pointed at: a marker, a beam line, or the marker with the gamepad's focus.</summary>
        private void Point(bool inside, Vector2 at)
        {
            int marker = inside && !dragged ? markers.Pick(at) : -1;
            int line = inside && !dragged && marker < 0 ? lines.Pick(view, at, LineReach) : 0;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
            {
                bool click = held && !dragged;
                held = dragged = false;
                if (click && line > 0 && mining.Beams.FindLine(line) is BeamLine chain && mining.OpenDevice(DeviceTarget.Of(chain, 0))) return;
            }
            if (marker < 0 && line == 0 && !inside && EventSystem.current) marker = markers.IndexOf(EventSystem.current.currentSelectedGameObject);
            if (marker >= 0 && !markers.Leads(marker)) marker = -1;
            if (marker < 0 && line == 0 && chosenLine == 0 && chosen.Kind != DeviceKind.None)
            {
                marker = markers.IndexOf(chosen);
                if (!markers.Seen(marker)) marker = -1;
            }
            lines.Mark(line > 0 ? line : chosenLine);
            if (marker >= 0) info.ShowMarker(markers, marker);
            else if (line > 0) info.ShowLine(line);
            else if (chosenLine > 0) info.ShowLine(chosenLine);
            else info.Hide();
        }

        // ------------------------------------------------------------------ texts

        private int Signature() => unchecked(((mining.LogisticsStatus.Revision * 31 + Localization.Revision) * 31 + InputHints.Revision) * 31 +
            (int)filter * 2 + (mining.LogisticsMode ? 1 : 0));

        private static string Key(string path) => "[" + InputHints.Short(path) + "]";

        private void Refresh()
        {
            shownSignature = Signature();
            var stats = mining.LogisticsStatus;
            title.text = Localization.Text("map.title").ToUpperInvariant();
            homeLabel.text = Localization.Text("map.toMe");
            refreshLabel.text = Localization.Text("map.refresh");
            worldLabel.text = Localization.Text(mining.LogisticsMode ? "logistics.worldOff" : "logistics.worldOn");
            ScreenKit.SetActive(worldButton, worldLabel, mining.LogisticsMode);
            filterLabel.text = filter == MaterialId.None ? Localization.Text("logistics.filterAll") : Localization.Format("logistics.filter", filter.Name());
            ScreenKit.SetActive(filterButton, filterLabel, filter != MaterialId.None);
            bool pad = InputHints.Scheme == InputScheme.Gamepad;
            string turn = Key(pad ? "<Gamepad>/rightStick" : "<Mouse>/leftButton");
            string zoom = pad ? Key("<Gamepad>/leftTrigger") + "/" + Key("<Gamepad>/rightTrigger") : Key("<Mouse>/scroll");
            footer.text = UiText.Keys(Localization.Format("map.keys", turn, zoom, MenuKeys.Click, MenuKeys.Of(GuideKey.Pause), MenuKeys.Tabs));
            legendHeading.text = Localization.Text("map.legend");
            for (int i = 0; i < States; i++) legend[i].text = Localization.Text("logistics.state." + i);
            RefreshTotals(stats.Totals);
            RefreshProblems(stats);
        }

        private void RefreshTotals(in LogisticsTotals t)
        {
            float most = Mathf.Max(1, Mathf.Max(t.Mined, Mathf.Max(t.Transport, t.Orbit)));
            for (int i = 0; i < Totals; i++)
            {
                float rate = i == 0 ? t.Mined : i == 1 ? t.Transport : t.Orbit;
                totalNames[i].text = Localization.Text(TotalKeys[i]);
                totalValues[i].text = Localization.Format("field.rate", Localization.Number(Mathf.RoundToInt(rate)));
                totalBars[i].Set(rate / most);
            }
        }

        private void RefreshProblems(LogisticsStats stats)
        {
            var problems = stats.Problems;
            int all = problems.Count + stats.MoreProblems;
            problemHeading.text = Localization.Format("map.problems", all);
            UiGauges.SetLamp(problemLamp, all > 0 ? UiKit.Pink : UiKit.Mint, all > 0);
            ProblemCount = Mathf.Min(problems.Count, Rows);
            for (int i = 0; i < Rows; i++)
            {
                var row = problemRows[i];
                bool shown = i < ProblemCount;
                if (row.Button.gameObject.activeSelf != shown) row.Button.gameObject.SetActive(shown);
                if (!shown) continue;
                var problem = problems[i];
                var state = StateOf(problem.Kind);
                row.Symbol.sprite = Symbol(state);
                row.Label.text = NameOf(problem);
                row.State.text = Localization.Text(problem.Kind == ProblemKind.RobotFull || problem.Kind == ProblemKind.StoreFull
                    ? "logistics.problem." + (int)problem.Kind : "logistics.state." + (int)state);
            }
            problemMore.text = all > ProblemCount ? Localization.Format("logistics.more", all - ProblemCount) : string.Empty;
            empty.text = all > 0 ? string.Empty : Localization.Text(stats.Count == 0 ? "logistics.empty" : "logistics.noProblems");
        }

        private static LineState StateOf(ProblemKind kind) => kind switch
        {
            ProblemKind.LineBroken => LineState.Broken, ProblemKind.LineNoTaker => LineState.NoTaker, _ => LineState.Backlog
        };

        private string NameOf(in LogisticsProblem problem)
        {
            switch (problem.Kind)
            {
                case ProblemKind.RobotFull:
                {
                    var target = DeviceTarget.Robot((RobotFleet)problem.Fleet, problem.Id);
                    return mining.DeviceExists(target) ? DeviceText.Name(mining, target) : Localization.Text("logistics.robot");
                }
                case ProblemKind.StoreFull:
                {
                    var target = DeviceTarget.Building(problem.Id);
                    return mining.DeviceExists(target) ? DeviceText.Name(mining, target) : string.Empty;
                }
                default:
                {
                    var line = mining.Beams ? mining.Beams.FindLine(problem.Id) : null;
                    return line != null ? DeviceLinks.LineName(mining, line) : string.Empty;
                }
            }
        }
    }
}
