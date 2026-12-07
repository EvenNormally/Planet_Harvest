using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>Ground under the robots in planet-local metres (voxel data in the game, plain shapes in tests).</summary>
    public interface IRobotGround
    {
        /// <summary>False when the probes of this frame are used up: wait with everything that is not urgent.</summary>
        bool Ready { get; }

        /// <summary>
        /// First ground below a point: the search starts <paramref name="above"/> metres over it and ends
        /// <paramref name="below"/> metres under it. A start inside rock moves up to the next open space.
        /// </summary>
        bool Find(Vector3 local, float above, float below, out Vector3 point, out Vector3 normal);
    }

    /// <summary>
    /// Probes the voxel data straight down (towards the planet centre), then corrects the hit to the smooth surface the
    /// mesher shows. Works without colliders, so also far from every player. No allocation.
    /// </summary>
    public sealed class RobotGround : IRobotGround
    {
        /// <summary>Probes all robots together may make per frame; positions on load ignore the limit.</summary>
        public const int PerFrame = 40;
        /// <summary>How far a start inside rock looks upwards for open space (m).</summary>
        private const float Rise = 80;

        private static int left = PerFrame;

        private readonly VoxelData data;
        private readonly float cell, headroom;

        /// <param name="cell">Size of a voxel (m).</param>
        /// <param name="headroom">Open height a robot needs to stand somewhere (m).</param>
        public RobotGround(VoxelData data, float cell, float headroom)
        {
            this.data = data;
            this.cell = Mathf.Max(.1f, cell);
            this.headroom = headroom;
        }

        public bool Ready => left > 0;

        /// <summary>New frame: the probes are available again.</summary>
        public static void Refill() => left = PerFrame;

        private bool Solid(Vector3 local) => data.IsSolid(Vector3Int.FloorToInt(local / cell));

        public bool Find(Vector3 local, float above, float below, out Vector3 point, out Vector3 normal)
        {
            left--;
            float radius = local.magnitude;
            point = normal = default;
            if (!(radius > 1)) return false;
            Vector3 up = local / radius;
            float step = cell * .5f, top = radius + above, low = radius - below;
            if (Solid(up * top))
            {
                // Inside rock (ground left standing, a filter robot far below the surface): up to the next place with room.
                float open = 0, end = top + Rise;
                while (open < headroom && top < end)
                {
                    top += step;
                    open = Solid(up * top) ? 0 : open + step;
                }
                if (open < headroom) return false;
                low = top - headroom - step * 2;
            }
            float at = top;
            while (at > low && !Solid(up * at)) at -= step;
            if (at <= low && !Solid(up * at)) return false;
            // Border between the last open and the first solid sample.
            float air = at + step, rock = at;
            for (int i = 0; i < 4; i++)
            {
                float middle = (air + rock) * .5f;
                if (Solid(up * middle)) rock = middle;
                else air = middle;
            }
            point = up * air;
            normal = up;
            var corner = Vector3Int.RoundToInt(point / cell);
            Vector3 slope = data.SurfaceNormal(corner);
            float steep = Vector3.Dot(slope, up);
            if (steep < .45f) return true;
            // Plane of the visible surface at the nearest corner of the voxel grid.
            float shift = Vector3.Dot(data.RoundSurfaceVertex(corner) * cell - point, slope) / steep;
            point += up * Mathf.Clamp(shift, -.7f * cell, .7f * cell);
            normal = slope;
            return true;
        }
    }

    /// <summary>Level ground at one height (robots far from the camera, where nobody sees single feet).</summary>
    public sealed class LevelGround : IRobotGround
    {
        /// <summary>Distance of the level from the planet centre (m).</summary>
        public float Radius;

        public bool Ready => true;

        public bool Find(Vector3 local, float above, float below, out Vector3 point, out Vector3 normal)
        {
            normal = local.normalized;
            point = normal * Radius;
            return true;
        }
    }
}
