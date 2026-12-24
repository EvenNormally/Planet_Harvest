using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// How the vegetation ends with distance (pure). The drawing limits themselves are fixed per setting
    /// (<see cref="FloraRange"/>): a limit that followed the height of the eye made every plant before it grow and shrink
    /// with every step up or down. Within the limit every plant has an end of its own (<see cref="Share"/>), so the
    /// vegetation thins out instead of ending in a ring; the planet is small, so with the middle setting the thinning starts
    /// about where the ground hides a tree anyway (<see cref="Horizon"/>). One level of detail hands over to the next at
    /// once, where the arrays are sorted (<see cref="LodReach"/>); nothing grows or shrinks for a change of level.
    /// </summary>
    public static class FloraSight
    {
        /// <summary>Heights the limits were chosen for: a tall tree, a tall bush.</summary>
        public const float TreeHeight = 14, UnderHeight = 2.5f;
        /// <summary>The first plants end at this share of the limit, the last at the limit itself.</summary>
        public const float ThinFrom = .6f;
        /// <summary>
        /// Metres between the end of the last plant and the drawing limit. The sorted arrays may be a little old and leave
        /// out what is beyond its own limit, so this has to stay well above <see cref="FloraHold.EyeSlack"/>.
        /// </summary>
        public const float EndMargin = 1;
        /// <summary>
        /// Metres at which trees and undergrowth have changed from the near to the middle and from the middle to the far mesh.
        /// The last change lies before the first plants are left out at every <see cref="FloraRange"/>, so only far meshes are
        /// ever left out. Farther out than before #463 (35 / 80 and 12 / 25 m): the change is at once, so it has to happen
        /// where the difference between two levels is a few pixels.
        /// </summary>
        public const float TreeNear = 45, TreeMiddle = 95, UnderNear = 18, UnderMiddle = 40;
        /// <summary>
        /// Metres before those limits over which one level hands over to the next by size: none. A copy that grew from the
        /// foot inside the other one showed as plants coming out of the ground right before the player, because the levels do
        /// not have the same outline (#439 gave undergrowth bands of 3 and 5 m). A change at once is decided where the arrays
        /// are sorted, never in the shader: the camera may still move after the sorting (shake), and a plant must then show at
        /// the level it was sorted into instead of at none. The bands stay in the code as numbers, so a level could get one
        /// again without touching the shader.
        /// </summary>
        public const float TreeNearBand = 0, TreeMiddleBand = 0, UnderNearBand = 0, UnderMiddleBand = 0;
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
    /// A drawing limit that follows a change of the setting without a jump (pure). The plants are sorted up to <see cref="Sorted"/>, the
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
        /// The limit in force (it only changes with the setting). <paramref name="now"/>: without the glide (first picture,
        /// shots).
        /// </summary>
        public void Want(float metres, bool now)
        {
            if (now)
            {
                Sorted = Shown = Wanted = metres;
                return;
            }
            if (metres == Wanted) return;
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
