using UnityEngine;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// When two raised hands meet (pure): both players played the high-five gesture within a short window, stand close
    /// and face each other. Every client derives it from the gestures it sees, so the clap needs no message of its own.
    /// </summary>
    public static class HighFiveRule
    {
        /// <summary>Seconds a raised hand waits for the other one.</summary>
        public const float Window = 3f;
        /// <summary>Largest distance between the two (metres, feet to feet along the ground).</summary>
        public const float Reach = 2.2f;
        /// <summary>Each must look at the other within this angle (degrees) of the body's heading.</summary>
        public const float Facing = 70f;
        /// <summary>Largest height difference (metres).</summary>
        public const float Step = 1.2f;

        /// <summary>
        /// True when the hands raised at <paramref name="raisedA"/> and <paramref name="raisedB"/> (seconds, any clock)
        /// meet. Positions and headings in one frame; <paramref name="up"/> is the local up at A.
        /// </summary>
        public static bool Meets(Vector3 a, Vector3 forwardA, float raisedA, Vector3 b, Vector3 forwardB, float raisedB, Vector3 up)
        {
            if (Mathf.Abs(raisedA - raisedB) > Window) return false;
            return Near(a, forwardA, b, up) && Near(b, forwardB, a, up);
        }

        /// <summary>True when <paramref name="other"/> stands within reach in front of the body at <paramref name="self"/>.</summary>
        public static bool Near(Vector3 self, Vector3 forward, Vector3 other, Vector3 up)
        {
            Vector3 way = other - self;
            float height = Vector3.Dot(way, up);
            if (Mathf.Abs(height) > Step) return false;
            Vector3 flat = way - up * height;
            float distance = flat.magnitude;
            if (distance > Reach) return false;
            // standing in each other: any heading counts
            if (distance < .2f) return true;
            Vector3 heading = Vector3.ProjectOnPlane(forward, up);
            if (heading.sqrMagnitude < 1e-6f) return false;
            return Vector3.Angle(heading, flat) <= Facing;
        }

        /// <summary>Where the hands meet: half way, at hand height above the feet.</summary>
        public static Vector3 Point(Vector3 feetA, Vector3 feetB, Vector3 up) => (feetA + feetB) * .5f + up * 1.35f;
    }
}
