using System;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>Step of the drone assembly of a large vehicle in front of the workshop.</summary>
    public enum AssemblyPhase
    {
        /// <summary>Drones fly in from high outside (nothing built yet).</summary>
        Approach = 0,
        /// <summary>The lower half of the part groups appears.</summary>
        Chassis = 1,
        /// <summary>The remaining part groups appear.</summary>
        Superstructure = 2,
        /// <summary>The vehicle is complete; the drones climb away.</summary>
        Depart = 3,
        /// <summary>The zone is released and the vehicle handed over.</summary>
        Release = 4
    }

    /// <summary>
    /// Drone assembly of large vehicles as a pure function of the order's progress (from the saved remaining seconds), so
    /// loading and a co-op join resume at the same step and every machine shows the same picture. Phases by progress:
    /// approach 0–0.10, chassis 0.10–0.45, superstructure 0.45–0.85, depart 0.85–0.95, release 0.95–1. This is the coarse
    /// view (state, tests); the way of every single part comes from <see cref="AssemblyPlan"/>.
    /// <para>Drone positions are relative to the assembly zone centre in the zone frame (+y = site up, metres) and
    /// continuous in the progress (no jumps at phase borders), never below <see cref="MinHeight"/>.</para>
    /// </summary>
    public static class AssemblyPhases
    {
        public const float ChassisStart = .10f, SuperstructureStart = .45f, DepartStart = .85f, ReleaseStart = .95f;

        /// <summary>Large vehicles: <see cref="BaseSeconds"/> + <see cref="SecondsPerThousandCredits"/> per 1 000 Cr, at most <see cref="MaxSeconds"/>.</summary>
        public const float BaseSeconds = 20, SecondsPerThousandCredits = 4, MaxSeconds = 90;
        /// <summary>Small vehicles (built inside the bay): 8 s + 1 s per 1 000 Cr, at most 12 s (an order in a save keeps its own total).</summary>
        public const float SmallBaseSeconds = 8, SmallSecondsPerThousandCredits = 1, SmallMaxSeconds = 12;

        /// <summary>Lowest drone height above the zone floor (metres).</summary>
        public const float MinHeight = 1.5f;
        public const int MinDrones = 2, MaxDrones = 4;
        /// <summary>Footprint area (m²) from which three, and four, drones build.</summary>
        public const float ThreeDroneArea = 40, FourDroneArea = 100;

        /// <summary>Drones fly in from this far outside the zone and this high above the vehicle (metres).</summary>
        public const float ArrivalDistance = 20, ArrivalHeight = 20;
        /// <summary>During depart and release the drones move this far out and up (metres).</summary>
        public const float LeaveDistance = 14, LeaveHeight = 30;
        /// <summary>Orbits per whole assembly and shuttle strokes (in and out) per whole assembly.</summary>
        public const float WorkTurns = 1.5f, Shuttles = 6;

        private const float TwoPi = Mathf.PI * 2;

        /// <summary>Build time of a large vehicle (seconds): 900 Cr 23.6 s, 6 000 Cr 44 s, from 17 500 Cr 90 s.</summary>
        public static float Duration(int price) =>
            Math.Min(MaxSeconds, BaseSeconds + SecondsPerThousandCredits * Math.Max(0, price) / 1000f);

        /// <summary>Build time of a small vehicle (seconds).</summary>
        public static float SmallDuration(int price) =>
            Math.Min(SmallMaxSeconds, SmallBaseSeconds + SmallSecondsPerThousandCredits * Math.Max(0, price) / 1000f);

        /// <summary>Progress 0..1 from the remaining seconds; 1 for a non-positive total, 0 for NaN.</summary>
        public static float Progress(float secondsLeft, float total)
        {
            if (!(total > 0)) return 1;
            return Clamp01(1 - secondsLeft / total);
        }

        /// <summary>Phase of a progress and the progress within it (<paramref name="local"/> 0..1).</summary>
        public static AssemblyPhase PhaseOf(float progress, out float local)
        {
            float p = Clamp01(progress);
            if (p < ChassisStart)
            {
                local = p / ChassisStart;
                return AssemblyPhase.Approach;
            }
            if (p < SuperstructureStart)
            {
                local = (p - ChassisStart) / (SuperstructureStart - ChassisStart);
                return AssemblyPhase.Chassis;
            }
            if (p < DepartStart)
            {
                local = (p - SuperstructureStart) / (DepartStart - SuperstructureStart);
                return AssemblyPhase.Superstructure;
            }
            if (p < ReleaseStart)
            {
                local = (p - DepartStart) / (ReleaseStart - DepartStart);
                return AssemblyPhase.Depart;
            }
            local = (p - ReleaseStart) / (1 - ReleaseStart);
            return AssemblyPhase.Release;
        }

        /// <summary>
        /// Visible part groups of <paramref name="groups"/> (ordered bottom to top): none during the approach, the lower
        /// half (rounded up) rising evenly through the chassis phase, the rest through the superstructure, all from depart on.
        /// </summary>
        public static int RevealedGroups(float progress, int groups)
        {
            if (groups <= 0) return 0;
            int lower = (groups + 1) / 2;
            switch (PhaseOf(progress, out float local))
            {
                case AssemblyPhase.Approach:
                    return 0;
                case AssemblyPhase.Chassis:
                    return Math.Min(lower, Steps(local, lower));
                case AssemblyPhase.Superstructure:
                    return Math.Min(groups, lower + Steps(local, groups - lower));
                default:
                    return groups;
            }
        }

        /// <summary>0 at local 0, rising to <paramref name="count"/> at local 1 (the first one right after the start).</summary>
        private static int Steps(float local, int count) => count <= 0 ? 0 : Math.Max(0, Mathf.CeilToInt(local * count - 1e-4f));

        /// <summary>Drones of an assembly by footprint area: 2 below 40 m², 3 below 100 m², else 4.</summary>
        public static int DroneCount(Vector2 footprint)
        {
            float area = Mathf.Abs(footprint.x * footprint.y);
            if (!(area >= ThreeDroneArea)) return MinDrones;
            return area < FourDroneArea ? 3 : MaxDrones;
        }

        /// <summary>
        /// Position of drone <paramref name="drone"/> of <paramref name="drones"/> relative to the zone centre (zone frame,
        /// +y up; <paramref name="zoneSize"/> = vehicle width x, height y, length z). Approach: from high outside to the
        /// work orbit; chassis and superstructure: orbit and shuttle over the vehicle, rising with it; depart: climb away;
        /// release: further out and up. Deterministic and continuous in the progress.
        /// </summary>
        public static Vector3 DroneOffset(int drone, int drones, float progress, Vector3 zoneSize)
        {
            drones = Math.Max(1, drones);
            drone = ((drone % drones) + drones) % drones;
            float slot = drone / (float)drones;
            float p = Clamp01(progress);
            float sx = Mathf.Max(1, Finite(Mathf.Abs(zoneSize.x)));
            float sy = Finite(Mathf.Abs(zoneSize.y));
            float sz = Mathf.Max(1, Finite(Mathf.Abs(zoneSize.z)));
            Vector3 position;
            if (p < ChassisStart)
                position = Vector3.Lerp(Arrival(slot, sx, sy, sz), Work(slot, p, sx, sy, sz), Smooth(p / ChassisStart));
            else if (p < DepartStart)
                position = Work(slot, p, sx, sy, sz);
            else if (p < ReleaseStart)
                position = Vector3.Lerp(Work(slot, p, sx, sy, sz), Leave(slot, p, sx, sy, sz),
                    Smooth((p - DepartStart) / (ReleaseStart - DepartStart)));
            else
                position = Leave(slot, p, sx, sy, sz);
            position.y = Mathf.Max(MinHeight, position.y);
            return position;
        }

        /// <summary>Start point high outside the zone on the drone's side.</summary>
        private static Vector3 Arrival(float slot, float sx, float sy, float sz)
        {
            float angle = slot * TwoPi;
            float radius = Mathf.Max(sx, sz) * .5f + ArrivalDistance;
            return new Vector3(Mathf.Cos(angle) * radius, sy + ArrivalHeight, Mathf.Sin(angle) * radius);
        }

        /// <summary>Work orbit over the vehicle: turns with the progress, shuttles in and out, rises with the build.</summary>
        private static Vector3 Work(float slot, float p, float sx, float sy, float sz)
        {
            float angle = (slot + p * WorkTurns) * TwoPi;
            float shuttle = .5f + .5f * Mathf.Sin((p * Shuttles + slot) * TwoPi);
            float reach = Mathf.Lerp(.25f, .6f, shuttle);
            float build = Mathf.Clamp01((p - ChassisStart) / (DepartStart - ChassisStart));
            float y = MinHeight + .5f + sy * Mathf.Lerp(.4f, 1f, build) + .3f * Mathf.Sin((p * Shuttles * 2 + slot) * TwoPi);
            return new Vector3(Mathf.Cos(angle) * sx * .5f * reach, y, Mathf.Sin(angle) * sz * .5f * reach);
        }

        /// <summary>Way out: keeps turning, moves outward and climbs over depart and release.</summary>
        private static Vector3 Leave(float slot, float p, float sx, float sy, float sz)
        {
            float angle = (slot + p * WorkTurns) * TwoPi;
            float away = Mathf.Clamp01((p - DepartStart) / (1 - DepartStart));
            float radius = Mathf.Max(sx, sz) * .5f + LeaveDistance * away;
            return new Vector3(Mathf.Cos(angle) * radius, MinHeight + sy + 3 + LeaveHeight * away, Mathf.Sin(angle) * radius);
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        private static float Clamp01(float value) => float.IsNaN(value) ? 0 : Mathf.Clamp01(value);

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : value;
    }
}
