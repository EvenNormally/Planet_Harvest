using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Drones;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the hangar of the salvage drones, all on one glass: on top the island they work on, floating, filled with what
    /// is left of it, beside it that amount and how many drones are out as key figures; below one large tile per drone of the hangar's level with what it does now and a ring
    /// for how far it is (way out, island cleared, way home). The drones come from the compact list a guest has as well
    /// (<see cref="DroneFleet.CaptureViews"/>); how much of an island is left only the host knows, a guest sees it whole.
    /// </summary>
    public sealed class HangarFace : DevicePart
    {
        public const string PartName = "Drohnenhangar", TilePrefix = "Drohnenplatz:";
        private const float Width = 480, Height = 420, Edge = 12, TilesY = 156, Gap = CasingKit.Gap, LabelHeight = 32;

        /// <summary>What a drone does, as the tile tells it apart.</summary>
        private enum Doing { Docked, Out, Cutting, Waiting, Home }

        private sealed class Tile
        {
            public Image Plate;
            public RectTransform Badge;
            public Glide Ring;
            public DroneShape Drone;
            public Image BadgePicture;
            public TextMeshProUGUI State;
            /// <summary>State shown (-1 = none yet), and its leg: the ring starts over with a new one.</summary>
            public int Shown = -1;
            public Doing Doing;
            public float Farthest;
            /// <summary>Island whose first size is remembered, to tell how much of it is gone.</summary>
            public int Island, Cells;
        }

        private readonly Tile[] tiles = new Tile[DroneSettings.MaxDronesPerHangar];
        private readonly List<DroneView> views = new List<DroneView>(12);
        private IslandShape island;
        private DroneShape worker;
        private FlowDashes beam;
        private CasingStat left, away;
        private int laidOut, shownId, revision = -1, cellsSeen = -1, awaySeen = -1;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;

        protected override void Build(float w, float h)
        {
            const float statX = 204, statHeight = 60;
            var glass = CasingKit.Pane(root, "Auftrag", 0, 0, w, h, false).rectTransform;
            worker = DroneShape.Create(glass, "Drohne", 82, 8, 36);
            beam = UiFaces.Arrow(glass, "Schneidstrahl", 88, 42, 24, 16, CasingKit.Readout, -90, 2);
            island = IslandShape.Create(glass, "Insel", 20, 64, 160, 78);
            left = CasingGauges.Stat(glass, "Rest", statX, Edge, w - statX - Edge, statHeight, IconKit.Get(Icon.Gem));
            away = CasingGauges.Stat(glass, "Unterwegs", statX, Edge + statHeight + Gap, w - statX - Edge, statHeight, IconKit.Get(Icon.Drone), true);
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = tiles[i] = new Tile { Plate = CasingKit.Tile(glass, TilePrefix + i, 0, 0, 0, 0) };
                var box = tile.Plate.rectTransform;
                tile.Ring = UiGauges.Ring(box, "Ring", 0, 0, 0, CasingKit.Readout, 7);
                tile.Drone = DroneShape.Create(box, "Drohne", 0, 0, 0);
                tile.BadgePicture = CasingKit.Picture(box, "Zustandssymbol", null, 0, 0, 22, 22, Color.white);
                tile.Badge = tile.BadgePicture.rectTransform;
                tile.Badge.pivot = new Vector2(.5f, .5f);
                tile.Badge.anchoredPosition = new Vector2(20, -20);
                tile.State = CasingKit.Text(box, "Zustand", 0, 0, 0, LabelHeight, 13, CasingKit.Cream, TextRole.Hint, true, TextAlignmentOptions.Center);
            }
        }

        /// <summary>Two drones get two high tiles, four and six two rows; done again only when the level changes.</summary>
        private void Lay(int count)
        {
            if (laidOut == count) return;
            laidOut = count;
            awaySeen = -1;
            away.Bar.Shape.Count = Mathf.Max(1, count);
            away.Bar.Shape.Thickness = count > 1 ? 4 : 0;
            int perLine = count > 4 ? 3 : 2, lines = (count + perLine - 1) / perLine;
            float w = (Width - Edge * 2 - (perLine - 1) * Gap) / perLine, h = (Height - Edge - TilesY - (lines - 1) * Gap) / lines;
            float ring = Mathf.Min(w - 40, h - LabelHeight - 14), drone = ring * .56f, x = (w - ring) * .5f, y = 8;
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = tiles[i];
                FaceParts.Show(tile.Plate, i < count);
                if (i >= count) continue;
                Place(tile.Plate.rectTransform, Edge + i % perLine * (w + Gap), TilesY + i / perLine * (h + Gap), w, h);
                CasingKit.Slice(tile.Plate, CasingArt.Tile);
                Place((RectTransform)tile.Ring.transform, x, y, ring, ring);
                Place(tile.Drone.rectTransform, (w - drone) * .5f, y + (ring - drone) * .5f, drone, drone);
                Place(tile.State.rectTransform, 5, h - LabelHeight - 3, w - 10, LabelHeight);
            }
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        protected override void Fill()
        {
            var building = mining.Buildings.Ledger.Find(target.Id);
            var fleet = mining.Drones;
            if (building == null || !fleet) return;
            int count = Mathf.Min(HangarTiers.Tier(building.Level).Drones, tiles.Length);
            Lay(count);
            bool other = shownId != target.Id;
            if (other || revision != Localization.Revision)
            {
                shownId = target.Id;
                revision = Localization.Revision;
                cellsSeen = awaySeen = -1;
                left.SetCaption(Localization.Text("hangar.left"));
                away.SetCaption(Localization.Text("hangar.out"));
                foreach (var tile in tiles)
                {
                    tile.Shown = -1;
                    if (other) tile.Island = 0;
                }
            }

            fleet.CaptureViews(views);
            Vector3 home = mining.Planet.transform.InverseTransformPoint(mining.DevicePosition(target));
            int flying = 0, best = -1, bestSlot = -1;
            for (int i = 0; i < count; i++)
            {
                var view = new DroneView { hangar = target.Id, slot = (byte)i, position = home, aim = home };
                for (int v = 0; v < views.Count; v++) if (views[v].hangar == target.Id && views[v].slot == i) view = views[v];
                var brain = Brain(fleet, i);
                FillTile(tiles[i], view, home, Gone(fleet, brain, tiles[i]), other);
                if (tiles[i].Doing != Doing.Docked) flying++;
                // The picture shows the island being cut, or without one the next one a drone flies to.
                int rank = view.target == (byte)DroneTargetKind.None ? -1 : tiles[i].Doing == Doing.Cutting ? 2 : tiles[i].Doing == Doing.Out ? 0 : 1;
                if (tiles[i].Doing == Doing.Docked || tiles[i].Doing == Doing.Home || rank <= best) continue;
                best = rank;
                bestSlot = i;
            }
            FillJob(fleet, bestSlot, best == 2);
            if (flying == awaySeen) return;
            awaySeen = flying;
            away.Set(Localization.Format("works.share", flying, count), flying / (float)Mathf.Max(1, count));
        }

        /// <summary>The drone itself (host and solo; null on a guest).</summary>
        private DroneBrain Brain(DroneFleet fleet, int slot)
        {
            if (fleet.Islands == null) return null;
            for (int i = 0; i < fleet.State.Count; i++)
                if (fleet.State[i].Hangar == target.Id && fleet.State[i].Slot == slot) return fleet.State[i];
            return null;
        }

        /// <summary>Share of the drone's island that is gone since the window saw it first; below 0 = not known.</summary>
        private static float Gone(DroneFleet fleet, DroneBrain drone, Tile tile)
        {
            if (drone == null || drone.TargetKind != DroneTargetKind.Island || !fleet.Islands.TryGet(drone.TargetId, out var info)) return -1;
            if (tile.Island != info.Id)
            {
                tile.Island = info.Id;
                // Opened in the middle of a cut: what this drone took already counts as well.
                tile.Cells = info.Cells + (drone.Job != null && drone.Job.IslandId == info.Id ? drone.Job.Mined : 0);
            }
            tile.Cells = Mathf.Max(tile.Cells, info.Cells);
            return tile.Cells > 0 ? 1 - info.Cells / (float)tile.Cells : 0;
        }

        private void FillTile(Tile tile, in DroneView view, Vector3 home, float gone, bool snap)
        {
            var state = (DroneState)view.state;
            var doing = Of(state);
            float way = Vector3.Distance(view.position, view.aim);
            if (tile.Shown < 0 || doing != tile.Doing)
            {
                tile.Farthest = doing == Doing.Out ? Vector3.Distance(home, view.aim) : way;
                snap = true;
            }
            tile.Farthest = Mathf.Max(tile.Farthest, way);
            tile.Doing = doing;
            float share = doing == Doing.Out || doing == Doing.Home ? tile.Farthest > .5f ? 1 - way / tile.Farthest : 1
                : doing == Doing.Cutting && gone >= 0 ? gone : 1;
            if (snap) tile.Ring.Snap(share);
            else tile.Ring.Set(share);
            if (tile.Shown == view.state) return;
            tile.Shown = view.state;
            Color32 colour = Colour(state);
            tile.Ring.Shape.color = colour;
            tile.Drone.color = state == DroneState.Hangar ? UiKit.Steel : UiKit.Paper;
            tile.BadgePicture.sprite = IconKit.Get(Badge(state), colour);
            // The way home is the way out, mirrored.
            tile.Badge.localScale = new Vector3(doing == Doing.Home ? -1 : 1, 1, 1);
            tile.State.text = Localization.Text(state == DroneState.Idle ? "hangar.ready" : DroneSettings.StateKey(state));
        }

        private static Doing Of(DroneState state) => state switch
        {
            DroneState.Climb => Doing.Out,
            DroneState.Cruise => Doing.Out,
            DroneState.Descend => Doing.Out,
            DroneState.Mining => Doing.Cutting,
            DroneState.Backlog => Doing.Waiting,
            DroneState.Parked => Doing.Waiting,
            DroneState.Return => Doing.Home,
            _ => Doing.Docked
        };

        private static Color32 Colour(DroneState state) => state switch
        {
            DroneState.Hangar => UiKit.Steel,
            DroneState.Idle => UiKit.Mint,
            DroneState.Mining => UiKit.Orange,
            DroneState.Backlog => UiKit.Selection,
            DroneState.Parked => UiKit.Selection,
            _ => UiKit.Cyan
        };

        private static Icon Badge(DroneState state) => state switch
        {
            DroneState.Hangar => Icon.ActPower,
            DroneState.Idle => Icon.StateTick,
            DroneState.Mining => Icon.ActMine,
            DroneState.Backlog => Icon.StateTriangle,
            DroneState.Parked => Icon.StateTriangle,
            _ => Icon.ActFlow
        };

        /// <summary>The island with what is left of it; without a job a dark one, without numbers.</summary>
        private void FillJob(DroneFleet fleet, int slot, bool cutting)
        {
            var drone = slot >= 0 ? Brain(fleet, slot) : null;
            var kind = MaterialId.None;
            int cells = -1;
            float rest = slot >= 0 ? 1 : 0;
            if (drone != null && drone.TargetKind == DroneTargetKind.Island && fleet.Islands.TryGet(drone.TargetId, out var info))
            {
                kind = info.Material;
                cells = info.Cells;
                rest = tiles[slot].Cells > 0 ? Mathf.Clamp01(info.Cells / (float)tiles[slot].Cells) : 1;
            }
            island.Show(rest, kind != MaterialId.None ? IconKit.MaterialColor(kind) : UiKit.Steel, slot >= 0);
            if (worker.gameObject.activeSelf != slot >= 0) worker.gameObject.SetActive(slot >= 0);
            if (beam.gameObject.activeSelf != cutting) beam.gameObject.SetActive(cutting);
            beam.Rate = cutting ? 1.6f : 0;

            FaceParts.Show(left.Tile, cells >= 0);
            if (cells < 0) return;
            left.Picture.sprite = GameIcons.Material(kind);
            if (cells == cellsSeen) return;
            cellsSeen = cells;
            left.Set(Localization.Format("unit.m3", Localization.Number(cells)));
        }
    }

    /// <summary>A salvage drone from above: body, two crossed arms, four rotors. <see cref="Graphic.color"/> is its colour.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class DroneShape : MaskableGraphic
    {
        private const int Steps = 18;

        public static DroneShape Create(RectTransform parent, string name, float x, float y, float size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(size, size);
            var shape = rect.gameObject.AddComponent<DroneShape>();
            shape.raycastTarget = false;
            shape.color = UiKit.Paper;
            return shape;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0) return;
            Color32 tint = color, dark = Color32.Lerp(tint, UiKit.Ink, .35f);
            float unit = r.width * .5f, reach = unit * .62f;
            for (int i = 0; i < 4; i++)
            {
                var way = new Vector2((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1);
                Vector2 rotor = r.center + way * reach, across = new Vector2(-way.y, way.x) * (unit * .055f);
                UiShape.Quad(vh, r.center - across, r.center + across, rotor + across, rotor - across, dark);
                Disc(vh, rotor, unit * .28f, unit * .36f, tint);
                Disc(vh, rotor, 0, unit * .1f, tint);
            }
            Disc(vh, r.center, 0, unit * .34f, tint);
            Disc(vh, r.center, 0, unit * .14f, UiKit.Ink);
        }

        /// <summary>Ring between two radii (a full disc from 0).</summary>
        private static void Disc(VertexHelper vh, Vector2 centre, float inner, float outer, Color32 tint)
        {
            Vector2 before = Vector2.up;
            for (int i = 1; i <= Steps; i++)
            {
                float angle = i * Mathf.PI * 2 / Steps;
                var now = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                UiShape.Quad(vh, centre + before * inner, centre + before * outer, centre + now * outer, centre + now * inner, tint);
                before = now;
            }
        }
    }

    /// <summary>
    /// A floating island in section: a flat top and a ragged underside, filled from below with what is left of it. It hovers
    /// gently while a drone is on it. The mesh is rebuilt only when a value changes.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class IslandShape : MaskableGraphic
    {
        private static readonly float[] Top = { .60f, .72f, .80f, .83f, .90f, .98f, 1, .97f, .88f, .85f, .82f, .74f, .60f };
        private static readonly float[] Bottom = { .56f, .42f, .36f, .24f, .15f, .10f, 0, .07f, .20f, .22f, .38f, .44f, .56f };
        private const float Hover = 2.5f, Edge = 3;

        private float rest;
        private bool afloat;
        private Vector2 place;

        public static IslandShape Create(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var shape = rect.gameObject.AddComponent<IslandShape>();
            shape.raycastTarget = false;
            shape.color = UiKit.Steel;
            shape.place = rect.anchoredPosition;
            return shape;
        }

        /// <summary>Rest of the island 0..1, its colour, and whether somebody works on it.</summary>
        public void Show(float share, Color32 colour, bool hovers)
        {
            if (!colour.Equals((Color32)color)) color = colour;
            if (Mathf.Abs(share - rest) > .002f)
            {
                rest = share;
                SetVerticesDirty();
            }
            if (afloat == hovers) return;
            afloat = hovers;
            rectTransform.anchoredPosition = place;
        }

        private void Update()
        {
            if (!afloat) return;
            rectTransform.anchoredPosition = UiMotion.Reduced ? place : place + new Vector2(0, Mathf.Sin(Time.unscaledTime * 1.4f) * Hover);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            Color32 full = color, deep = Color32.Lerp(full, UiKit.Ink, .5f), hollow = UiKit.NavyLight, rim = Color32.Lerp(full, UiKit.Paper, .45f);
            for (int i = 0; i + 1 < Top.Length; i++)
            {
                float x0 = Mathf.Lerp(r.xMin, r.xMax, i / (Top.Length - 1f)), x1 = Mathf.Lerp(r.xMin, r.xMax, (i + 1) / (Top.Length - 1f));
                Slice(vh, r, x0, x1, Bottom[i], Bottom[i + 1], Top[i], Top[i + 1], hollow, hollow);
                float left = Mathf.Clamp(rest, Bottom[i], Top[i]), right = Mathf.Clamp(rest, Bottom[i + 1], Top[i + 1]);
                if (left <= Bottom[i] && right <= Bottom[i + 1]) continue;
                Slice(vh, r, x0, x1, Bottom[i], Bottom[i + 1], left, right, deep, full);
                float edge = Edge / Mathf.Max(1, r.height);
                Slice(vh, r, x0, x1, Mathf.Max(Bottom[i], left - edge), Mathf.Max(Bottom[i + 1], right - edge), left, right, rim, rim);
            }
        }

        /// <summary>Column between two heights on each side (0..1 of the rectangle), shaded from below to above.</summary>
        private static void Slice(VertexHelper vh, Rect r, float x0, float x1, float low0, float low1, float high0, float high1, Color32 below, Color32 above)
        {
            int start = vh.currentVertCount;
            vh.AddVert(new Vector2(x0, Mathf.Lerp(r.yMin, r.yMax, low0)), below, Vector2.zero);
            vh.AddVert(new Vector2(x0, Mathf.Lerp(r.yMin, r.yMax, high0)), above, Vector2.zero);
            vh.AddVert(new Vector2(x1, Mathf.Lerp(r.yMin, r.yMax, high1)), above, Vector2.zero);
            vh.AddVert(new Vector2(x1, Mathf.Lerp(r.yMin, r.yMax, low1)), below, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
