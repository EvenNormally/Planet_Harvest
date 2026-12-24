using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The one info card of the world map, in the lower left corner of the globe's picture: name, state sentence and,
    /// where there is one, a fill bar or a rate of the marker or beam line under the pointer. Written only when the thing
    /// or its numbers changed.
    /// </summary>
    public sealed class WorldMapCard
    {
        public const string ObjectName = "Kartenauskunft";
        public const float Width = 304, Height = 92;

        private readonly EarthMining mining;
        private readonly RectTransform root;
        private readonly TextMeshProUGUI title, state, value;
        private readonly Glide bar;
        private int shownThing = int.MinValue, shownStatus, shownLanguage;

        public bool Shown => root.gameObject.activeSelf;
        public string Title => title.text;

        public WorldMapCard(EarthMining owner, RectTransform parent, float x, float y)
        {
            mining = owner;
            var plate = UiKit.Box(parent, x, y, Width, Height, UiKit.Ink);
            plate.name = ObjectName;
            UiKit.Round(plate, 18);
            root = plate.rectTransform;
            title = UiKit.Label(root, UiKit.Font, 14, 8, Width - 28, 20, 15, UiKit.Paper, TextRole.Value, true);
            title.name = "Name";
            state = UiKit.Label(root, UiKit.Font, 14, 28, Width - 28, 34, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            state.name = "Zustand";
            bar = UiGauges.Segments(root, "Anzeige", 14, 72, 150, 6, 16, UiKit.Orange);
            value = UiKit.Label(root, UiKit.Font, 172, 65, Width - 172 - 14, 20, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            value.name = "Wert";
            root.gameObject.SetActive(false);
        }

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

        private void Write(string name, string text, Color32 tone, float share, string number)
        {
            title.text = name;
            state.text = text;
            state.color = tone;
            bar.gameObject.SetActive(share >= 0);
            if (share >= 0)
            {
                bar.Snap(share);
                bar.Shape.color = tone;
            }
            value.text = number;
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
                facts.Capacity > 0 ? facts.Rate / facts.Capacity : 0, Localization.Format("logistics.rate", facts.Rate, facts.Capacity));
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
                    Write(Localization.Format("site.mapGroup", group), SiteText.CityState(mining.Digs, markers.NumberOf(index)), UiKit.Muted, -1, string.Empty);
                    return;
                }
                Write(Localization.Format("map.group", group), member.Kind != DeviceKind.None
                    ? DeviceText.Name(mining, member) + ": " + DeviceText.Status(mining.DeviceStatus(member)) : Localization.Text("map.groupHint"),
                    markers.ToneOf(worst), -1, string.Empty);
                return;
            }
            switch (markers.KindOf(index))
            {
                case MapMarkerKind.Building:
                case MapMarkerKind.Robot:
                    ShowDevice(markers.TargetOf(index));
                    break;
                case MapMarkerKind.Elevator:
                    Write(Localization.Text("map.elevator"), Localization.Text("map.elevatorState"), UiKit.Muted, -1,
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
                        UiKit.Muted, hold != null ? Share(hold.Amount, hold.Capacity) : -1, hold != null ? Volume(hold.Amount) : string.Empty);
                    break;
                }
                case MapMarkerKind.Site:
                {
                    int site = markers.NumberOf(index);
                    bool done = mining.Digs.IsDone(site), known = mining.Digs.IsKnown(site);
                    float share = mining.Digs.Progress(site);
                    Write(SiteText.Name(mining.Digs, site), Localization.Text(done ? "site.done" : "site.open") + "\n" + SiteText.CityState(mining.Digs, site),
                        done ? UiKit.Mint : UiKit.Muted, known ? share : -1,
                        known ? Localization.Format("site.percent", Mathf.FloorToInt(share * 100)) : string.Empty);
                    break;
                }
                case MapMarkerKind.Find:
                {
                    string model = mining.Finds.PlaceOf(markers.NumberOf(index)).Model;
                    Write(FindText.Name(model), FindText.About(model), UiKit.Cyan, -1, string.Empty);
                    break;
                }
                case MapMarkerKind.Mate:
                    Write(mining.Crew.NameOf(markers.NumberOf(index)), Localization.Text("map.mate"), UiKit.Muted, -1, string.Empty);
                    break;
                default:
                    Write(Localization.Text("map.self"), Localization.Text("map.selfState"), UiKit.Muted, -1, string.Empty);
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
            Write(DeviceText.Name(mining, target), DeviceText.Status(status), DeviceText.Tone(status.Tone), share, number);
        }

        private static float Share(long amount, long capacity) => capacity > 0 ? Mathf.Clamp01((float)((double)amount / capacity)) : 0;
        private static string Volume(long amount) => Localization.Format("field.volume", amount / HarvestInventory.CubicMetre);
    }
}
