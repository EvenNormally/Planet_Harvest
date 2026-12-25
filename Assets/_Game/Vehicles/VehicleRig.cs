using System;
using PlanetHarvest.Art;
using Unity.Profiling;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Moving parts of a vehicle (ENTSCHEIDUNGEN.md #248). Everything is read from where the body stands and whether
    /// someone rides it, so host and guests show the same without extra network data: speed, steering, acceleration and
    /// sprint drive the movement table of the type (<see cref="VehicleMotions"/>). Upgrade parts are shown by stage.
    /// Presentation only.
    /// </summary>
    public sealed class VehicleRig
    {
        /// <summary>
        /// Signals of the movement tables (index into the signal array). <see cref="WayL"/> and <see cref="WayR"/> are no
        /// shares: the signed way of the left and right track since the body was built, in metres of the model (0 for a type
        /// without <see cref="VehicleMotions.Table.TrackGauge"/>), for Scroll, ScrollTurn and Roll.
        /// <see cref="DigTime"/> is no share either: the seconds the type has dug, eased at start and stop (belts, with Scroll).
        /// <see cref="Discharge"/> jumps to 1 when a charged pulse goes off and is gone in a moment, <see cref="Cooldown"/> is the
        /// share left of the pause after it (1 … 0), <see cref="Full"/> tells that the hold takes nothing more.
        /// <see cref="Travel0"/> … <see cref="Travel11"/>: the suspension at the model's stations "Federpunkt&lt;i&gt;"
        /// (<see cref="Suspension.Travel"/>: 1 = pushed in, negative = hanging out).
        /// </summary>
        public const int Always = 0, Ridden = 1, Parked = 2, Speed = 3, Steer = 4, Throttle = 5, Brake = 6, Boost = 7, Dig = 8,
            Walk = 9, Shuffle = 10, Pivot = 11, Gait = 12, Strafe = 13, Charge = 14, Load = 15, Unload = 16, Climb = 17,
            WayL = 18, WayR = 19, DigTime = 20, Discharge = 21, Cooldown = 22, Full = 23,
            Travel0 = 24, Travel1 = 25, Travel2 = 26, Travel3 = 27, Travel4 = 28, Travel5 = 29, Travel6 = 30, Travel7 = 31,
            Travel8 = 32, Travel9 = 33, Travel10 = 34, Travel11 = 35, Count = 36;

        /// <summary>Full steering (degrees per second), full throttle (m/s²), jump that counts as a teleport (metres).</summary>
        public const float FullTurn = 110, FullThrottle = 14, Jump = 6;
        /// <summary>
        /// Walkers. The feet cover one common way: metres ahead, metres aside and the arc of a turn at <see cref="PivotArm"/>
        /// (metres from the centre). <see cref="Walk"/>, <see cref="Shuffle"/> and <see cref="Pivot"/> are the signed shares
        /// of that way (sum of their sizes = <see cref="Gait"/>), so standing feet follow the ground in every mixture.
        /// <see cref="Gait"/> reaches 1 at <see cref="FullGait"/> (m/s) and falls to 0 when the walker stands.
        /// </summary>
        public const float PivotArm = 4.5f, FullGait = .4f;
        /// <summary>Lean into a curve and pitch under throttle (degrees).</summary>
        public const float Lean = 9, Pitch = 5;

        private readonly PartMotion motion;
        private readonly WalkerLegs legs;
        private readonly Transform body, model;
        private readonly Quaternion upright;
        private readonly bool leans;
        /// <summary>Half the distance between the two tracks (model metres), 0 without tracks.</summary>
        private readonly float halfGauge;
        private readonly Transform[] upgrades;
        private readonly int[] stages;
        private readonly float[] signals = new float[Count];
        private Vector3 lastPosition, lastForward;
        private float speed, turn, push, lift, ahead, aside, arc;
        private double wayL, wayR, digTime;
        /// <summary>Digging as shown, eased like the drums and wheels of the table (<see cref="MoveSpec.Ease"/> 4).</summary>
        private float digShown;
        private int shownStage = -1;
        private bool seen;

        /// <summary>
        /// Ground below a point: origin and direction in the world, reach in metres. Set by whoever owns the vehicle;
        /// without it the suspension rides on level ground.
        /// </summary>
        public delegate bool GroundProbe(Vector3 origin, Vector3 down, float reach, out float distance);
        public GroundProbe Probe;
        /// <summary>Probes start this far above a station and reach this far below it (m); a standing vehicle looks again after so many seconds.</summary>
        public const float ProbeUp = 1.2f, ProbeDown = 1.2f, ProbeEvery = .5f;

        /// <summary>What the suspension costs each frame (probes, springs, struts), for the profiler and QA-033.</summary>
        public const string SpringCostName = "PH.Suspension";
        private static readonly ProfilerMarker SpringCost = new ProfilerMarker(SpringCostName);
        private readonly Suspension springs;
        private readonly StrutPairs struts;
        /// <summary>The part that takes the sprung pose: the hull of a walker (its feet stay), otherwise the whole model.</summary>
        private readonly Transform sprung;
        private readonly Vector3 sprungPlace;
        private readonly Quaternion sprungTurn;
        private readonly bool sprungMoved;
        /// <summary>Stations in the frame of the body at rest, and the ground under them (m above rest, NaN = none).</summary>
        private readonly Vector3[] stations;
        private readonly float[] ground;
        private Quaternion lastTurn;
        private float lastRise, lastNod, lastSway, nextProbe;

        /// <summary>The suspension (tests), null for a type without one.</summary>
        public Suspension Springs => springs;
        public int Struts => struts?.Count ?? 0;
        /// <summary>Where the sprung body stands above its chassis now (world): what a camera that rides along adds.</summary>
        public Vector3 SprungLift => springs != null ? body.up * springs.Heave : Vector3.zero;

        /// <summary>Signal now (tests).</summary>
        public float Signal(int index) => signals[index];
        public int Parts => motion.Parts + 3 * Legs;
        /// <summary>Legs that walk with the ground (0 without <see cref="VehicleMotions.Table.Stroke"/>).</summary>
        public int Legs => legs?.Count ?? 0;
        /// <summary>0 = stands on its stand, 1 = hovers (eased): scales the hover height and the bobbing of the body.</summary>
        public float Lift => lift;
        /// <summary>
        /// The body moved on in the last step instead of being set somewhere; then its unsmoothed speed over the ground and
        /// towards the planet (m/s), otherwise both are 0 and say nothing. Read by the sound.
        /// </summary>
        public bool Driven { get; private set; }
        public float Pace { get; private set; }
        public float Sink { get; private set; }
        /// <summary>Claws a walker has set down and where the last one stands (world); 0 for everything on tracks or cushions.</summary>
        public int Steps => legs?.Steps ?? 0;
        public Vector3 StepPlace => legs != null ? model.TransformPoint(legs.LastStep) : body.position;

        private VehicleRig(Transform body, Transform model, VehicleMotions.Table table, SuspensionSpec suspension)
        {
            this.body = body;
            this.model = model;
            upright = model.localRotation;
            leans = table.Leans;
            halfGauge = table.TrackGauge * .5f;
            motion = new PartMotion(model, table.Moves);
            legs = WalkerLegs.Create(model, table.Stroke, table.StepHeight, PivotArm);
            upgrades = new Transform[table.Upgrades.Length];
            stages = new int[table.Upgrades.Length];
            for (int i = 0; i < upgrades.Length; i++)
            {
                upgrades[i] = ModelLibrary.Find(model, table.Upgrades[i].Part);
                stages[i] = table.Upgrades[i].Stage;
            }
            signals[Always] = 1;
            // Read in the rest pose, before anything moves.
            struts = StrutPairs.Create(model);
            if (!suspension.Valid) return;
            var hull = legs != null ? ModelLibrary.Find(model, "Rumpf") : null;
            sprung = hull ? hull : model;
            sprungPlace = sprung.localPosition;
            sprungTurn = sprung.localRotation;
            sprungMoved = motion.Moves(sprung);
            int count = 0;
            if (legs != null) count = Mathf.Min(legs.Count, Suspension.MaxStations);
            else while (count < Suspension.MaxStations && ModelLibrary.Find(model, "Federpunkt" + count)) count++;
            stations = new Vector3[count];
            ground = new float[count];
            for (int i = 0; i < count; i++)
                stations[i] = body.InverseTransformPoint(legs != null ? model.TransformPoint(legs.Claw(i)) : ModelLibrary.Find(model, "Federpunkt" + i).position);
            springs = new Suspension(suspension, stations);
            if (legs != null) legs.GroundAt = GroundUnder;
        }

        /// <summary>Ground under a place of the model (model metres above the model's own ground), for the claws of a walker.</summary>
        private float GroundUnder(Vector3 place)
        {
            float scale = model.lossyScale.y;
            if (Probe == null || scale < 1e-4f) return 0;
            Vector3 up = model.up;
            return Probe(model.TransformPoint(place) + up * ProbeUp, -up, ProbeUp + ProbeDown, out float distance) ? (ProbeUp - distance) / scale : 0;
        }

        /// <summary>The rig of a type, or null when the type has no movement table or the model none of its parts.</summary>
        public static VehicleRig Create(VehicleKind kind, Transform body, Transform model)
        {
            var table = VehicleMotions.Of(kind);
            if (table == null || !body || !model) return null;
            var rig = new VehicleRig(body, model, table, SuspensionSpec.Of(kind));
            return rig.motion.Parts > 0 ? rig : null;
        }

        /// <summary>
        /// Reads the body's movement since the last step. <paramref name="cruise"/> = speed without sprint (m/s),
        /// <paramref name="up"/> = away from the planet. <paramref name="charge"/> = share of a charging pulse,
        /// <paramref name="load"/> = share of the hold in use (0 … 1), <paramref name="climb"/> = sinks or rises (-1 … 1, the
        /// swimming leviathan; 0 for everything that stays on or over the ground). <paramref name="discharge"/>,
        /// <paramref name="cooldown"/> = the moment a pulse goes off and the pause after it (0 … 1, crystal crawler),
        /// <paramref name="full"/> = the hold is full.
        /// </summary>
        public void Step(float seconds, Vector3 up, bool ridden, float cruise, int stage, bool digging = false,
            float charge = 0, float load = 0, bool unloading = false, float climb = 0, float discharge = 0, float cooldown = 0, bool full = false)
        {
            if (!(seconds > 0)) return;
            ShowStage(stage);
            Vector3 position = body.position, forward = body.forward;
            Vector3 moved = position - lastPosition;
            float now = 0, yaw = 0, walked = 0, sidled = 0, along = 0;
            if (seen && moved.sqrMagnitude < Jump * Jump)
            {
                Vector3 way = Vector3.ProjectOnPlane(moved, up), heading = Vector3.ProjectOnPlane(forward, up).normalized;
                now = way.magnitude / seconds;
                walked = Vector3.Dot(way, heading);
                along = Vector3.Dot(moved, forward);
                sidled = Vector3.Dot(way, Vector3.Cross(up, heading));
                yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(lastForward, up), Vector3.ProjectOnPlane(forward, up), up) / seconds;
            }
            else speed = ahead = aside = arc = 0;
            bool driven = seen && moved.sqrMagnitude < Jump * Jump;
            Driven = driven;
            Pace = now;
            Sink = driven ? -Vector3.Dot(moved, up) / seconds : 0;
            seen = true;
            lastPosition = position;
            lastForward = forward;

            float k = 1 - Mathf.Exp(-8 * seconds);
            float before = speed;
            speed = Mathf.Lerp(speed, now, k);
            turn = Mathf.Lerp(turn, Mathf.Clamp(yaw / FullTurn, -1, 1), k);
            push = Mathf.Lerp(push, Mathf.Clamp((speed - before) / seconds / FullThrottle, -1, 1), k);
            ahead = Mathf.Lerp(ahead, walked / seconds, k);
            aside = Mathf.Lerp(aside, sidled / seconds, k);
            float swept = yaw * Mathf.Deg2Rad * PivotArm;
            arc = Mathf.Lerp(arc, swept, k);
            cruise = Mathf.Max(1, cruise);
            signals[Ridden] = ridden ? 1 : 0;
            signals[Parked] = ridden || speed > .5f ? 0 : 1;
            signals[Speed] = Mathf.Clamp01(speed / cruise);
            signals[Steer] = turn;
            signals[Throttle] = Mathf.Max(0, push);
            signals[Brake] = Mathf.Max(0, -push);
            signals[Boost] = Mathf.Clamp01((speed / cruise - 1.15f) / .5f);
            lift = Mathf.MoveTowards(lift, 1 - signals[Parked], seconds * 1.5f);
            signals[Dig] = digging ? 1 : 0;
            digShown = Mathf.Lerp(digShown, signals[Dig], 1 - Mathf.Exp(-4 * seconds));
            digTime += digShown * seconds;
            signals[DigTime] = (float)digTime;
            float feet = Mathf.Abs(ahead) + Mathf.Abs(aside) + Mathf.Abs(arc);
            float share = 1 / Mathf.Max(FullGait, feet);
            signals[Walk] = ahead * share;
            signals[Shuffle] = aside * share;
            signals[Pivot] = arc * share;
            signals[Gait] = feet * share;
            signals[Strafe] = Mathf.Clamp(aside / cruise, -1, 1);
            signals[Charge] = Mathf.Clamp01(charge);
            signals[Load] = Mathf.Clamp01(load);
            signals[Unload] = unloading ? 1 : 0;
            signals[Climb] = Mathf.Clamp(climb, -1, 1);
            signals[Discharge] = Mathf.Clamp01(discharge);
            signals[Cooldown] = Mathf.Clamp01(cooldown);
            signals[Full] = full ? 1 : 0;
            float scale = model.lossyScale.x, gone = scale > 1e-4f ? feet * seconds / scale : 0;
            if (halfGauge > 0 && scale > 1e-4f)
            {
                // Measured along the tracks, also on a slope. A turn to the right (yaw > 0) sends the left track ahead.
                float swing = yaw * seconds * Mathf.Deg2Rad * halfGauge;
                wayL += along / scale + swing;
                wayR += along / scale - swing;
                signals[WayL] = (float)wayL;
                signals[WayR] = (float)wayR;
            }
            if (springs != null)
            {
                SpringCost.Begin();
                Spring(seconds, up, moved, driven, scale);
                SpringCost.End();
            }
            motion.Step(seconds, signals, gone);
            SpringCost.Begin();
            if (springs != null) PoseSprung();
            // Hover machines lean into the curve, dip under braking and rise under throttle; tracked ones stay level.
            else if (leans) model.localRotation = Quaternion.Euler(-Pitch * push, 0, -Lean * turn * signals[Speed]) * upright;
            SpringCost.End();
            legs?.Step(gone, signals[Walk], signals[Shuffle], signals[Pivot], signals[Gait]);
            SpringCost.Begin();
            struts?.Aim();
            SpringCost.End();
        }

        /// <summary>
        /// The suspension one frame on (#526): what the chassis did since the last step jolts the body, the ground under
        /// the stations moves the running gear, and the travel of each station becomes its signal.
        /// </summary>
        private void Spring(float seconds, Vector3 up, Vector3 moved, bool driven, float scale)
        {
            Quaternion now = body.rotation;
            if (!driven)
            {
                springs.Reset();
                lastRise = lastNod = lastSway = 0;
                lastTurn = now;
                nextProbe = 0;
            }
            float rise = driven ? Vector3.Dot(moved, up) / seconds : 0;
            (Quaternion.Inverse(lastTurn) * now).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180) angle -= 360;
            bool turned = driven && !float.IsNaN(axis.x) && !float.IsInfinity(axis.x);
            // Unity turns nose-down about +x and right-side-up about +z.
            float nod = turned ? -axis.x * angle / seconds : 0, sway = turned ? axis.z * angle / seconds : 0;
            float lift = rise - lastRise, nodded = nod - lastNod, swayed = sway - lastSway;
            lastRise = rise; lastNod = nod; lastSway = sway; lastTurn = now;

            if (legs != null)
            {
                // A walker stands on its feet: each claw knows the ground it was set on.
                for (int i = 0; i < ground.Length; i++) ground[i] = legs.Ground(i) * scale;
            }
            else if (Probe != null && ground.Length > 0 && (speed > .05f || Time.time >= nextProbe))
            {
                nextProbe = Time.time + ProbeEvery;
                Vector3 bodyUp = body.up;
                float sum = 0;
                int found = 0;
                for (int i = 0; i < ground.Length; i++)
                {
                    bool hit = Probe(body.TransformPoint(stations[i]) + bodyUp * ProbeUp, -bodyUp, ProbeUp + ProbeDown, out float distance);
                    ground[i] = hit ? ProbeUp - distance : float.NaN;
                    if (hit) { sum += ground[i]; found++; }
                }
                // No ground at all: its colliders are not there (far away) or the machine flies; it rests. A machine
                // that floats holds its height over the ground by itself: only what differs between its cushions is
                // for the suspension.
                if (found == 0) System.Array.Clear(ground, 0, ground.Length);
                else if (leans)
                    for (int i = 0; i < ground.Length; i++) ground[i] -= sum / found;
            }
            springs.Step(seconds, ground, lift, nodded, swayed, push, turn * signals[Speed]);
            for (int i = 0; i < ground.Length; i++) signals[Travel0 + i] = springs.Signal(i, scale);
        }

        /// <summary>
        /// The sprung pose of a model that is sprung as a whole, in the frame of the body: it turns by
        /// <paramref name="tilt"/> about <paramref name="pivot"/> and rises by <paramref name="lift"/>. For parts that are
        /// placed in that frame by other code (the bucket wheel's superstructure).
        /// </summary>
        public bool Sprung(out Vector3 pivot, out Vector3 lift, out Quaternion tilt)
        {
            pivot = sprungPlace;
            lift = Vector3.zero;
            tilt = Quaternion.identity;
            if (springs == null || sprung != model || sprung.parent != body) return false;
            float scale = body.lossyScale.y;
            lift = Vector3.up * (scale > 1e-4f ? springs.Heave / scale : 0);
            tilt = Quaternion.Euler(-springs.Pitch, 0, springs.Roll);
            return true;
        }

        /// <summary>Sets the sprung part over its running gear, on top of what the table did with it this step.</summary>
        private void PoseSprung()
        {
            float scale = sprung.parent ? sprung.parent.lossyScale.y : 1;
            Vector3 lift = Vector3.up * (scale > 1e-4f ? springs.Heave / scale : 0);
            Quaternion tilt = Quaternion.Euler(-springs.Pitch, 0, springs.Roll);
            if (sprungMoved)
            {
                sprung.localPosition += lift;
                sprung.localRotation = tilt * sprung.localRotation;
            }
            else
            {
                sprung.localPosition = sprungPlace + lift;
                sprung.localRotation = tilt * sprungTurn;
            }
        }

        /// <summary>
        /// The parked vehicle at once, exactly as its assembly leaves it: every part in its parked place, what spins at the
        /// angle the test run of an order of <paramref name="seconds"/> ends with (<see cref="AssemblyTest.Signals"/>). The
        /// idle swaying fades in afterwards. The next step reads no speed from the way the body was moved before.
        /// </summary>
        public void Settle(VehicleDig dig, float seconds, int stage, float load = 0)
        {
            ShowStage(stage);
            seen = Driven = false;
            Pace = Sink = 0;
            speed = turn = push = lift = ahead = aside = arc = digShown = 0;
            wayL = wayR = digTime = 0;
            Array.Clear(signals, 0, signals.Length);
            signals[Always] = signals[Parked] = 1;
            signals[Load] = Mathf.Clamp01(load);
            var run = new float[2 * Count];
            AssemblyTest.Signals(1, seconds, run, AssemblyTest.PeakOf(dig));
            var turned = new float[Count];
            Array.Copy(run, Count, turned, 0, Count);
            motion.Settle(signals, turned);
            if (springs != null)
            {
                springs.Reset();
                for (int i = 0; i < ground.Length; i++) { ground[i] = 0; signals[Travel0 + i] = 0; }
                if (!sprungMoved) sprung.SetLocalPositionAndRotation(sprungPlace, sprungTurn);
            }
            legs?.Step(0, 0, 0, 0, 0);
            struts?.Aim();
            if (leans && springs == null) model.localRotation = upright;
        }

        private void ShowStage(int stage)
        {
            if (stage == shownStage) return;
            shownStage = stage;
            for (int i = 0; i < upgrades.Length; i++) if (upgrades[i]) upgrades[i].gameObject.SetActive(stage >= stages[i]);
        }
    }
}
