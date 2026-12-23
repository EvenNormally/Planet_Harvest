using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// How far plants and scenery are drawn (pure). The planet is small, so the horizon is close: something of a given
    /// height disappears behind it at <see cref="Horizon"/> of the eye plus <see cref="Horizon"/> of its own height. The
    /// drawing limits follow that distance, so things come up over the horizon instead of appearing inside the picture.
    /// Limits move in steps, so the sorted arrays of <see cref="FloraRenderer"/> stay as they are while the eye bobs.
    /// Within the limit every plant has one of its own (<see cref="Share"/>), so the vegetation thins out instead of ending
    /// in a ring. One level of detail hands over to the next by size, in a band before every change (<see cref="Lod"/>).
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
        /// <summary>
        /// Metres at which trees and undergrowth have changed from the near to the middle and from the middle to the far mesh.
        /// The last change ends before the first plants are left out, so only far meshes are ever left out. (At the smallest
        /// limit undergrowth already starts to shrink towards its own end inside the last band; both copies then shrink
        /// alike.)
        /// </summary>
        public const float TreeNear = 35, TreeMiddle = 80, UnderNear = 12, UnderMiddle = 25;
        /// <summary>
        /// Metres before those limits over which one level hands over to the next. Undergrowth grows from its foot, so the
        /// smaller copy is hidden inside the whole one. Trees change at once (0): a smaller copy would stand as a second small
        /// tree under the crown, and their three levels share shape and colour per variant, so the change is hard to see.
        /// A change at once is decided where the arrays are sorted, never in the shader: the camera may still move after the
        /// sorting (shake), and a plant must then show at the level it was sorted into instead of at none.
        /// </summary>
        public const float TreeNearBand = 0, TreeMiddleBand = 0, UnderNearBand = 3, UnderMiddleBand = 5;
        /// <summary>
        /// Trees cast shadows this far, close ones from their middle mesh, the rest from the far mesh; and the bands before
        /// both limits. The two shadow meshes change at once like the trees themselves; at the far limit the shadow shrinks
        /// into the foot of the tree, so it need not reach the shadow distance.
        /// </summary>
        public const float ShadowNear = 16, ShadowFar = 42, ShadowNearBand = 0, ShadowFarBand = 6;
        /// <summary>
        /// Smallest and largest size of a copy while another level is whole. The largest stays a little below 1, so the faces of
        /// the two meshes never coincide (no z-fighting) and the outline does not change: 3 cm at the top of a tall tree, less
        /// than a pixel at its distance. A smallest size above 0 lets the copy start inside the crown instead of at the foot.
        /// </summary>
        public const float LodLeast = 0, LodMost = .998f;
        /// <summary>Levels that are seen (0 near, 1 middle, 2 far), and all with the two shadow levels (3 close, 4 wide).</summary>
        public const int SeenLevels = 3, DetailLevels = 5;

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

        /// <summary>
        /// Shader value _Lod of a level: x = start and y = end of the way on which it grows, z = start and w = end of the way on
        /// which it shrinks (metres). An end of 0 means that there is no such way, all zero that the plant is always whole.
        /// A band has two halves: in the first the coming level grows inside the whole going one, in the second the going one
        /// shrinks inside the whole coming one.
        /// </summary>
        public static Vector4 Lod(bool tree, int level)
        {
            float near = tree ? TreeNear : UnderNear, nearBand = tree ? TreeNearBand : UnderNearBand;
            float middle = tree ? TreeMiddle : UnderMiddle, middleBand = tree ? TreeMiddleBand : UnderMiddleBand;
            const float closeHalf = ShadowNear - ShadowNearBand / 2;
            // Both neighbours get the very same number for the middle of their band, so one of them is always whole.
            float nearHalf = near - nearBand / 2, middleHalf = middle - middleBand / 2;
            switch (level)
            {
                case 0: return Ways(0, 0, 0, nearBand, nearHalf, near);
                case 1: return Ways(nearBand, near - nearBand, nearHalf, middleBand, middleHalf, middle);
                case 2: return Ways(middleBand, middle - middleBand, middleHalf, 0, 0, 0);
                case 3: return Ways(0, 0, 0, ShadowNearBand, closeHalf, ShadowNear);
                case 4: return Ways(ShadowNearBand, ShadowNear - ShadowNearBand, closeHalf, ShadowFarBand, ShadowFar - ShadowFarBand, ShadowFar);
                default: return Vector4.zero;
            }
        }

        // A band of no width leaves its way out of the shader value: that change is made where the arrays are sorted.
        private static Vector4 Ways(float growBand, float growStart, float growEnd, float shrinkBand, float shrinkStart, float shrinkEnd) =>
            new Vector4(growBand > 0 ? growStart : 0, growBand > 0 ? growEnd : 0, shrinkBand > 0 ? shrinkStart : 0, shrinkBand > 0 ? shrinkEnd : 0);

        /// <summary>
        /// Size (0..1) at which a level draws a plant at a distance. The same as FloraLodSize in Flora.hlsl, change both
        /// together.
        /// </summary>
        public static float LodSize(in Vector4 lod, float distance)
        {
            float size = 1;
            if (lod.y > 0 && distance < lod.y) size = Hidden(Way(lod.x, lod.y, distance));
            if (lod.w > 0 && distance >= lod.z) size *= Hidden(1 - Way(lod.z, lod.w, distance));
            return size;
        }

        private static float Way(float start, float end, float distance)
        {
            // A band of no width is a change at once, exactly at its end.
            if (end <= start) return distance >= end ? 1 : 0;
            float way = Mathf.Clamp01((distance - start) / (end - start));
            return way * way * (3 - 2 * way);
        }

        private static float Hidden(float way) => way > 0 ? Mathf.Lerp(LodLeast, LodMost, way) : 0;

        /// <summary>
        /// Distances from which (inclusive) and up to which (exclusive) a plant belongs into the arrays of a level. With a band:
        /// where the shader draws any of it, widened by <paramref name="slack"/> and a centimetre because the arrays may have
        /// been sorted for an eye that far away. Without one the two levels meet exactly at the limit, so a plant is always in
        /// exactly one of them, wherever the camera goes afterwards.
        /// </summary>
        public static Vector2 LodReach(bool tree, int level, float slack)
        {
            float near = tree ? TreeNear : UnderNear, nearBand = tree ? TreeNearBand : UnderNearBand;
            float middle = tree ? TreeMiddle : UnderMiddle, middleBand = tree ? TreeMiddleBand : UnderMiddleBand;
            switch (level)
            {
                case 0: return new Vector2(-1, End(near, nearBand, slack));
                case 1: return new Vector2(Start(near, nearBand, slack), End(middle, middleBand, slack));
                case 2: return new Vector2(Start(middle, middleBand, slack), float.PositiveInfinity);
                case 3: return new Vector2(-1, End(ShadowNear, ShadowNearBand, slack));
                case 4: return new Vector2(Start(ShadowNear, ShadowNearBand, slack), End(ShadowFar, ShadowFarBand, slack));
                default: return new Vector2(-1, float.PositiveInfinity);
            }
        }

        private static float Start(float limit, float band, float slack) => band > 0 ? limit - band - slack - .01f : limit;

        private static float End(float limit, float band, float slack) => band > 0 ? limit + slack + .01f : limit;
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
