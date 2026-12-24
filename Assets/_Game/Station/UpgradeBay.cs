using PlanetHarvest.Art;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The upgrade room at work: after a purchase the two ceiling arms come down to the turntable, weld with sparks and
    /// light while the piece turns, a scan frame runs over it, and a beam licence ends in a test beam across the room
    /// that is wider for every stage (ENTSCHEIDUNGEN.md #499). Only a picture: what was bought is booked before it starts.
    /// The motion is <see cref="UpgradeBayRules"/>, the joints and places come from <see cref="StationLayout"/>;
    /// nothing is allocated while it runs.
    /// </summary>
    public sealed class UpgradeBay : MonoBehaviour
    {
        private StationLayout layout;
        private Transform station;
        private AssemblyEffects effects;
        private AssemblyEffects.Pool welds, flashes, bars, beams;
        private Transform piece, scan;
        private Renderer pieceLight;
        private MaterialPropertyBlock block;
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private StationDesk desk;
        private int level;
        private float since = -1, length = 1;

        /// <summary>True while a fitting is shown.</summary>
        public bool Running => since >= 0;
        /// <summary>Share of the running fitting (0 … 1), 0 at rest.</summary>
        public float Progress => Running ? Mathf.Clamp01(since / length) : 0;
        /// <summary>Fittings shown so far (tests).</summary>
        public int Runs { get; private set; }
        public StationDesk LastDesk => desk;

        public void Build(Transform stationRoot, StationLayout places, Material finish)
        {
            station = stationRoot;
            layout = places;
            block = new MaterialPropertyBlock();
            effects = new AssemblyEffects(transform, finish);
            welds = effects.Beams(transform, effects.Weld, 2);
            beams = effects.Beams(transform, effects.Tow, 1);
            flashes = effects.Flashes(transform, 2);
            // The scan frame lies in the plane of the turntable, whatever way the station looks.
            scan = new GameObject("Abtastrahmen").transform;
            scan.SetParent(station, false);
            scan.SetLocalPositionAndRotation(layout.Turntable.position, Quaternion.identity);
            bars = effects.Bars(scan);
            // The piece on the turntable: a plain core that lights up while it is worked on.
            piece = new GameObject("Werkstück").transform;
            piece.SetParent(layout.TurntableTop ? layout.TurntableTop : transform, false);
            if (!layout.TurntableTop) piece.SetLocalPositionAndRotation(layout.Turntable.position, layout.Turntable.rotation);
            else piece.position = station.TransformPoint(layout.Turntable.position);
            var core = FieldProps.Part(piece, "Kern", PrimitiveType.Cylinder, Vector3.up * .55f, new Vector3(.7f, .32f, .7f), new Color(.86f, .88f, .9f), finish);
            pieceLight = FieldProps.Part(piece, "Band", PrimitiveType.Cylinder, Vector3.up * .55f, new Vector3(.74f, .06f, .74f),
                new Color(.3f, .9f, .75f), effects.Light).GetComponent<Renderer>();
            core.transform.localRotation = Quaternion.identity;
            piece.gameObject.SetActive(false);
            Rest();
        }

        /// <summary>Starts the fitting of a purchase at <paramref name="at"/>; <paramref name="stage"/> = the stage bought.</summary>
        public void Play(StationDesk at, int stage)
        {
            if (layout == null) return;
            desk = at;
            level = Mathf.Clamp(stage, 0, UpgradeBayRules.HighestLevel);
            length = UpgradeBayRules.Duration(at, level);
            since = 0;
            Runs++;
            piece.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (since < 0) return;
            since += Time.deltaTime;
            float t = Mathf.Clamp01(since / length);
            Drive(t);
            if (since < length) return;
            since = -1;
            Rest();
        }

        private void Rest()
        {
            Drive(0);
            welds?.Close();
            beams?.Close();
            flashes?.Close();
            bars?.Close();
            if (piece) piece.gameObject.SetActive(false);
        }

        private static void Turn(Transform joint, Vector3 axis, float degrees)
        {
            if (joint) joint.localRotation = Quaternion.AngleAxis(degrees, axis);
        }

        private void Arm(StationArm arm, int side, float t)
        {
            UpgradeBayRules.Arm(side, t, out float turn, out float shoulder, out float elbow, out float wrist, out float head);
            Turn(arm.Base, Vector3.up, turn);
            Turn(arm.Shoulder, Vector3.right, shoulder);
            Turn(arm.Elbow, Vector3.right, elbow);
            Turn(arm.Wrist, Vector3.right, wrist);
            Turn(arm.Head, Vector3.up, head);
        }

        private void Drive(float t)
        {
            if (layout == null || !station) return;
            bool beamTest = desk == StationDesk.Beam;
            float power = UpgradeBayRules.Power(level);
            Arm(layout.ArmA, 1, t);
            Arm(layout.ArmB, -1, t);
            Turn(layout.TurntableTop, Vector3.up, UpgradeBayRules.Table(t, level));
            Turn(layout.BeamEmitter, Vector3.right, beamTest ? UpgradeBayRules.Emitter(t) : 0);
            if (!Running) return;
            Vector3 up = station.up;
            Vector3 centre = station.TransformPoint(layout.Turntable.position) + up * .55f;
            welds.Close();
            flashes.Close();
            bars.Close();
            beams.Close();
            if (UpgradeBayRules.Welding(t))
            {
                var eye = Camera.main;
                Weld(layout.ArmA, centre, up, power, eye);
                Weld(layout.ArmB, centre, up, power, eye);
            }
            // Scan frame over the piece: once up and down per run.
            float lift = Mathf.PingPong(t * 2, 1);
            AssemblyEffects.Frame(bars, Vector3.up * (.3f + lift * .6f), new Vector2(.62f, .62f), .03f + .02f * power);
            if (pieceLight)
            {
                pieceLight.GetPropertyBlock(block);
                block.SetColor(TintId, Color.Lerp(new Color(.3f, .9f, .75f), new Color(1f, .75f, .35f), UpgradeBayRules.Reach(t)) * (1 + power));
                pieceLight.SetPropertyBlock(block);
            }
            if (beamTest && UpgradeBayRules.BeamOn(t))
                AssemblyEffects.Span(beams, station.TransformPoint(layout.BeamFrom.position), station.TransformPoint(layout.BeamTo.position),
                    UpgradeBayRules.BeamWidth(level));
        }

        private void Weld(StationArm arm, Vector3 centre, Vector3 up, float power, Camera eye)
        {
            if (!arm.Head) return;
            Vector3 tip = arm.Head.position;
            Vector3 seam = centre + (tip - centre).normalized * .34f;
            AssemblyEffects.Span(welds, tip, seam, .035f + .03f * power);
            if (eye) AssemblyEffects.Flare(flashes, eye, seam, .35f + .5f * power);
            effects.Sparks(seam, (tip - centre).normalized, up, Time.deltaTime * (40 + 110 * power), .7f + .5f * power);
        }

        private void OnDestroy() => effects?.Dispose();
    }
}
