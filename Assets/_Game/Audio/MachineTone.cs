using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>The three kinds of small drones over a base.</summary>
    public enum DroneFamily
    {
        /// <summary>Salvage drone of a hangar.</summary>
        Mining = 0,
        /// <summary>Courier of a drone sender.</summary>
        Courier = 1,
        /// <summary>Collection drone of a collector station.</summary>
        Collector = 2
    }

    /// <summary>What a drone did between two looks.</summary>
    public enum DroneCue
    {
        None = 0,
        /// <summary>Took off, or appeared in the air.</summary>
        Launch = 1,
        /// <summary>Came down on a pad, or disappeared into its station.</summary>
        Dock = 2,
        /// <summary>Appeared standing on a pad: its load goes aboard.</summary>
        Load = 3
    }

    /// <summary>
    /// How the machines of the base sound (pure): which loop a building, robot or drone plays, how loud and how high it is for
    /// what it does, and which call or movement belongs to a change of its state. <see cref="MachineSound"/> reads the scene
    /// and plays it.
    /// </summary>
    public static class MachineTone
    {
        // ------------------------------------------------------------------ buildings

        /// <summary>
        /// The loop of a working building. None: hangar and drone stations have no loop of their own, only their movements and
        /// the drones at them are heard.
        /// </summary>
        public static SoundId LoopOf(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop: return SoundId.WorkshopLoop;
                case BuildingKind.Survey: return SoundId.SurveyLoop;
                case BuildingKind.Teleporter: return SoundId.TeleporterLoop;
                case BuildingKind.Depot: return SoundId.DepotLoop;
                case BuildingKind.Buffer:
                case BuildingKind.GreatStore:
                case BuildingKind.Merger:
                case BuildingKind.Sorter: return SoundId.StoreFlowLoop;
                case BuildingKind.Silo: return SoundId.SiloLoop;
                case BuildingKind.ShorePump: return SoundId.PumpShoreLoop;
                case BuildingKind.FloatPump: return SoundId.PumpFloatLoop;
                case BuildingKind.SuctionTower: return SoundId.PumpTowerLoop;
                case BuildingKind.PumpHub: return SoundId.PumpHubLoop;
                case BuildingKind.BallTank: return SoundId.TankLoop;
                case BuildingKind.CargoDock: return SoundId.DockLoop;
                default: return SoundId.None;
            }
        }

        /// <summary>One of the three pumps (not the hub).</summary>
        public static bool IsPumpLoop(SoundId loop) =>
            loop == SoundId.PumpShoreLoop || loop == SoundId.PumpFloatLoop || loop == SoundId.PumpTowerLoop;

        /// <summary>Fixed pitch of a kind: the stores share one loop, the larger the bin the lower.</summary>
        public static float PitchOf(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.GreatStore: return .7f;
                case BuildingKind.Buffer: return .95f;
                case BuildingKind.Merger: return 1.15f;
                case BuildingKind.Sorter: return 1.35f;
                default: return 1;
            }
        }

        /// <summary>Seconds a machine takes to come up to its full tone, and to run down.</summary>
        public const float SpinUp = 1.2f, SpinDown = 2;
        /// <summary>Below this effort a machine is silent.</summary>
        public const float Rest = .05f;

        /// <summary>How far a machine has come up (0 … 1), moved towards its effort: it never starts or stops dead.</summary>
        public static float Run(float run, float effort, float seconds) =>
            Mathf.MoveTowards(run, Mathf.Clamp01(effort), seconds / (effort > run ? SpinUp : SpinDown));

        public static float Level(float run) => run < Rest ? 0 : Mathf.Lerp(.35f, 1, run);

        /// <summary>
        /// Pitch of a building's loop. The loops of shore and floating pump hold a whole number of crank turns, one per second
        /// at pitch 1: with <paramref name="turns"/> (per second at full effort) the strokes fall together with the pistons.
        /// Everything else rises to the pitch of its kind while it comes up.
        /// </summary>
        public static float Pitch(BuildingKind kind, float run, float turns = 0)
        {
            run = Mathf.Clamp01(run);
            if (turns > 0 && (kind == BuildingKind.ShorePump || kind == BuildingKind.FloatPump)) return Mathf.Max(.5f, Beat(turns) * run);
            return PitchOf(kind) * (.8f + .2f * run);
        }

        /// <summary>
        /// Playing speed for a drive with this many turns per second: the same, or halved or doubled until the machine still
        /// sounds like itself (.7 … 1.4). Every second stroke then falls on a piston.
        /// </summary>
        public static float Beat(float turns)
        {
            turns = Mathf.Clamp(turns, .01f, 100);
            while (turns >= 1.4f) turns *= .5f;
            while (turns < .7f) turns *= 2;
            return turns;
        }

        /// <summary>Fixed pitch factor of one machine among its kind (± 2.5 %), so two of them side by side never merge.</summary>
        public static float Detune(int key)
        {
            int step = key % 11 * 7 % 11;
            return 1 + .005f * (Mathf.Abs(step) - 5);
        }

        /// <summary>How loud a door is; 0 for kinds that open only a flap of their desk or a shutter.</summary>
        public static float DoorLevel(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Workshop:
                case BuildingKind.Hangar:
                case BuildingKind.Depot: return 1;
                case BuildingKind.SuctionTower: return .8f;
                // Service doors and hatches.
                case BuildingKind.GreatStore:
                case BuildingKind.CargoDock:
                case BuildingKind.Silo:
                case BuildingKind.Buffer: return .5f;
                default: return 0;
            }
        }

        /// <summary>The roller shutters of the depot are heavier than a door, hatches are lighter.</summary>
        public static float DoorPitch(BuildingKind kind) =>
            kind == BuildingKind.Depot ? .8f : DoorLevel(kind) < .6f ? 1.2f : 1;

        /// <summary>What moves when a building's gate signal changes: the roll gate of the workshop, the roof of the hangar.</summary>
        public static SoundId GateOf(BuildingKind kind) =>
            kind == BuildingKind.Workshop ? SoundId.WorkshopGate : kind == BuildingKind.Hangar ? SoundId.HangarRoof : SoundId.None;

        /// <summary>The tone of a lamp that changed: fault when it turns to stopped, ready when it works again. Amber says nothing.</summary>
        public static SoundId LampCue(BuildingLamp before, BuildingLamp now)
        {
            if (before == now) return SoundId.None;
            if (now == BuildingLamp.Stopped) return SoundId.LampFault;
            return before == BuildingLamp.Stopped && now == BuildingLamp.Works ? SoundId.LampOk : SoundId.None;
        }

        /// <summary>
        /// Two feet of a mast (planet-local) are the same place: it may have sunk with the ground, but it did not move sideways.
        /// </summary>
        public static bool SamePlace(Vector3 a, Vector3 b)
        {
            float radius = Mathf.Max(a.magnitude, b.magnitude);
            return (a.normalized - b.normalized).sqrMagnitude * radius * radius < .25f;
        }

        // ------------------------------------------------------------------ robots

        public static SoundId LoopOf(RobotClass kind) =>
            kind == RobotClass.Giant ? SoundId.RobotGiantLoop : kind == RobotClass.Sweeper ? SoundId.RobotSweeperLoop : SoundId.RobotPrecisionLoop;

        /// <summary>The step of a walker; none for the sweeper on its tracks.</summary>
        public static SoundId StepOf(RobotClass kind) =>
            kind == RobotClass.Giant ? SoundId.RobotStepHeavy : kind == RobotClass.Precision ? SoundId.RobotStepLight : SoundId.None;

        /// <summary>The giant robot covers several cells like a building, the others are small devices.</summary>
        public static SoundId PlacedOf(RobotClass kind) => kind == RobotClass.Giant ? SoundId.PlaceLarge : SoundId.PlaceSmall;

        /// <summary>Turning on the spot (degrees per second) that works the drive as hard as driving at full speed.</summary>
        public const float FullTurn = 60;

        /// <summary>0 … 1: how hard the drive of a robot works.</summary>
        public static float Drive(float speed, float fullSpeed, float turn) =>
            Mathf.Clamp01(Mathf.Max(speed / Mathf.Max(.1f, fullSpeed), Mathf.Abs(turn) / FullTurn));

        /// <summary>Level of the drive: silent at rest, an idling engine while it only works, up to full with its speed.</summary>
        public static float DriveLevel(float drive, bool working) =>
            drive > Rest ? Mathf.Lerp(.35f, 1, drive) : working ? .25f : 0;

        public static float DrivePitch(float drive) => .85f + .3f * Mathf.Clamp01(drive);

        /// <summary>Pitch of the tool: presses harder, turns higher.</summary>
        public static float ToolPitch(float contact) => .9f + .2f * Mathf.Clamp01(contact);

        /// <summary>
        /// The call of a robot whose state changed: start, stop (also when it was called back), full, finished. Going on after
        /// its box was emptied is no news.
        /// </summary>
        public static SoundId CallOf(RobotState before, RobotState now, RobotEnd end)
        {
            if (before == now) return SoundId.None;
            switch (now)
            {
                case RobotState.Working: return before == RobotState.Full ? SoundId.None : SoundId.RobotStart;
                case RobotState.Full: return SoundId.RobotFull;
                case RobotState.Finished: return end == RobotEnd.Recalled ? SoundId.RobotStop : SoundId.RobotFinished;
                default: return SoundId.RobotStop;
            }
        }

        // ------------------------------------------------------------------ drones

        public static SoundId LoopOf(DroneFamily family) =>
            family == DroneFamily.Courier ? SoundId.DroneCourierLoop : family == DroneFamily.Collector ? SoundId.DroneCollectorLoop : SoundId.DroneMiningLoop;

        /// <summary>Pitch of taking off and docking: the sounds are made for the collection drone; the courier is larger, the mining drone smaller.</summary>
        public static float PadPitch(DroneFamily family) => family == DroneFamily.Courier ? .67f : family == DroneFamily.Collector ? 1 : 1.33f;

        public static float FlightLevel(float speed) => .7f + .3f * Mathf.Clamp01(speed);

        public static float FlightPitch(float speed) => .92f + .2f * Mathf.Clamp01(speed);

        /// <summary>One number per drone of all families; <paramref name="owner"/> is its building, <paramref name="slot"/> its number there.</summary>
        public static int DroneKey(DroneFamily family, int owner, int slot) => (owner * 64 + slot) * 4 + (int)family;

        /// <summary>
        /// What a drone did since the last look: <paramref name="known"/> it was there and <paramref name="wasDocked"/> stood on
        /// a pad; <paramref name="here"/> it is there now and <paramref name="docked"/> stands on one.
        /// </summary>
        public static DroneCue CueOf(bool known, bool wasDocked, bool here, bool docked)
        {
            if (!here) return known && !wasDocked ? DroneCue.Dock : DroneCue.None;
            if (!known) return docked ? DroneCue.Load : DroneCue.Launch;
            if (wasDocked == docked) return DroneCue.None;
            return docked ? DroneCue.Dock : DroneCue.Launch;
        }

        // ------------------------------------------------------------------ reach

        /// <summary>Reach (m) of a machine loop when no sound bank says it (the values of Tools/Audio/katalog.json).</summary>
        public static float ReachOf(SoundId loop)
        {
            switch (loop)
            {
                case SoundId.RobotPrecisionLoop:
                case SoundId.RobotSweeperLoop:
                case SoundId.RobotGiantLoop:
                case SoundId.RobotToolLoop: return 55;
                case SoundId.RobotBoxLoop: return 30;
                case SoundId.DroneBeamLoop: return 50;
                case SoundId.DroneCourierLoop: return 90;
                case SoundId.DroneCollectorLoop: return 70;
                default: return 60;
            }
        }
    }
}
