using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Survey station. The radar projects the terrain onto the tangent plane with north at the top. Each sample marks
    /// its own deposit. The compass follows the find on the card, and doubles as the key for the nearest one. A click
    /// on a dot marks that find in the world, like the main action does with the nearest one. The finds come from the
    /// terrain, which every player has, so the face works the same for a guest. The registry keeps its own list to itself;
    /// this one is searched with the same rules while the window is open and kept until another station is shown.
    /// </summary>
    public sealed class SurveyFace : DevicePart
    {
        public const string PartName = "Bodenradar", DotPrefix = "Fund:";
        private const int MaxDots = 36;
        private const float Width = 576, Height = 324, Disc = 300, DiscAt = 12, DotSize = 14, HitSize = 24, MarkSize = 28;
        private const float PanelWidth = 600, PanelHeight = 426, Scope = 380, ScopeX = 10, ScopeY = (PanelHeight - Scope) * .5f;
        private const float Aperture = 286, Inset = (Scope - Aperture) * .5f, Sample = 30, Pitch = 34;
        private const int Grid = 7;
        private const float Side = 400, Column = PanelWidth - Side - 12, StatsY = 140, LocateY = 314;
        private static readonly Vector2 Mid = new Vector2(Aperture * .5f, -Aperture * .5f);

        /// <summary>Seconds after which the dots are checked against the terrain again although the list did not change.</summary>
        private const float CheckSeconds = 2;

        private sealed class Dot
        {
            public Button Button;
            public Image Fill, Pin, Leader;
        }

        /// <summary>Terrain in which only one material exists: lets the list hand out its finds material by material.</summary>
        private readonly struct OneMaterial : IOreSource
        {
            private readonly VoxelData data;
            private readonly MaterialId only;

            public OneMaterial(VoxelData data, MaterialId only)
            {
                this.data = data;
                this.only = only;
            }

            public MaterialId MaterialAt(Vector3Int cell) => data.MaterialAt(cell) == only ? only : MaterialId.None;
        }

        private readonly SurveyFinds finds = new SurveyFinds();
        private readonly SurveyFind[] found = new SurveyFind[MaxDots], some = new SurveyFind[SurveyFinds.MaxMarks];
        private readonly Dot[] dots = new Dot[MaxDots];
        private readonly bool[] occupied = new bool[Grid * Grid];
        private RectTransform disc, mark, needle;
        private SurveySweep sweep;
        private Image station, picture;
        private TextMeshProUGUI north, reach, heading, name;
        private CasingStat distance, depth, rest;
        private Vector3 centre;
        private GridAddress address;
        private float foot, checkAt;
        private int count, nearest = -1, stationId, level = -1, materials, listSeen = -1, revision = -1;
        // What the card shows, to write it only on a change.
        private MaterialId shownMaterial;
        private int shownDistance = int.MinValue, shownDepth, shownRest, shownState = -1;

        protected override string ObjectName => PartName;
        public override Vector2 Size => HasMain ? new Vector2(PanelWidth, PanelHeight) : new Vector2(Width, Height);
        public override bool Glazed => false;
        public override GameObject First => nearest >= 0 ? dots[nearest].Button.gameObject : null;

        protected override void Build(float w, float h)
        {
            var scope = DeviceArtLibrary.Get("Vermessung/SurveyScope");
            var pad = DeviceArtLibrary.Get("Vermessung/SamplePad");
            var compass = DeviceArtLibrary.Get("Vermessung/FinderBody");
            var hand = DeviceArtLibrary.Get("Vermessung/FinderHand");
            bool painted = scope && pad && compass && hand;
            if (painted) { w = PanelWidth; h = PanelHeight; }
            var glass = CasingKit.Pane(root, "Umgebung", 0, 0, w, h, false).rectTransform;
            if (painted)
            {
                CasingKit.Picture(glass, "Radarfassung", scope, ScopeX, ScopeY, Scope, Scope, Color.white);
                disc = FaceParts.Area(glass, "Radar", ScopeX + Inset, ScopeY + Inset, Aperture, Aperture);
                BuildReadout(glass, pad, compass, hand);
            }
            else
            {
                disc = RadarShape.Create(glass, "Radar", DiscAt, DiscAt, Disc, false).rectTransform;
                BuildOriginalCard(glass, w, h);
            }
            float size = painted ? Aperture : Disc, middle = size * .5f;
            var turning = RadarShape.Create(disc, "Strahl", 0, 0, size, true);
            turning.rectTransform.pivot = new Vector2(.5f, .5f);
            turning.rectTransform.anchoredPosition = new Vector2(middle, -middle);
            sweep = root.gameObject.AddComponent<SurveySweep>();
            sweep.Beam = turning.rectTransform;
            sweep.Work = Scan;
            north = CasingKit.Text(disc, "Norden", middle - 12, painted ? 9 : 3, 24, 18, 13, CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center);
            reach = painted
                ? CasingKit.Text(glass, "Reichweite", ScopeX + 6, PanelHeight - 33, 70, 22, 15, CasingKit.Readout, TextRole.Caption, true)
                : CasingKit.Text(disc, "Reichweite", 0, Disc - 20, 60, 20, 13, CasingKit.Dim, TextRole.Caption);
            station = CasingKit.Picture(disc, "Station", null, middle - 17, middle - 17, 34, 34, Color.white);
            var lines = painted ? FaceParts.Area(disc, "Fundorte", 0, 0, size, size) : null;
            var ring = UiGauges.Ring(disc, "Markierung", 0, 0, painted ? MarkSize + 6 : MarkSize, UiKit.Selection, 3);
            ring.Snap(1);
            mark = (RectTransform)ring.transform;
            mark.pivot = new Vector2(.5f, .5f);
            for (int i = 0; i < MaxDots; i++) dots[i] = painted ? MakeSample(i, lines) : MakeDot(i);
        }

        private void BuildReadout(RectTransform glass, Sprite pad, Sprite compass, Sprite hand)
        {
            const float pictureSize = 78, nameTop = 112, dial = 68, handW = 10, handH = 40, key = 20;
            const float middle = Side + Column * .5f, statHeight = 52, step = statHeight + 6;
            CasingKit.Picture(glass, "Probentisch", pad, middle - 55, 75, 110, 16, Color.white);
            picture = CasingKit.Picture(glass, "Material", null, middle - pictureSize * .5f, 4, pictureSize, pictureSize, Color.white);
            heading = CasingKit.Text(glass, "Überschrift", Side, 94, Column, 18, 13, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Center);
            name = CasingKit.Text(glass, "Name", Side, nameTop, Column, 24, 18, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            name.enableAutoSizing = true;
            name.fontSizeMin = 14;
            name.fontSizeMax = 18;
            distance = CasingGauges.Stat(glass, "Entfernung", Side, StatsY, Column, statHeight, IconKit.Get(Icon.ActScan), true);
            depth = CasingGauges.Stat(glass, "Tiefe", Side, StatsY + step, Column, statHeight, IconKit.Get(Icon.Measure));
            rest = CasingGauges.Stat(glass, "Rest", Side, StatsY + step * 2, Column, statHeight, IconKit.Get(Icon.Gem));

            var hit = CasingKit.Box(glass, Side, LocateY, Column, PanelHeight - LocateY - 10, Color.clear);
            var control = hit.rectTransform;
            var bezel = CasingKit.Picture(control, "Kompass", compass, (Column - dial) * .5f, 4, dial, dial, Color.white);
            needle = CasingKit.Picture(control, "Nadel", hand, 0, 0, handW, handH, Color.white).rectTransform;
            needle.pivot = new Vector2(.5f, .5f);
            needle.anchoredPosition = new Vector2(Column * .5f, -4 - dial * .5f);
            var label = CasingKit.Text(control, "Aktion", 3, 76, Column - key - 10, 22, 15, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = 15;
            MainOnGlass(hit, bezel, label, UiGauges.KeyCap(control, "Taste", Column - key - 4, 77, key));
        }

        private void BuildOriginalCard(RectTransform glass, float w, float h)
        {
            const float x = DiscAt + Disc + 16, picture = 56, statHeight = 56, statStep = statHeight + CasingKit.Gap;
            float width = w - x - 12, statY = h - 12 - statStep * 3 + CasingKit.Gap, textX = x + picture + 12;
            this.picture = CasingKit.Picture(glass, "Material", null, x, 28, picture, picture, Color.white);
            heading = CasingKit.Text(glass, "Überschrift", textX, 30, w - textX - 12, 20, 13, CasingKit.Dim, TextRole.Caption);
            name = CasingKit.Text(glass, "Name", textX, 50, w - textX - 12, 30, 20, CasingKit.Cream, TextRole.Value, true);
            distance = CasingGauges.Stat(glass, "Entfernung", x, statY, width, statHeight, IconKit.Get(Icon.ActScan), true);
            depth = CasingGauges.Stat(glass, "Tiefe", x, statY + statStep, width, statHeight, IconKit.Get(Icon.Measure));
            rest = CasingGauges.Stat(glass, "Rest", x, statY + statStep * 2, width, statHeight, IconKit.Get(Icon.Gem));
        }

        /// <summary>A sample is a button. A small pin and leader keep its exact bearing when the ore is crowded.</summary>
        private Dot MakeSample(int index, RectTransform lines)
        {
            const float spot = 8, icon = 29;
            var hit = CasingKit.Box(disc, 0, 0, Sample, Sample, Color.clear);
            hit.name = DotPrefix + index;
            hit.rectTransform.pivot = new Vector2(.5f, .5f);
            var part = CasingKit.Picture(hit.rectTransform, "Punkt", null, (Sample - icon) * .5f, (Sample - icon) * .5f, icon, icon, Color.white);
            var frame = CasingKit.Picture(hit.rectTransform, "Fokus", UiKit.Ring, 0, 0, Sample, Sample, CasingKit.Readout);
            var button = CasingControls.DiagramKey(part, () => Mark(index), frame, hit: hit);
            var stem = CasingKit.Box(lines, 0, 0, 1, 1, CasingKit.Dim);
            stem.name = "Verweis";
            stem.rectTransform.pivot = new Vector2(0, .5f);
            var pin = CasingKit.Picture(lines, "Fundpunkt", CasingArt.Light, 0, 0, spot, spot, Color.white);
            pin.rectTransform.pivot = new Vector2(.5f, .5f);
            hit.gameObject.SetActive(false);
            return new Dot { Button = button, Fill = part, Pin = pin, Leader = stem };
        }

        // The middle belongs to the station and the top to north. The remaining places outnumber MaxDots.
        // Compare in screen space, without changing the order, direction or world cell used for the find.
        private Vector2 FreeSlot(Vector2 point)
        {
            const float radius = (Aperture - Sample) * .5f - 3;
            float best = float.MaxValue;
            int slot = -1;
            var chosen = point;
            for (int i = 0; i < occupied.Length; i++)
            {
                if (occupied[i]) continue;
                int x = i % Grid - Grid / 2, y = i / Grid - Grid / 2;
                if (x == 0 && (y == 0 || y == Grid / 2)) continue;
                var offset = new Vector2(x, y) * Pitch;
                if (offset.sqrMagnitude > radius * radius) continue;
                var position = Mid + offset;
                float cost = (position - point).sqrMagnitude;
                if (cost >= best) continue;
                best = cost;
                chosen = position;
                slot = i;
            }
            if (slot >= 0) occupied[slot] = true;
            return chosen;
        }

        private void PlaceSample(Dot dot, Vector2 point, MaterialId material)
        {
            // Let the samples fan out towards the rim so they leave the centre free for the actual pins.
            var direction = point - Mid;
            var slot = FreeSlot(Mid + (direction + direction.normalized * (Aperture * .5f - Sample)) * .5f);
            ((RectTransform)dot.Button.transform).anchoredPosition = slot;
            dot.Fill.sprite = GameIcons.Material(material);
            Vector2 toKey = slot - point;
            float length = toKey.magnitude - Sample * .4f;
            bool separate = length > 2;
            FaceParts.Show(dot.Leader, separate);
            FaceParts.Show(dot.Pin, separate);
            if (!separate) return;
            dot.Pin.rectTransform.anchoredPosition = point;
            dot.Leader.color = dot.Pin.color = IconKit.MaterialColor(material);
            var line = dot.Leader.rectTransform;
            line.anchoredPosition = point;
            line.sizeDelta = new Vector2(length, 1.5f);
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(toKey.y, toKey.x) * Mathf.Rad2Deg);
        }

        /// <summary>A dot in a hit area large enough for the pointer; the area lights up while it is under it or selected.</summary>
        private Dot MakeDot(int index)
        {
            var area = UiKit.Box(disc, 0, 0, HitSize, HitSize, Color.white);
            area.name = DotPrefix + index;
            area.raycastTarget = true;
            UiKit.Round(area, HitSize * .5f - 1);
            area.rectTransform.pivot = new Vector2(.5f, .5f);
            var button = area.gameObject.AddComponent<Button>();
            button.targetGraphic = area;
            var colours = button.colors;
            colours.normalColor = new Color(1, 1, 1, .01f);
            colours.highlightedColor = colours.selectedColor = UiKit.Paper;
            colours.pressedColor = UiKit.Selection;
            colours.disabledColor = colours.normalColor;
            colours.colorMultiplier = 1;
            colours.fadeDuration = .07f;
            button.colors = colours;
            ButtonSound.Give(button);
            button.onClick.AddListener(() => Mark(index));
            var fill = UiKit.Box(area.rectTransform, (HitSize - DotSize) * .5f, (HitSize - DotSize) * .5f, DotSize, DotSize, UiKit.Paper);
            fill.name = "Punkt";
            UiKit.Round(fill, DotSize * .5f);
            area.gameObject.SetActive(false);
            return new Dot { Button = button, Fill = fill };
        }

        /// <summary>Marks this find in the world and on the compass, as the main action marks the nearest one.</summary>
        private void Mark(int index)
        {
            if (index >= count) return;
            var find = found[index];
            mining.MarkFind(find.Cell, find.Material);
            if (HasMain)
            {
                int down = Mathf.Max(0, Mathf.RoundToInt(OreBearing.RadialDepth(centre, find.Cell)));
                mining.Notify(Localization.Format("survey.mark", find.Material.Name(), Mathf.RoundToInt(find.Distance), down));
            }
            window.Redraw();
        }

        // ------------------------------------------------------------------ searching

        /// <summary>One slice of the search per frame while the face is visible; faster until every material was looked for once.</summary>
        private void Scan()
        {
            var data = mining.Planet ? mining.Planet.Data : null;
            if (data == null || level < 0) return;
            finds.Step(new VoxelOreSource(data), finds.Cycles == 0 ? SurveyFinds.FrameBudget * 2 : SurveyFinds.RefreshBudget);
        }

        /// <summary>Starts the list over for another station, level, place or a longer list of materials.</summary>
        private bool Follow(Building building, FreightProgram program)
        {
            if (stationId == building.Id && level == building.Level && address == building.Address && foot == building.Foot &&
                materials == program.Materials.Count) return true;
            if (!mining.Sites.TryGet(building.Address.Site, out var site)) return false;
            stationId = building.Id;
            level = building.Level;
            address = building.Address;
            foot = building.Foot;
            materials = program.Materials.Count;
            centre = SurfaceGrid.Centre(site, building.Address, building.Cells, building.Foot);
            finds.Configure(Vector3Int.FloorToInt(centre / Mathf.Max(1, mining.Planet.CellSize)), program, building.Level);
            count = 0;
            nearest = listSeen = revision = -1;
            return true;
        }

        // ------------------------------------------------------------------ filling

        protected override void Fill()
        {
            var building = mining.Buildings.Ledger.Find(target.Id);
            var data = mining.Planet ? mining.Planet.Data : null;
            if (building == null || data == null || !Follow(building, mining.Elevator.Freight.Program)) return;
            sweep.Running = !building.Paused;
            if (revision != Localization.Revision)
            {
                revision = Localization.Revision;
                shownState = -1;
                listSeen = -1;
                north.text = Localization.Text("radar.north");
                reach.text = Localization.Format("unit.m", finds.Radius);
                distance.SetCaption(Localization.Text("works.survey.distance"));
                depth.SetCaption(Localization.Text("depot.depth"));
                rest.SetCaption(Localization.Text("works.survey.rest"));
            }
            station.sprite = GameIcons.Build(building.Entry.Id);
            if (listSeen != finds.Revision || Time.unscaledTime >= checkAt)
            {
                listSeen = finds.Revision;
                checkAt = Time.unscaledTime + CheckSeconds;
                Collect(data);
            }
            FillCard();
        }

        /// <summary>Reads the finds that still exist and lays their dots out.</summary>
        private void Collect(VoxelData data)
        {
            count = 0;
            nearest = -1;
            for (int t = 0; t < finds.TargetCount && count < MaxDots; t++)
            {
                int marks = finds.Marks(new OneMaterial(data, finds.Target(t)), centre, some);
                for (int i = 0; i < marks && count < MaxDots; i++)
                {
                    found[count] = some[i];
                    if (nearest < 0 || some[i].Distance < found[nearest].Distance) nearest = count;
                    count++;
                }
            }
            if (HasMain) System.Array.Clear(occupied, 0, occupied.Length);
            for (int i = 0; i < MaxDots; i++)
            {
                var button = dots[i].Button;
                if (button.gameObject.activeSelf != i < count) button.gameObject.SetActive(i < count);
                if (i >= count)
                {
                    if (HasMain)
                    {
                        FaceParts.Show(dots[i].Pin, false);
                        FaceParts.Show(dots[i].Leader, false);
                    }
                    continue;
                }
                var point = OnDisc(found[i].Cell);
                if (HasMain)
                {
                    PlaceSample(dots[i], point, found[i].Material);
                    continue;
                }
                ((RectTransform)button.transform).anchoredPosition = point;
                Color32 colour = IconKit.MaterialColor(found[i].Material);
                if (!colour.Equals((Color32)dots[i].Fill.color)) dots[i].Fill.color = colour;
            }
        }

        /// <summary>Place of a cell on the disc: its direction on the ground around the station, up is north.</summary>
        private Vector2 OnDisc(Vector3Int cell)
        {
            // Up is away from the planet's centre; east and north lie in the tangent plane.
            Vector3 up = centre.normalized;
            Vector3 east = Vector3.Cross(Mathf.Abs(up.y) < .95f ? Vector3.up : Vector3.right, up).normalized, north3 = Vector3.Cross(up, east);
            Vector3 offset = Middle(cell) - centre;
            var at = new Vector2(Vector3.Dot(offset, east), Vector3.Dot(offset, north3)) / Mathf.Max(1, finds.Radius);
            if (HasMain) return Mid + Vector2.ClampMagnitude(at, 1) * (Aperture * .5f - 8);
            at = Vector2.ClampMagnitude(at, 1) * (Disc * .5f - HitSize * .5f - 2);
            return new Vector2(Disc * .5f + at.x, -Disc * .5f + at.y);
        }

        private static Vector3 Middle(Vector3Int cell) => new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f);

        /// <summary>The marked find if it lies around this station, else the nearest one.</summary>
        private void FillCard()
        {
            var current = mining.SurveyMarks.Current;
            bool marked = current.Valid && Vector3.Distance(Middle(current.Cell), centre) <= finds.Radius * 1.8f;
            if (mark.gameObject.activeSelf != marked) mark.gameObject.SetActive(marked);

            bool any = marked || nearest >= 0;
            int state = marked ? 0 : any ? 1 : finds.Cycles == 0 ? 2 : 3;
            var material = marked ? current.Material : any ? found[nearest].Material : MaterialId.None;
            var cell = marked ? current.Cell : any ? found[nearest].Cell : default;
            int metres = any ? Mathf.RoundToInt(Vector3.Distance(Middle(cell), centre)) : 0;
            int down = any ? Mathf.Max(0, Mathf.RoundToInt(OreBearing.RadialDepth(centre, cell))) : 0;
            // The remaining amount belongs to a find of the list; a mark that moved on with its deposit has none.
            int left = 0;
            bool capped = false;
            int match = -1;
            for (int i = 0; any && i < count; i++)
                if (found[i].Cell == cell)
                {
                    match = i;
                    left = found[i].RestCells;
                    capped = found[i].RestCapped;
                }
            if (marked) mark.anchoredPosition = HasMain && match >= 0
                ? ((RectTransform)dots[match].Button.transform).anchoredPosition : OnDisc(current.Cell);
            if (needle)
            {
                // Use the physical bearing before spreading the samples, even if a mark has moved within its deposit.
                Vector2 direction = any ? OnDisc(cell) - Mid : Vector2.zero;
                bool known = direction.sqrMagnitude > .001f;
                FaceParts.Show(needle, known);
                if (known) needle.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg);
            }
            if (state == shownState && material == shownMaterial && metres == shownDistance && down == shownDepth && left == shownRest) return;
            shownState = state;
            shownMaterial = material;
            shownDistance = metres;
            shownDepth = down;
            shownRest = left;

            picture.sprite = any ? GameIcons.Material(material) : IconKit.Get(state == 2 ? Icon.ActScan : Icon.StateCross, CasingKit.Dim);
            heading.text = any ? Localization.Text(marked ? "radar.marked" : "radar.nearest") : string.Empty;
            name.text = any ? material.Name() : Localization.Text(state == 2 ? "radar.search" : "radar.none");
            FaceParts.Show(distance.Tile, any);
            FaceParts.Show(depth.Tile, any);
            FaceParts.Show(rest.Tile, left > 0);
            if (!any) return;
            distance.Set(Localization.Format("unit.m", metres), metres / (float)Mathf.Max(1, finds.Radius));
            depth.Set(Localization.Format("unit.m", down));
            if (left <= 0) return;
            string amount = Localization.Number(left);
            rest.Set(Localization.Format("unit.m3", capped ? amount + "+" : amount));
        }
    }

    /// <summary>Turns the beam of the radar and lets the face search on, while it is visible.</summary>
    internal sealed class SurveySweep : MonoBehaviour
    {
        private const float DegreesPerSecond = 70;
        public RectTransform Beam;
        public System.Action Work;
        public bool Running;

        private void Update()
        {
            if (!Running) return;
            Work?.Invoke();
            if (!UiMotion.Reduced) Beam.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * DegreesPerSecond % 360);
        }
    }

    /// <summary>The radar disc (dark ground, range rings, cross) or its beam, a wedge that fades out behind its edge.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class RadarShape : MaskableGraphic
    {
        private const int Steps = 72, Rings = 3, WedgeSteps = 16;
        private const float WedgeDegrees = 70;
        private bool beam;

        public static RadarShape Create(RectTransform parent, string name, float x, float y, float size, bool beam)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(size, size);
            var shape = rect.gameObject.AddComponent<RadarShape>();
            shape.raycastTarget = false;
            shape.color = UiKit.Cyan;
            shape.beam = beam;
            shape.SetVerticesDirty();
            return shape;
        }

        private static Vector2 Way(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float radius = Mathf.Min(r.width, r.height) * .5f;
            if (radius <= 0) return;
            Color32 tint = color;
            if (beam)
            {
                for (int i = 0; i < WedgeSteps; i++)
                {
                    // Brightest at its front edge, which points up before the turn.
                    var fade = tint;
                    fade.a = (byte)Mathf.RoundToInt(80f * (1 - i / (float)WedgeSteps) * (1 - i / (float)WedgeSteps));
                    Vector2 a = Way(-WedgeDegrees * i / WedgeSteps), b = Way(-WedgeDegrees * (i + 1) / WedgeSteps);
                    UiShape.Quad(vh, r.center, r.center + a * (radius - 3), r.center + b * (radius - 3), r.center, fade);
                }
                return;
            }
            Circle(vh, r.center, 0, radius, UiKit.Ink);
            var faint = tint;
            faint.a = 70;
            UiShape.Box(vh, r.center.x - radius, r.center.y - .5f, r.center.x + radius, r.center.y + .5f, faint);
            UiShape.Box(vh, r.center.x - .5f, r.center.y - radius, r.center.x + .5f, r.center.y + radius, faint);
            for (int i = 1; i < Rings; i++) Circle(vh, r.center, radius * i / Rings - .75f, radius * i / Rings + .75f, faint);
            Circle(vh, r.center, radius - 3, radius, UiKit.Steel);
        }

        private static void Circle(VertexHelper vh, Vector2 centre, float inner, float outer, Color32 tint)
        {
            Vector2 before = Way(0);
            for (int i = 1; i <= Steps; i++)
            {
                var now = Way(360f * i / Steps);
                UiShape.Quad(vh, centre + before * inner, centre + before * outer, centre + now * outer, centre + now * inner, tint);
                before = now;
            }
        }
    }
}
