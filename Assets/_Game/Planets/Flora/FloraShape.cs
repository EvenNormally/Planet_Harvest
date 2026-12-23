using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>Pose and solid body of a plant (pure): shared by aiming, collision and drawing.</summary>
    public static class FloraShape
    {
        /// <summary>Colliders of tall plants end here; nobody bumps into a trunk ten metres up.</summary>
        public const float MaxSolidHeight = 8;
        /// <summary>
        /// Allowance of the solid body over the measured trunk (factor and metres). Rough on purpose: one shall bump into a
        /// tree, not slip along its bark.
        /// </summary>
        public const float SolidFactor = 1.25f, SolidExtra = .1f;
        /// <summary>Solid middle of big undergrowth: share of its crown radius and of its height; the outer leaves stay soft.</summary>
        public const float BushGirth = .4f, BushHeight = .6f;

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

        /// <summary>Undergrowth big enough to stand in the way; flowers, pods and reeds only bend aside.</summary>
        public static bool IsBigUndergrowth(FloraSpecies species) =>
            species == FloraSpecies.Fern_Giant || species == FloraSpecies.Bush_Broadleaf || species == FloraSpecies.Sapling;

        /// <summary>
        /// Capsules a walker bumps into (0 = soft); apart from the slimmer ones of <see cref="CapsuleCount"/> that tools aim
        /// at. Says what the species is like; whether this very plant is solid says <see cref="PlantInfo.Solid"/>.
        /// </summary>
        public static int SolidCount(in FloraTraits traits, in PlantInfo plant) =>
            traits.Blocks ? CapsuleCount(traits, plant) : IsBigUndergrowth(traits.Species) ? 1 : 0;

        /// <summary>Radius of the solid middle of a big bush of this size.</summary>
        public static float BushRadius(in FloraTraits traits, float scale) => traits.CrownRadius * scale * BushGirth;

        /// <summary>Ends (planet local, tip to tip) and radius of one solid capsule; <paramref name="index"/> below <see cref="SolidCount"/>.</summary>
        public static void Solid(in FloraTraits traits, in PlantInfo plant, int index, out Vector3 a, out Vector3 b, out float radius)
        {
            if (!traits.Blocks)
            {
                a = plant.Position;
                b = plant.Position + plant.Up * (plant.Height * BushHeight);
                radius = BushRadius(traits, plant.Scale);
                return;
            }
            Capsule(traits, plant, index, out a, out b, out radius);
            radius = radius * SolidFactor + SolidExtra;
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length > MaxSolidHeight) b = a + axis * (MaxSolidHeight / length);
        }

        /// <summary>
        /// True if a capsule (tip to tip) overlaps a body that is itself a line from <paramref name="low"/> to
        /// <paramref name="high"/> with a girth. Good to a few centimetres.
        /// </summary>
        public static bool Touches(Vector3 a, Vector3 b, float radius, Vector3 low, Vector3 high, float girth)
        {
            // The round ends belong to the capsule's length.
            Vector3 axis = b - a;
            float length = axis.magnitude, inset = length > 1e-4f ? Mathf.Min(radius, length * .5f) / length : 0;
            a += axis * inset;
            b -= axis * inset;
            Vector3 mine = (low + high) * .5f, other = a;
            // Going to and fro between two lines ends at their nearest points; for upright ones after a step or two.
            for (int i = 0; i < 3; i++)
            {
                other = Nearest(a, b, mine);
                mine = Nearest(low, high, other);
            }
            float reach = radius + girth;
            return (mine - other).sqrMagnitude < reach * reach;
        }

        private static Vector3 Nearest(Vector3 a, Vector3 b, Vector3 point)
        {
            Vector3 way = b - a;
            float square = way.sqrMagnitude;
            return square < 1e-8f ? a : a + way * Mathf.Clamp01(Vector3.Dot(point - a, way) / square);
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
