using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The way mark of the tutorial: where the open step sends the player (<see cref="Tutorial.Goal"/>), shown as a sign
    /// in the world above the place itself (<see cref="WorldLabel"/>, growing with the distance so it stays readable) and,
    /// on the planet, as a marker in the compass strip at the same bearing (the strip mapping of <see cref="CompassMath"/>,
    /// as the survey mark uses it). Every place comes from the models: the intake, the firing console and the teleporter
    /// from the cannon, the desks and the pad from the station. Without an open step, with the hints off, near the goal
    /// or in another place than the player nothing shows. Only display, no state.
    /// </summary>
    public sealed class TutorialMarker : MonoBehaviour
    {
        /// <summary>Scene object names (test contract): the sign at the goal and the compass marker.</summary>
        public const string SignName = "Wegmarke", CompassName = "Kompassweg";
        /// <summary>Closer than this the goal is in plain sight: the sign steps back (metres).</summary>
        public const float NearMetres = 3.5f;
        /// <summary>
        /// The sign hangs this far above its place (plus its own half height). Its size follows the distance of the eye, so
        /// the writing stays about as tall as a HUD value: scale per metre, held between the smallest and the largest size.
        /// </summary>
        public const float SignHeight = 2.4f, SizePerMetre = 1 / 20f, SmallestSize = .4f, LargestSize = 4;
        private const float MarkerY = 18, CompassMargin = 12;

        private EarthMining mining;
        private EarthHud hud;
        private RectTransform compass, marker;
        private TextMeshPro sign;
        private ShippingTerminal terminal;
        private float halfWidth;
        private TutorialGoal shownGoal;
        private int shownDistance = int.MinValue, shownLanguage = -1;

        /// <summary>The goal marked now (None while nothing shows) and its world position.</summary>
        public TutorialGoal Shown { get; private set; }
        public Vector3 GoalWorld { get; private set; }

        public void Initialize(EarthMining owner, RectTransform compassStrip, float compassHalfWidth)
        {
            mining = owner;
            hud = GetComponent<EarthHud>();
            compass = compassStrip;
            halfWidth = compassHalfWidth;

            sign = WorldLabel.Create(null, SignName, Vector3.zero, new Vector2(3.2f, .8f), TextAlignmentOptions.Center);
            WorldLabel.Accent(sign, UiKit.Selection);
            sign.gameObject.SetActive(false);

            marker = (RectTransform)new GameObject(CompassName, typeof(RectTransform)).transform;
            marker.SetParent(compass, false);
            marker.anchorMin = marker.anchorMax = new Vector2(0, 1);
            marker.pivot = new Vector2(.5f, 1);
            marker.sizeDelta = new Vector2(12, 12);
            Diamond("Fassung", 13).color = UiKit.InkLine;
            Diamond("Marke", 8).color = UiKit.Selection;
            marker.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (sign) Destroy(sign.gameObject);
        }

        private Image Diamond(string name, float size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(marker, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.Euler(0, 0, 45);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private void Hide()
        {
            Shown = TutorialGoal.None;
            if (sign.gameObject.activeSelf) sign.gameObject.SetActive(false);
            if (marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
        }

        /// <summary>World position of a goal; false while its model part is missing or it lies where the player is not.</summary>
        public bool TryPlace(TutorialGoal goal, out Vector3 world)
        {
            world = default;
            bool aboard = mining.Location == CrewLocation.Station;
            var elevator = mining.Elevator;
            switch (goal)
            {
                case TutorialGoal.Intake:
                    world = elevator.IntakePoint;
                    return !aboard;
                case TutorialGoal.Console:
                    if (aboard || elevator.Rig == null || !elevator.Rig.FireConsole) return false;
                    world = elevator.Rig.FireConsole.position;
                    return true;
                case TutorialGoal.Terminal:
                    if (!terminal) terminal = elevator.GetComponentInChildren<ShippingTerminal>();
                    if (aboard || !terminal) return false;
                    var body = terminal.GetComponent<Collider>();
                    world = body ? body.bounds.center : terminal.transform.position;
                    return true;
                case TutorialGoal.Teleporter:
                    if (aboard || !mining.BasePad) return false;
                    world = mining.BasePad.transform.position;
                    return true;
                case TutorialGoal.ToolDesk:
                case TutorialGoal.PackDesk:
                    if (!aboard || !mining.Hub) return false;
                    world = mining.Hub.ToWorld(mining.Hub.Layout.Desks[(int)(goal == TutorialGoal.ToolDesk ? StationDesk.ToolStages : StationDesk.Pack)].position);
                    return true;
                case TutorialGoal.StationPad:
                    if (!aboard || !mining.Hub || !mining.Hub.Pad) return false;
                    world = mining.Hub.Pad.transform.position;
                    return true;
                case TutorialGoal.Cupola:
                    if (!aboard || !mining.Hub) return false;
                    // Right above the plate over its door: that can be seen from the other rooms.
                    world = mining.Hub.ToWorld(mining.Hub.Layout.Signs[CupolaSign].position + Vector3.down * (SignHeight - .15f));
                    return true;
                default: return false;
            }
        }

        private static readonly int CupolaSign = System.Array.FindIndex(StationLayout.SignNames, s => s.key == "station.room.cupola");

        private static string NameKey(TutorialGoal goal)
        {
            switch (goal)
            {
                case TutorialGoal.Intake: return "guide.spot.intake";
                case TutorialGoal.Console: return "guide.spot.console";
                case TutorialGoal.Terminal: return "guide.spot.terminal";
                case TutorialGoal.ToolDesk: return "bank.toolStages";
                case TutorialGoal.PackDesk: return "bank.pack";
                case TutorialGoal.Cupola: return "tutorial.mark.cupola";
                default: return "tutorial.mark.teleporter";
            }
        }

        private void LateUpdate()
        {
            if (!mining || mining.Elevator == null || !hud || hud.TutorialGuide == null) { if (sign) Hide(); return; }
            var guide = hud.TutorialGuide;
            var view = Camera.main;
            var goal = guide.HasStep && guide.Tips && !mining.FinaleWaitsForElevator && mining.Menu == FieldMenu.Closed
                ? Tutorial.Goal(guide.Step, guide.State) : TutorialGoal.None;
            // The cupola is still shut: worth the way also for somebody whose tutorial has no step for it any more.
            if (goal == TutorialGoal.None && guide.Tips && mining.Menu == FieldMenu.Closed && mining.Hub && mining.Hub.Reveal && mining.Hub.Reveal.Waiting)
                goal = TutorialGoal.Cupola;
            if (goal == TutorialGoal.None || !view || !TryPlace(goal, out Vector3 world)) { Hide(); return; }
            float metres = Vector3.Distance(mining.transform.position, world);
            if (metres < NearMetres) { Hide(); return; }
            Shown = goal;
            GoalWorld = world;

            // Sign above the place, along the local "up": away from the planet's centre, on the station its own up.
            bool aboard = mining.Location == CrewLocation.Station;
            Vector3 up = aboard && mining.Hub ? mining.Hub.transform.up
                : mining.Planet ? (world - mining.Planet.transform.position).normalized : Vector3.up;
            if (!sign.gameObject.activeSelf) sign.gameObject.SetActive(true);
            float size = Mathf.Clamp(Vector3.Distance(view.transform.position, world) * SizePerMetre, SmallestSize, LargestSize);
            sign.transform.position = world + up * (SignHeight + .5f * size);
            sign.transform.localScale = Vector3.one * size;
            int distance = Mathf.RoundToInt(metres);
            if (goal != shownGoal || distance != shownDistance || shownLanguage != Localization.Revision)
            {
                shownGoal = goal;
                shownDistance = distance;
                shownLanguage = Localization.Revision;
                WorldLabel.Write(sign, Localization.Format("survey.markSurface", Localization.Text(NameKey(goal)), distance));
            }

            // Compass marker on the planet only: the station has no north.
            bool strip = false;
            if (!aboard && mining.Planet)
            {
                var planet = mining.Planet.transform;
                Vector3 eye = view.transform.position, above = (eye - planet.position).normalized;
                Vector3 north = CompassMath.North(above, planet.up, planet.forward);
                if (CompassMath.TryHeading(above, north, view.transform.forward, out float heading))
                {
                    if (!CompassMath.TryBearing(above, north, eye, world, out float bearing)) bearing = heading;
                    float offset = CompassMath.Offset(heading, bearing, halfWidth, CompassMargin, out _);
                    marker.anchoredPosition = new Vector2(halfWidth + offset, -MarkerY);
                    strip = true;
                }
            }
            if (marker.gameObject.activeSelf != strip) marker.gameObject.SetActive(strip);
        }
    }
}
