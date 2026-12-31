using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The one info card of the world map, in the lower left corner of the globe's picture: name, lamp with the state
    /// sentence, where there is one a tile with a fill bar or a rate, and the keys that show the thing and open its window
    /// (the yellow one). It tells about the marker or beam line that was pointed at. Written only when the thing or its
    /// numbers changed.
    /// </summary>
    public sealed class WorldMapCard
    {
        public const string ObjectName = "Kartenauskunft", ShowName = "Kartenauskunft:Zeigen", OpenName = "Kartenauskunft:Öffnen";
        public const float Width = 320;
        private const float Side = 12, Inner = Width - Side * 2, FiguresY = 70, FiguresH = 30, KeyH = 36, Bottom = 12;

        private readonly EarthMining mining;
        private readonly RectTransform root;
        private readonly TextMeshProUGUI title, state, value;
        private readonly Image plate, lamp, figures;
        private readonly CasingGlide bar;
        private readonly CasingKey show, open;
        private readonly float left, floor;
        private int shownThing = int.MinValue, shownStatus, shownLanguage;

        public bool Shown => root.gameObject.activeSelf;
        public string Title => title.text;

        /// <summary><paramref name="bottom"/> is where the lower edge of the card stays while its height follows what it tells.</summary>
        public WorldMapCard(EarthMining owner, RectTransform parent, float x, float bottom, UnityAction showIt, UnityAction openIt)
        {
            mining = owner;
            left = x;
            floor = bottom;
            plate = CasingKit.Pane(parent, ObjectName, x, bottom - 150, Width, 150, false);
            // The markers below the card do not answer through it.
            plate.raycastTarget = true;
            root = plate.rectTransform;
            title = CasingKit.Text(root, "Name", Side + 2, 8, Inner - 4, 22, 16, CasingKit.Cream, TextRole.Value, true);
            lamp = CasingKit.Lamp(root, "Lampe", Side + 2, 35, 14);
            state = CasingKit.Text(root, "Zustand", Side + 24, 32, Inner - 26, 34, 13, CasingKit.Dim, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            figures = CasingKit.Tile(root, "Werte", Side, FiguresY, Inner, FiguresH);
            bar = CasingGauges.Bar(figures.rectTransform, "Anzeige", 10, 11, 150, 8, 16, CasingKit.Readout);
            value = CasingKit.Text(figures.rectTransform, "Wert", 168, 0, Inner - 168 - 10, FiguresH, 13, CasingKit.Cream, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            show = CasingControls.Key(root, ShowName, Side, FiguresY, Inner, KeyH, showIt, KeyLook.Plain, ButtonVoice.Click, 14);
            open = CasingControls.Key(root, OpenName, Side, FiguresY, Inner, KeyH, openIt, KeyLook.Primary, ButtonVoice.Click, 14);
            root.gameObject.SetActive(false);
        }

        /// <summary>The place (layout pixels from the top left of the glass) is on the card.</summary>
        public bool Covers(Vector2 at) => Shown && at.x >= left && at.x <= left + Width && at.y <= floor && at.y >= floor - root.sizeDelta.y;

        public void Hide()
        {
            shownThing = int.MinValue;
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        /// <summary>True when this thing is not on the card yet, or not with the numbers of the last refresh.</summary>
        private bool Changed(int thing)
        {
            int status = mining.LogisticsStatus.Revision;
            if (thing == shownThing && status == shownStatus && shownLanguage == Localization.Revision) return false;
            shownThing = thing;
            shownStatus = status;
            shownLanguage = Localization.Revision;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            return true;
        }

        /// <summary><paramref name="share"/> below 0 = no bar, an empty <paramref name="number"/> = none; <paramref name="opens"/>: it has a window.</summary>
        private void Write(string name, string text, Color32 tone, float share, string number, bool opens = false)
        {
            title.text = name;
            state.text = text;
            state.color = tone;
            CasingKit.SetLamp(lamp, tone, false);
            bool measured = share >= 0, tells = measured || !string.IsNullOrEmpty(number);
            if (figures.gameObject.activeSelf != tells) figures.gameObject.SetActive(tells);
            if (bar.gameObject.activeSelf != measured) bar.gameObject.SetActive(measured);
            if (measured)
            {
                bar.Snap(share);
                bar.Shape.color = tone;
            }
            value.text = number;

            float keys = FiguresY + (tells ? FiguresH + CasingKit.Gap : 0), height = keys + KeyH + Bottom, half = (Inner - CasingKit.Gap) * .5f;
            show.SetText(Localization.Text("device.show"));
            open.Show(opens);
            if (opens) open.SetText(Localization.Text("device.openOther"));
            show.Place(Side, keys, opens ? half : Inner);
            open.Place(Side + half + CasingKit.Gap, keys, half);
            if (Mathf.Approximately(root.sizeDelta.y, height)) return;
            root.sizeDelta = new Vector2(Width, height);
            root.anchoredPosition = new Vector2(left, height - floor);
            CasingKit.Slice(plate, CasingArt.Glass);
        }

        /// <summary>A beam line: state and rate against what it could carry.</summary>
        public void ShowLine(int lineId)
        {
            if (!Changed(-1 - lineId)) return;
            var stats = mining.LogisticsStatus;
            var line = mining.Beams ? mining.Beams.FindLine(lineId) : null;
            int index = stats.IndexOf(lineId);
            if (line == null || index < 0) { Hide(); return; }
            ref readonly var facts = ref stats.Facts(index);
            var lineState = stats.State(index);
            Write(DeviceLinks.LineName(mining, line), Localization.Text("logistics.state." + (int)lineState), LogisticsScreen.Tone(lineState),
                facts.Capacity > 0 ? facts.Rate / facts.Capacity : 0, Localization.Format("logistics.rate", facts.Rate, facts.Capacity), true);
        }

        /// <summary>A marker, or the group its plate stands for.</summary>
        public void ShowMarker(WorldMapMarkers markers, int index)
        {
            // The size of the group is part of the key: zooming splits it under a resting pointer.
            int group = markers.GroupOf(index);
            if (!Changed(index * 1024 + Mathf.Min(group, 1023))) return;
            if (group > 1)
            {
                int worst = markers.WorstOf(index);
                var member = markers.TargetOf(worst);
                if (markers.KindOf(worst) == MapMarkerKind.Site && markers.KindOf(index) == MapMarkerKind.Site)
                {
                    // Only ruins lie under this plate (they are collected last): how far their city is.
                    Write(Localization.Format("site.mapGroup", group), SiteText.CityState(mining.Digs, markers.NumberOf(index)), CasingKit.Dim, -1, string.Empty);
                    return;
                }
                Write(Localization.Format("map.group", group), member.Kind != DeviceKind.None
                    ? DeviceText.Name(mining, member) + ": " + DeviceText.Status(mining.DeviceStatus(member)) : Localization.Text("map.groupHint"),
                    markers.ToneOf(worst), -1, string.Empty, member.Kind != DeviceKind.None);
                return;
            }
            switch (markers.KindOf(index))
            {
                case MapMarkerKind.Building:
                case MapMarkerKind.Robot:
                    ShowDevice(markers.TargetOf(index));
                    break;
                case MapMarkerKind.Elevator:
                    Write(Localization.Text("map.elevator"), Localization.Text("map.elevatorState"), CasingKit.Dim, -1,
                        Localization.Format("field.rate", Localization.Number(Mathf.RoundToInt(mining.LogisticsStatus.Totals.Orbit))));
                    break;
                case MapMarkerKind.Vehicle:
                {
                    var kind = (global::PlanetHarvest.Vehicles.VehicleKind)markers.NumberOf(index);
                    var bay = mining.Vehicles;
                    var hold = bay.Cargo(kind);
                    int rider = bay.Rider(kind);
                    Write(global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind).Name,
                        rider >= 0 && mining.Crew != null ? Localization.Format("map.driven", mining.Crew.NameOf(rider)) : Localization.Text("map.parked"),
                        CasingKit.Dim, hold != null ? Share(hold.Amount, hold.Capacity) : -1, hold != null ? Volume(hold.Amount) : string.Empty);
                    break;
                }
                case MapMarkerKind.Site:
                {
                    int site = markers.NumberOf(index);
                    bool done = mining.Digs.IsDone(site), known = mining.Digs.IsKnown(site);
                    float share = mining.Digs.Progress(site);
                    Write(SiteText.Name(mining.Digs, site), Localization.Text(done ? "site.done" : "site.open") + "\n" + SiteText.CityState(mining.Digs, site),
                        done ? CasingKit.LampOk : CasingKit.Dim, known ? share : -1,
                        known ? Localization.Format("site.percent", Mathf.FloorToInt(share * 100)) : string.Empty);
                    break;
                }
                case MapMarkerKind.Find:
                {
                    string model = mining.Finds.PlaceOf(markers.NumberOf(index)).Model;
                    Write(FindText.Name(model), FindText.About(model), CasingKit.Readout, -1, string.Empty);
                    break;
                }
                case MapMarkerKind.Mate:
                    Write(mining.Crew.NameOf(markers.NumberOf(index)), Localization.Text("map.mate"), CasingKit.Dim, -1, string.Empty);
                    break;
                default:
                    Write(Localization.Text("map.self"), Localization.Text("map.selfState"), CasingKit.Dim, -1, string.Empty);
                    break;
            }
        }

        private void ShowDevice(in DeviceTarget target)
        {
            if (!mining.DeviceExists(target)) { Hide(); return; }
            var status = mining.DeviceStatus(target);
            float share = -1;
            string number = string.Empty;
            if (target.Kind == DeviceKind.Building)
            {
                var hint = mining.Buildings.Hint(target.Id);
                if (hint.IsPump) number = Localization.Format("field.rate", status.Tone == SheetTone.Good ? hint.PumpRate : 0f);
                else if (hint.Capacity > 0)
                {
                    share = Share(hint.Stored, hint.Capacity);
                    number = Volume(hint.Stored);
                }
            }
            else
            {
                var hopper = mining.FleetOf(target.Fleet).Robot(mining.RobotIndex(target)).Hopper;
                share = Share(hopper.Amount, hopper.Capacity);
                number = Volume(hopper.Amount);
            }
            Write(DeviceText.Name(mining, target), DeviceText.Status(status), DeviceText.Tone(status.Tone), share, number, true);
        }

        private static float Share(long amount, long capacity) => capacity > 0 ? Mathf.Clamp01((float)((double)amount / capacity)) : 0;
        private static string Volume(long amount) => Localization.Format("field.volume", amount / HarvestInventory.CubicMetre);
    }
}
