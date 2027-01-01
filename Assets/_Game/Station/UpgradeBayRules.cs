using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The timetable of the upgrade room (pure): what the two robot arms, the turntable, its jaws and the beam stand do while a
    /// purchase is fitted (ENTSCHEIDUNGEN.md #499). At the start and at the end everything is at rest, so a guest who arrives in
    /// between sees nothing left half-way. No state besides the time of the run; where the arms go is <see cref="UpgradeBayPlan"/>.
    /// The run (0 … 1): the thing appears as a blueprint, the jaws close on it, arm A picks its tool and both arms reach in. Then
    /// one step per stage: arm A sets a part while the table stands, draws back, and arm B welds the seam while the table turns the
    /// piece under its nozzle. A scan pass, one lamp per stage, a turn of honour while the arms leave, a last flash.
    /// </summary>
    public static class UpgradeBayRules
    {
        public const int HighestLevel = 5;
        /// <summary>Range of the beam emitter's nod (degrees).</summary>
        public const float EmitterNod = 18;

        /// <summary>The blueprint stands (share of the run).</summary>
        public const float AppearEnd = .14f;
        /// <summary>The jaws close on the piece; they let go with the glow after the run.</summary>
        public const float JawStart = .05f, JawEnd = .14f;
        /// <summary>The arms set off, stand ready beside the piece, leave and are back at rest. Arm B follows a little later.</summary>
        public const float ReachStart = .05f, ReachEnd = .175f, LeaveStart = .73f, LeaveEnd = .89f, Lag = .012f;
        /// <summary>Arm A is back beside the piece after the scan: from here both fold up again.</summary>
        public const float FoldStart = .775f;
        /// <summary>Window of the steps, one per stage.</summary>
        public const float WeldStart = .25f, WeldEnd = .60f;
        /// <summary>The scan frame runs over the finished thing.</summary>
        public const float ScanStart = .62f, ScanEnd = .73f;
        /// <summary>The first stage lamp lights, and the time to each next one.</summary>
        public const float LampStart = .73f, LampStep = .03f;
        /// <summary>Middle and half length of the last flash.</summary>
        public const float FlashAt = .89f, FlashHalf = .04f;

        /// <summary>
        /// Shares of a step: arm A is at the piece, its part sits, it is away again; from <see cref="BurstFrom"/> to the end the arc
        /// burns and the table turns.
        /// </summary>
        public const float TouchFrom = .16f, TapAt = .22f, TouchTo = .28f, AwayAt = .40f, BurstFrom = .40f;
        /// <summary>Turn of the table under the nozzle in one step (degrees).</summary>
        public const float StepTurn = 40;
        /// <summary>Opening of the gripper round a part, and wide open (degrees; the model allows 26).</summary>
        public const float FingerHold = 7, FingerOpen = 24;

        /// <summary>Seconds the finished thing stays on the table after the run, and the stage lamps after it.</summary>
        public const float Afterglow = 1.1f, LampHold = 5;

        /// <summary>Seconds a fitting takes: longer for a higher stage, longest for a beam licence (the beam test).</summary>
        public static float Duration(StationDesk desk, int level) =>
            (desk == StationDesk.Beam ? 6.2f : 5.2f) + .5f * Mathf.Clamp(level, 0, HighestLevel);

        /// <summary>Tool of arm A for what a desk sells: big things get parts set, tools and machines are screwed, a beam is measured.</summary>
        public static StationTool ToolFor(StationDesk desk) =>
            desk == StationDesk.Beam ? StationTool.Scanner : desk == StationDesk.ToolStages || desk == StationDesk.Machines ? StationTool.Driver : StationTool.Gripper;

        /// <summary>Strength of the picture (0.35 … 1): sparks, light and beam width grow with the stage.</summary>
        public static float Power(int level) => Mathf.Lerp(.35f, 1, Mathf.Clamp(level, 0, HighestLevel) / (float)HighestLevel);

        /// <summary>How much of the blueprint stands (0 … 1).</summary>
        public static float Appear(float t) => RobotIk.Ease(0, AppearEnd, t);

        /// <summary>How far the jaws are closed (0 … 1).</summary>
        public static float Jaws(float t) => RobotIk.Ease(JawStart, JawEnd, t);

        /// <summary>
        /// How far an arm is on its way from rest to the place beside the piece (0 … 1, not eased: every joint eases by itself).
        /// <paramref name="side"/> +1 = arm A, -1 = arm B.
        /// </summary>
        public static float Reach(int side, float t)
        {
            float late = side > 0 ? 0 : Lag;
            return t < WeldStart ? Mathf.InverseLerp(ReachStart + late, ReachEnd + late, t) : 1 - Mathf.InverseLerp(FoldStart + late, LeaveEnd - Lag + late, t);
        }

        /// <summary>True within the window of the steps; whether an arc burns right now says <see cref="Burst"/>.</summary>
        public static bool Welding(float t) => t > WeldStart && t < WeldEnd;

        /// <summary>Steps of a fitting, each with one burst of welding: one per stage, at least one.</summary>
        public static int Bursts(int level) => Mathf.Clamp(level, 1, HighestLevel);

        /// <summary>The step at a moment and how far it is (0 … 1); before the window the start of the first, after it the end of the last.</summary>
        public static int Step(float t, int level, out float share)
        {
            int count = Bursts(level);
            float at = Mathf.InverseLerp(WeldStart, WeldEnd, t) * count;
            int index = Mathf.Min((int)at, count - 1);
            share = Mathf.Clamp01(at - index);
            return index;
        }

        /// <summary>Index of the burst that burns at <paramref name="t"/>, or -1 (before, after and while arm A sets its part).</summary>
        public static int Burst(float t, int level)
        {
            if (!Welding(t)) return -1;
            int index = Step(t, level, out float share);
            return share >= BurstFrom ? index : -1;
        }

        /// <summary>From blueprint (0) to the real thing (1): grows while the arc burns.</summary>
        public static float Solid(float t, int level)
        {
            int index = Step(t, level, out float share);
            return (index + Mathf.InverseLerp(BurstFrom, 1, share)) / Bursts(level);
        }

        /// <summary>
        /// How near arm A is to setting its part (0 = drawn back … 1 = it sits) in a step.
        /// </summary>
        public static float Touch(float share) => RobotIk.Ease(0, TouchFrom, share) * (1 - RobotIk.Ease(TouchTo, AwayAt, share));

        /// <summary>Metres arm A pushes after once its part sits, less than any tool keeps from the hull.</summary>
        public static float Push(float share) => .015f * RobotIk.Ease(0, 1, 1 - Mathf.Abs(share - TapAt) / .05f);

        /// <summary>Opening of the gripper (degrees): round its part, wide after setting it, shut at rest.</summary>
        public static float Fingers(float t, int level)
        {
            if (t < WeldStart) return FingerHold * RobotIk.Ease(.06f, .10f, t);
            if (t >= WeldEnd) return FingerOpen * (1 - RobotIk.Ease(WeldEnd, .68f, t));
            int index = Step(t, level, out float share);
            float open = RobotIk.Ease(TapAt, TouchTo, share), shut = index + 1 < Bursts(level) ? RobotIk.Ease(.6f, .8f, share) : 0;
            return Mathf.Lerp(FingerHold, FingerOpen, open * (1 - shut));
        }

        /// <summary>Size of the part in the gripper (0 none … 1): made there like the blueprint, gone once it is set.</summary>
        public static float Part(float t, int level)
        {
            if (t < WeldStart) return RobotIk.Ease(.08f, .13f, t);
            if (t >= WeldEnd) return 0;
            int index = Step(t, level, out float share);
            return share < TapAt + .02f ? 1 : index + 1 < Bursts(level) ? RobotIk.Ease(.7f, .95f, share) : 0;
        }

        /// <summary>Height of the scan frame over the thing (0 foot … 1 top), or -1 while it is off: once up with the blueprint, once at the end.</summary>
        public static float Scan(float t)
        {
            if (t > 0 && t < AppearEnd) return Appear(t);
            return t > ScanStart && t < ScanEnd ? RobotIk.Ease(ScanStart, ScanEnd, t) : -1;
        }

        /// <summary>Stage lamps that are lit: one after another up to the stage, at most <see cref="HighestLevel"/>.</summary>
        public static int Lit(float t, int level)
        {
            if (t < LampStart) return 0;
            return Mathf.Clamp(1 + Mathf.FloorToInt((t - LampStart) / LampStep), 0, Mathf.Clamp(level, 0, HighestLevel));
        }

        /// <summary>Strength of the last flash (0 … 1), 0 at both ends of the run.</summary>
        public static float Flash(float t) => Mathf.Clamp01(1 - Mathf.Abs(t - FlashAt) / FlashHalf);

        /// <summary>
        /// Turn of the turntable so far (degrees): still while something is set, <see cref="StepTurn"/> under every burst, then on to
        /// one whole turn, which shows the result.
        /// </summary>
        public static float Table(float t, int level)
        {
            int index = Step(t, level, out float share);
            float worked = (index + RobotIk.Ease(BurstFrom, 1, share)) * StepTurn;
            return worked + (360 - Bursts(level) * StepTurn) * RobotIk.Ease(WeldEnd, 1, t);
        }

        /// <summary>
        /// An arm that stops swings a little (degrees, at most 1.5): <paramref name="seconds"/> since it stood, nothing before and
        /// nothing any more after a second.
        /// </summary>
        public static float Settle(float seconds) =>
            seconds <= 0 || seconds >= 1.2f ? 0 : 1.5f * Mathf.Sin(seconds * 20) * Mathf.Exp(-seconds * 6) * (1 - seconds / 1.2f);

        /// <summary>Nod of the beam emitter (degrees): it searches the target, then holds still while the beam stands.</summary>
        public static float Emitter(float t) => BeamOn(t) ? 0 : Mathf.Sin(t * Mathf.PI * 2 * 2.5f) * EmitterNod * (1 - Mathf.Clamp01(t * 3.5f));

        /// <summary>True while the test beam stands between emitter and target.</summary>
        public static bool BeamOn(float t) => t > .3f && t < .88f;

        /// <summary>Width of the test beam (metres): the licence that was bought is seen.</summary>
        public static float BeamWidth(int level) => .06f + .05f * Mathf.Clamp(level, 0, HighestLevel);
    }
}
