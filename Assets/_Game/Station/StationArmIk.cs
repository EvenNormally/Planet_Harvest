using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>Turns of the five joints of a ceiling arm (degrees, about the axes of the model: base and head y, the others x).</summary>
    public struct StationArmPose
    {
        public float Base, Shoulder, Elbow, Wrist, Head;
        /// <summary>The tip stands on the wanted place with every joint inside its range.</summary>
        public bool Reached;

        public static StationArmPose Blend(in StationArmPose a, in StationArmPose b, float share) => new StationArmPose
        {
            Base = Mathf.Lerp(a.Base, b.Base, share), Shoulder = Mathf.Lerp(a.Shoulder, b.Shoulder, share), Elbow = Mathf.Lerp(a.Elbow, b.Elbow, share),
            Wrist = Mathf.Lerp(a.Wrist, b.Wrist, share), Head = StationArmIk.Between(a.Head, b.Head, share), Reached = a.Reached && b.Reached
        };
    }

    /// <summary>A place for the tip of a tool, on the side of the turntable the arm hangs on.</summary>
    public struct StationArmPlace
    {
        /// <summary>Metres from the axis of the turntable, height in the frame of the station, and lean of the tool from "straight down" (degrees).</summary>
        public float Distance, Height, Pitch;

        public StationArmPlace(float distance, float height, float pitch)
        {
            Distance = distance;
            Height = height;
            Pitch = pitch;
        }

        /// <summary>
        /// On the way from one place to another (0 … 1, eased). Outwards the distance changes first and the height last, inwards the
        /// other way round: the tip goes round a piece that is wider above.
        /// </summary>
        public static StationArmPlace Travel(in StationArmPlace from, in StationArmPlace to, float share)
        {
            bool outwards = to.Distance > from.Distance;
            float first = RobotIk.Ease(0, .7f, share), last = RobotIk.Ease(.3f, 1, share);
            return new StationArmPlace(Mathf.Lerp(from.Distance, to.Distance, outwards ? first : last),
                Mathf.Lerp(from.Height, to.Height, outwards ? last : first), Mathf.Lerp(from.Pitch, to.Pitch, RobotIk.Ease(0, 1, share)));
        }
    }

    /// <summary>
    /// Inverse kinematics of a ceiling arm of the upgrade room (pure), measured once from the rest pose of the model: base about y,
    /// shoulder, elbow and wrist about x, and a head whose tools lean out of its axis. The base turns the plane of the arm through
    /// the axis of the turntable; in it two bones and the wrist put the tip on a place with a chosen lean. The ranges are those of
    /// <c>Tools/Blender/station/st_contract.json</c>; <c>station_motion.py</c> poses the kit's checks by the same rules: who changes
    /// one side changes the other.
    /// </summary>
    public sealed class StationArmIk
    {
        /// <summary>Ranges of the joints (degrees) of arm A; for the arm opposite shoulder, elbow and wrist count the other way round.</summary>
        public const float BaseMost = 100, ShoulderMost = 100, ElbowMost = 125, WristLeast = -12, WristMost = 80;
        /// <summary>Metres below the head where a model without tips ends.</summary>
        private const float StubLength = .34f;

        private readonly Vector3 axis, turn, shoulder, elbow, wrist, head;
        private readonly Vector3[] tips;
        private readonly float side, away, reachIn, upper, fore, upperRest, foreRest, shoulderAt;
        // By tool: the tip from the wrist (towards the table, up) with the tool turned to the table, its lean, the turn of the head.
        private readonly float[] tipIn, tipUp, lean, headTurn;

        /// <summary>Direction the arm hangs in, seen from the axis of the turntable (degrees, 0 = +z, 90 = +x of the station).</summary>
        public float Bearing { get; }
        /// <summary>Turn of the base that brings the plane of the arm through the axis of the turntable.</summary>
        public float Toward { get; }
        public int Tools => tips.Length;

        /// <summary>
        /// All points station-local, at rest. <paramref name="points"/> = the way each tool points in; without
        /// <paramref name="tips"/> a point straight below the head stands in.
        /// </summary>
        public StationArmIk(Vector3 table, Vector3 turn, Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 head, Vector3[] tips = null, Vector3[] points = null)
        {
            axis = table;
            this.turn = turn;
            this.shoulder = shoulder;
            this.elbow = elbow;
            this.wrist = wrist;
            this.head = head;
            Vector3 inwards = RobotIk.Level(wrist - elbow, Vector3.up), toTable = table - turn;
            if (inwards == Vector3.zero) inwards = Vector3.forward;
            toTable.y = 0;
            // A positive turn about x lifts what points inwards, or lowers it (the arm opposite).
            side = Vector3.Dot(Vector3.Cross(Vector3.right, inwards), Vector3.up) < 0 ? -1 : 1;
            away = toTable.magnitude;
            Toward = RobotIk.Angle(inwards, toTable, Vector3.up);
            Bearing = Mathf.Atan2(-toTable.x, -toTable.z) * Mathf.Rad2Deg;
            shoulderAt = shoulder.y;
            reachIn = Vector3.Dot(shoulder - turn, inwards);
            Vector3 a = elbow - shoulder, b = wrist - elbow;
            float ax = Vector3.Dot(a, inwards), bx = Vector3.Dot(b, inwards);
            upper = Mathf.Max(.01f, Mathf.Sqrt(ax * ax + a.y * a.y));
            fore = Mathf.Max(.01f, Mathf.Sqrt(bx * bx + b.y * b.y));
            upperRest = Mathf.Atan2(a.y, ax) * Mathf.Rad2Deg;
            foreRest = Mathf.Atan2(b.y, bx) * Mathf.Rad2Deg;

            bool known = tips != null && tips.Length > 0 && points != null && points.Length == tips.Length;
            this.tips = known ? (Vector3[])tips.Clone() : new[] { head + Vector3.down * StubLength };
            int count = this.tips.Length;
            tipIn = new float[count];
            tipUp = new float[count];
            lean = new float[count];
            headTurn = new float[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 arm = this.tips[i] - head, flat = new Vector3(arm.x, 0, arm.z);
                tipIn[i] = Vector3.Dot(head - wrist, inwards) + flat.magnitude;
                tipUp[i] = this.tips[i].y - wrist.y;
                if (flat.sqrMagnitude > 1e-6f) headTurn[i] = RobotIk.Angle(flat, inwards, Vector3.up);
                if (!known) continue;
                Vector3 point = points[i];
                lean[i] = Mathf.Atan2(new Vector2(point.x, point.z).magnitude, -point.y) * Mathf.Rad2Deg;
            }
        }

        /// <summary>The arm of a model, measured while it rests; null without its joints.</summary>
        public static StationArmIk Of(StationArm arm, Transform station, Vector3 table)
        {
            if (arm == null || !arm.Complete) return null;
            int count = 0;
            while (count < arm.Tips.Length && arm.Tips[count]) count++;
            var tips = new Vector3[count];
            var points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                tips[i] = station.InverseTransformPoint(arm.Tips[i].position);
                points[i] = station.InverseTransformDirection(-arm.Tips[i].up);
            }
            return new StationArmIk(table, station.InverseTransformPoint(arm.Base.position), station.InverseTransformPoint(arm.Shoulder.position),
                station.InverseTransformPoint(arm.Elbow.position), station.InverseTransformPoint(arm.Wrist.position),
                station.InverseTransformPoint(arm.Head.position), tips, points);
        }

        /// <summary>Between two turns the shorter way round, −180 … 180.</summary>
        public static float Between(float from, float to, float share) => RobotIk.Wrap(from + RobotIk.Wrap(to - from) * share);

        /// <summary>Turn of the head that brings a tool to the side of the table.</summary>
        public float HeadTurn(int tool) => headTurn[Index(tool)];

        private int Index(int tool) => tool >= 0 && tool < tips.Length ? tool : 0;

        /// <summary>
        /// Turns that put the tip of <paramref name="tool"/> on a place. Out of reach the joints stop at their ranges: the pose stays
        /// next to the place and <see cref="StationArmPose.Reached"/> is false.
        /// </summary>
        public StationArmPose Solve(in StationArmPlace place, int tool)
        {
            int i = Index(tool);
            // The whole head leans by what the tool does not lean by itself.
            float tilt = place.Pitch - lean[i], c = Mathf.Cos(tilt * Mathf.Deg2Rad), s = Mathf.Sin(tilt * Mathf.Deg2Rad);
            float x = away - place.Distance - reachIn - (tipIn[i] * c - tipUp[i] * s);
            float y = place.Height - shoulderAt - (tipIn[i] * s + tipUp[i] * c);
            // Mirrored, so that the elbow hangs below the line from the shoulder to the wrist, as it does at rest.
            bool inside = RobotIk.TwoBone(x, -y, upper, fore, out float first, out float second);
            float a = RobotIk.Wrap(-first - upperRest), b = RobotIk.Wrap(-second - foreRest) - a;
            var pose = new StationArmPose { Base = Mathf.Clamp(Toward, -BaseMost, BaseMost), Head = headTurn[i] };
            float heldA = Mathf.Clamp(a, 0, ShoulderMost), heldB = Mathf.Clamp(b, -ElbowMost, 0), w = tilt - heldA - heldB, heldW = Mathf.Clamp(w, WristLeast, WristMost);
            pose.Reached = inside && Mathf.Abs(a - heldA) < .01f && Mathf.Abs(b - heldB) < .01f && Mathf.Abs(w - heldW) < .01f && Mathf.Abs(Toward) <= BaseMost;
            pose.Shoulder = heldA * side;
            pose.Elbow = heldB * side;
            pose.Wrist = heldW * side;
            return pose;
        }

        /// <summary>
        /// A pose part of the way from rest (0 … 1): the base sets off first, then shoulder and elbow, the wrist arrives last. Taken
        /// backwards the wrist leaves the piece first and the base turns home last.
        /// </summary>
        public static StationArmPose OnTheWay(in StationArmPose pose, float share) => new StationArmPose
        {
            Base = pose.Base * RobotIk.Ease(0, .55f, share), Shoulder = pose.Shoulder * RobotIk.Ease(.12f, .80f, share),
            Elbow = pose.Elbow * RobotIk.Ease(.22f, .95f, share), Wrist = pose.Wrist * RobotIk.Ease(.45f, 1, share), Head = pose.Head, Reached = pose.Reached
        };

        /// <summary>The elbow gives by some degrees and stays inside its range (settling of the arm).</summary>
        public StationArmPose Give(StationArmPose pose, float degrees)
        {
            pose.Elbow = side * Mathf.Clamp(pose.Elbow * side + degrees, -ElbowMost, 0);
            return pose;
        }

        /// <summary>Tip of a tool in a pose, station-local: joint by joint, as the model turns.</summary>
        public Vector3 Tip(in StationArmPose pose, int tool)
        {
            Quaternion q = RobotIk.Turn(pose.Base, Vector3.up);
            Vector3 at = turn + q * (shoulder - turn);
            q *= RobotIk.Turn(pose.Shoulder, Vector3.right);
            at += q * (elbow - shoulder);
            q *= RobotIk.Turn(pose.Elbow, Vector3.right);
            at += q * (wrist - elbow);
            q *= RobotIk.Turn(pose.Wrist, Vector3.right);
            at += q * (head - wrist);
            q *= RobotIk.Turn(pose.Head, Vector3.up);
            return at + q * (tips[Index(tool)] - head);
        }

        /// <summary>Metres of a station-local point from the axis of the turntable.</summary>
        public float FromAxis(Vector3 point) => new Vector2(point.x - axis.x, point.z - axis.z).magnitude;
    }
}
