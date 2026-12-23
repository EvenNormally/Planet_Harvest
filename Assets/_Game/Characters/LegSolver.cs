using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// Geometry of putting a foot on uneven ground (<see cref="FootPlanting"/>): pure functions in any frame, "up" is
    /// whatever the caller passes (radial gravity).
    /// </summary>
    public static class LegSolver
    {
        /// <summary>Foot lift in the clip up to which the foot stands, and from which it swings freely (metres).</summary>
        public const float StandLift = .02f, SwingLift = .12f;

        /// <summary>1 while the foot stands, 0 while it swings; <paramref name="lift"/> is the lower one of heel and ball.</summary>
        public static float Stance(float lift) => 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(StandLift, SwingLift, lift));

        /// <summary>
        /// How far the ankle moves along up. Rising ground lifts the foot in every phase (it never passes through the
        /// slope), falling ground pulls it down only while it stands. A tilted sole needs a little more height, because
        /// the ankle keeps its distance to the ground along the normal.
        /// </summary>
        /// <param name="height">Ground under the foot against the figure's own level.</param>
        /// <param name="slopeCosine">Cosine between up and the ground normal.</param>
        /// <param name="ankle">Height of the ankle above the sole.</param>
        public static float AnkleOffset(float height, float slopeCosine, float ankle, float stance) =>
            (height > 0 ? height : height * stance) + ankle * (1 / Mathf.Max(.5f, slopeCosine) - 1) * stance;

        /// <summary>
        /// Two-bone solution: keeps both bone lengths and the side the knee bends to, and brings the ankle to
        /// <paramref name="target"/> (as near as the leg reaches). <paramref name="ahead"/> is the bend direction for a
        /// stretched leg.
        /// </summary>
        public static void Solve(Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 target, Vector3 ahead,
            out Vector3 newKnee, out Vector3 newAnkle)
        {
            float thigh = (knee - hip).magnitude, shin = (ankle - knee).magnitude;
            Vector3 line = target - hip;
            float distance = line.magnitude;
            if (thigh < 1e-4f || shin < 1e-4f || distance < 1e-4f)
            {
                newKnee = knee;
                newAnkle = ankle;
                return;
            }
            Vector3 direction = line / distance;
            distance = Mathf.Clamp(distance, Mathf.Abs(thigh - shin) + 1e-3f, (thigh + shin) * .9995f);
            Vector3 old = (ankle - hip).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(knee - hip, old);
            // a nearly straight leg has no usable side of its own
            if (bend.sqrMagnitude < 1e-5f) bend = Vector3.ProjectOnPlane(ahead, old);
            bend = Vector3.ProjectOnPlane(Quaternion.FromToRotation(old, direction) * bend, direction).normalized;
            float along = (thigh * thigh - shin * shin + distance * distance) / (2 * distance);
            float out2 = Mathf.Max(0, thigh * thigh - along * along);
            newKnee = hip + direction * along + bend * Mathf.Sqrt(out2);
            newAnkle = hip + direction * distance;
        }
    }
}
