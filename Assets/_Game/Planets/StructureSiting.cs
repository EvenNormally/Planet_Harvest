using System;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Puts a ruin on the ground (pure; heights come from a callback that returns the surface radius of a direction).
    /// The whole footprint is sampled, up is the radial through its middle, and the ground line of the model lies on the
    /// lowest ground below the footprint: the foundation is then in the ground everywhere as long as the relief stays
    /// below its depth. The measuring functions serve the bake, the tests and the reserved areas of the scenery.
    /// </summary>
    public static class StructureSiting
    {
        /// <summary>Largest distance (m) between two samples of a footprint; the edges and corners are always sampled.</summary>
        public const float Step = 1;
        /// <summary>Part of the foundation that stays in the ground at the highest gap (m).</summary>
        public const float Reserve = .5f;

        /// <summary>A pose on the ground (planet-local metres) and the ground it was found on.</summary>
        public readonly struct Pose
        {
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            /// <summary>Height difference of the ground below the footprint and its mean height above the ground line (m).</summary>
            public readonly float Relief, Mean;
            /// <summary>False if the relief is larger than the foundation can bridge: the ground has to be levelled first.</summary>
            public readonly bool Fits;

            public Pose(Vector3 position, Quaternion rotation, float relief, float mean, bool fits)
            {
                Position = position; Rotation = rotation; Relief = relief; Mean = mean; Fits = fits;
            }
        }

        /// <summary>Largest relief (m) below the footprint the foundation of a model bridges.</summary>
        public static float MaxRelief(in StructureSpec spec) => spec.Foundation - Reserve;

        /// <summary>
        /// Pose of a model at a point of the sphere. <paramref name="forward"/> is any direction that is not radial; the
        /// front of the model points along its tangential part.
        /// </summary>
        public static Pose Place(in StructureSpec spec, Vector3 direction, Vector3 forward, Func<Vector3, float> surface)
        {
            Vector3 up = direction.normalized;
            Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up).normalized, up);
            Vector3 middle = up * surface(up);
            Measure(spec, middle, rotation, surface, out float low, out float high, out float mean, out _);
            return new Pose(middle + up * low, rotation, high - low, mean - low, high - low <= MaxRelief(spec));
        }

        /// <summary>
        /// Largest gap (m) between the bottom of the foundation and the ground anywhere below the footprint. Zero or
        /// negative = the foundation is in the ground everywhere.
        /// </summary>
        public static float LargestGap(in StructureSpec spec, Vector3 position, Quaternion rotation, Func<Vector3, float> surface)
        {
            Measure(spec, position, rotation, surface, out float low, out _, out _, out _);
            return -spec.Foundation - low;
        }

        /// <summary>Share (0..1) of the height above the ground line that lies under earth, averaged over the footprint.</summary>
        public static float BuriedShare(in StructureSpec spec, Vector3 position, Quaternion rotation, Func<Vector3, float> surface)
        {
            Measure(spec, position, rotation, surface, out _, out _, out _, out float buried);
            return buried;
        }

        /// <summary>Horizontal distance (m) from a planet-local point to the footprint, negative inside.</summary>
        public static float Distance(in StructureSpec spec, Vector3 position, Quaternion rotation, Vector3 point)
        {
            // The far side of the planet projects onto the same rectangle.
            if (Vector3.Dot(point, position) <= 0) return float.MaxValue;
            return Distance(spec, Quaternion.Inverse(rotation) * (point - position));
        }

        /// <summary>The same for a point in model coordinates.</summary>
        public static float Distance(in StructureSpec spec, Vector3 local)
        {
            float x = Mathf.Abs(local.x) - spec.HalfX, z = Mathf.Abs(local.z) - spec.HalfZ;
            if (x <= 0 && z <= 0) return Mathf.Max(x, z);
            x = Mathf.Max(x, 0);
            z = Mathf.Max(z, 0);
            return Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>
        /// True if two footprints overlap by more than <paramref name="tolerance"/> metres (separating axes in the tangent
        /// plane between the two; neighbours are close enough for that).
        /// </summary>
        public static bool Overlap(in StructureSpec a, Vector3 positionA, Quaternion rotationA,
            in StructureSpec b, Vector3 positionB, Quaternion rotationB, float tolerance = .1f)
        {
            Vector3 between = positionB - positionA;
            Vector2 halfA = new Vector2(a.HalfX, a.HalfZ), halfB = new Vector2(b.HalfX, b.HalfZ);
            Vector3 up = (positionA.normalized + positionB.normalized).normalized;
            between = Vector3.ProjectOnPlane(between, up);
            if (Vector3.Dot(positionA, positionB) <= 0 || between.magnitude > halfA.magnitude + halfB.magnitude) return false;
            Vector3 ax = Flat(rotationA * Vector3.right, up), az = Flat(rotationA * Vector3.forward, up);
            Vector3 bx = Flat(rotationB * Vector3.right, up), bz = Flat(rotationB * Vector3.forward, up);
            return !Separated(ax) && !Separated(az) && !Separated(bx) && !Separated(bz);

            bool Separated(Vector3 axis) => Mathf.Abs(Vector3.Dot(between, axis)) + tolerance >=
                Mathf.Abs(Vector3.Dot(ax, axis)) * halfA.x + Mathf.Abs(Vector3.Dot(az, axis)) * halfA.y +
                Mathf.Abs(Vector3.Dot(bx, axis)) * halfB.x + Mathf.Abs(Vector3.Dot(bz, axis)) * halfB.y;
        }

        private static Vector3 Flat(Vector3 v, Vector3 up) => Vector3.ProjectOnPlane(v, up).normalized;

        /// <summary>
        /// Heights of the ground below the footprint above the plane of <paramref name="position"/> (model y), and the share
        /// of the model height below it.
        /// </summary>
        private static void Measure(in StructureSpec spec, Vector3 position, Quaternion rotation, Func<Vector3, float> surface,
            out float low, out float high, out float mean, out float buried)
        {
            Vector3 up = rotation * Vector3.up, right = rotation * Vector3.right, forward = rotation * Vector3.forward;
            int columns = Mathf.Max(2, Mathf.CeilToInt(2 * spec.HalfX / Step)), rows = Mathf.Max(2, Mathf.CeilToInt(2 * spec.HalfZ / Step));
            low = float.MaxValue;
            high = float.MinValue;
            mean = buried = 0;
            for (int i = 0; i <= columns; i++)
            for (int j = 0; j <= rows; j++)
            {
                float x = Mathf.Lerp(-spec.HalfX, spec.HalfX, i / (float)columns), z = Mathf.Lerp(-spec.HalfZ, spec.HalfZ, j / (float)rows);
                Vector3 direction = (position + right * x + forward * z).normalized;
                float height = Vector3.Dot(direction * surface(direction) - position, up);
                if (height < low) low = height;
                if (height > high) high = height;
                mean += height;
                buried += Mathf.Clamp01(height / Mathf.Max(.01f, spec.Height));
            }
            int samples = (columns + 1) * (rows + 1);
            mean /= samples;
            buried /= samples;
        }
    }
}
