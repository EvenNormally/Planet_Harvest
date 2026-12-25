using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Pure rules of the shaft the orbital cannon rides down on (#532). The shaft stands still on the planet: equal
    /// segments are stacked from its top at the landing down into the planet heart, and the platform cuts it off at the
    /// roof of its drive well. Everything follows from the landing and the depth of the platform, so nothing of it is
    /// saved or sent.
    /// </summary>
    public static class ShaftPlan
    {
        /// <summary>How far the lowest segment reaches below the top of the heart (m): its cut end hides in the heart.</summary>
        public const float HeartBite = .5f;
        /// <summary>Seconds the brake jaws take to open or close (shorter than the warning before a descent).</summary>
        public const float ReleaseSeconds = 1.2f;

        /// <summary>
        /// Segments of <paramref name="segment"/> m that reach from the top of the shaft (<paramref name="top"/>, height in
        /// the landing frame) down to <see cref="HeartBite"/> below the heart top (<paramref name="heartTop"/>, same frame).
        /// </summary>
        public static int SegmentCount(float top, float heartTop, float segment) =>
            segment <= 0 || top <= heartTop - HeartBite ? 0 : Mathf.CeilToInt((top - heartTop + HeartBite) / segment - 1e-4f);

        /// <summary>
        /// The segment (0 = top) the platform's cut crosses after sinking <paramref name="drop"/> m; segments before it are
        /// gone into the hub. Equals <paramref name="count"/> when nothing is left.
        /// </summary>
        public static int Head(float drop, float segment, int count) =>
            segment <= 0 ? count : Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0, drop) / segment + 1e-4f), 0, count);

        /// <summary>Height above the bottom of the head segment at which the platform cuts it (segment length = uncut).</summary>
        public static float HeadCut(float drop, float segment, int head) =>
            Mathf.Clamp(segment - (Mathf.Max(0, drop) - head * segment), 0, segment);

        /// <summary>Height above the bottom of the last segment below which the heart cuts it (0 = uncut).</summary>
        public static float TailCut(float top, float heartTop, float segment, int count) =>
            Mathf.Clamp(heartTop - HeartBite - (top - count * segment), 0, segment);

        /// <summary>Length of shaft left between the heart top and the platform's cut (m, never negative).</summary>
        public static float Standing(float top, float heartTop, float drop) => Mathf.Max(0, top - drop - heartTop);

        /// <summary>
        /// Axis a pinion turns about when it rolls down a rack on the shaft: the tangent, for a pinion that sits
        /// <paramref name="radial"/> from the shaft axis <paramref name="up"/>. A positive <see cref="PinionAngle"/> about
        /// it lets the teeth at the rack stand still on the rack while the pinion sinks.
        /// </summary>
        public static Vector3 PinionAxis(Vector3 up, Vector3 radial)
        {
            Vector3 axis = Vector3.Cross(up, radial);
            return axis.sqrMagnitude > 1e-8f ? axis.normalized : Vector3.right;
        }

        /// <summary>Degrees a pinion of this pitch radius has turned after <paramref name="travel"/> m down the rack.</summary>
        public static float PinionAngle(float travel, float pitchRadius) =>
            pitchRadius > 1e-4f ? Mathf.Repeat(travel / pitchRadius * Mathf.Rad2Deg, 360f) : 0;

        /// <summary>Share (0 closed … 1 open) of the brake jaws after <paramref name="dt"/> s on the way to their state.</summary>
        public static float Release(float share, bool released, float dt) =>
            Mathf.MoveTowards(share, released ? 1 : 0, dt / ReleaseSeconds);

        /// <summary>Eased way of a jaw for a share of <see cref="Release"/>: soft start, soft stop.</summary>
        public static float Ease(float share)
        {
            share = Mathf.Clamp01(share);
            return share * share * (3 - 2 * share);
        }

        /// <summary>
        /// Height of the heart top on the shaft axis in the landing frame: the axis runs along <paramref name="up"/> through
        /// <paramref name="origin"/> (both relative to the planet centre). An axis that misses the heart gives the height of
        /// the point nearest to the centre.
        /// </summary>
        public static float HeartTop(Vector3 origin, Vector3 up, float heartRadius)
        {
            float along = Vector3.Dot(origin, up);
            float off = origin.sqrMagnitude - along * along;
            return Mathf.Sqrt(Mathf.Max(0, heartRadius * heartRadius - off)) - along;
        }
    }
}
