using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Station;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    public enum MapMarkerKind { Building, Robot, Elevator, Vehicle, Site, Mate, Self, Find }

    /// <summary>
    /// Markers on the world map: a small plate with a rim in the state colour for every building, robot, vehicle and the
    /// elevator, a dot for the crew. Plates that would overlap merge into one with a count, in the colour of the worst
    /// state; markers behind the horizon are hidden. The list is read anew with every refresh of the statistic (once a
    /// second), the places follow the view every frame without allocating.
    /// </summary>
    public sealed class WorldMapMarkers
    {
        /// <summary>Button names (test contract): prefix, <see cref="MapMarkerKind"/>, number, e.g. <c>Kartenmarke:Building:12</c>.</summary>
        public const string Prefix = "Kartenmarke:";
        public const float PlateSize = 26, FigureSize = 14;
        private const float Rim = 2, FrameSize = 38;

        private sealed class Entry
        {
            public MapMarkerKind Kind;
            public DeviceTarget Target;
            /// <summary>Building or robot id, vehicle kind, excavation site, sea floor find, seat.</summary>
            public int Number;
            public Transform Body;
            public Vector3 Local;
            public Sprite Icon;
            public Color32 Tone;
            /// <summary>Severity for the colour of a merged plate.</summary>
            public int Rank;
            public Vector2 At;
            public bool Seen;
            /// <summary>Entry whose plate shows this one (itself, or the first of its group), and for that one the group.</summary>
            public int Lead, Count, Worst;
        }

        private sealed class Plate
        {
            public RectTransform Root;
            public Button Button;
            public Image Rim, Icon;
            public TextMeshProUGUI Count;
            public Color32 ShownTone;
            public Sprite ShownIcon;
            public int ShownCount;
            public MapMarkerKind NamedKind;
            public RobotFleet NamedFleet;
            public int NamedNumber;
        }

        private readonly EarthMining mining;
        private readonly WorldMapView view;
        private readonly RectTransform layer;
        private readonly Action<int> clicked;
        private readonly List<Entry> entries = new List<Entry>(64);
        private readonly List<int> leads = new List<int>(64);
        private readonly List<Plate> plates = new List<Plate>(64);
        private readonly Image[] figures = new Image[CrewRoster.MaxPlayers + 1];
        private readonly Image frame;
        private int count, shownStatus = int.MinValue, shownLedger = int.MinValue, shownSites = int.MinValue, shownFinds = int.MinValue;
        private DeviceTarget marked;
        private Vector3 markedAt;
        private bool hasMark;

        /// <summary>Known markers (hidden ones too) and plates on the map now.</summary>
        public int Count => count;
        public int Plates => leads.Count;
        /// <summary>A place is framed (<see cref="Highlight"/>).</summary>
        public bool Highlighted => hasMark && frame.gameObject.activeSelf;

        public WorldMapMarkers(EarthMining owner, WorldMapView view, RectTransform layer, Action<int> clicked)
        {
            mining = owner;
            this.view = view;
            this.layer = layer;
            this.clicked = clicked;
            for (int i = 0; i < figures.Length; i++)
            {
                var rim = UiKit.Box(layer, 0, 0, FigureSize, FigureSize, UiKit.InkLine);
                rim.name = "Figur";
                rim.rectTransform.pivot = new Vector2(.5f, .5f);
                UiKit.Round(rim, FigureSize * .5f);
                var dot = UiKit.Box(rim.rectTransform, Rim, Rim, FigureSize - Rim * 2, FigureSize - Rim * 2, UiKit.Cyan);
                dot.name = "Punkt";
                UiKit.Round(dot, (FigureSize - Rim * 2) * .5f);
                figures[i] = dot;
                rim.gameObject.SetActive(false);
            }
            frame = UiKit.Box(layer, 0, 0, FrameSize, FrameSize, UiKit.Selection);
            frame.name = "Zielrahmen";
            frame.rectTransform.pivot = new Vector2(.5f, .5f);
            UiKit.Outline(frame, 14);
            frame.gameObject.SetActive(false);
        }

        /// <summary>The crew is drawn as dots, everything else as plates.</summary>
        private static bool IsPerson(MapMarkerKind kind) => kind == MapMarkerKind.Mate || kind == MapMarkerKind.Self;

        // ------------------------------------------------------------------ queries

        public MapMarkerKind KindOf(int index) => entries[index].Kind;
        public DeviceTarget TargetOf(int index) => entries[index].Target;
        public int NumberOf(int index) => entries[index].Number;
        public Vector3 LocalOf(int index) => entries[index].Local;
        public Color32 ToneOf(int index) => entries[index].Tone;
        /// <summary>Markers the plate of this entry stands for (1 = only itself).</summary>
        public int GroupOf(int index) => Mathf.Max(1, entries[index].Count);
        /// <summary>The marker is on the map with a plate of its own or as the first of a group.</summary>
        public bool Leads(int index) => index >= 0 && index < count && entries[index].Seen && entries[index].Lead == index;

        /// <summary>The marker's place is on the picture, with its own plate or inside a group.</summary>
        public bool Seen(int index) => index >= 0 && index < count && entries[index].Seen;

        /// <summary>Index of a device's marker, -1 = none.</summary>
        public int IndexOf(in DeviceTarget target)
        {
            for (int i = 0; i < count; i++) if (entries[i].Target.Kind != DeviceKind.None && entries[i].Target.Same(target)) return i;
            return -1;
        }

        /// <summary>Worst member of a group, for its card and for opening it at the closest zoom.</summary>
        public int WorstOf(int index) => entries[index].Worst;

        /// <summary>Marker under a place on the map, -1 = none.</summary>
        public int Pick(Vector2 at)
        {
            for (int i = 0; i < count; i++)
            {
                var entry = entries[i];
                if (!entry.Seen || entry.Lead != i) continue;
                float half = (IsPerson(entry.Kind) ? FigureSize : PlateSize) * .5f + 1;
                if (Mathf.Abs(entry.At.x - at.x) <= half && Mathf.Abs(entry.At.y - at.y) <= half) return i;
            }
            return -1;
        }

        /// <summary>Marker whose button is this object (gamepad focus), -1 = none.</summary>
        public int IndexOf(GameObject button)
        {
            if (!button) return -1;
            for (int i = 0; i < plates.Count && i < count; i++) if (plates[i].Button.gameObject == button) return i;
            return -1;
        }

        /// <summary>Planet-local place of a device; false when it is gone.</summary>
        public bool TryPlace(in DeviceTarget target, out Vector3 local)
        {
            local = default;
            if (!mining.Planet || !mining.DeviceExists(target)) return false;
            var planet = mining.Planet.transform;
            switch (target.Kind)
            {
                case DeviceKind.Building: return PlaceOf(mining.Buildings.Ledger.Find(target.Id), planet, out _, out local);
                case DeviceKind.Node:
                    local = planet.InverseTransformPoint(mining.Beams.Orb(target.Line, target.Node));
                    return true;
                default:
                    var body = mining.FleetOf(target.Fleet).Body(mining.RobotIndex(target));
                    if (!body) return false;
                    local = planet.InverseTransformPoint(body.position);
                    return true;
            }
        }

        private bool PlaceOf(Building building, Transform planet, out Transform root, out Vector3 local)
        {
            root = mining.Buildings.RootOf(building.Id);
            if (root) local = planet.InverseTransformPoint(root.position);
            else if (BuildRules.TryPose(building, mining.Sites, planet.localToWorldMatrix, out Pose pose)) local = planet.InverseTransformPoint(pose.position);
            else { local = default; return false; }
            return true;
        }

        // ------------------------------------------------------------------ highlight

        /// <summary>Frames a device (or, without one, a place) until <see cref="ClearHighlight"/>.</summary>
        public void Highlight(in DeviceTarget target, Vector3 local)
        {
            marked = target;
            markedAt = local;
            hasMark = true;
        }

        public void ClearHighlight()
        {
            hasMark = false;
            if (frame.gameObject.activeSelf) frame.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ list

        /// <summary>One frame: the list when the statistic or the buildings changed, then every place on the map.</summary>
        public void Step()
        {
            int status = mining.LogisticsStatus.Revision, ledger = mining.Buildings ? mining.Buildings.Ledger.Revision : 0;
            int sites = mining.Digs != null ? mining.Digs.Revision : 0;
            int finds = mining.Finds != null ? mining.Finds.Revision : 0;
            if (status != shownStatus || ledger != shownLedger || sites != shownSites || finds != shownFinds)
            {
                shownFinds = finds;
                shownSites = sites;
                shownStatus = status;
                shownLedger = ledger;
                Collect();
            }
            Place();
        }

        private Entry Next(MapMarkerKind kind, int number, in DeviceTarget target)
        {
            if (count == entries.Count) entries.Add(new Entry());
            var entry = entries[count++];
            entry.Kind = kind;
            entry.Number = number;
            entry.Target = target;
            entry.Body = null;
            entry.Rank = 0;
            entry.Tone = UiKit.Muted;
            entry.Icon = null;
            return entry;
        }

        private void Judge(Entry entry)
        {
            var tone = mining.DeviceStatus(entry.Target).Tone;
            entry.Tone = DeviceText.Tone(tone);
            entry.Rank = tone == SheetTone.Stopped ? 3 : tone == SheetTone.Warning ? 2 : tone == SheetTone.Good ? 1 : 0;
        }

        private void Collect()
        {
            count = 0;
            if (!mining.Planet) return;
            var planet = mining.Planet.transform;
            if (mining.Elevator)
            {
                var lift = Next(MapMarkerKind.Elevator, 0, default);
                lift.Local = mining.Elevator.FootLocal;
                lift.Icon = IconKit.Get(Icon.ActUnload, UiKit.Orange);
                lift.Tone = UiKit.Orange;
            }
            if (mining.Buildings)
            {
                var ledger = mining.Buildings.Ledger;
                for (int i = 0; i < ledger.Count; i++)
                {
                    var building = ledger[i];
                    if (!PlaceOf(building, planet, out var root, out var local)) continue;
                    var entry = Next(MapMarkerKind.Building, building.Id, DeviceTarget.Building(building.Id));
                    entry.Body = root;
                    entry.Local = local;
                    entry.Icon = GameIcons.Build(building.Entry.Id);
                    Judge(entry);
                }
            }
            for (var kind = RobotFleet.Precision; kind <= RobotFleet.Giant; kind++)
            {
                MiningRobotFleet fleet = mining.FleetOf(kind);
                if (!fleet) continue;
                for (int i = 0; i < fleet.Count; i++)
                {
                    var body = fleet.Body(i);
                    if (!body) continue;
                    var target = DeviceTarget.Robot(kind, fleet.Robot(i).Id);
                    var entry = Next(MapMarkerKind.Robot, fleet.Robot(i).Id, target);
                    entry.Body = body;
                    entry.Icon = GameIcons.Build(DeviceText.EntryId(mining, target));
                    Judge(entry);
                }
            }
            CollectVehicles(planet);
            CollectFinds();
            CollectSites();
            if (mining.Crew != null)
                for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
                {
                    var avatar = mining.Crew.AvatarOf(seat);
                    if (!avatar) continue;
                    var mate = Next(MapMarkerKind.Mate, seat, default);
                    mate.Body = avatar;
                    mate.Tone = UiKit.Paper;
                }
            if (mining.Location == CrewLocation.Planet) Next(MapMarkerKind.Self, mining.RiderId, default).Tone = UiKit.Cyan;
        }

        private void CollectVehicles(Transform planet)
        {
            var bay = mining.Vehicles;
            if (!bay) return;
            for (int i = 0; i < global::PlanetHarvest.Vehicles.VehicleBay.Count; i++)
            {
                var kind = (global::PlanetHarvest.Vehicles.VehicleKind)i;
                // The one the player rides is where the player's own dot is.
                if (!bay.Owned(kind) || (bay.Rider(kind) >= 0 && bay.Rider(kind) == mining.RiderId)) continue;
                var body = bay.Body(kind);
                Vector3 parked = default;
                if (!body && !bay.ParkedPosition(kind, out parked)) continue;
                var entry = Next(MapMarkerKind.Vehicle, i, default);
                entry.Body = body;
                if (!body) entry.Local = planet.InverseTransformPoint(parked);
                entry.Icon = GameIcons.VehiclePicture(kind);
                entry.Tone = UiKit.Steel;
            }
        }

        /// <summary>
        /// The buried ruins, open or dug free. After the crew's own things, so a plate they share shows those first.
        /// </summary>
        private void CollectSites()
        {
            var sites = mining.Digs;
            for (int i = 0; sites != null && i < sites.Count; i++)
            {
                int id = sites.IdAt(i);
                bool done = sites.IsDone(id);
                var entry = Next(MapMarkerKind.Site, id, default);
                entry.Local = sites.PlaceOf(id);
                entry.Icon = IconKit.Get(done ? Icon.StateTick : Icon.ActMine, done ? UiKit.Mint : UiKit.Muted);
                entry.Tone = done ? UiKit.Mint : UiKit.Muted;
            }
        }

        /// <summary>Landmarks of the sea floor, only those the falling water has shown already. Before the ruins: a plate led by a ruin holds nothing but ruins.</summary>
        private void CollectFinds()
        {
            var finds = mining.Finds;
            for (int i = 0; finds != null && i < finds.Count; i++)
            {
                if (!finds.IsDiscovered(i)) continue;
                var entry = Next(MapMarkerKind.Find, i, default);
                entry.Local = finds.PlaceOf(i).Position;
                entry.Icon = IconKit.Get(Icon.ActScan, UiKit.Cyan);
                entry.Tone = UiKit.Cyan;
            }
        }

        // ------------------------------------------------------------------ places

        private void Place()
        {
            leads.Clear();
            var planet = mining.Planet ? mining.Planet.transform : null;
            float outside = view.Globe.Radius * 1.6f;
            int figure = 0;
            for (int i = 0; i < count; i++)
            {
                var entry = entries[i];
                if (planet && entry.Kind == MapMarkerKind.Self) entry.Local = planet.InverseTransformPoint(mining.CrewPosition);
                else if (planet && entry.Body) entry.Local = planet.InverseTransformPoint(entry.Body.position);
                bool person = IsPerson(entry.Kind);
                entry.Lead = i;
                entry.Count = 1;
                entry.Worst = i;
                // Crew aboard the station is not on the planet.
                entry.Seen = entry.Local.sqrMagnitude < outside * outside && view.Project(entry.Local, out entry.At) &&
                    view.Inside(entry.At, (person ? FigureSize : PlateSize) * .5f + 1);
                if (person)
                {
                    if (entry.Seen && figure < figures.Length) ShowFigure(figures[figure++], entry);
                    continue;
                }
                if (entry.Seen) Join(entry, i);
            }
            for (; figure < figures.Length; figure++) Switch(figures[figure].transform.parent.gameObject, false);
            for (int i = 0; i < count; i++)
            {
                if (IsPerson(entries[i].Kind)) { if (i < plates.Count) Switch(plates[i].Root.gameObject, false); continue; }
                bool shown = entries[i].Seen && entries[i].Lead == i;
                if (i >= plates.Count)
                {
                    if (!shown) continue;
                    while (plates.Count <= i) plates.Add(MakePlate(plates.Count));
                }
                Switch(plates[i].Root.gameObject, shown);
                if (shown) ShowPlate(plates[i], entries[i]);
            }
            for (int i = count; i < plates.Count; i++) Switch(plates[i].Root.gameObject, false);
            PlaceFrame();
        }

        /// <summary>The entry joins the first plate it would overlap, else it gets its own.</summary>
        private void Join(Entry entry, int index)
        {
            for (int k = 0; k < leads.Count; k++)
            {
                var lead = entries[leads[k]];
                if (Mathf.Abs(lead.At.x - entry.At.x) >= PlateSize + 1 || Mathf.Abs(lead.At.y - entry.At.y) >= PlateSize + 1) continue;
                entry.Lead = leads[k];
                lead.Count++;
                if (entry.Rank > entries[lead.Worst].Rank) lead.Worst = index;
                return;
            }
            leads.Add(index);
        }

        private static void Switch(GameObject thing, bool on)
        {
            if (thing.activeSelf != on) thing.SetActive(on);
        }

        private static void ShowFigure(Image dot, Entry entry)
        {
            var root = (RectTransform)dot.transform.parent;
            Switch(root.gameObject, true);
            root.anchoredPosition = new Vector2(entry.At.x, -entry.At.y);
            dot.color = entry.Tone;
        }

        private void ShowPlate(Plate plate, Entry entry)
        {
            plate.Root.anchoredPosition = new Vector2(entry.At.x, -entry.At.y);
            Color32 tone = entry.Count > 1 ? entries[entry.Worst].Tone : entry.Tone;
            if (tone.r != plate.ShownTone.r || tone.g != plate.ShownTone.g || tone.b != plate.ShownTone.b)
            {
                plate.ShownTone = tone;
                plate.Rim.color = tone;
            }
            if (plate.ShownIcon != entry.Icon)
            {
                plate.ShownIcon = entry.Icon;
                plate.Icon.sprite = entry.Icon;
            }
            if (plate.ShownCount != entry.Count)
            {
                bool group = entry.Count > 1;
                Switch(plate.Icon.gameObject, !group);
                Switch(plate.Count.gameObject, group);
                if (group) plate.Count.SetText("{0}", entry.Count);
                plate.ShownCount = entry.Count;
            }
            if (plate.NamedNumber == entry.Number && plate.NamedKind == entry.Kind && plate.NamedFleet == entry.Target.Fleet) return;
            plate.NamedNumber = entry.Number;
            plate.NamedKind = entry.Kind;
            plate.NamedFleet = entry.Target.Fleet;
            plate.Button.name = NameOf(entry.Kind, entry.Number, entry.Target.Fleet);
        }

        /// <summary>Button name of a marker: <c>Kartenmarke:Building:12</c>, robots with their type: <c>Kartenmarke:Robot:Giant:3</c>.</summary>
        public static string NameOf(MapMarkerKind kind, int number, RobotFleet fleet = default) =>
            Prefix + kind + ":" + (kind == MapMarkerKind.Robot ? fleet + ":" : string.Empty) + number;

        private Plate MakePlate(int index)
        {
            var rim = UiKit.Box(layer, 0, 0, PlateSize, PlateSize, UiKit.Muted);
            rim.rectTransform.pivot = new Vector2(.5f, .5f);
            UiKit.Round(rim, 11);
            rim.raycastTarget = true;
            var tile = UiKit.Box(rim.rectTransform, Rim, Rim, PlateSize - Rim * 2, PlateSize - Rim * 2, Color.white);
            tile.name = "Platte";
            UiKit.Round(tile, 9);
            var button = rim.gameObject.AddComponent<Button>();
            button.targetGraphic = tile;
            var colours = button.colors;
            colours.normalColor = UiKit.DeepTile;
            colours.highlightedColor = colours.selectedColor = UiKit.TileActive;
            colours.pressedColor = UiKit.Selection;
            colours.colorMultiplier = 1;
            colours.fadeDuration = .05f;
            button.colors = colours;
            ButtonSound.Give(button);
            button.onClick.AddListener(() => clicked(index));
            var icon = UiKit.Picture(rim.rectTransform, "Symbol", null, 4, 4, PlateSize - 8, PlateSize - 8);
            var number = UiKit.Label(rim.rectTransform, UiKit.Font, 2, 3, PlateSize - 4, PlateSize - 6, 13, UiKit.Paper, TextRole.Caption, true,
                TextAlignmentOptions.Center);
            number.name = "Anzahl";
            number.gameObject.SetActive(false);
            // The frame and the crew stay above the plates.
            rim.transform.SetAsFirstSibling();
            rim.gameObject.SetActive(false);
            return new Plate
            {
                Root = rim.rectTransform, Button = button, Rim = rim, Icon = icon, Count = number, ShownTone = UiKit.Muted, ShownCount = 1, NamedNumber = int.MinValue
            };
        }

        private void PlaceFrame()
        {
            if (!hasMark) return;
            Vector2 at = default;
            bool seen = false;
            int index = marked.Kind != DeviceKind.None ? IndexOf(marked) : -1;
            if (index >= 0)
            {
                markedAt = entries[index].Local;
                if (entries[index].Seen)
                {
                    at = entries[entries[index].Lead].At;
                    seen = true;
                }
            }
            else seen = view.Project(markedAt, out at) && view.Inside(at, FrameSize * .5f);
            Switch(frame.gameObject, seen);
            if (!seen) return;
            frame.rectTransform.anchoredPosition = new Vector2(at.x, -at.y);
            float pulse = UiMotion.Reduced ? 1 : 1 + .06f * Mathf.Sin(Time.unscaledTime * 5);
            frame.rectTransform.localScale = new Vector3(pulse, pulse, 1);
        }
    }
}
