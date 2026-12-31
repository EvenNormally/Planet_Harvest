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
    /// Face of the survey station: on the glass a radar disc with the station in the middle and north on top, every find as
    /// a dot in the colour of its material; beside it the find that is marked, or else the nearest one, with distance, depth
    /// and what is left of it as key figures. A click
    /// on a dot marks that find in the world, like the main action does with the nearest one. The finds come from the
    /// terrain, which every player has, so the face works the same for a guest. The registry keeps its own list to itself;
    /// this one is searched with the same rules while the window is open and kept until another station is shown.
    /// </summary>
    public sealed class SurveyFace : DevicePart
    {
        public const string PartName = "Bodenradar", DotPrefix = "Fund:";
        private const int MaxDots = 36;
        private const float Width = 576, Height = 324, Disc = 300, DiscAt = 12, DotSize = 14, HitSize = 24, MarkSize = 28;
        /// <summary>Seconds after which the dots are checked against the terrain again although the list did not change.</summary>
        private const float CheckSeconds = 2;

        private sealed class Dot
        {
            public Button Button;
            public Image Fill;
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
        private RectTransform disc, mark;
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
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;
        public override GameObject First => nearest >= 0 ? dots[nearest].Button.gameObject : null;

        protected override void Build(float w, float h)
        {
            var glass = CasingKit.Pane(root, "Umgebung", 0, 0, w, h, false).rectTransform;
            disc = RadarShape.Create(glass, "Radar", DiscAt, DiscAt, Disc, false).rectTransform;
            var turning = RadarShape.Create(disc, "Strahl", 0, 0, Disc, true);
            turning.rectTransform.pivot = new Vector2(.5f, .5f);
            turning.rectTransform.anchoredPosition = new Vector2(Disc * .5f, -Disc * .5f);
            sweep = root.gameObject.AddComponent<SurveySweep>();
            sweep.Beam = turning.rectTransform;
            sweep.Work = Scan;
            north = CasingKit.Text(disc, "Norden", Disc * .5f - 12, 3, 24, 18, 13, CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center);
            // In the corner beside the disc: how far its edge is away.
            reach = CasingKit.Text(disc, "Reichweite", 0, Disc - 20, 60, 20, 13, CasingKit.Dim, TextRole.Caption);
            station = CasingKit.Picture(disc, "Station", null, (Disc - 34) * .5f, (Disc - 34) * .5f, 34, 34, Color.white);
            var ring = UiGauges.Ring(disc, "Markierung", 0, 0, MarkSize, UiKit.Selection, 3);
            ring.Snap(1);
            mark = (RectTransform)ring.transform;
            mark.pivot = new Vector2(.5f, .5f);
            for (int i = 0; i < MaxDots; i++) dots[i] = MakeDot(i);

            const float x = DiscAt + Disc + 16, picture = 56, statHeight = 56, statStep = statHeight + CasingKit.Gap;
            float width = w - x - 12, statY = h - 12 - statStep * 3 + CasingKit.Gap, textX = x + picture + 12;
            this.picture = CasingKit.Picture(glass, "Material", null, x, 28, picture, picture, Color.white);
            heading = CasingKit.Text(glass, "Überschrift", textX, 30, w - textX - 12, 20, 13, CasingKit.Dim, TextRole.Caption);
            name = CasingKit.Text(glass, "Name", textX, 50, w - textX - 12, 30, 20, CasingKit.Cream, TextRole.Value, true);
            distance = CasingGauges.Stat(glass, "Entfernung", x, statY, width, statHeight, IconKit.Get(Icon.ActScan), true);
            depth = CasingGauges.Stat(glass, "Tiefe", x, statY + statStep, width, statHeight, IconKit.Get(Icon.Measure));
            rest = CasingGauges.Stat(glass, "Rest", x, statY + statStep * 2, width, statHeight, IconKit.Get(Icon.Gem));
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
            mining.MarkFind(found[index].Cell, found[index].Material);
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
            for (int i = 0; i < MaxDots; i++)
            {
                var button = dots[i].Button;
                if (button.gameObject.activeSelf != i < count) button.gameObject.SetActive(i < count);
                if (i >= count) continue;
                ((RectTransform)button.transform).anchoredPosition = OnDisc(found[i].Cell);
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
            if (marked) mark.anchoredPosition = OnDisc(current.Cell);

            bool any = marked || nearest >= 0;
            int state = marked ? 0 : any ? 1 : finds.Cycles == 0 ? 2 : 3;
            var material = marked ? current.Material : any ? found[nearest].Material : MaterialId.None;
            var cell = marked ? current.Cell : any ? found[nearest].Cell : default;
            int metres = any ? Mathf.RoundToInt(Vector3.Distance(Middle(cell), centre)) : 0;
            int down = any ? Mathf.Max(0, Mathf.RoundToInt(OreBearing.RadialDepth(centre, cell))) : 0;
            // The remaining amount belongs to a find of the list; a mark that moved on with its deposit has none.
            int left = 0;
            bool capped = false;
            for (int i = 0; any && i < count; i++)
                if (found[i].Cell == cell)
                {
                    left = found[i].RestCells;
                    capped = found[i].RestCapped;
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
