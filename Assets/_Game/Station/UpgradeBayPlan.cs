using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Where the arms go during a fitting (pure): made anew for every piece from its hull (<see cref="Prepare"/>), then only read,
    /// by the time of the run. The tips stop before the piece, draw back before they change their height, and a place the joints do
    /// not reach is raised until they do. Nothing is allocated after the first fitting.
    /// </summary>
    public sealed class UpgradeBayPlan
    {
        /// <summary>The place beside the piece every arm passes on its way in and out: outside everything that fits the table. Height over the table.</summary>
        public const float ReadyDistance = 1.12f, ReadyHeight = 1.25f, Lean = 50;
        /// <summary>Metres between a tip and the hull: nozzle at the seam, screwdriver at its bolt, gripper with a part between its fingers, scanner; and drawn back.</summary>
        public const float NozzleGap = .045f, DriverGap = .02f, GripGap = .09f, ScanGap = .28f, Drawn = .10f;
        /// <summary>No tip works nearer to the axis or farther from it, higher over the table, or so low that a jaw would pass under it too closely.</summary>
        private const float Nearest = .16f, Farthest = 1.15f, Highest = 1.75f, Lowest = .24f;
        /// <summary>Where a long piece is narrow the tips follow it only this far in from its widest reach: from step to step they never lunge.</summary>
        private const float Follow = .2f;
        /// <summary>Half the space a tool needs along the height of the piece, and to the side (degrees of the table).</summary>
        private const float ToolHeight = .10f, ToolWidth = 8;

        private readonly StationArmIk a, b;
        private readonly float floor;
        private readonly StationArmPlace[] setAt = new StationArmPlace[UpgradeBayRules.HighestLevel], setOut = new StationArmPlace[UpgradeBayRules.HighestLevel],
            weldAt = new StationArmPlace[UpgradeBayRules.HighestLevel], weldOut = new StationArmPlace[UpgradeBayRules.HighestLevel];
        private StationArmPlace scanLow, scanHigh;
        private StationArmPose readyA, readyScan, readyB;
        private int stage;

        /// <summary>Tool arm A works with; after the last step it always takes the scanner.</summary>
        public StationTool Tool { get; private set; }

        /// <summary>Place of both arms before and after the work.</summary>
        public StationArmPlace Ready { get; }

        /// <param name="tableHeight">Top of the turntable in the frame of the station.</param>
        public UpgradeBayPlan(StationArmIk armA, StationArmIk armB, float tableHeight)
        {
            a = armA;
            b = armB;
            floor = tableHeight;
            Ready = new StationArmPlace(ReadyDistance, tableHeight + ReadyHeight, Lean);
        }

        /// <summary>Height of the seam of a step, as a share of half the height from the middle of the piece (-0.6 … 0.6): every step sits higher.</summary>
        public static float SeamShare(int step, int steps) => Mathf.Lerp(-.6f, .6f, (step + .5f) / steps);

        /// <summary>Plans a fitting of <paramref name="level"/> stages with a tool on a piece.</summary>
        public void Prepare(StationHull hull, StationTool tool, int level)
        {
            Tool = tool;
            stage = level;
            int steps = UpgradeBayRules.Bursts(level);
            float middle = (hull.Foot + hull.Top) * .5f, half = (hull.Top - hull.Foot) * .5f;
            if (a != null)
            {
                float gap = tool == StationTool.Gripper ? GripGap : tool == StationTool.Driver ? DriverGap : ScanGap;
                for (int i = 0; i < steps; i++)
                {
                    // The table stands while arm A is at the piece.
                    float at = a.Bearing - i * UpgradeBayRules.StepTurn;
                    setAt[i] = Settle(a, (int)tool, hull, at - ToolWidth, at + ToolWidth, middle + half * SeamShare(i, steps), gap);
                }
                Outside(hull, setAt, setOut, steps);
                scanLow = Settle(a, (int)StationTool.Scanner, hull, 0, 360, middle - half * .35f, ScanGap);
                scanHigh = Settle(a, (int)StationTool.Scanner, hull, 0, 360, middle + half * .35f, ScanGap);
                scanLow.Pitch = Aim(a, scanLow, hull.Foot);
                scanHigh.Pitch = Aim(a, scanHigh, hull.Top);
                readyA = a.Solve(Ready, (int)tool);
                readyScan = a.Solve(Ready, (int)StationTool.Scanner);
            }
            if (b == null) return;
            for (int i = 0; i < steps; i++)
            {
                // The whole arc the table turns under the nozzle: the nozzle itself stands still.
                float at = b.Bearing - i * UpgradeBayRules.StepTurn;
                weldAt[i] = Settle(b, 0, hull, at - UpgradeBayRules.StepTurn - ToolWidth, at + ToolWidth, middle + half * SeamShare(i, steps), NozzleGap);
            }
            Outside(hull, weldAt, weldOut, steps);
            readyB = b.Solve(Ready, 0);
        }

        /// <summary>The nearest place before the hull at a height over the table, or as little above it as the joints allow.</summary>
        private StationArmPlace Settle(StationArmIk arm, int tool, StationHull hull, float from, float to, float height, float gap)
        {
            for (float at = Mathf.Max(height, Lowest); at <= Highest; at += .05f)
            {
                float low = at - ToolHeight, high = at + ToolHeight * 1.5f;
                float distance = Mathf.Clamp(Mathf.Max(hull.Envelope(from, to, low, high), hull.Envelope(0, 360, low, high) - Follow) + gap, Nearest, Farthest);
                for (int i = 0; i < 4; i++)
                {
                    var place = new StationArmPlace(distance, floor + at, i == 0 ? Lean : i == 1 ? 40 : i == 2 ? 60 : 32);
                    if (arm.Solve(place, tool).Reached) return place;
                }
            }
            return Ready;
        }

        /// <summary>The scanner looks towards a height on the axis as far as the arm can lean it.</summary>
        private float Aim(StationArmIk arm, StationArmPlace place, float height)
        {
            float wanted = Mathf.Clamp(Mathf.Atan2(place.Distance, Mathf.Max(place.Height - floor - height, .01f)) * Mathf.Rad2Deg, 35, 70), held = place.Pitch;
            place.Pitch = wanted;
            return arm.Solve(place, (int)StationTool.Scanner).Reached ? wanted : held;
        }

        /// <summary>Drawn back from every step, clear of the piece all round from the step before to the one after.</summary>
        private void Outside(StationHull hull, StationArmPlace[] at, StationArmPlace[] clear, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                float before = at[Mathf.Max(i - 1, 0)].Height, after = at[Mathf.Min(i + 1, steps - 1)].Height;
                float low = Mathf.Min(before, at[i].Height, after) - floor, high = Mathf.Max(before, at[i].Height, after) - floor;
                clear[i] = at[i];
                clear[i].Distance = Mathf.Clamp(Mathf.Max(hull.Envelope(0, 360, low - ToolHeight, high + ToolHeight * 1.5f), at[i].Distance) + Drawn, at[i].Distance, Farthest);
            }
        }

        /// <summary>Moment at which arm A stands beside the piece again after the last step, with the scanner turned to it.</summary>
        private const float Switched = UpgradeBayRules.WeldEnd + .04f;

        /// <summary>Tool of arm A that works at a moment (its tip is what stands at the piece).</summary>
        public StationTool ToolAt(float t) => t < Switched ? Tool : StationTool.Scanner;

        /// <summary>Place of the tip of arm A between its ways in and out.</summary>
        private StationArmPlace PlaceA(float t)
        {
            if (t < UpgradeBayRules.WeldStart) return StationArmPlace.Travel(Ready, setOut[0], Mathf.InverseLerp(UpgradeBayRules.ReachEnd, UpgradeBayRules.WeldStart, t));
            if (t < UpgradeBayRules.WeldEnd)
            {
                int i = UpgradeBayRules.Step(t, stage, out float share);
                // While the arc burns arm A moves on to the next part, so it is there when the table stands again.
                if (share >= UpgradeBayRules.AwayAt)
                    return i + 1 < UpgradeBayRules.Bursts(stage) ? StationArmPlace.Travel(setOut[i], setOut[i + 1], Mathf.InverseLerp(.45f, 1, share)) : setOut[i];
                var place = setOut[i];
                if (Tool != StationTool.Scanner) place.Distance = Mathf.Lerp(place.Distance, setAt[i].Distance, UpgradeBayRules.Touch(share)) - UpgradeBayRules.Push(share);
                return place;
            }
            if (t < Switched) return StationArmPlace.Travel(setOut[UpgradeBayRules.Bursts(stage) - 1], Ready, Mathf.InverseLerp(UpgradeBayRules.WeldEnd, Switched, t));
            float leave = Mathf.InverseLerp(UpgradeBayRules.LeaveStart, UpgradeBayRules.FoldStart, t);
            var scan = Sweep(UpgradeBayRules.Scan(t), t);
            return leave > 0 ? StationArmPlace.Travel(scan, Ready, leave) : StationArmPlace.Travel(Ready, scan, Mathf.InverseLerp(Switched, Switched + .05f, t));
        }

        /// <summary>The scanner follows its frame up the piece.</summary>
        private StationArmPlace Sweep(float share, float t)
        {
            float up = share >= 0 ? share : t < UpgradeBayRules.ScanEnd ? 0 : 1;
            return new StationArmPlace(Mathf.Max(scanLow.Distance, scanHigh.Distance), Mathf.Lerp(scanLow.Height, scanHigh.Height, up), Mathf.Lerp(scanLow.Pitch, scanHigh.Pitch, up));
        }

        /// <summary>Place of the nozzle of arm B between its ways in and out.</summary>
        private StationArmPlace PlaceB(float t)
        {
            int steps = UpgradeBayRules.Bursts(stage);
            if (t < UpgradeBayRules.WeldStart) return StationArmPlace.Travel(Ready, weldOut[0], Mathf.InverseLerp(UpgradeBayRules.ReachEnd + UpgradeBayRules.Lag, UpgradeBayRules.WeldStart, t));
            if (t >= UpgradeBayRules.WeldEnd)
            {
                float back = Mathf.InverseLerp(UpgradeBayRules.WeldEnd, UpgradeBayRules.WeldEnd + .08f, t);
                return back < .3f ? Pull(weldAt[steps - 1], weldOut[steps - 1].Distance, RobotIk.Ease(0, .3f, back)) : StationArmPlace.Travel(weldOut[steps - 1], Ready, Mathf.InverseLerp(.3f, 1, back));
            }
            int i = UpgradeBayRules.Step(t, stage, out float share);
            const float there = UpgradeBayRules.BurstFrom - .03f;
            if (share >= there) return weldAt[i];
            if (i == 0) return Pull(weldAt[0], weldOut[0].Distance, 1 - RobotIk.Ease(there - .2f, there, share));
            // Off the seam, up to the next one, back in.
            float on = RobotIk.Ease(.05f, there - .05f, share);
            var place = new StationArmPlace(Mathf.Lerp(weldAt[i - 1].Distance, weldAt[i].Distance, on), Mathf.Lerp(weldAt[i - 1].Height, weldAt[i].Height, on),
                Mathf.Lerp(weldAt[i - 1].Pitch, weldAt[i].Pitch, on));
            return Pull(place, Mathf.Max(weldOut[i - 1].Distance, weldOut[i].Distance), RobotIk.Ease(0, .13f, share) * (1 - RobotIk.Ease(there - .13f, there, share)));
        }

        private static StationArmPlace Pull(StationArmPlace place, float distance, float share)
        {
            place.Distance = Mathf.Lerp(place.Distance, distance, share);
            return place;
        }

        /// <summary>Joints of arm A at a moment of a run of <paramref name="seconds"/>.</summary>
        public StationArmPose PoseA(float t, float seconds)
        {
            if (a == null || t <= 0 || t >= 1) return default;
            float reach = UpgradeBayRules.Reach(1, t);
            StationArmPose pose;
            if (t < UpgradeBayRules.ReachEnd) pose = StationArmIk.OnTheWay(readyA, reach);
            else if (reach < 1) pose = StationArmIk.OnTheWay(readyScan, reach);
            else
            {
                var place = PlaceA(t);
                float changed = RobotIk.Ease(UpgradeBayRules.WeldEnd, Switched, t);
                pose = changed >= 1 ? a.Solve(place, (int)StationTool.Scanner) : a.Solve(place, (int)Tool);
                if (changed > 0 && changed < 1) pose = StationArmPose.Blend(pose, a.Solve(place, (int)StationTool.Scanner), changed);
                pose = a.Give(pose, UpgradeBayRules.Settle((t - UpgradeBayRules.ReachEnd) * seconds));
            }
            // The revolver turns while the arm still hangs under the ceiling, and home only when it hangs there again.
            if (t < UpgradeBayRules.ReachStart + .02f) pose.Head = StationArmIk.Between(0, readyA.Head, RobotIk.Ease(.005f, UpgradeBayRules.ReachStart + .02f, t));
            else if (t > UpgradeBayRules.LeaveEnd) pose.Head = StationArmIk.Between(readyScan.Head, 0, RobotIk.Ease(UpgradeBayRules.LeaveEnd, .97f, t));
            return pose;
        }

        /// <summary>Joints of arm B at a moment of a run of <paramref name="seconds"/>.</summary>
        public StationArmPose PoseB(float t, float seconds)
        {
            if (b == null || t <= 0 || t >= 1) return default;
            float reach = UpgradeBayRules.Reach(-1, t), stood = UpgradeBayRules.ReachEnd + UpgradeBayRules.Lag;
            if (reach < 1) return StationArmIk.OnTheWay(readyB, reach);
            return b.Give(b.Solve(PlaceB(t), 0), UpgradeBayRules.Settle((t - stood) * seconds));
        }
    }
}
