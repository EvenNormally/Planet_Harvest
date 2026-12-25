using PlanetHarvest.Buildings;
using PlanetHarvest.Drones;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The machines of the base: buildings and their pumps, the construction kit, robots and drones.
    /// Added to the player by <see cref="ExpeditionAudio"/>, which calls <see cref="Initialize"/> once and <see cref="Pumps"/>
    /// every frame. Everything is read from what host and guest show alike: each machine is compared with what it was in the
    /// last frame (<see cref="SeenList{T}"/>), the loudest few at the listener get a running voice (<see cref="SoundVoices"/>),
    /// and changes sound at their place. What stands there after loading or joining is taken in silently. The rules are in
    /// <see cref="MachineTone"/>.
    /// </summary>
    public sealed class MachineSound : MonoBehaviour
    {
        /// <summary>Machines with a running voice at the same time.</summary>
        public const int BuildingVoices = 6, RobotVoices = 4, DroneVoices = 4;
        /// <summary>Seconds after loading or joining in which changes are taken in silently.</summary>
        public const float QuietSeconds = .5f;
        /// <summary>Seconds after a building was set, moved or rebuilt in which its doors, lamp and parts find their place silently.</summary>
        public const float SettleSeconds = 1;
        /// <summary>Seconds in which a robot unfolds: it does not call meanwhile.</summary>
        public const float DeploySeconds = 2.3f;
        /// <summary>Shortest time between two tones of the same lamp, turns of the same valve and "full" calls of the same robot (s).</summary>
        public const float LampGap = 5, ValveGap = 8, FullGap = 20;

        private struct BuildingMemory
        {
            public int Level;
            public GridAddress Address;
            public BuildingLamp Lamp;
            public bool Lowering, Door, Gate, Works, DockBegan, DockEnded;
            public int HeadTurns, FlapMoves, LegMoves, PipeMoves, Lumps;
            public float Run, Settled, NextLamp, NextValve;
        }

        private struct RobotMemory
        {
            public RobotState State;
            public Vector3 Stand;
            public int Steps;
            public float Ready, NextFull;
        }

        private struct DroneMemory
        {
            public DroneFamily Family;
            public Vector3 Position;
            public bool Docked;
            public float FlyFrom;
        }

        private readonly SoundVoices buildingVoices = new SoundVoices(BuildingVoices, .4f), robotVoices = new SoundVoices(RobotVoices),
            droneVoices = new SoundVoices(DroneVoices);
        private readonly SeenList<BuildingMemory> buildings = new SeenList<BuildingMemory>(64);
        private readonly SeenList<RobotMemory> robots = new SeenList<RobotMemory>(24);
        private readonly SeenList<DroneMemory> drones = new SeenList<DroneMemory>(48);
        /// <summary>Feet and tiers of the hoppers and masts as they stood at the last layout change (planet-local).</summary>
        private Vector3[] mastFeet = new Vector3[128];
        private int[] mastTiers = new int[128];
        private int mastCount;

        private EarthMining miner;
        private bool primed, quiet;
        private int seenLoads, seenGoneBuildings, seenGoneParts, seenParts, nextPart, seenBeams;
        private float quietUntil;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
        }

        /// <summary>Pump voices sounding right now (tests): working pumps in reach that hold one of the building voices.</summary>
        public int PumpsHeard { get; private set; }

        /// <summary>One frame of every machine sound; allocates nothing once its lists have grown to the base.</summary>
        public void Pumps()
        {
            if (!miner) return;
            float now = Time.time;
            if (!primed || miner.WorldLoads != seenLoads) Prime(now);
            quiet = now < quietUntil;
            Vector3 ear = SoundBoard.EarPosition(miner.transform.position);
            StepBuildings(ear, now);
            StepParts();
            StepMasts();
            StepRobots(ear, now);
            StepDrones(ear, now);
        }

        /// <summary>Another world: everything in it counts as old.</summary>
        private void Prime(float now)
        {
            primed = true;
            seenLoads = miner.WorldLoads;
            quietUntil = now + QuietSeconds;
            buildings.Clear();
            robots.Clear();
            drones.Clear();
            seenParts = seenBeams = -1;
        }

        private void OnDisable()
        {
            buildingVoices.Stop();
            robotVoices.Stop();
            droneVoices.Stop();
            PumpsHeard = 0;
            primed = false;
        }

        /// <summary>Reach of a loop as the bank has it: who is heard is decided by the same distance that fades it out.</summary>
        private static float ReachOf(SoundId loop)
        {
            var board = SoundBoard.Current;
            var entry = board && board.Bank ? board.Bank.Find(loop) : null;
            return entry != null ? entry.Reach : MachineTone.ReachOf(loop);
        }

        // ------------------------------------------------------------------ buildings

        private void StepBuildings(Vector3 ear, float now)
        {
            var registry = miner.Buildings;
            buildingVoices.Begin(ear);
            buildings.Begin();
            bool rang = false;
            int count = registry ? registry.HeardCount : 0;
            for (int i = 0; i < count; i++)
            {
                if (!registry.Heard(i, out var building)) continue;
                ref var was = ref buildings.See(building.Id, i, out bool fresh);
                bool raised = !fresh && building.Level > was.Level;
                if (fresh || raised || building.Address != was.Address)
                {
                    if (!quiet) SoundBoard.PlayAt(raised ? SoundId.Upgrade : SoundId.PlaceLarge, building.Position);
                    was.Settled = now + SettleSeconds;
                }
                if (now >= was.Settled) Changes(building, ref was, now, ref rang);
                Remember(building, ref was);

                // Pumps and their hub come up and run down in the game itself.
                bool eased = building.Turns <= 0 && !(fresh && quiet);
                was.Run = eased ? MachineTone.Run(was.Run, building.Effort, Time.deltaTime) : building.Effort;
                var loop = MachineTone.LoopOf(building.Kind);
                float level = MachineTone.Level(was.Run);
                if (loop == SoundId.None || level <= 0) continue;
                float pitch = MachineTone.Pitch(building.Kind, was.Run, building.Turns);
                // The strokes of a piston pump stay with its crank; everything else is a little off its neighbour.
                if (loop != SoundId.PumpShoreLoop && loop != SoundId.PumpFloatLoop) pitch *= MachineTone.Detune(building.Id);
                buildingVoices.Offer(building.Id, loop, building.Position, level, pitch, ReachOf(loop));
            }
            while (buildings.TakeGone(out _, out _)) { }
            buildingVoices.End();

            int pumps = 0;
            var ranks = buildingVoices.Ranks;
            for (int i = 0; i < ranks.Voices; i++)
                if (ranks.Used(i) && MachineTone.IsPumpLoop((SoundId)ranks.Kind(i))) pumps++;
            PumpsHeard = pumps;

            if (!registry) return;
            if (registry.GoneCount != seenGoneBuildings && !quiet) SoundBoard.PlayAt(SoundId.Demolish, registry.GoneAt);
            seenGoneBuildings = registry.GoneCount;
        }

        /// <summary>What moved or changed at a standing building since the last frame.</summary>
        private static void Changes(in HeardBuilding building, ref BuildingMemory was, float now, ref bool rang)
        {
            Vector3 at = building.Position;
            float door = MachineTone.DoorLevel(building.Kind);
            if (door > 0 && building.Door != was.Door)
                SoundBoard.PlayAt(building.Door ? SoundId.DoorOpen : SoundId.DoorClose, at, door, MachineTone.DoorPitch(building.Kind));
            var gate = MachineTone.GateOf(building.Kind);
            if (gate != SoundId.None && building.Gate != was.Gate) SoundBoard.PlayAt(gate, at, 1, building.Gate ? 1 : .94f);
            if (building.Works && !was.Works)
            {
                if (building.Kind == BuildingKind.Hangar) SoundBoard.PlayAt(SoundId.HangarClamp, at);
                else if (building.Kind == BuildingKind.BallTank && now >= was.NextValve)
                {
                    SoundBoard.PlayAt(SoundId.TankValve, at);
                    was.NextValve = now + ValveGap;
                }
            }
            // The counters start over with a new model.
            if (building.HeadTurns > was.HeadTurns) SoundBoard.PlayAt(SoundId.SorterHead, at);
            if (building.FlapMoves > was.FlapMoves) SoundBoard.PlayAt(SoundId.MergerFlap, at);
            if (building.LegMoves > was.LegMoves) SoundBoard.PlayAt(SoundId.PumpLegs, at);
            if (building.PipeMoves > was.PipeMoves) SoundBoard.PlayAt(SoundId.PumpTelescope, at);
            if (building.Lowering && !was.Lowering) SoundBoard.PlayAt(SoundId.LowerGlide, at);
            if (building.Lumps != was.Lumps) SoundBoard.PlayAt(SoundId.DockLump, at);
            if (building.DockBegan && !was.DockBegan) SoundBoard.PlayAt(SoundId.DockSignal, at);
            else if (building.DockEnded && !was.DockEnded) SoundBoard.PlayAt(SoundId.DockSignal, at, 1, .85f);
            // One lamp per frame: a hub that loses its support must not ring with every pump at once.
            if (building.Moving || building.Lamp < 0 || rang || now < was.NextLamp) return;
            var tone = MachineTone.LampCue(was.Lamp, building.Lamp);
            if (tone == SoundId.None) return;
            SoundBoard.PlayAt(tone, at);
            was.NextLamp = now + LampGap;
            rang = true;
        }

        private static void Remember(in HeardBuilding building, ref BuildingMemory was)
        {
            was.Level = building.Level;
            was.Address = building.Address;
            // A building being carried shows red only for that time.
            if (!building.Moving && building.Lamp >= 0) was.Lamp = building.Lamp;
            was.Lowering = building.Lowering;
            was.Door = building.Door;
            was.Gate = building.Gate;
            was.Works = building.Works;
            was.DockBegan = building.DockBegan;
            was.DockEnded = building.DockEnded;
            was.HeadTurns = building.HeadTurns;
            was.FlapMoves = building.FlapMoves;
            was.LegMoves = building.LegMoves;
            was.PipeMoves = building.PipeMoves;
            was.Lumps = building.Lumps;
        }

        // ------------------------------------------------------------------ construction kit, masts and hoppers

        private void StepParts()
        {
            var parts = miner.Modules;
            if (!parts) return;
            if (parts.Revision != seenParts)
            {
                seenParts = parts.Revision;
                // Ids rise and are never used again: every id from the last known one on is new.
                var all = parts.Ledger.All;
                for (int i = 0; i < all.Count && !quiet; i++)
                {
                    if (all[i].Id < nextPart) continue;
                    var root = parts.RootOf(all[i].Id);
                    if (root) SoundBoard.PlayAt(SoundId.PlacePart, root.position);
                }
                nextPart = parts.NextId;
            }
            if (parts.GoneCount != seenGoneParts && !quiet) SoundBoard.PlayAt(SoundId.Demolish, parts.GoneAt, .8f);
            seenGoneParts = parts.GoneCount;
        }

        /// <summary>
        /// Hoppers and masts of the tractor beam: after a layout change a foot where none stood was just set (or moved there), a
        /// higher tier at a known foot was just built. At most one sound per change.
        /// </summary>
        private void StepMasts()
        {
            var beams = miner.Beams;
            if (!beams || beams.LayoutRevision == seenBeams) return;
            seenBeams = beams.LayoutRevision;
            var lines = beams.Lines;
            var frame = miner.Planet.transform;
            int nodes = 0;
            bool said = quiet;
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                for (int n = 0; n < line.NodeCount; n++)
                {
                    nodes++;
                    if (said) continue;
                    Vector3 foot = line.NodeLocal(n);
                    int tier = -1;
                    for (int m = 0; m < mastCount; m++)
                        if (mastTiers[m] > tier && MachineTone.SamePlace(mastFeet[m], foot)) tier = mastTiers[m];
                    if (tier >= line.Tier(n)) continue;
                    SoundBoard.PlayAt(tier < 0 ? SoundId.PlaceSmall : SoundId.Upgrade, frame.TransformPoint(foot));
                    said = true;
                }
            }
            if (nodes > mastFeet.Length)
            {
                mastFeet = new Vector3[nodes * 2];
                mastTiers = new int[nodes * 2];
            }
            mastCount = 0;
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                for (int n = 0; n < line.NodeCount; n++)
                {
                    mastFeet[mastCount] = line.NodeLocal(n);
                    mastTiers[mastCount++] = line.Tier(n);
                }
            }
        }

        // ------------------------------------------------------------------ robots

        private void StepRobots(Vector3 ear, float now)
        {
            robotVoices.Begin(ear);
            robots.Begin();
            int number = 0;
            for (var type = RobotFleet.Precision; type <= RobotFleet.Giant; type++)
            {
                var fleet = miner.FleetOf(type);
                if (!fleet) continue;
                for (int i = 0; i < fleet.Count; i++) HearRobot(fleet, i, number++, now);
            }
            while (robots.TakeGone(out _, out _)) { }
            robotVoices.End();
        }

        private void HearRobot(MiningRobotFleet fleet, int index, int number, float now)
        {
            var robot = fleet.Robot(index);
            var kind = fleet.Spec.Class;
            int key = RobotBox.LinkId(kind, robot.Id);
            var body = fleet.Body(index);
            if (key == 0 || !robot.Placed || !body) return;
            Vector3 at = body.position;
            float tune = MachineTone.Detune(key);
            ref var was = ref robots.See(key, number, out bool fresh);
            // The stand is the place the player chose: it changes only when the robot is set or moved.
            bool placed = fresh || robot.Stand != was.Stand;
            if (placed && !quiet)
            {
                SoundBoard.PlayAt(MachineTone.PlacedOf(kind), at);
                SoundBoard.PlayAt(SoundId.RobotDeploy, at, 1, 1, .25f);
                was.Ready = now + DeploySeconds;
            }
            else if (!placed && !quiet && now >= was.Ready)
            {
                var call = MachineTone.CallOf(was.State, robot.State, robot.End);
                // A box that a slow chain empties in small portions fills again and again.
                if (call == SoundId.RobotFull && now < was.NextFull) call = SoundId.None;
                if (call == SoundId.RobotFull) was.NextFull = now + FullGap;
                if (call != SoundId.None) SoundBoard.PlayAt(call, at);
            }
            was.State = robot.State;
            was.Stand = robot.Stand;

            if (fleet.BoxOpen(index)) robotVoices.Offer(key, SoundId.RobotBoxLoop, fleet.BoxWorld(index), 1, tune, ReachOf(SoundId.RobotBoxLoop));
            var rig = fleet.Rig(index);
            var motion = rig ? rig.Motion : null;
            if (motion == null) return;
            var gait = motion.Gait;
            int steps = gait != null ? gait.Steps : 0;
            var step = MachineTone.StepOf(kind);
            if (steps > was.Steps && !placed && !quiet && step != SoundId.None) SoundBoard.PlayAt(step, at);
            was.Steps = steps;
            if (motion.SettingUp) return;

            float drive = MachineTone.Drive(motion.Velocity.magnitude, robot.Spec.BodySpeed, motion.TurnRate);
            var loop = MachineTone.LoopOf(kind);
            robotVoices.Offer(key, loop, at, MachineTone.DriveLevel(drive, robot.State == RobotState.Working), MachineTone.DrivePitch(drive) * tune,
                ReachOf(loop));
            float contact = motion.Contact;
            if (contact > MachineTone.Rest)
                robotVoices.Offer(key, SoundId.RobotToolLoop, miner.Planet.transform.TransformPoint(motion.WorkPoint), contact,
                    MachineTone.ToolPitch(contact) * tune, ReachOf(SoundId.RobotToolLoop));
        }

        // ------------------------------------------------------------------ drones

        private void StepDrones(Vector3 ear, float now)
        {
            droneVoices.Begin(ear);
            drones.Begin();
            int number = 0;
            var fleet = miner.Drones;
            int count = fleet ? fleet.HeardCount : 0;
            for (int i = 0; i < count; i++)
                if (fleet.Heard(i, out var drone)) HearDrone(DroneFamily.Mining, drone, number++, now);
            var registry = miner.Buildings;
            count = registry ? registry.CouriersShown : 0;
            for (int i = 0; i < count; i++) HearDrone(DroneFamily.Courier, registry.HeardCourier(i), number++, now);
            count = registry ? registry.CollectorsShown : 0;
            for (int i = 0; i < count; i++) HearDrone(DroneFamily.Collector, registry.HeardCollector(i), number++, now);
            while (drones.TakeGone(out _, out var last))
                if (!quiet) Cue(last.Family, MachineTone.CueOf(true, last.Docked, false, false), last.Position, false);
            droneVoices.End();
        }

        private void HearDrone(DroneFamily family, in HeardDrone drone, int number, float now)
        {
            int key = MachineTone.DroneKey(family, drone.Owner, drone.Slot);
            ref var was = ref drones.See(key, number, out bool fresh);
            if (!quiet)
            {
                var cue = MachineTone.CueOf(!fresh, was.Docked, true, drone.Docked);
                Cue(family, cue, drone.Position, true);
                // The rotors come in over the end of the launch.
                if (cue == DroneCue.Launch) was.FlyFrom = now + .35f;
            }
            was.Family = family;
            was.Position = drone.Position;
            was.Docked = drone.Docked;
            if (drone.Docked) return;
            float tune = MachineTone.Detune(key);
            var loop = MachineTone.LoopOf(family);
            if (now >= was.FlyFrom)
                droneVoices.Offer(key, loop, drone.Position, MachineTone.FlightLevel(drone.Speed), MachineTone.FlightPitch(drone.Speed) * tune, ReachOf(loop));
            if (drone.Cutting) droneVoices.Offer(key, SoundId.DroneBeamLoop, drone.Position, 1, tune, ReachOf(SoundId.DroneBeamLoop));
        }

        /// <summary>
        /// Taking off and landing; a freight drone that stands on a pad afterwards (<paramref name="stays"/>) is loaded or
        /// unloaded there.
        /// </summary>
        private static void Cue(DroneFamily family, DroneCue cue, Vector3 at, bool stays)
        {
            if (cue == DroneCue.None) return;
            float pitch = MachineTone.PadPitch(family);
            if (cue == DroneCue.Launch) SoundBoard.PlayAt(SoundId.DroneLaunch, at, 1, pitch);
            if (cue == DroneCue.Dock) SoundBoard.PlayAt(SoundId.DroneDock, at, 1, pitch);
            if (family != DroneFamily.Mining && stays && cue != DroneCue.Launch)
                SoundBoard.PlayAt(SoundId.CourierLoad, at, 1, 1, cue == DroneCue.Dock ? .4f : 0);
        }
    }
}
