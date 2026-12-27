using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>What a water building does right now; everything its rig shows comes from here (host and guest alike).</summary>
    public struct PumpRigInput
    {
        /// <summary>0..1: how hard the pump works (<c>BuildingRegistry.PumpEffort</c>); 0 for tanks.</summary>
        public float Effort;
        /// <summary>Turns faster with the level and the pump hub (1 = base speed).</summary>
        public float Speed;
        /// <summary>0..1: fill of its tank.</summary>
        public float Fill;
        /// <summary>The floating pump stands on the bed (outriggers down).</summary>
        public bool Settled;
        /// <summary>Metres from the model's origin down to the water line it draws from (telescope); negative = unknown.</summary>
        public float Drop;
        /// <summary>Direction to the intake in model space (jib); zero = unknown.</summary>
        public Vector3 Intake;
    }

    /// <summary>
    /// Moves the named parts of a water building (contract: Tools/Blender/pumpen/pump_kit.py, MOTION CONTRACT): crank
    /// drive with pistons and rods, flywheels, turbines, fans, governor, gauges, valve wheels, fill column, float,
    /// outriggers, telescopic suction pipe and jib. Plain class, stepped by <see cref="BuildingRegistry"/>; all parts are
    /// optional (the primitive fallback has none) and rest without rotation, so angles are set directly. No allocation
    /// after construction.
    /// </summary>
    public sealed class PumpRig
    {
        /// <summary>Fully animated up to this camera distance, every third frame up to <see cref="ReducedDistance"/>, then not at all.</summary>
        /// <remarks>Not constants: film pictures widen them (#541); the game never changes them.</remarks>
        public static float FullDistance = 60, ReducedDistance = 140;
        /// <summary>Seconds a valve wheel takes to open or close, the outriggers to swing, the telescope to run out.</summary>
        public const float ValveSeconds = 1.6f, LegSeconds = 2.4f, TelescopeSeconds = 5f;
        /// <summary>Needle angle at zero and sweep to full (degrees, negative = clockwise seen from the front).</summary>
        public const float NeedleZero = 120, NeedleSweep = -240;
        public const float ValveTurn = 300, LegTurn = 180, SpoutDown = 24, GovernorOut = 46, JibLimit = 115, JibSpeed = 25;

        /// <summary>Geometry of a kind's drive (metres); the same numbers as RIG in the Blender modules.</summary>
        public struct Geometry
        {
            public float Crank, Rod, Telescope, Float;
            /// <summary>Turns of the crankshaft per second at full effort and speed 1.</summary>
            public float Turns;
        }

        public static Geometry GeometryOf(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.ShorePump: return new Geometry { Crank = .16f, Rod = .62f, Turns = .8f };
                case BuildingKind.FloatPump: return new Geometry { Crank = .14f, Rod = .6f, Turns = 1f };
                case BuildingKind.SuctionTower: return new Geometry { Crank = .18f, Rod = .7f, Telescope = 2.1f, Turns = .65f };
                case BuildingKind.BallTank: return new Geometry { Float = 2.6f };
                case BuildingKind.PumpHub: return new Geometry { Crank = .15f, Rod = .58f, Turns = .9f };
                default: return default;
            }
        }

        /// <summary>Kinds that have a rig.</summary>
        public static bool Has(BuildingKind kind) => PumpRules.HoldsWater(kind) || kind == BuildingKind.PumpHub;

        /// <summary>
        /// Height of a crosshead above its rest pose at crank angle <paramref name="degrees"/> (slider crank).
        /// Odd pistons run half a turn later and rest at the bottom.
        /// </summary>
        public static float PistonOffset(in Geometry g, int index, float degrees, out float rodDegrees)
        {
            bool odd = (index & 1) == 1;
            float angle = (degrees + (odd ? 180 : 0)) * Mathf.Deg2Rad;
            float side = g.Crank * Mathf.Sin(angle);
            rodDegrees = g.Rod > 0 ? -Mathf.Asin(Mathf.Clamp(side / g.Rod, -1, 1)) * Mathf.Rad2Deg : 0;
            float height = g.Crank * Mathf.Cos(angle) + Mathf.Sqrt(Mathf.Max(0, g.Rod * g.Rod - side * side));
            return height - ((odd ? -g.Crank : g.Crank) + g.Rod);
        }

        /// <summary>Needle angle for a value 0..1.</summary>
        public static float NeedleAngle(float value) => NeedleZero + NeedleSweep * Mathf.Clamp01(value);

        private readonly struct Part
        {
            public readonly Transform T;
            public readonly Vector3 Rest;
            public Part(Transform t) { T = t; Rest = t.localPosition; }
            public void Turn(float degrees, Vector3 axis) => T.localRotation = Quaternion.AngleAxis(degrees, axis);
            public void Slide(float y) => T.localPosition = new Vector3(Rest.x, Rest.y + y, Rest.z);
        }

        private static readonly Part[] None = new Part[0];

        private readonly Geometry geometry;
        private readonly Part[] flywheels, pistons, rods, turbines, fans, valves, needles, legs, pipes, arms;
        private readonly bool[] legForward;
        private readonly Transform level, floater, reel, beacon, governor, jib, head, spout;
        private readonly Vector3 floaterRest;
        private readonly float seed, nozzleHeight;
        private float crank, spin, open, legsDown, telescope, shownFill, yaw, flow;
        private bool posed, settled, piping;

        /// <summary>A run of the telescope counts from this share of its way on: it also follows the sinking water in small steps.</summary>
        public const float PipeMove = .25f;
        /// <summary>Times the outriggers set out to swing (sound).</summary>
        public int LegMoves { get; private set; }
        /// <summary>Times the telescope set out on a run of at least <see cref="PipeMove"/> (sound).</summary>
        public int PipeMoves { get; private set; }
        /// <summary>Crank angle in degrees (tests, sound).</summary>
        public float CrankAngle => crank;
        /// <summary>0..1: smoothed share of the full speed the drive turns with.</summary>
        public float Flow => flow;
        /// <summary>True if the model has at least one part of the contract.</summary>
        public bool Any { get; }

        public PumpRig(BuildingKind kind, Transform model)
        {
            geometry = GeometryOf(kind);
            var byName = new Dictionary<string, Transform>(64, StringComparer.Ordinal);
            if (model)
                foreach (var child in model.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(child.name)) byName.Add(child.name, child);
            flywheels = Row(byName, "Schwungrad");
            pistons = Row(byName, "Kolben");
            rods = Row(byName, "Pleuel");
            turbines = Row(byName, "Turbine");
            fans = Row(byName, "Kuehlluefter");
            valves = Row(byName, "Ventilrad");
            needles = Row(byName, "Zeiger");
            legs = Row(byName, "Stelze");
            pipes = Row(byName, "Saugrohr");
            arms = Row(byName, "Reglerarm");
            legForward = new bool[legs.Length];
            for (int i = 0; i < legs.Length; i++) legForward[i] = legs[i].Rest.z > 0;
            byName.TryGetValue("Fuellstand", out level);
            byName.TryGetValue("Schwimmer", out floater);
            byName.TryGetValue("Schlauchtrommel", out reel);
            byName.TryGetValue("Warnleuchte", out beacon);
            byName.TryGetValue("Regler", out governor);
            byName.TryGetValue("Ausleger", out jib);
            byName.TryGetValue("Saugkopf", out head);
            byName.TryGetValue("Saugarm", out spout);
            if (floater) floaterRest = floater.localPosition;
            if (head) nozzleHeight = model.InverseTransformPoint(head.position).y;
            Any = flywheels.Length + pistons.Length + turbines.Length + valves.Length + needles.Length + legs.Length + pipes.Length > 0 ||
                level || floater || governor;
            // Two pumps side by side never run in step.
            seed = model ? Mathf.Abs(model.GetInstanceID() % 360) : 0;
            crank = seed;
            shownFill = -1;
        }

        private static Part[] Row(Dictionary<string, Transform> byName, string prefix)
        {
            int count = 0;
            while (byName.ContainsKey(prefix + count)) count++;
            if (count == 0) return None;
            var row = new Part[count];
            for (int i = 0; i < count; i++) row[i] = new Part(byName[prefix + i]);
            return row;
        }

        /// <summary>
        /// Advances the rig by <paramref name="seconds"/> and poses the parts. Far rigs are stepped with the summed time of
        /// the skipped frames by the caller; the first step poses everything at once.
        /// </summary>
        public void Step(float seconds, in PumpRigInput input)
        {
            if (!Any) return;
            float effort = Mathf.Clamp01(input.Effort);
            float turns = geometry.Turns * Mathf.Max(.2f, input.Speed) * effort;
            flow = effort;
            crank = Mathf.Repeat(crank + turns * 360 * seconds, 360);
            spin = Mathf.Repeat(spin + turns * 360 * 3.2f * seconds, 360);
            bool first = !posed;
            posed = true;
            open = first ? (effort > .02f ? 1 : 0) : Mathf.MoveTowards(open, effort > .02f ? 1 : 0, seconds / ValveSeconds);
            legsDown = first ? (input.Settled ? 1 : 0) : Mathf.MoveTowards(legsDown, input.Settled ? 1 : 0, seconds / LegSeconds);
            if (!first && legs.Length > 0 && input.Settled != settled) LegMoves++;
            settled = input.Settled;
            float fill = Mathf.Clamp01(input.Fill);
            shownFill = first || shownFill < 0 ? fill : Mathf.MoveTowards(shownFill, fill, seconds * .6f);

            for (int i = 0; i < flywheels.Length; i++) flywheels[i].Turn(crank, Vector3.right);
            for (int i = 0; i < pistons.Length; i++)
            {
                float offset = PistonOffset(geometry, i, crank, out float rod);
                pistons[i].Slide(offset);
                if (i < rods.Length) rods[i].Turn(rod, Vector3.right);
            }
            for (int i = 0; i < turbines.Length; i++) turbines[i].Turn(spin, Vector3.up);
            for (int i = 0; i < fans.Length; i++) fans[i].Turn(-spin * 1.7f, Vector3.up);
            if (head) head.localRotation = Quaternion.AngleAxis(spin * .25f, Vector3.up);
            if (beacon && effort > .02f) beacon.localRotation = Quaternion.AngleAxis(spin * .5f, Vector3.up);
            if (governor)
            {
                governor.localRotation = Quaternion.AngleAxis(spin * .6f, Vector3.up);
                float swing = 6 + (GovernorOut - 6) * Mathf.Clamp01(effort * Mathf.Max(.2f, input.Speed) / 2.5f + effort * .45f);
                for (int i = 0; i < arms.Length; i++) arms[i].Turn((i & 1) == 0 ? -swing : swing, Vector3.forward);
            }
            for (int i = 0; i < valves.Length; i++) valves[i].Turn(((i & 1) == 0 ? 1 : -1) * ValveTurn * Smooth(open), Vector3.forward);
            for (int i = 0; i < needles.Length; i++)
            {
                // First needle: pressure (follows the effort and trembles with the stroke), second: fill, third: speed.
                float value = i == 1 ? shownFill : i == 2 ? Mathf.Clamp01(input.Speed / 2.5f) * effort : effort * .82f;
                float tremble = i == 1 ? 0 : effort * 4 * Mathf.Sin((crank * 2 + i * 70) * Mathf.Deg2Rad);
                needles[i].Turn(NeedleAngle(value) + tremble, Vector3.forward);
            }
            if (level) level.localScale = new Vector3(1, Mathf.Max(.02f, shownFill), 1);
            if (floater) floater.localPosition = floaterRest + Vector3.up * (shownFill * geometry.Float);
            for (int i = 0; i < legs.Length; i++) legs[i].Turn((legForward[i] ? LegTurn : -LegTurn) * Smooth(legsDown), Vector3.right);
            if (reel) reel.localRotation = Quaternion.AngleAxis(legsDown * -220 + Mathf.Sin(crank * Mathf.Deg2Rad) * 3 * effort, Vector3.right);

            if (pipes.Length > 0)
            {
                // The nozzle follows the water line as far as the telescope reaches.
                float reach = geometry.Telescope * pipes.Length;
                float wanted = input.Drop < 0 || reach <= 0 ? 0 : Mathf.Clamp01((nozzleHeight + input.Drop) / reach);
                float way = first ? 0 : Mathf.Abs(wanted - telescope);
                if (way > PipeMove && !piping) PipeMoves++;
                piping = way > PipeMove || (piping && way > .01f);
                telescope = first ? wanted : Mathf.MoveTowards(telescope, wanted, seconds / TelescopeSeconds);
                for (int i = 0; i < pipes.Length; i++) pipes[i].Slide(-geometry.Telescope * telescope);
            }
            if (jib)
            {
                float wanted = 0;
                if (input.Intake.sqrMagnitude > .01f) wanted = Mathf.Clamp(Mathf.Atan2(-input.Intake.x, -input.Intake.z) * Mathf.Rad2Deg, -JibLimit, JibLimit);
                yaw = first ? wanted : Mathf.MoveTowards(yaw, wanted, seconds * JibSpeed);
                jib.localRotation = Quaternion.AngleAxis(yaw, Vector3.up);
            }
            if (spout) spout.localRotation = Quaternion.AngleAxis(SpoutDown * Smooth(open), Vector3.right);
        }

        private static float Smooth(float t) => t * t * (3 - 2 * t);
    }
}
