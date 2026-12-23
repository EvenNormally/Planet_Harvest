using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// How far plants and scenery are drawn (pure). The planet is small, so the horizon is close: something of a given
    /// height disappears behind it at <see cref="Horizon"/> of the eye plus <see cref="Horizon"/> of its own height. The
    /// drawing limits follow that distance, so things come up over the horizon instead of appearing inside the picture.
    /// Limits move in steps, so the sorted arrays of <see cref="FloraRenderer"/> stay as they are while the eye bobs.
    /// Within the limit every plant has one of its own (<see cref="Share"/>), so the vegetation thins out instead of ending
    /// in a ring.
    /// </summary>
    public static class FloraSight
    {
        /// <summary>Limits of trees and undergrowth in metres: never below the first, never above the second.</summary>
        public const float TreeLeast = 160, TreeMost = 300, UnderLeast = 45, UnderMost = 70;
        /// <summary>Limits of the decoration sectors (rocks, crystals).</summary>
        public const float PropLeast = 95, PropMost = 220;
        /// <summary>Heights the limits are computed for: a tall tree, a tall bush, a big rock.</summary>
        public const float TreeHeight = 14, UnderHeight = 2.5f, PropHeight = 3;
        /// <summary>Metres beyond the horizon (hills, the fade band) and size of a step.</summary>
        public const float Reserve = 8, Step = 5;
        /// <summary>The first plants end at this share of the limit, the last at the limit itself.</summary>
        public const float ThinFrom = .6f;
        /// <summary>
        /// Metres between the end of the last plant and the drawing limit. The sorted arrays may be a little old and leave
        /// out what is beyond its own limit, so this has to stay well above <see cref="FloraHold.EyeSlack"/>.
        /// </summary>
        public const float EndMargin = 1;

        /// <summary>Distance to the horizon of a sphere for a point this high above it (0 at or below the surface).</summary>
        public static float Horizon(float radius, float height) =>
            height <= 0 || radius <= 0 ? 0 : Mathf.Sqrt(height * (2 * radius + height));

        /// <summary>
        /// Height of the eye that counts for the horizon: above the ground below it, or above the mean sphere if that is
        /// more (on a hill one sees as far as the hill is high; in a hollow the ground below still counts).
        /// </summary>
        public static float EyeHeight(float eyeRadius, float groundRadius, float meanRadius) =>
            Mathf.Max(0, Mathf.Max(eyeRadius - groundRadius, eyeRadius - meanRadius));

        /// <summary>Drawing limit for things of one height, rounded up to a step and kept within its bounds.</summary>
        public static float Limit(float radius, float eyeHeight, float thingHeight, float least, float most)
        {
            float limit = Horizon(radius, eyeHeight) + Horizon(radius, thingHeight) + Reserve;
            return Mathf.Clamp(Mathf.Ceil(limit / Step) * Step, least, most);
        }

        public static float Trees(float radius, float eyeHeight) => Limit(radius, eyeHeight, TreeHeight, TreeLeast, TreeMost);

        public static float Undergrowth(float radius, float eyeHeight) => Limit(radius, eyeHeight, UnderHeight, UnderLeast, UnderMost);

        public static float Props(float radius, float eyeHeight) => Limit(radius, eyeHeight, PropHeight, PropLeast, PropMost);

        /// <summary>
        /// How long a plant stays (0 = one of the first to go, 1 = one of the last): even over the foot points, three quarters
        /// chance and one quarter size. The same as FloraKeep in Flora.hlsl, change both together: a sawtooth of small numbers
        /// instead of a sine, because both sides have to agree to a few centimetres.
        /// </summary>
        public static float Keep(float x, float y, float z, float size)
        {
            float turns = x * 1.273f + y * .917f + z * 1.519f;
            float even = Mathf.Abs((turns - Mathf.Floor(turns)) * 2 - 1);
            return .75f * even + .25f * Mathf.Clamp01((size - .85f) / .33f);
        }

        /// <summary>Own limit of a plant as a share of the limit in force (<see cref="ThinFrom"/> .. 1).</summary>
        public static float Share(float x, float y, float z, float size) => 1 - (1 - ThinFrom) * (1 - Keep(x, y, z, size));

        /// <summary>
        /// Shader value _Fade for a limit: x = start and y = end of the growth of the last plant (metres), z = how much nearer
        /// the first one ends (share). Every plant grows over the same <paramref name="band"/> before its own end.
        /// </summary>
        public static Vector4 Fade(float limit, float band) =>
            new Vector4(limit - EndMargin - band, limit - EndMargin, 1 - ThinFrom, 0);
    }

    /// <summary>
    /// A drawing limit that follows the eye without a jump (pure). The plants are sorted up to <see cref="Sorted"/>, the
    /// shader shows them up to <see cref="Shown"/>, which glides to the wanted limit and is never the larger one: new plants
    /// are there before they grow, old ones leave the arrays after they are gone.
    /// </summary>
    public struct FloraLimit
    {
        /// <summary>Speed of the glide: at least so many metres per second, and this share of what is missing.</summary>
        private const float LeastSpeed = 6, SpeedShare = 1.2f;

        public float Sorted, Shown, Wanted;

        public FloraLimit(float metres)
        {
            Sorted = metres;
            Shown = metres;
            Wanted = metres;
        }

        /// <summary>
        /// The limit for the present eye height. A single step down is ignored, so an eye on the border between two steps does
        /// not switch back and forth. <paramref name="now"/>: without the glide (first picture, shots).
        /// </summary>
        public void Want(float metres, bool now)
        {
            if (now)
            {
                Sorted = Shown = Wanted = metres;
                return;
            }
            if (metres <= Wanted && metres > Wanted - 2 * FloraSight.Step) return;
            Wanted = metres;
            Sorted = Mathf.Max(Sorted, metres);
        }

        public void Glide(float seconds)
        {
            if (Shown != Wanted)
                Shown = Mathf.MoveTowards(Shown, Wanted, Mathf.Max(LeastSpeed, Mathf.Abs(Wanted - Shown) * SpeedShare) * seconds);
            if (Shown <= Wanted) Sorted = Wanted;
        }
    }
}
