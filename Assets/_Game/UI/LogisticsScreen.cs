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
    /// a marker (<see cref="WorldMapMarkers"/>); pointing at one shows its card, a click opens the device window. The card
    /// stays until something else is pointed at or the empty map is clicked, so its keys can be reached. The globe and the
    /// legend share one glass; the column beside it holds the totals, one cell per material for its path, and the problems;
    /// a click on a problem turns the globe there. Opened by Tab in the logistics mode, from the inventory, the shipping
    /// terminal and a device window (<see cref="EarthMining.MapFocus"/>); Esc/B/Tab close it. Texts are rebuilt only when
    /// the statistic, the choice or the language changed.
    /// </summary>
    public sealed class LogisticsScreen : MonoBehaviour
    {
        public const string ObjectName = "Logistikübersicht";
        /// <summary>
        /// Button names (test contract); problems: <c>LogistikProblem:i</c>, markers: <see cref="WorldMapMarkers.Prefix"/>,
        /// material path: <see cref="FilterButton"/> = all, <c>Logistik:Material:Stone</c> = one material.
        /// </summary>
        public const string ProblemPrefix = "LogistikProblem:", WorldButton = "Logistik:Welt", FilterButton = "Logistik:Material",
            FilterPrefix = FilterButton + ":", HomeButton = "Weltkarte:ZuMir", RefreshButton = "Weltkarte:Neu";
        public const int Rows = 7;
        public const float Width = 1240, Height = 684;
        /// <summary>Inside the window: the glass with the globe, the column beside it, the row of keys below.</summary>
        private const float KeyY = Height - CasingFrame.PlainHead - CasingKit.Gap - CasingKit.Pad - CasingKit.KeyHeight, GlobeW = 908,
            GlobeH = KeyY - CasingKit.Gap, SideX = GlobeW + CasingKit.Gap, SideW = Width - CasingKit.Pad * 2 - SideX;
        /// <summary>The picture stays inside the cut corners of the glass; the legend runs below it.</summary>
        private const float Inset = 6, LegendH = 30;
        private const float TotalsH = 128, FilterY = TotalsH + CasingKit.Gap, FilterH = 122, ProblemsY = FilterY + FilterH + CasingKit.Gap,
            ProblemsH = GlobeH - ProblemsY;
        private const float RowHeight = 36, RowStep = 38;
        /// <summary>Material cells in a row and the space between two of them.</summary>
        private const int FilterColumns = 6;
        private const float CellGap = 4, CellH = 34;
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

        /// <summary>One material of the program: a click shows only its path.</summary>
        private sealed class Cell
        {
            public MaterialId Material;
            public Button Button;
            public Image Ring;
        }

        private EarthMining mining;
        private Canvas canvas;
        private CasingWindow window;
        private RectTransform globe, filterPane;
        private WorldMapView view;
        private WorldMapLines lines;
        private WorldMapMarkers markers;
        private WorldMapCard info;
        private readonly Row[] problemRows = new Row[Rows];
        private Cell[] cells = System.Array.Empty<Cell>();
        private readonly TextMeshProUGUI[] totalNames = new TextMeshProUGUI[Totals], totalValues = new TextMeshProUGUI[Totals], legend = new TextMeshProUGUI[States];
        private readonly RectTransform[] legendItems = new RectTransform[States];
        private readonly CasingGlide[] totalBars = new CasingGlide[Totals];
        private TextMeshProUGUI filterHeading, problemHeading, problemMore, footer, empty;
        private CasingKey world, all, home, refresh;
        private ScrollRect problemList;
        private Image problemLamp;
        private bool open, held, dragged, stickHeld;
        private MaterialId filter = MaterialId.None;
        private int shownSignature = int.MinValue, seenFocus, chosenLine;
        /// <summary>Device the globe last turned to: its card stays while nothing else is pointed at.</summary>
        private DeviceTarget chosen;
        /// <summary>What was pointed at last: its card stays, so the pointer can go to the keys on it.</summary>
        private bool keptMarker;
        private MapMarkerKind keptKind;
        private int keptNumber, keptLine;
        private RobotFleet keptFleet;
        /// <summary>What the card shows now (its keys act on it): a marker, or a beam line.</summary>
        private int cardMarker = -1, cardLine;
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
            window = CasingFrame.Window(screen, ObjectName, new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu());
            BuildGlobe();
            BuildTotals();
            BuildFilter();
            BuildProblems();
            home = CasingControls.Key(window.Main, HomeButton, 0, KeyY, 130, CasingKit.KeyHeight, GoHome);
            refresh = CasingControls.Key(window.Main, RefreshButton, 138, KeyY, 190, CasingKit.KeyHeight, TakeSnapshot);
            footer = CasingKit.Text(window.Main, "Fußzeile", 340, KeyY, GlobeW - 340 - 4, CasingKit.KeyHeight, 14, CasingKit.Cream, TextRole.Hint, false,
                TextAlignmentOptions.Center);
            // Silent: switching the mode has its own sound.
            world = CasingControls.Key(window.Main, WorldButton, SideX, KeyY, SideW, CasingKit.KeyHeight, ToggleWorld, KeyLook.Plain, ButtonVoice.None, 15);
        }

        // ------------------------------------------------------------------ building

        private static RectTransform Area(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var area = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            area.SetParent(parent, false);
            area.anchorMin = area.anchorMax = area.pivot = Vector2.up;
            area.anchoredPosition = new Vector2(x, -y);
            area.sizeDelta = new Vector2(w, h);
            return area;
        }

        private void BuildGlobe()
        {
            var pane = CasingKit.Pane(window.Main, "Globus", 0, 0, GlobeW, GlobeH, false).rectTransform;
            const float w = GlobeW - Inset * 2, h = GlobeH - Inset * 2 - LegendH;
            globe = Area(pane, "Weltbild", Inset, Inset, w, h);
            var image = globe.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            var layer = Area(pane, "Marken", Inset, Inset, w, h);
            BuildLegend(pane, Inset + h);
            view = WorldMapView.Create(mining, image);
            lines = WorldMapLines.Create(mining, view.transform);
            markers = new WorldMapMarkers(mining, view, layer, ClickMarker);
            info = new WorldMapCard(mining, pane, 14, Inset + h - 8, ShowCarded, OpenCarded);
        }

        /// <summary>The states of the beams in one line along the lower edge of the glass.</summary>
        private void BuildLegend(RectTransform pane, float y)
        {
            CasingKit.Hair(pane, 14, y, GlobeW - 28, 1);
            var strip = Area(pane, "Legende", 14, y + 2, GlobeW - 28, LegendH - 2);
            for (int i = 0; i < States; i++)
            {
                var state = (LineState)i;
                var item = legendItems[i] = Area(strip, "Strahl " + i, 0, 0, 10, LegendH - 2);
                CasingKit.Box(item, 0, 12, 10, 4, Tone(state)).name = "Strahl";
                CasingKit.Picture(item, "Zustandssymbol", Symbol(state), 14, 6, 16, 16, Color.white);
                legend[i] = CasingKit.Text(item, "Zustand", 34, 3, 80, 22, 13, CasingKit.Cream, TextRole.Caption);
            }
        }

        /// <summary>Every item as wide as its word in this language, spread over the strip.</summary>
        private void ArrangeLegend()
        {
            const float room = GlobeW - 28, lead = 34;
            float used = 0;
            for (int i = 0; i < States; i++)
            {
                legend[i].text = Localization.Text("logistics.state." + i);
                float text = Mathf.Ceil(legend[i].GetPreferredValues(legend[i].text, 9999, 0).x) + 4;
                legend[i].rectTransform.sizeDelta = new Vector2(text, 22);
                legendItems[i].sizeDelta = new Vector2(lead + text, LegendH - 2);
                used += lead + text;
            }
            float gap = Mathf.Max(4, (room - used) / (States - 1)), x = 0;
            for (int i = 0; i < States; i++)
            {
                legendItems[i].anchoredPosition = new Vector2(x, 0);
                x += legendItems[i].sizeDelta.x + gap;
            }
        }

        private static readonly Icon[] TotalSymbols = { Icon.ActMine, Icon.ActFlow, Icon.ActUnload };
        private static readonly string[] TotalKeys = { "field.total.mined", "field.total.transport", "field.total.orbit" };

        /// <summary>Mined, transported and delivered per minute; the bars compare the three, so a bottleneck shows at once.</summary>
        private void BuildTotals()
        {
            var pane = CasingKit.Pane(window.Main, "Summen", SideX, 0, SideW, TotalsH, false).rectTransform;
            for (int i = 0; i < Totals; i++)
            {
                float y = 10 + i * 38;
                CasingKit.Picture(pane, "Symbol", IconKit.Get(TotalSymbols[i], CasingKit.Readout), 14, y + 4, 24, 24, Color.white);
                totalNames[i] = CasingKit.Text(pane, "Name", 50, y, 100, 20, 13, CasingKit.Dim, TextRole.Caption);
                totalValues[i] = CasingKit.Text(pane, "Wert", 150, y, SideW - 150 - 14, 20, 16, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
                totalBars[i] = CasingGauges.Bar(pane, "Anteil", 50, y + 22, SideW - 50 - 14, 7, 20, i == Totals - 1 ? CasingKit.Primary : CasingKit.Readout);
            }
        }

        private void BuildFilter()
        {
            filterPane = CasingKit.Pane(window.Main, "Materialweg", SideX, FilterY, SideW, FilterH, false).rectTransform;
            filterHeading = CasingKit.Text(filterPane, "Überschrift", 14, 8, SideW - 14 - 14 - 72 - 4, 28, 15, CasingKit.Cream, TextRole.Heading, true);
            all = CasingControls.Key(filterPane, FilterButton, SideW - 14 - 72, 7, 72, 30, () => ChooseFilter(MaterialId.None), KeyLook.Plain, ButtonVoice.Step, 13);
        }

        /// <summary>One cell per material of the program; the program is there only once the cannon is.</summary>
        private void BuildCells()
        {
            var program = mining.Elevator ? mining.Elevator.Freight.Program : null;
            int count = program != null ? program.Materials.Count : 0;
            if (cells.Length == count) return;
            foreach (var old in cells) Destroy(old.Button.gameObject);
            cells = new Cell[count];
            int columns = Mathf.Max(FilterColumns, (count + 1) / 2);
            float pitch = (SideW - 28 + CellGap) / columns, w = pitch - CellGap, picture = Mathf.Min(28, w - 4);
            for (int i = 0; i < count; i++)
            {
                var cell = new Cell { Material = program.Materials[i].Id };
                cell.Button = CasingControls.ListRow(filterPane, FilterPrefix + cell.Material, 14 + i % columns * pitch, 43 + i / columns * (CellH + 3), w, CellH,
                    () => ChooseFilter(cell.Material), ButtonVoice.Step);
                var area = (RectTransform)cell.Button.transform;
                CasingKit.Picture(area, "Bild", GameIcons.Material(cell.Material), (w - picture) * .5f, (CellH - picture) * .5f, picture, picture, Color.white);
                cell.Ring = CasingKit.Box(area, 0, 0, w, CellH, CasingKit.Readout);
                cell.Ring.name = "Gewählt";
                cell.Ring.sprite = CasingArt.Ring;
                cell.Ring.type = Image.Type.Sliced;
                cell.Ring.pixelsPerUnitMultiplier = 1.6f;
                cell.Ring.enabled = false;
                cells[i] = cell;
            }
        }

        private void BuildProblems()
        {
            var pane = CasingKit.Pane(window.Main, "Probleme", SideX, ProblemsY, SideW, ProblemsH, false).rectTransform;
            problemHeading = CasingKit.Text(pane, "Überschrift", 14, 7, SideW - 28 - 28, 26, 15, CasingKit.Cream, TextRole.Heading, true);
            problemLamp = CasingKit.Lamp(pane, "Problemlampe", SideW - 32, 12, 16);
            problemList = CasingControls.Scroll(pane, "Liste", 8, 38, SideW - 16, ProblemsH - 46);
            const float w = SideW - 16 - CasingControls.ScrollInset;
            for (int i = 0; i < Rows; i++)
            {
                var row = new Row();
                row.Button = CasingControls.ListRow(problemList.content, ProblemPrefix + i.ToString(CultureInfo.InvariantCulture), 0, i * RowStep, w, RowHeight,
                    () => GoToProblem(row), ButtonVoice.Click, problemList);
                var tile = (RectTransform)row.Button.transform;
                row.Symbol = CasingKit.Picture(tile, "Zustandssymbol", null, 8, 8, 20, 20, Color.white);
                row.Label = CasingKit.Text(tile, "Text", 36, 0, w - 36 - 6, 19, 14, CasingKit.Cream, TextRole.Value, true);
                row.State = CasingKit.Text(tile, "Zustand", 36, 19, w - 36 - 6, 16, 12, CasingKit.Dim, TextRole.Caption);
                row.Button.gameObject.SetActive(false);
                problemRows[i] = row;
            }
            problemMore = CasingKit.Text(problemList.content, "Weitere", 8, 0, w - 16, 20, 12, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Center);
            empty = CasingKit.Text(problemList.content, "Leer", 8, 6, w - 16, 96, 14, CasingKit.Dim, TextRole.Body, false, TextAlignmentOptions.TopLeft);
        }

        // ------------------------------------------------------------------ states

        /// <summary>
        /// State colour, the same as in the logistics mode of the HUD (so from its palette). States that share a colour
        /// differ by their symbol.
        /// </summary>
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

        /// <summary>Shows only the path of one material; None shows every line.</summary>
        private void ChooseFilter(MaterialId material)
        {
            filter = material;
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
            Forget();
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

        /// <summary>The key "show" of the card: turns to the thing on it, a group is taken apart by coming closer.</summary>
        private void ShowCarded()
        {
            if (cardLine > 0)
            {
                if (!lines.TryMiddle(cardLine, out var middle)) return;
                view.Centre(middle);
            }
            else if (cardMarker >= 0 && cardMarker < markers.Count)
            {
                view.Centre(markers.LocalOf(cardMarker));
                if (markers.GroupOf(cardMarker) > 1)
                {
                    view.Zoom(.3f);
                    return;
                }
            }
            else return;
            view.SetZoom(Mathf.Max(view.TargetZoom, WorldMapView.DeviceZoom));
        }

        /// <summary>The key "open" of the card: the window of the device it names (of a group: the one that needs attention most).</summary>
        private void OpenCarded()
        {
            if (cardLine > 0)
            {
                if (mining.Beams.FindLine(cardLine) is BeamLine chain) mining.OpenDevice(DeviceTarget.Of(chain, 0));
                return;
            }
            if (cardMarker < 0 || cardMarker >= markers.Count) return;
            var target = markers.TargetOf(markers.GroupOf(cardMarker) > 1 ? markers.WorstOf(cardMarker) : cardMarker);
            if (target.Kind != DeviceKind.None) mining.OpenDevice(target);
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Logistics;
            if (wanted != open)
            {
                open = wanted;
                window.Root.gameObject.SetActive(open);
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
                EventSystem.current.SetSelectedGameObject(home.Object);
        }

        private void Begin()
        {
            window.Root.SetAsLastSibling();
            mining.RefreshLogistics();
            held = dragged = false;
            chosenLine = 0;
            chosen = default;
            Forget();
            markers.ClearHighlight();
            view.Show(true);
            CentreOnPlayer(true);
        }

        private void End()
        {
            ReleaseFocus();
            window.Reset();
            HideCard();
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
                held = inside && !OnCard(at);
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

        private bool OnCard(Vector2 at) => info.Covers(at + new Vector2(Inset, Inset));

        /// <summary>Nothing was pointed at: the card goes back to the chosen device.</summary>
        private void Forget()
        {
            keptMarker = false;
            keptLine = 0;
        }

        private void HideCard()
        {
            cardMarker = -1;
            cardLine = 0;
            info.Hide();
        }

        /// <summary>
        /// Index of the marker that was pointed at last, -1 when it is gone or not on the picture. The list is collected
        /// anew every second, so it is found by what it stands for.
        /// </summary>
        private int KeptIndex()
        {
            for (int i = 0; i < markers.Count; i++)
                if (markers.KindOf(i) == keptKind && markers.NumberOf(i) == keptNumber && markers.TargetOf(i).Fleet == keptFleet) return markers.Seen(i) ? i : -1;
            return -1;
        }

        /// <summary>
        /// Card and mark of the thing pointed at: a marker, a beam line, or the marker with the gamepad's focus. It stays
        /// when the pointer moves on over the empty map or onto the card.
        /// </summary>
        private void Point(bool inside, Vector2 at)
        {
            bool free = inside && !dragged && !OnCard(at);
            int marker = free ? markers.Pick(at) : -1;
            int line = free && marker < 0 ? lines.Pick(view, at, LineReach) : 0;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
            {
                bool click = held && !dragged;
                held = dragged = false;
                if (click && line > 0 && mining.Beams.FindLine(line) is BeamLine chain && mining.OpenDevice(DeviceTarget.Of(chain, 0))) return;
                if (click && line == 0 && marker < 0) Forget();
            }
            if (marker < 0 && line == 0 && !inside && EventSystem.current) marker = markers.IndexOf(EventSystem.current.currentSelectedGameObject);
            if (marker >= 0 && !markers.Leads(marker)) marker = -1;
            if (marker >= 0)
            {
                keptMarker = true;
                keptKind = markers.KindOf(marker);
                keptNumber = markers.NumberOf(marker);
                keptFleet = markers.TargetOf(marker).Fleet;
                keptLine = 0;
            }
            else if (line > 0)
            {
                keptMarker = false;
                keptLine = line;
            }
            else if (keptMarker) marker = KeptIndex();
            else if (keptLine > 0 && mining.Beams && mining.Beams.FindLine(keptLine) != null) line = keptLine;
            else
            {
                keptLine = 0;
                if (chosenLine > 0) line = chosenLine;
                else if (chosen.Kind != DeviceKind.None)
                {
                    marker = markers.IndexOf(chosen);
                    if (!markers.Seen(marker)) marker = -1;
                }
            }
            lines.Mark(line > 0 ? line : chosenLine);
            cardMarker = marker;
            cardLine = marker < 0 ? line : 0;
            if (marker >= 0) info.ShowMarker(markers, marker);
            else if (line > 0) info.ShowLine(line);
            else HideCard();
        }

        // ------------------------------------------------------------------ texts

        private int Signature() => unchecked(((mining.LogisticsStatus.Revision * 31 + Localization.Revision) * 31 + InputHints.Revision) * 31 +
            (int)filter * 2 + (mining.LogisticsMode ? 1 : 0));

        private static string Key(string path) => "[" + InputHints.Short(path) + "]";

        private void Refresh()
        {
            shownSignature = Signature();
            var stats = mining.LogisticsStatus;
            window.SetTitle(Localization.Text("map.title"));
            home.SetText(Localization.Text("map.toMe"));
            refresh.SetText(Localization.Text("map.refresh"));
            world.SetText(Localization.Text(mining.LogisticsMode ? "logistics.worldOff" : "logistics.worldOn"));
            world.SetSymbol(IconKit.Get(Icon.ActFlow, mining.LogisticsMode ? CasingKit.Readout : CasingKit.Dim));
            RefreshFilter();
            bool pad = InputHints.Scheme == InputScheme.Gamepad;
            string turn = Key(pad ? "<Gamepad>/rightStick" : "<Mouse>/leftButton");
            string zoom = pad ? Key("<Gamepad>/leftTrigger") + "/" + Key("<Gamepad>/rightTrigger") : Key("<Mouse>/scroll");
            footer.text = UiText.Keys(Localization.Format("map.keys", turn, zoom, MenuKeys.Click, MenuKeys.Of(GuideKey.Pause), MenuKeys.Tabs));
            ArrangeLegend();
            RefreshTotals(stats.Totals);
            RefreshProblems(stats);
        }

        private void RefreshFilter()
        {
            BuildCells();
            filterHeading.text = filter == MaterialId.None ? Localization.Text("logistics.filterAll") : Localization.Format("logistics.filter", filter.Name());
            all.SetText(Localization.Text("map.all"));
            foreach (var cell in cells) cell.Ring.enabled = cell.Material == filter;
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
            int total = problems.Count + stats.MoreProblems;
            problemHeading.text = Localization.Format("map.problems", total);
            CasingKit.SetLamp(problemLamp, total > 0 ? CasingKit.LampFault : CasingKit.LampOk, total > 0);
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
                row.State.color = Tone(state);
            }
            bool more = total > ProblemCount;
            problemMore.text = more ? Localization.Format("logistics.more", total - ProblemCount) : string.Empty;
            problemMore.rectTransform.anchoredPosition = new Vector2(8, -ProblemCount * RowStep);
            empty.text = total > 0 ? string.Empty : Localization.Text(stats.Count == 0 ? "logistics.empty" : "logistics.noProblems");
            CasingControls.SetScrollHeight(problemList, total > 0 ? ProblemCount * RowStep + (more ? 22 : 0) : 104);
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
