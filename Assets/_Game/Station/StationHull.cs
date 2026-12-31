using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// How far a piece on the turntable reaches out, by direction and height (pure): the arms stop before it and the jaws close on
    /// it. Filled from the boxes of its parts in the frame of the table (origin on the axis, foot at 0); a box is never smaller than
    /// its part, so the profile errs outwards.
    /// </summary>
    public sealed class StationHull
    {
        public const int Angles = 24, Heights = 8;
        private const float Step = 360f / Angles;
        /// <summary>Rays through a box per direction of the profile.</summary>
        private const int Rays = 4;
        private readonly float[] radius = new float[Angles * Heights];

        /// <summary>Heights the piece fills (metres over the table).</summary>
        public float Foot { get; private set; }
        public float Top { get; private set; }

        public void Clear(float foot, float top)
        {
            Foot = foot;
            Top = Mathf.Max(top, foot + .01f);
            System.Array.Clear(radius, 0, radius.Length);
        }

        /// <summary>Adds the box of a part.</summary>
        public void Add(Vector3 min, Vector3 max)
        {
            float layer = (Top - Foot) / Heights;
            int low = Mathf.Clamp(Mathf.FloorToInt((min.y - Foot) / layer), 0, Heights - 1), high = Mathf.Clamp(Mathf.FloorToInt((max.y - Foot) / layer), 0, Heights - 1);
            for (int ray = 0; ray < Angles * Rays; ray++)
            {
                float bearing = ray * Step / Rays;
                Raise(bearing, low, high, Leaves(bearing, min, max));
            }
            for (int corner = 0; corner < 4; corner++)
            {
                float x = (corner & 1) == 0 ? min.x : max.x, z = (corner & 2) == 0 ? min.z : max.z;
                Raise(Mathf.Atan2(x, z) * Mathf.Rad2Deg, low, high, Mathf.Sqrt(x * x + z * z));
            }
        }

        private void Raise(float bearing, int low, int high, float reach)
        {
            int angle = Mathf.RoundToInt(Mathf.Repeat(bearing, 360) / Step) % Angles;
            for (int i = low; i <= high; i++) radius[angle * Heights + i] = Mathf.Max(radius[angle * Heights + i], reach);
        }

        /// <summary>Where a ray from the axis leaves a box seen from above, 0 when it misses.</summary>
        private static float Leaves(float bearing, Vector3 min, Vector3 max)
        {
            float x = Mathf.Sin(bearing * Mathf.Deg2Rad), z = Mathf.Cos(bearing * Mathf.Deg2Rad), from = 0, to = float.MaxValue;
            return Slab(x, min.x, max.x, ref from, ref to) && Slab(z, min.z, max.z, ref from, ref to) && to < float.MaxValue ? to : 0;
        }

        private static bool Slab(float way, float min, float max, ref float from, ref float to)
        {
            if (Mathf.Abs(way) < 1e-5f) return min <= 0 && max >= 0;
            float a = min / way, b = max / way;
            from = Mathf.Max(from, Mathf.Min(a, b));
            to = Mathf.Min(to, Mathf.Max(a, b));
            return from <= to;
        }

        /// <summary>Reach in a direction of the table (degrees) at a height over it, without steps from direction to direction; 0 above and below the piece.</summary>
        public float Radius(float bearing, float height)
        {
            if (height < Foot || height > Top) return 0;
            int layer = Mathf.Min((int)((height - Foot) / (Top - Foot) * Heights), Heights - 1);
            float at = Mathf.Repeat(bearing, 360) / Step;
            int angle = (int)at;
            return Mathf.Lerp(radius[angle % Angles * Heights + layer], radius[(angle + 1) % Angles * Heights + layer], at - angle);
        }

        /// <summary>Greatest reach between two directions (from ≤ to, degrees) and two heights.</summary>
        public float Envelope(float from, float to, float low, float high)
        {
            if (high < Foot || low > Top) return 0;
            float layer = (Top - Foot) / Heights, most = 0;
            int first = Mathf.Clamp(Mathf.FloorToInt((low - Foot) / layer), 0, Heights - 1), last = Mathf.Clamp(Mathf.FloorToInt((high - Foot) / layer), 0, Heights - 1);
            int a = Mathf.FloorToInt(from / Step), b = Mathf.Min(Mathf.CeilToInt(to / Step), a + Angles - 1);
            for (int i = a; i <= b; i++)
            {
                int angle = (i % Angles + Angles) % Angles;
                for (int k = first; k <= last; k++) most = Mathf.Max(most, radius[angle * Heights + k]);
            }
            return most;
        }
    }
}
