using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Movement character of a robot type: what its model can reach and how fast and heavy it moves (metres, seconds, degrees;
    /// display only, nothing here changes the digging). The joints themselves are measured from the model.
    /// </summary>
    public sealed class RobotStyle
    {
        /// <summary>Drives on tracks instead of walking; mills with a drum instead of an arm.</summary>
        public bool Tracked;

        // Standing place (RobotStands)
        /// <summary>Space the body keeps from the zone's border, and from its middle to the front feet or the drum.</summary>
        public float Margin, Front;
        /// <summary>Share by which the places of a 2 × 2 zone move to its middle; way the robot goes ahead of the work in long rows.</summary>
        public float Pull, Lead;

        // Body
        public float Accel, TurnSpeed, TurnAccel;
        /// <summary>Most a robot that fell behind its work goes faster than its usual speed (factor).</summary>
        public float Hurry;
        /// <summary>Above this distance from its place the robot looks where it goes and hurries up.</summary>
        public float Far;
        /// <summary>Highest step the body takes, and ground it lets pass below its belly.</summary>
        public float Climb, Clearance;
        /// <summary>Open height the robot needs.</summary>
        public float Headroom;
        /// <summary>Pace of the body springs (1/s): height, tilt and gestures.</summary>
        public float HeightRate, BodyRate;
        /// <summary>Size of small body movements: sway under acceleration, bob per step, vibration of the tool, depth of a dip.</summary>
        public float Sway, Bob, Shake, Dip;
        /// <summary>How far the body sinks when it sits down (setting up), parks and works below its feet.</summary>
        public float Sit, Park, Crouch, Deep;
        /// <summary>Lean against the tool and dip of the hopper (degrees).</summary>
        public float Lean, Tip;

        // Legs
        public GaitStyle Gait;
        public float MaxSwing;

        // Arm
        /// <summary>Where the tool works in front of the body, its way to each side, how deep it goes into the ground.</summary>
        public float Near, Reach, Side, Sink;
        /// <summary>The tool counts as in the rock within this distance.</summary>
        public float Tolerance;
        /// <summary>Elevation of the head line on level ground, and how much it rises per metre the rock is higher.</summary>
        public float Head, HeadPerMetre;
        /// <summary>Carried arm between two pieces: distance ahead and height of the tip.</summary>
        public float CarryAhead, CarryHeight;
        public float HeadLow, HeadHigh, MaxSlew;
        /// <summary>Seconds of one sweep, pace of the joints at work and when folding (1/s).</summary>
        public float Sweep, ArmRate, FoldRate;

        // Other parts
        /// <summary>Turns of tool (degrees/s, sign = direction), open hatch (degrees), fan at work (degrees/s).</summary>
        public float Spin, Hatch, Fan;
        public float LookRate;
        /// <summary>Seconds of the set-up sequence.</summary>
        public float SetUp;
        /// <summary>Size of the chips, seconds between two bursts.</summary>
        public float Chips, ChipSeconds;

        public static readonly RobotStyle Precision = new RobotStyle
        {
            Margin = .95f, Front = .87f, Pull = .4f, Accel = 5, Hurry = 1.3f, TurnSpeed = 150, TurnAccel = 520, Far = 3.2f, Climb = 1.3f, Clearance = .3f,
            Headroom = 1.8f, HeightRate = 8, BodyRate = 11, Sway = .011f, Bob = .05f, Shake = .006f, Dip = .07f, Sit = .3f, Park = .1f,
            Crouch = .17f, Deep = .16f, Lean = 3, Tip = 8, Gait = new GaitStyle(.2f, .17f, .34f, .13f, 1.15f, .1f), MaxSwing = 45,
            Near = 1.02f, Reach = 1.5f, Side = .6f, Sink = .2f, Tolerance = .1f, Head = -90, HeadPerMetre = 18, CarryAhead = 1.2f,
            CarryHeight = .42f, HeadLow = -62, HeadHigh = 58, MaxSlew = 40, Sweep = 2.1f, ArmRate = 13, FoldRate = 4.2f, Spin = 900, Hatch = -100,
            Fan = 1500, LookRate = 9, SetUp = 3.2f, Chips = 1, ChipSeconds = .13f
        };

        public static readonly RobotStyle Giant = new RobotStyle
        {
            Margin = 4, Front = 3.75f, Pull = .3f, Lead = 2.6f, Accel = 3, Hurry = 1.6f, TurnSpeed = 42, TurnAccel = 70, Far = 13, Climb = 4.8f,
            Clearance = 1.5f, Headroom = 8, HeightRate = 3, BodyRate = 4.5f, Sway = .05f, Bob = .16f, Shake = .018f, Dip = .35f, Sit = 1.2f,
            Park = .5f, Crouch = .8f, Deep = 1.3f, Lean = 2, Tip = 5, Gait = new GaitStyle(1.1f, .42f, 1.15f, .62f, 4.4f, .7f), MaxSwing = 34,
            Near = 4.9f, Reach = 7.3f, Side = 1.7f, Sink = .9f, Tolerance = .55f, Head = -77, HeadPerMetre = 11, CarryAhead = 6.1f,
            CarryHeight = 2.6f, HeadLow = -71, HeadHigh = 34, MaxSlew = 24, Sweep = 5.2f, ArmRate = 4, FoldRate = 1.5f, Spin = -120, Hatch = -88,
            Fan = 700, LookRate = 4, SetUp = 5.2f, Chips = 3, ChipSeconds = .09f
        };

        public static readonly RobotStyle Sweeper = new RobotStyle
        {
            Tracked = true, Margin = 1.75f, Front = 2.15f, Accel = 5, Hurry = 1.9f, TurnSpeed = 105, TurnAccel = 320, Far = 6, Climb = 2.5f, Clearance = .2f,
            Headroom = 2.8f, HeightRate = 6, BodyRate = 8, Sway = .012f, Shake = .008f, Dip = .03f, Lean = 1.2f, Tip = 1.5f, Near = 2.1f,
            Reach = 2.1f, Side = 1.15f, Sink = .1f, Tolerance = .9f, Sweep = 2.6f, ArmRate = 6, FoldRate = 3, Spin = 620, Hatch = -115, Fan = 1100,
            LookRate = 7, SetUp = 2.8f, Chips = 1.7f, ChipSeconds = .07f
        };

        public static RobotStyle Of(RobotClass robotClass) => robotClass switch
        {
            RobotClass.Giant => Giant,
            RobotClass.Sweeper => Sweeper,
            _ => Precision
        };
    }

    /// <summary>The joints of a model in its rest pose (body space: metres, x right, y up, z forward, origin on the ground).</summary>
    public sealed class RobotMeasure
    {
        public LegBones[] Legs = new LegBones[0];
        public bool HasArm;
        public ArmBones Arm;
        /// <summary>Pivot of the sensor head; it rides on the slewing ring or on the body.</summary>
        public Vector3 Head = new Vector3(0, 1, 0);
        public bool HeadOnRing;
        /// <summary>Half distance of the tracks and of their ends (ground contact).</summary>
        public float Gauge = 1.01f, TrackEnd = .95f;
    }
}
