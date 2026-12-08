using System;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Everything a robot's body does, from the replicated state of its <see cref="MiningRobot"/> alone (pure, host and guest
    /// alike): where it stands, how it gets there, its feet or tracks, the tool on the rock, looks and gestures. The result is
    /// a set of joint angles that <see cref="RobotRig"/> copies to the model. Positions are planet-local metres. No allocation
    /// after construction, every step length including 0 is allowed.
    /// </summary>
    public sealed class RobotMotion
    {
        /// <summary>Value on a critically damped spring.</summary>
        private struct Eased
        {
            public float Value, Speed;

            public float To(float target, float rate, float dt) => Value = RobotIk.Spring(Value, target, ref Speed, rate, dt);

            public void Set(float value)
            {
                Value = value;
                Speed = 0;
            }
        }

        private const float SteepestTilt = 20;
        private const int Gestures = 5;

        private readonly MiningRobot robot;
        private readonly RobotStyle style;
        private readonly RobotMeasure measure;
        private readonly IRobotGround ground;
        private readonly LevelGround level = new LevelGround();
        private readonly RobotDrive drive;
        private readonly RobotGait gait;
        private readonly float[] ends = new float[4];
        private readonly int seed;
        private readonly float phase;

        // order
        private RobotZone zone;
        private int shell = int.MinValue, piece;
        private RobotPlace place;
        private float widthU = 1, widthV = 1, pieceTime, pieceSeconds = 1, pace = 2;
        private Vector3 goal, hold;
        private bool working;

        // ground
        private float groundRadius, wallRadius, climbFor, nextWall, nextGround, nextEnd, blockedFor, nextBlocked, radiusSpeed;
        private int end;
        private bool far = true, started;

        // body
        private float clock, setUp = float.MaxValue;
        private Vector3 lastVelocity, push;
        private Eased rise, pitch, roll, aside, along;
        private float slopeZ, slopeX, crouch;

        // tool
        private float sweep, engaged, nextWork, workRadius, spin;
        private Eased workHeight, slewing, upper, fore, head, drum, blade;

        // small parts
        private Eased lookYaw, lookPitch, hatch;
        private float gazeYaw, gazePitch, nextGaze, fanSpeed, swayX, swayZ, swaySpeedX, swaySpeedZ;
        private float nextGesture, gestureTime = 10, nextHopper, flowing;
        private int gesture, gestures;
        private long hopper;

        /// <summary>Planet-local points taken by something else (elevator platform …); null = all free.</summary>
        public Func<Vector3, bool> Blocked { get; set; }

        // ------------------------------------------------------------------ result

        /// <summary>Point on the ground below the robot and its level heading: pose of the rig's root.</summary>
        public Vector3 Position => drive.Position;
        public Quaternion Heading => drive.Heading;
        public Vector3 Velocity => drive.Velocity;
        public float TurnRate => drive.TurnRate;
        /// <summary>Pose of the body against the root: a point p of the rest pose is now at <c>BodyTurn · p + BodyOffset</c>.</summary>
        public Vector3 BodyOffset { get; private set; }
        public Quaternion BodyTurn { get; private set; } = Quaternion.identity;
        public LegPose[] Legs { get; }
        /// <summary>Turn of every foot against its shin.</summary>
        public Quaternion[] Feet { get; }
        public ArmPose Arm => new ArmPose(slewing.Value, upper.Value, fore.Value, head.Value);
        public float Drum => drum.Value;
        public float Blade => blade.Value;
        /// <summary>Turned angles of tool and fans (degrees, within one round).</summary>
        public float ToolTurn { get; private set; }
        public float FanTurn { get; private set; }
        public float Hatch => hatch.Value * style.Hatch;
        public float LookYaw => lookYaw.Value;
        public float LookPitch => lookPitch.Value;
        public float AntennaX => swayX;
        public float AntennaZ => swayZ;
        /// <summary>Link offset and wheel way (m) of the left and right track.</summary>
        public float ShiftLeft { get; private set; }
        public float ShiftRight { get; private set; }
        public float WayLeft { get; private set; }
        public float WayRight { get; private set; }
        /// <summary>How hard the tool works in the rock, 0 … 1, and the point on the rock (planet-local).</summary>
        public float Contact { get; private set; }
        public Vector3 WorkPoint { get; private set; }
        /// <summary>Pieces done since the robot is shown.</summary>
        public int Pieces { get; private set; }
        /// <summary>Brightness of the status lamp during the set-up, 0 … 1.</summary>
        public float Lamp { get; private set; } = 1;
        public bool SettingUp => setUp < style.SetUp;
        /// <summary>Where the robot wants to stand now.</summary>
        public Vector3 Goal => goal;
        public RobotGait Gait => gait;
        public RobotMeasure Measure => measure;

        public RobotMotion(MiningRobot robot, RobotStyle style, RobotMeasure measure, IRobotGround ground, int seed)
        {
            this.robot = robot;
            this.style = style;
            this.measure = measure;
            this.ground = ground;
            this.seed = seed;
            phase = RobotIk.Hash(seed, 7) * 6.28f;
            clock = RobotIk.Hash(seed, 3) * 50;
            drive = new RobotDrive(style.Accel, style.TurnSpeed, style.TurnAccel);
            Legs = new LegPose[measure.Legs.Length];
            Feet = new Quaternion[Legs.Length];
            var homes = new Vector3[Legs.Length];
            for (int i = 0; i < homes.Length; i++)
            {
                Vector3 ankle = measure.Legs[i].Ankle;
                homes[i] = new Vector3(ankle.x, 0, ankle.z);
                Feet[i] = Quaternion.identity;
            }
            if (homes.Length > 0) gait = new RobotGait(homes, in style.Gait);
            Fold();
            nextGesture = clock + 3 + 5 * RobotIk.Hash(seed, 11);
        }

        private float Rand(int number) => RobotIk.Hash(seed * 31 + number, gestures);

        private void Fold()
        {
            if (!measure.HasArm) return;
            var rest = measure.Arm.Rest;
            slewing.Set(0);
            upper.Set(rest.Upper);
            fore.Set(rest.Fore);
            head.Set(rest.Head);
        }

        // ------------------------------------------------------------------ places

        /// <summary>Starts at the point and facing the player chose and sets itself up there.</summary>
        public void Deploy()
        {
            if (!robot.Placed) return;
            Vector3 stand = robot.Stand;
            if (ground.Find(stand, 1.5f, 8, out Vector3 point, out _)) stand = point;
            Start(stand, robot.Facing);
            setUp = 0;
            Fold();
            hatch.Set(0);
            rise.Set(-style.Sit);
            lookPitch.Set(20);
            Lamp = 0;
            Pose(0, true);
        }

        /// <summary>Stands at its working place at once (load, join).</summary>
        public void Settle()
        {
            if (!robot.Placed) return;
            setUp = float.MaxValue;
            shell = int.MinValue;
            Follow();
            float high = Mathf.Max(robot.Stand.magnitude, robot.Spec.Plan.Top(robot.Shell)) + 2;
            Vector3 stand = robot.Stand, facing = robot.Facing;
            for (int i = 0; i < 5; i++)
            {
                // The place itself, then mirrored ones and the middle where the first is taken or a hole.
                float u = i == 4 ? .5f : (i & 1) == 0 ? place.U : 1 - place.U, v = i == 4 ? .5f : i < 2 ? place.V : 1 - place.V;
                Vector3 direction = robot.Grid.Direction(in zone, u, v);
                if (!ground.Find(direction * high, 0, high - robot.Grid.CoreRadius + 4, out Vector3 point, out _)) continue;
                if (Blocked != null && Blocked(point)) continue;
                stand = point;
                facing = RobotStands.Facing(robot.Grid, in zone, u, v, place.FaceU, place.FaceV);
                break;
            }
            Start(stand, facing);
            Fold();
            rise.Set(0);
            Lamp = 1;
            Pose(0, true);
        }

        private void Start(Vector3 stand, Vector3 facing)
        {
            drive.Place(stand, facing);
            goal = hold = stand;
            groundRadius = level.Radius = workRadius = stand.magnitude;
            workHeight.Set(workRadius);
            radiusSpeed = engaged = Contact = spin = blockedFor = climbFor = 0;
            nextGround = nextWall = nextEnd = nextBlocked = nextWork = clock;
            lastVelocity = push = Vector3.zero;
            pitch.Set(0);
            roll.Set(0);
            aside.Set(0);
            along.Set(0);
            slopeX = slopeZ = 0;
            for (int i = 0; i < ends.Length; i++) ends[i] = groundRadius;
            gait?.Plant(drive.Position, drive.Heading, ground);
            hopper = robot.Hopper.Amount;
            far = false;
            started = true;
        }

        /// <summary>Takes over a new zone, shell or piece: new standing place.</summary>
        private void Follow()
        {
            var plan = robot.Spec.Plan;
            var now = robot.Zone;
            int current = Mathf.Clamp(robot.CurrentPiece, 0, plan.Pieces(in now) - 1);
            if (now == zone && robot.Shell == shell && current == piece) return;
            bool known = shell != int.MinValue;
            if (known && working && Contact > .3f) Pieces++;
            // Thin or partly open pieces take less time than full ones.
            float took = pieceTime;
            zone = now;
            shell = robot.Shell;
            piece = current;
            pieceTime = 0;
            RobotStands.Widths(robot.Grid, in zone, Mathf.Max(plan.Bottom(shell), robot.Grid.CoreRadius), out widthU, out widthV);
            float edge = plan.Edge(in zone);
            pieceSeconds = Mathf.Clamp(widthU * widthV * plan.Thickness / (edge * edge) * robot.Spec.SecondsPerCubicMetre, .5f, 20);
            pace = known && working ? Mathf.Min(pieceSeconds, Mathf.Lerp(pace, Mathf.Max(.15f, took), .5f)) : pieceSeconds;
            place = RobotStands.Find(in plan, in zone, piece, widthU, widthV, style);
            nextWork = 0;
            if (known) Choose();
        }

        /// <summary>The way to the new place: its ground must carry the robot and be free, otherwise one nearer to the middle.</summary>
        private void Choose()
        {
            float radius = drive.Position.magnitude, deepest = robot.Spec.Plan.Thickness * 1.6f + 2;
            for (int i = 0; i < 3; i++)
            {
                float u = Mathf.Lerp(place.U, .5f, i * .3f), v = Mathf.Lerp(place.V, .5f, i * .3f);
                Vector3 point = robot.Grid.Direction(in zone, u, v) * radius;
                if (!far)
                {
                    if (!ground.Find(point, style.Climb, deepest + 8, out Vector3 found, out _)) continue;
                    if (i < 2 && found.magnitude < Mathf.Min(radius, robot.Spec.Plan.Bottom(shell)) - deepest) continue;
                    point = found;
                }
                if (Blocked != null && Blocked(point)) continue;
                goal = far || gait == null ? point : Level(point, u, v);
                return;
            }
            // Nothing free: the last place stays.
        }

        /// <summary>The most level of a few spots around a walker's place, so that no foot hangs over an edge.</summary>
        private Vector3 Level(Vector3 point, float u, float v)
        {
            Vector3 best = point;
            float least = float.MaxValue, marginU = Mathf.Min(.5f, style.Margin / widthU), marginV = Mathf.Min(.5f, style.Margin / widthV);
            int last = measure.Legs.Length - 1;
            for (int i = 0; i < 6; i++)
            {
                // Sideways 0, +1, -1, +2, -2 steps, then a step back from the piece.
                float side = i == 5 ? 0 : ((i + 1) >> 1) * ((i & 1) == 1 ? 1 : -1), step = style.Margin * .42f;
                float tryU = Mathf.Clamp(u + side * step / widthU, marginU, 1 - marginU);
                float tryV = Mathf.Clamp(v - (i == 5 ? place.FaceV * step / widthV : 0), marginV, 1 - marginV);
                Vector3 spot = robot.Grid.Direction(in zone, tryU, tryV) * point.magnitude;
                if (!ground.Find(spot, style.Climb, style.Climb * 1.5f, out Vector3 middle, out _)) continue;
                Quaternion heading = RobotIk.Frame(RobotStands.Facing(robot.Grid, in zone, tryU, tryV, 0, place.FaceV), middle);
                float low = middle.magnitude, high = low;
                for (int c = 0; c < 4; c++)
                {
                    Vector3 home = measure.Legs[c < 2 ? c : last - 3 + c].Ankle;
                    bool found = ground.Find(middle + heading * new Vector3(home.x, 0, home.z), style.Climb, style.Climb * 1.5f, out Vector3 sole, out _);
                    float radius = found ? sole.magnitude : middle.magnitude - style.Climb * 1.5f;
                    low = Mathf.Min(low, radius);
                    high = Mathf.Max(high, radius);
                }
                float cost = high - low + Mathf.Abs(side) * style.Climb * .06f + (i == 5 ? style.Climb * .1f : 0);
                if (cost >= least || (Blocked != null && Blocked(middle))) continue;
                least = cost;
                best = middle;
                if (high - low < style.Climb * .2f) break;
            }
            return best;
        }

        // ------------------------------------------------------------------ movement

        /// <summary>Moves the body. <paramref name="near"/> false: no probing for tracks and feet, only the ground below the middle.</summary>
        public void Drive(float dt, bool near)
        {
            if (!robot.Placed) return;
            if (!started) Settle();
            far = !near;
            clock += dt;
            if (SettingUp) setUp += dt;
            Follow();
            pieceTime += dt;
            bool works = robot.State == RobotState.Working && !SettingUp;
            if (works != working)
            {
                working = works;
                if (works) Choose();
                // Runs out instead of stopping dead.
                else hold = drive.Position + drive.Velocity * (drive.Velocity.magnitude / (1.5f * style.Accel));
            }
            Vector3 target = working ? goal : hold, way = drive.To(target, out float distance);
            if (Blocked != null && clock >= nextBlocked)
            {
                nextBlocked = clock + .2f;
                blockedFor = distance > .2f && Blocked(drive.Position + way * Mathf.Min(distance, style.Margin)) && !Blocked(drive.Position) ? .25f : 0;
            }
            if (blockedFor > 0)
            {
                blockedFor -= dt;
                target = drive.Position;
                distance = 0;
            }
            // At its place when the piece is done: a steady pace instead of stop and go, hurrying only when it fell behind.
            float speed = robot.Spec.BodySpeed;
            if (working) speed = Mathf.Clamp(distance / Mathf.Max(.3f, (pace - pieceTime) * .8f), speed * .7f, speed * style.Hurry);
            speed *= Climbing(way, distance, dt);
            Vector3 face = !working ? drive.Ahead : distance > style.Far ? way : Towards();
            bool inside = Inside(out _, out _);
            if (style.Tracked) drive.Roll(target, face, speed, dt);
            else drive.Walk(target, face, speed, dt);
            if (inside && !Inside(out float u, out float v)) drive.Hold(robot.Grid.Direction(in zone, u, v));
            RobotIk.TrackTravel(drive.Rolled, drive.Turned, measure.Gauge, out float left, out float right);
            ShiftLeft = RobotIk.TrackShift(ShiftLeft, left);
            ShiftRight = RobotIk.TrackShift(ShiftRight, right);
            WayLeft = (WayLeft + left) % 1000;
            WayRight = (WayRight + right) % 1000;
            Height(dt, near);
        }

        /// <summary>
        /// Looks for a wall on the way that is higher than a step (cliffs, the edge of a pit). The robot stops in front of it,
        /// rises along it and only then goes on, instead of walking through the rock. Returns the share of its speed left.
        /// </summary>
        private float Climbing(Vector3 way, float distance, float dt)
        {
            float radius = drive.Position.magnitude;
            if (distance > .3f && clock >= nextWall && ground.Ready)
            {
                nextWall = clock + (far ? .3f : .12f);
                float look = Mathf.Min(distance, style.Margin * .6f + drive.Velocity.magnitude * .35f);
                if (ground.Find(drive.Position + way * look, style.Climb, style.Climb, out Vector3 point, out _) &&
                    point.magnitude > radius + (climbFor > 0 ? 0 : style.Climb))
                {
                    wallRadius = climbFor > 0 ? Mathf.Max(wallRadius, point.magnitude) : point.magnitude;
                    climbFor = 2.5f;
                }
            }
            if (climbFor <= 0) return 1;
            climbFor -= dt;
            // On top: the ground below the middle is as high as the wall was.
            if (groundRadius > wallRadius - style.Climb * .4f) climbFor = 0;
            return Mathf.Clamp(1 - (wallRadius - radius) / (style.Climb * .4f), .04f, 1);
        }

        /// <summary>The whole body is over the zone; gives the nearest share of the tile where it is.</summary>
        private bool Inside(out float u, out float v)
        {
            float marginU = Mathf.Min(.5f, style.Margin / widthU), marginV = Mathf.Min(.5f, style.Margin / widthV);
            RobotStands.Share(robot.Grid, in zone, drive.Position, out float atU, out float atV);
            u = Mathf.Clamp(atU, marginU, 1 - marginU);
            v = Mathf.Clamp(atV, marginV, 1 - marginV);
            return Mathf.Abs(u - atU) < 1e-4f && Mathf.Abs(v - atV) < 1e-4f;
        }

        /// <summary>Direction to the part of the piece in front of the robot.</summary>
        private Vector3 Towards()
        {
            if (style.Tracked) return RobotStands.Facing(robot.Grid, in zone, place.U, place.V, place.FaceU, place.FaceV);
            RobotStands.Share(robot.Grid, in zone, drive.Position, out float u, out _);
            float inset = (place.HighU - place.LowU) * .25f, depth = (place.HighV - place.LowV) * .35f;
            u = Mathf.Clamp(u, place.LowU + inset, place.HighU - inset);
            float v = place.FaceV > 0 ? place.LowV + depth : place.HighV - depth;
            Vector3 way = drive.To(robot.Grid.Direction(in zone, u, v) * drive.Position.magnitude, out float distance);
            return distance > style.Near * .4f ? way : RobotStands.Facing(robot.Grid, in zone, place.U, place.V, place.FaceU, place.FaceV);
        }

        /// <summary>The body follows the ground: the plane of its feet or tracks, never below the rock under its belly.</summary>
        private void Height(float dt, bool near)
        {
            Vector3 position = drive.Position;
            float radius = position.magnitude;
            bool moves = drive.Velocity.sqrMagnitude > .01f || Mathf.Abs(drive.TurnRate) > 2;
            if (clock >= nextGround && ground.Ready)
            {
                nextGround = clock + (moves ? near ? .09f : .3f : .45f);
                if (ground.Find(position, style.Climb, 60, out Vector3 point, out _)) groundRadius = level.Radius = point.magnitude;
            }
            float wanted = groundRadius;
            if (near && gait != null)
            {
                gait.Plane(position, drive.Heading, out float plane, out slopeZ, out slopeX);
                wanted = Mathf.Clamp(radius + plane, groundRadius - style.Clearance, groundRadius + style.Climb);
            }
            else if (near && style.Tracked) wanted = Ends(position, groundRadius, moves);
            else slopeX = slopeZ = 0;
            if (climbFor > 0) wanted = Mathf.Max(wanted, wallRadius);
            // Down a little faster than up, like something heavy.
            float rate = style.HeightRate * (wanted < radius ? 1.15f : 1);
            drive.SetRadius(RobotIk.Spring(radius, wanted, ref radiusSpeed, rate, dt));
        }

        /// <summary>Ground at the four ends of the tracks (one probe per frame) and its plane.</summary>
        private float Ends(Vector3 position, float middle, bool moves)
        {
            Quaternion heading = drive.Heading;
            if (ground.Ready && (moves || clock >= nextEnd))
            {
                nextEnd = clock + .15f;
                end = (end + 1) & 3;
                Vector3 corner = position + heading * new Vector3((end & 1) == 0 ? -measure.Gauge : measure.Gauge, 0,
                    end < 2 ? measure.TrackEnd : -measure.TrackEnd);
                if (ground.Find(corner, style.Climb, style.Climb * 1.6f, out Vector3 point, out _))
                    ends[end] = Vector3.Dot(point, heading * Vector3.up);
            }
            float front = (ends[0] + ends[1]) * .5f, rear = (ends[2] + ends[3]) * .5f;
            slopeZ = (front - rear) / (2 * measure.TrackEnd);
            slopeX = (ends[1] + ends[3] - ends[0] - ends[2]) * .5f / (2 * measure.Gauge);
            float mean = (front + rear) * .5f, steep = Mathf.Tan(SteepestTilt * Mathf.Deg2Rad);
            float held = Mathf.Clamp(slopeZ, -steep, steep) * measure.TrackEnd, wanted = Mathf.Max(mean, middle - style.Clearance);
            // No end deeper in the rock than a hand's breadth once the tilt is used up.
            wanted = Mathf.Max(wanted, Mathf.Max(front - held, rear + held) - .35f);
            return wanted;
        }

        // ------------------------------------------------------------------ pose

        /// <summary>Joints and small movements. <paramref name="near"/> false: feet step on a level, no probing.</summary>
        public void Pose(float dt, bool near)
        {
            if (!robot.Placed || !started) return;
            var status = robot.Status;
            Vector3 velocity = drive.Velocity;
            Quaternion heading = drive.Heading, back = RobotIk.Back(heading);
            if (dt > 0)
            {
                Vector3 jolt = back * ((velocity - lastVelocity) / dt);
                push = Vector3.Lerp(jolt, push, RobotIk.Decay(14, dt));
                lastVelocity = velocity;
            }
            if (gait != null)
            {
                IRobotGround below = near ? ground : level;
                if (gait.Farthest(drive.Position, heading) > 7) gait.Plant(drive.Position, heading, below);
                gait.Tick(drive.Position, heading, velocity, drive.TurnRate, below, dt);
                if (gait.Landed > 0) rise.Speed -= style.Bob * Mathf.Min(gait.Landed, 2) * Mathf.Clamp01(velocity.magnitude + .3f);
            }
            Gesture(status, dt);
            Unload(status, dt);
            Body(status, dt);
            if (measure.HasArm) WorkArm(status, near, dt);
            else if (style.Tracked) WorkDrum(dt);
            float set = Mathf.Min(setUp, style.SetUp) / style.SetUp;
            Lamp = set >= 1 ? 1 : set < .46f ? 0 : set < .5f || set > .56f ? 1 : .2f;
            SolveLegs(heading, back, set);
            Look(status, set, dt);
            Spin(dt);
        }

        private void Body(RobotStatus status, float dt)
        {
            float rate = style.BodyRate, small = style.Dip, calm = Mathf.Clamp01(1 - drive.Velocity.magnitude);
            float wantedRise = 0, wantedPitch = 0, wantedRoll = 0, wantedAside = 0;
            float set = setUp / style.SetUp;
            if (set < 1) wantedRise = -style.Sit * (1 - RobotIk.Ease(.18f, .5f, set)) - style.Dip * .6f * Bell((set - .6f) / .25f);
            switch (status)
            {
                case RobotStatus.Working:
                    // Leans against the tool; crouches for ground below its feet.
                    wantedPitch += style.Lean * Contact;
                    wantedRise -= crouch;
                    break;
                case RobotStatus.Backlog:
                    // Hopper down to the rear; shakes it now and then.
                    wantedPitch -= style.Tip * hatch.Value;
                    wantedRise -= style.Dip * .5f * hatch.Value;
                    if (hatch.Value > .7f && (clock + phase) % 5.5f < .8f) wantedPitch += style.Tip * .3f * Mathf.Sin(clock * 24);
                    break;
                case RobotStatus.NoTaker:
                    // A short warning bow every few seconds.
                    float bow = (clock + phase) % 4.2f;
                    wantedRise -= small * (Bell(bow / .45f) + Bell((bow - .6f) / .45f));
                    wantedPitch += style.Tip * .35f * (Bell(bow / .45f) + Bell((bow - .6f) / .45f));
                    break;
                case RobotStatus.Stopped:
                    break;
                default:
                    wantedRise -= style.Park;
                    break;
            }
            // Breathing of the hydraulics.
            wantedRise += small * .09f * calm * Mathf.Sin(clock * 1.3f + phase);
            // Gestures of a waiting robot.
            if (gestureTime < 2.4f)
            {
                float side = (gestures & 1) == 0 ? 1 : -1, held = RobotIk.Ease(0, .7f, gestureTime) * (1 - RobotIk.Ease(1.6f, 2.4f, gestureTime));
                if (gesture == 0)
                {
                    wantedAside += side * small * .6f * held;
                    wantedRoll -= side * 2.2f * held;
                }
                else if (gesture == 4) wantedRoll += 2.6f * Mathf.Sin(gestureTime * 21) * RobotIk.Decay(2.4f, gestureTime) * held * 2;
                else if (gesture == 1) wantedPitch -= 2.5f * held;
            }
            // Ground and inertia: the body stays behind when the robot speeds up.
            float slopeUp = Mathf.Atan(slopeZ) * Mathf.Rad2Deg, slopeAside = Mathf.Atan(slopeX) * Mathf.Rad2Deg;
            float less = SteepestTilt / Mathf.Max(SteepestTilt, Mathf.Sqrt(slopeUp * slopeUp + slopeAside * slopeAside));
            wantedPitch -= slopeUp * less + push.z * style.Sway * 25;
            wantedRoll += slopeAside * less + push.x * style.Sway * 25;
            rise.To(wantedRise, rate, dt);
            pitch.To(Mathf.Clamp(wantedPitch, -SteepestTilt - 5, SteepestTilt + 5), rate, dt);
            roll.To(Mathf.Clamp(wantedRoll, -SteepestTilt, SteepestTilt), rate, dt);
            aside.To(wantedAside - Mathf.Clamp(push.x, -6, 6) * style.Sway, rate, dt);
            along.To(-Mathf.Clamp(push.z, -6, 6) * style.Sway - style.Shake * 3 * Contact, rate, dt);
            // Vibration and kicks of the tool.
            float shake = style.Shake * Contact * (.6f + .4f * RobotIk.Noise(clock * 3, seed)), turn = shake * 25;
            if (style.Margin > 3) turn *= .25f;
            BodyTurn = RobotIk.Turn(pitch.Value + turn * RobotIk.Noise(clock * 19, seed + 1), Vector3.right) *
                RobotIk.Turn(roll.Value + turn * RobotIk.Noise(clock * 17, seed + 2), Vector3.forward);
            BodyOffset = new Vector3(aside.Value + shake * RobotIk.Noise(clock * 21, seed + 3), rise.Value + shake * RobotIk.Noise(clock * 23, seed + 4),
                along.Value + shake * RobotIk.Noise(clock * 18, seed + 5));
        }

        private static float Bell(float t) => t <= 0 || t >= 1 ? 0 : Mathf.Sin(t * Mathf.PI);

        private void Gesture(RobotStatus status, float dt)
        {
            gestureTime += dt;
            bool waits = status != RobotStatus.Working && !SettingUp;
            if (!waits) { nextGesture = Mathf.Max(nextGesture, clock + 2.5f); return; }
            if (clock < nextGesture) return;
            gestures++;
            gesture = (int)(Rand(1) * Gestures) % Gestures;
            gestureTime = 0;
            nextGesture = clock + (status == RobotStatus.Stopped ? 5 : 8) + 7 * Rand(2);
        }

        private void Unload(RobotStatus status, float dt)
        {
            if (clock >= nextHopper)
            {
                // Takers empty the hopper in small steps: the hatch stays ajar while something flows.
                nextHopper = clock + .25f;
                long now = robot.Hopper.Amount;
                flowing = now < hopper ? 1.1f : flowing;
                hopper = now;
            }
            flowing -= dt;
            float open = status == RobotStatus.Backlog ? .94f + .06f * Mathf.Sin(clock * 2 + phase) : flowing > 0 && !SettingUp ? .38f : 0;
            hatch.To(open, style.FoldRate * 1.3f, dt);
        }

        // ------------------------------------------------------------------ tools

        private Vector3 ToBody(Vector3 local) =>
            RobotIk.Back(BodyTurn) * (RobotIk.Back(drive.Heading) * (local - drive.Position) - BodyOffset);

        /// <summary>Point of the piece nearest to a place in front of the robot; false if the piece is elsewhere.</summary>
        private Vector3 OnPiece(Vector3 local, out float moved)
        {
            RobotStands.Share(robot.Grid, in zone, local, out float u, out float v);
            float insetU = Mathf.Min((place.HighU - place.LowU) * .3f, .25f * style.Side / widthU);
            float insetV = Mathf.Min((place.HighV - place.LowV) * .3f, .12f * style.Side / widthV);
            float nearU = Mathf.Clamp(u, place.LowU + insetU, place.HighU - insetU), nearV = Mathf.Clamp(v, place.LowV + insetV, place.HighV - insetV);
            float du = (nearU - u) * widthU, dv = (nearV - v) * widthV;
            moved = Mathf.Sqrt(du * du + dv * dv);
            return robot.Grid.Direction(in zone, nearU, nearV);
        }

        private void WorkArm(RobotStatus status, bool near, float dt)
        {
            var bones = measure.Arm;
            var pose = bones.Rest;
            float rate = style.FoldRate, wantedCrouch = 0;
            bool reached = false;
            if (working)
            {
                sweep += dt;
                float t = sweep * 6.2832f / style.Sweep + phase;
                float x = style.Side * (.8f * Mathf.Sin(t) + .2f * RobotIk.Noise(sweep * 1.7f, seed + 8));
                float z = Mathf.Lerp(style.Near, style.Reach, .5f + .5f * Mathf.Sin(t * .37f + phase * 2));
                Vector3 direction = OnPiece(drive.Position + drive.Heading * new Vector3(x, 0, z), out float moved);
                bool close = moved < style.Reach;
                if (close && clock >= nextWork && ground.Ready)
                {
                    nextWork = clock + (near ? .13f : .5f);
                    if (ground.Find(direction * drive.Position.magnitude, style.Climb, style.Climb * 1.4f, out Vector3 rock, out _))
                        workRadius = rock.magnitude;
                }
                workHeight.To(workRadius, style.ArmRate * .8f, dt);
                WorkPoint = direction * workHeight.Value;
                float sink = style.Sink * Mathf.Lerp(.15f, 1, RobotIk.Ease(0, pieceSeconds, pieceTime)) * (.88f + .12f * RobotIk.Noise(sweep * 4, seed + 9));
                Vector3 point = direction * (workHeight.Value - sink), target = ToBody(point);
                float low = Vector3.Dot(point - drive.Position, drive.Up);
                wantedCrouch = Mathf.Clamp(-low - style.Deep, 0, style.Crouch);
                if (close)
                {
                    float lean = style.Head + style.HeadPerMetre * Mathf.Clamp(low, -.5f, 5), least = float.MaxValue;
                    for (int i = 0; i < 4; i++)
                    {
                        // Upright first; a tilted head reaches farther and deeper.
                        float off = bones.Solve(target, lean + (i == 3 ? -10 : i * 12), out var tried);
                        if (off >= least) continue;
                        least = off;
                        pose = tried;
                        if (off < style.Tolerance * .2f) break;
                    }
                    reached = least < style.Tolerance;
                }
                engaged = Mathf.Clamp(engaged + (reached ? dt : -dt), -.3f, .3f);
                if (engaged > 0 && close) rate = style.ArmRate;
                else
                {
                    // Carried in front of the body, already turned to where it goes on.
                    Vector3 ahead = ToBody(direction * drive.Position.magnitude);
                    float slew = Mathf.Clamp(Mathf.Atan2(ahead.x, Mathf.Max(.1f, ahead.z)) * Mathf.Rad2Deg, -bones.MaxSlew, bones.MaxSlew) * Mathf.Deg2Rad;
                    float bob = style.Dip * .3f * RobotIk.Noise(clock * 1.1f, seed + 10);
                    bones.Solve(new Vector3(bones.Ring.x + Mathf.Sin(slew) * style.CarryAhead, style.CarryHeight + bob,
                        bones.Ring.z * .5f + Mathf.Cos(slew) * style.CarryAhead), style.Head + 14, out pose);
                    rate = Mathf.Lerp(style.FoldRate, style.ArmRate, .4f);
                }
            }
            else
            {
                engaged = -.3f;
                if (gesture == 3 && gestureTime < 2.4f && !SettingUp)
                {
                    float lift = RobotIk.Ease(0, .8f, gestureTime) * (1 - RobotIk.Ease(1.5f, 2.4f, gestureTime));
                    pose.Upper -= 14 * lift;
                    pose.Fore -= 6 * lift;
                    pose.Head += (9 * Mathf.Sin(gestureTime * 6) - 12) * lift;
                }
            }
            float set = setUp / style.SetUp;
            if (set < 1)
            {
                // Set-up: the arm unfolds over the robot, stretches and stays half raised.
                float open = RobotIk.Ease(.52f, .8f, set);
                var rest = bones.Rest;
                bones.Solve(new Vector3(0, style.CarryHeight * 2.2f, style.CarryAhead * 1.05f), style.Head + 60, out var stretched);
                pose = new ArmPose(18 * Mathf.Sin((set - .7f) * 14) * RobotIk.Ease(.7f, .8f, set), Mathf.Lerp(rest.Upper, stretched.Upper, open),
                    Mathf.Lerp(rest.Fore, stretched.Fore, open), Mathf.Lerp(rest.Head, stretched.Head, open));
                rate = style.FoldRate * 2;
            }
            crouch = Mathf.Lerp(wantedCrouch, crouch, RobotIk.Decay(3, dt));
            slewing.To(pose.Slew, rate, dt);
            upper.To(pose.Upper, rate, dt);
            fore.To(pose.Fore, rate, dt);
            head.To(pose.Head, rate * 1.15f, dt);
            bool touches = false;
            if (working && engaged > 0)
            {
                var now = Arm;
                touches = Vector3.Distance(bones.Tip(in now), ToBody(WorkPoint)) < style.Tolerance * 1.5f + style.Sink;
            }
            Contact = Mathf.MoveTowards(Contact, touches ? 1 : 0, dt * (touches ? 3 : 5));
        }

        private void WorkDrum(float dt)
        {
            float wantedDrum = -3, wantedBlade = 3;
            bool touches = false, skims = false;
            if (working)
            {
                sweep += dt;
                Vector3 front = drive.Position + drive.Heading * new Vector3(0, 0, style.Front), direction = OnPiece(front, out float gap);
                if (gap < 3 && clock >= nextWork && ground.Ready)
                {
                    nextWork = clock + .25f;
                    // The rock a little behind the face.
                    Vector3 inside = OnPiece(front + drive.Heading * new Vector3(0, 0, .7f), out _);
                    if (ground.Find(inside * drive.Position.magnitude, style.Climb, style.Climb, out Vector3 rock, out _)) workRadius = rock.magnitude;
                }
                workHeight.To(workRadius, 6, dt);
                float wall = workHeight.Value - drive.Position.magnitude;
                engaged = Mathf.Clamp(engaged + (gap < style.Tolerance && wall > -.6f ? dt : -dt), -.15f, .15f);
                touches = engaged > 0;
                // On the way to the face along its row it planes the fresh floor.
                skims = !touches && gap < widthU * (place.HighU - place.LowU) * 1.6f && drive.Velocity.sqrMagnitude > .2f &&
                    Vector3.Dot(drive.Velocity, RobotStands.Facing(robot.Grid, in zone, place.U, place.V, place.FaceU,
                        place.FaceV)) > .85f * drive.Velocity.magnitude;
                float wave = .5f + .5f * Mathf.Sin(sweep * 6.2832f / style.Sweep + phase), noise = RobotIk.Noise(sweep * 5, seed + 8);
                float up = Mathf.Clamp(wall, 0, 1.3f);
                wantedDrum = touches ? 7 - 22 * Mathf.Clamp01(up) * wave + 2 * noise : skims ? 3 + 2 * noise : -15 + 2 * noise;
                wantedBlade = touches || skims ? 4 + 2.5f * RobotIk.Noise(sweep * 2, seed + 9) : drive.Velocity.sqrMagnitude > .04f ? -9 : 2;
                WorkPoint = touches ? direction * Mathf.Min(workHeight.Value, drive.Position.magnitude + .3f + up * wave) : front;
            }
            else
            {
                engaged = -.3f;
                if (gesture == 3 && gestureTime < 2.4f) wantedBlade = -14 * Bell(gestureTime / 2.4f);
                if (robot.Status == RobotStatus.Backlog) wantedDrum = -10;
            }
            float set = setUp / style.SetUp;
            if (set < 1)
            {
                // Set-up: tool arms up, down to the ground, then to driving height.
                wantedDrum = -22 * RobotIk.Ease(.25f, .5f, set) + 24 * RobotIk.Ease(.55f, .75f, set) - 15 * RobotIk.Ease(.82f, 1, set);
                wantedBlade = -18 * RobotIk.Ease(.15f, .4f, set) + 22 * RobotIk.Ease(.5f, .7f, set) - 8 * RobotIk.Ease(.8f, 1, set);
            }
            float rate = touches || skims ? style.ArmRate : style.FoldRate, load = touches ? 1 : skims ? .6f : 0;
            drum.To(Mathf.Clamp(wantedDrum, -25, 15), rate, dt);
            blade.To(Mathf.Clamp(wantedBlade, -20, 10), rate, dt);
            Contact = Mathf.MoveTowards(Contact, load, dt * (load > Contact ? 4 : 3));
        }

        private void Spin(float dt)
        {
            // Runs up as soon as there is work, loses some speed in the rock, runs down slowly.
            float wanted = working && (engaged > 0 || pieceTime < 4) ? style.Spin * (1 - Contact * (.22f + .1f * RobotIk.Noise(clock * 6, seed + 12))) : 0;
            spin = Mathf.Lerp(wanted, spin, RobotIk.Decay(Mathf.Abs(wanted) > Mathf.Abs(spin) ? 2.2f : 1.1f, dt));
            ToolTurn = (ToolTurn + spin * dt) % 360;
            float air = robot.State == RobotState.Working ? style.Fan * (.6f + .4f * Contact) : SettingUp ? style.Fan * .7f : style.Fan * .12f;
            fanSpeed = Mathf.Lerp(air, fanSpeed, RobotIk.Decay(.9f, dt));
            FanTurn = (FanTurn + fanSpeed * dt) % 360;
        }

        // ------------------------------------------------------------------ legs, looks

        private void SolveLegs(Quaternion heading, Quaternion back, float set)
        {
            if (gait == null) return;
            Quaternion toBody = RobotIk.Back(BodyTurn);
            for (int i = 0; i < Legs.Length; i++)
            {
                var leg = measure.Legs[i];
                Vector3 sole = back * (gait.Sole(i) - drive.Position);
                Quaternion foot = back * RobotIk.Frame(gait.Ahead(i), gait.Normal(i));
                if (gait.Swinging(i)) foot = foot * RobotIk.Turn(14, Vector3.right);
                if (set < 1)
                {
                    // Set-up: tucked below the body, then one group after the other reaches out to the ground.
                    float start = RobotGait.Group(i) * .12f + .015f * i, open = RobotIk.Ease(start, start + .26f, set);
                    var tucked = new Vector3(leg.Ankle.x * .66f, style.Sit * .35f, leg.Ankle.z * .66f);
                    sole = Vector3.Lerp(tucked, sole, open) + Vector3.up * (style.Gait.Lift * .8f * Bell(open));
                }
                else if (gesture == 2 && gestureTime < 1.6f && i == gestures % Legs.Length && robot.State != RobotState.Working && !gait.Swinging(i))
                {
                    // Shakes the dust off one foot.
                    float lift = Bell(gestureTime / 1.6f);
                    sole += Vector3.up * (style.Gait.Lift * .9f * lift);
                    foot = foot * RobotIk.Turn(16 * lift * Mathf.Sin(gestureTime * 26), Vector3.forward);
                }
                sole += foot * Vector3.up * leg.Ankle.y;
                var pose = leg.Solve(toBody * (sole - BodyOffset), style.MaxSwing);
                Legs[i] = pose;
                Feet[i] = RobotIk.Back(leg.ShinTurn(in pose)) * (toBody * foot);
            }
        }

        private void Look(RobotStatus status, float set, float dt)
        {
            float yaw = 0, down = 0;
            if (set < 1)
            {
                // Looks round once while it gets up.
                float t = Mathf.Clamp01((set - .42f) / .5f);
                yaw = 85 * Mathf.Sin(t * 6.2832f) * RobotIk.Ease(0, .15f, t);
                down = 20 * (1 - RobotIk.Ease(.36f, .46f, set)) - 6 * Bell(t);
            }
            else if (working)
            {
                Vector3 target = engaged > 0 ? ToBody(WorkPoint) : ToBody(goal + drive.Up * measure.Head.y * .6f);
                Vector3 way = target - measure.Head;
                if (engaged > 0 || new Vector2(way.x, way.z).sqrMagnitude > style.Front * style.Front)
                {
                    yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - (measure.HeadOnRing ? slewing.Value : 0);
                    down = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
                }
                yaw = Mathf.Clamp(RobotIk.Wrap(yaw), -75, 75) + 5 * RobotIk.Noise(clock * .9f, seed + 20);
                down += 3 * RobotIk.Noise(clock * 1.3f, seed + 21);
            }
            else if (status == RobotStatus.NoTaker)
            {
                // Searches the horizon for somebody who takes the load.
                yaw = 78 * Mathf.Sin(clock * 1.7f + phase);
                down = -7 + 4 * Mathf.Sin(clock * 3.1f);
            }
            else
            {
                if (clock >= nextGaze)
                {
                    int number = (int)(clock * 10);
                    nextGaze = clock + 1.4f + 3.6f * RobotIk.Hash(seed, number);
                    bool rests = status != RobotStatus.Stopped && status != RobotStatus.Backlog && RobotIk.Hash(seed + 1, number) < .6f;
                    gazeYaw = rests ? 0 : 140 * (RobotIk.Hash(seed + 2, number) - .5f);
                    gazePitch = rests ? 13 : 24 * (RobotIk.Hash(seed + 3, number) - .55f);
                }
                yaw = gazeYaw;
                down = gazePitch - (gesture == 1 && gestureTime < 2.4f ? 12 : 0);
            }
            lookYaw.To(yaw, style.LookRate, dt);
            lookPitch.To(Mathf.Clamp(down, -18, 20), style.LookRate, dt);

            // Whips: pushed back when the robot speeds up, shaken by steps and tool, a little wind.
            float kick = gait != null ? gait.Landed * .9f : 0, buzz = Contact * 26;
            swaySpeedX += (-push.z * 60 + buzz * RobotIk.Noise(clock * 13, seed + 30)) * dt - kick * 9;
            swaySpeedZ += (push.x * 60 + drive.TurnRate * .6f + buzz * RobotIk.Noise(clock * 12, seed + 31)) * dt + kick * (Rand(5) - .5f) * 14;
            float whip = style.Margin > 3 ? 7.5f : 13;
            swayX = Mathf.Clamp(RobotIk.Swing(swayX, 1.6f * RobotIk.Noise(clock * .5f, seed + 32), ref swaySpeedX, whip, .13f, dt), -24, 24);
            swayZ = Mathf.Clamp(RobotIk.Swing(swayZ, 1.6f * RobotIk.Noise(clock * .4f, seed + 33), ref swaySpeedZ, whip, .13f, dt), -24, 24);
        }
    }
}
