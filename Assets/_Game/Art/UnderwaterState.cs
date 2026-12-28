using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>Where an eye is relative to the water: which body, how deep, and how much of the lens is under.</summary>
    public struct UnderwaterSample
    {
        /// <summary>Water body the eye is in or just above (-1 = none).</summary>
        public int Body;
        /// <summary>Metres of water above the eye (negative: the eye is above the surface).</summary>
        public float Depth;
        /// <summary>Radius of the surface over the eye (shown line plus swell).</summary>
        public float Surface;
        /// <summary>0 = lens above the water, 1 = lens under water; in between the water line crosses the picture.</summary>
        public float Blend;
    }

    /// <summary>
    /// Whether the water of a body reaches a point below its line (pure, #552). Water is not simulated: it stands in the
    /// basin and in everything that is dug below its line. Only the rock itself is dry: an eye inside it (the camera of
    /// a machine that swims through rock) is not under water, however far below the line it lies. No more than that on
    /// purpose: a rule that looks for a roof over the point changes its answer under every overhang of a dug pit, and
    /// the whole picture would change with it from frame to frame.
    /// </summary>
    public static class WaterReach
    {
        private static readonly Vector3Int[] Beside =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        /// <summary>
        /// True if the water reaches a planet-local point. <paramref name="solid"/> answers for a cell of
        /// <paramref name="cell"/> metres; without it everything is open. A point in a solid cell with an open one
        /// beside it still counts as open: the ground's mesh is smoother than its cells, so a diver at a wall or on the
        /// bed looks through the corner of a solid cell.
        /// </summary>
        public static bool Open(System.Predicate<Vector3Int> solid, Vector3 local, float cell)
        {
            if (solid == null || cell <= 0) return true;
            var at = Vector3Int.FloorToInt(local / cell);
            if (!solid(at)) return true;
            for (int i = 0; i < Beside.Length; i++)
                if (!solid(at + Beside[i])) return true;
            return false;
        }
    }

    /// <summary>
    /// The rule of the underwater look (pure): an eye is under water when it lies in a body's basin below the visible
    /// surface (level plus swell) while the bed there is still under the line, and the water reaches it
    /// (<see cref="WaterReach"/>). Across <see cref="Band"/> metres around the surface the lens is half in the water.
    /// </summary>
    public static class UnderwaterState
    {
        /// <summary>Half height (m) of the zone in which the water line crosses the lens.</summary>
        public const float Band = .08f;

        public static float Blend(float depth) => Mathf.Clamp01(depth / (2 * Band) + .5f);

        /// <summary>
        /// Evaluates a planet-local eye position. False (Body -1, Blend 0) outside every body, over dry ground and where
        /// rock keeps the water away (<paramref name="solid"/> with the edge of a cell in metres; null: no rock is asked).
        /// </summary>
        public static bool Evaluate(WaterLevels levels, Vector3 eye, out UnderwaterSample sample,
            System.Predicate<Vector3Int> solid = null, float cell = 1)
        {
            sample = new UnderwaterSample { Body = -1 };
            if (levels == null) return false;
            float radius = eye.magnitude;
            if (radius < 1e-3f) return false;
            Vector3 direction = eye / radius;
            int body = levels.BodyAt(direction);
            if (body < 0 || body >= levels.Count || levels.Empty(body)) return false;
            float ground = levels.GroundRadius(direction);
            if (ground >= levels.Shown(body)) return false;
            float surface = levels.Shown(body) + levels.WaveAt(body, direction, ground);
            float depth = surface - radius;
            if (depth <= -Band) return false;
            if (!WaterReach.Open(solid, eye, cell)) return false;
            sample = new UnderwaterSample { Body = body, Depth = depth, Surface = surface, Blend = Blend(depth) };
            return true;
        }
    }
}
