using System;
using UnityEngine;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// B-04: frees a player buried in solid voxels (pure, planet-local metres with the planet centre as origin; radial
    /// gravity, world y is never "up"). A player counts as buried when the body centre and the head both lie in solid
    /// cells on <see cref="ChecksBeforeRescue"/> checks in a row (one check every <see cref="CheckSeconds"/>). The rescue
    /// climbs radially outwards in <see cref="ClimbStep"/> steps up to <see cref="MaxClimb"/> until body and head are free;
    /// if nothing is free in that reach, or the player left the planet (inside the heart radius, beyond
    /// <see cref="LostFactor"/> × planet radius, not a number), the player returns to the base.
    /// </summary>
    public static class StuckRule
    {
        public const float CheckSeconds = .5f, ClimbStep = .5f, MaxClimb = 40f, HeadAbove = .8f, LostFactor = 3f;
        public const int ChecksBeforeRescue = 2;

        public enum Verdict { Free, Buried, Climb, ReturnToBase }

        /// <summary>Is a body (centre at <paramref name="centre"/>) stuck right now? No rescue decision yet.</summary>
        public static bool IsBuried(Vector3 centre, Func<Vector3, bool> solid)
        {
            Vector3 up = Up(centre);
            return solid(centre) && solid(centre + up * HeadAbove);
        }

        /// <summary>
        /// One check. <paramref name="buriedChecks"/> counts buried checks in a row (reset when free). Returns
        /// <see cref="Verdict.Climb"/> with the free body centre in <paramref name="freeCentre"/>, or
        /// <see cref="Verdict.ReturnToBase"/>; otherwise Free or Buried (wait for the next check).
        /// </summary>
        public static Verdict Check(Vector3 centre, float planetRadius, float heartRadius, Func<Vector3, bool> solid,
            ref int buriedChecks, out Vector3 freeCentre)
        {
            freeCentre = centre;
            float distance = centre.magnitude;
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance > planetRadius * LostFactor)
            {
                buriedChecks = 0;
                return Verdict.ReturnToBase;
            }
            if (distance < heartRadius && buriedChecks + 1 >= ChecksBeforeRescue && solid(centre))
            {
                buriedChecks = 0;
                return Verdict.ReturnToBase;
            }
            if (!IsBuried(centre, solid))
            {
                buriedChecks = 0;
                return Verdict.Free;
            }
            if (++buriedChecks < ChecksBeforeRescue) return Verdict.Buried;
            buriedChecks = 0;
            return TryClimb(centre, solid, out freeCentre) ? Verdict.Climb : Verdict.ReturnToBase;
        }

        /// <summary>First body centre radially above <paramref name="centre"/> with body and head out of the rock.</summary>
        public static bool TryClimb(Vector3 centre, Func<Vector3, bool> solid, out Vector3 freeCentre)
        {
            Vector3 up = Up(centre);
            for (float climb = ClimbStep; climb <= MaxClimb + 1e-3f; climb += ClimbStep)
            {
                Vector3 probe = centre + up * climb;
                if (!solid(probe) && !solid(probe + up * HeadAbove) && !solid(probe - up * .5f * HeadAbove))
                {
                    // A little above the free point so the capsule lands on the surface instead of in it.
                    freeCentre = probe + up * .2f;
                    return true;
                }
            }
            freeCentre = centre;
            return false;
        }

        private static Vector3 Up(Vector3 centre) => centre.sqrMagnitude > 1e-8f ? centre.normalized : Vector3.up;
    }
}
