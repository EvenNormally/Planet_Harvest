using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>Pose and solid body of a plant (pure): shared by aiming, collision and drawing.</summary>
    public static class FloraShape
    {
        /// <summary>Colliders of tall plants end here; nobody bumps into a trunk ten metres up.</summary>
        public const float MaxSolidHeight = 8;

        public static Quaternion Rotation(in PlantInfo plant) =>
            Quaternion.FromToRotation(Vector3.up, plant.Up) * Quaternion.Euler(0, plant.Yaw, 0);

        /// <summary>Number of capsules the plant's body consists of (at least one).</summary>
        public static int CapsuleCount(in FloraTraits traits, in PlantInfo plant)
        {
            int count = 0;
            if (traits.Capsules != null)
                foreach (var capsule in traits.Capsules) if (capsule.Variant == plant.Variant) count++;
            return Mathf.Max(1, count);
        }

        /// <summary>Axis (planet local) and radius of one capsule of the plant.</summary>
        public static void Capsule(in FloraTraits traits, in PlantInfo plant, int index, out Vector3 a, out Vector3 b, out float radius)
        {
            var rotation = Rotation(plant);
            if (traits.Capsules != null)
                foreach (var capsule in traits.Capsules)
                {
                    if (capsule.Variant != plant.Variant || index-- > 0) continue;
                    a = plant.Position + rotation * new Vector3(capsule.X, 0, capsule.Z) * plant.Scale;
                    b = a + rotation * Vector3.up * (capsule.Height * plant.Scale);
                    radius = capsule.Radius * plant.Scale;
                    return;
                }
            radius = plant.Radius;
            if (traits.LyingHalf > 0)
            {
                Vector3 axis = rotation * (traits.LiesAlongX ? Vector3.right : Vector3.forward) * (traits.LyingHalf * plant.Scale);
                Vector3 middle = plant.Position + plant.Up * (radius * .8f);
                a = middle - axis;
                b = middle + axis;
                return;
            }
            a = plant.Position;
            b = plant.Position + plant.Up * plant.Height;
        }

        /// <summary>
        /// Distance along a ray at which it passes closest to a segment, if it comes within <paramref name="radius"/> of it
        /// on its first <paramref name="reach"/> metres. The direction must be normalised.
        /// </summary>
        public static bool RayHits(Vector3 origin, Vector3 direction, float reach, Vector3 a, Vector3 b, float radius, out float distance)
        {
            Vector3 v = b - a, w = origin - a;
            float bend = Vector3.Dot(direction, v), length = Mathf.Max(1e-6f, Vector3.Dot(v, v));
            float d = Vector3.Dot(direction, w), e = Vector3.Dot(v, w), denominator = length - bend * bend;
            distance = denominator > 1e-5f ? Mathf.Clamp((bend * e - length * d) / denominator, 0, reach) : 0;
            float t = Mathf.Clamp01((bend * distance + e) / length);
            distance = Mathf.Clamp(t * bend - d, 0, reach);
            t = Mathf.Clamp01((bend * distance + e) / length);
            Vector3 gap = origin + direction * distance - (a + v * t);
            if (gap.sqrMagnitude > radius * radius) return false;
            // Something beside or behind the eye does not count, however close it stands.
            return Vector3.Dot(a + v * t - origin, direction) > -.05f;
        }
    }
}
