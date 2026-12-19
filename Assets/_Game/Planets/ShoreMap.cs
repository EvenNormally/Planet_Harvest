using System.Threading.Tasks;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Where the ground of a baked world belongs to a shore (visual only, ENTSCHEIDUNGEN.md #245): for every direction the
    /// nearest water body within <see cref="Reach"/> metres and the distance to it. From this the terrain meshes get one
    /// number per vertex, the height over the body's original water line (<see cref="Height"/>), which decides sand, beach
    /// grass, wet sand and sea floor in the terrain shader and keeps turf and grass blades out of the water. Built once from
    /// the original ground, so it never depends on mining or on the current water line and is the same for host and guest.
    /// </summary>
    public sealed class ShoreMap
    {
        /// <summary>A shore reaches this far inland (metres along the ground).</summary>
        public const float Reach = 12;
        /// <summary>Bare sand up to this height over the original water line, then beach grass up to <see cref="DuneTop"/>.</summary>
        public const float BeachTop = 1.5f, DuneTop = 3.4f;
        /// <summary>Range of the vertex colour channel: 0 = <see cref="Lowest"/>, 1 = <see cref="Highest"/> and everything that is no shore.</summary>
        public const float Lowest = -26, Highest = 6;
        private const int Step = 4, Spokes = 12, Rings = 6;

        private readonly EarthPlanetField field;
        private readonly int size;
        private readonly sbyte[] body;
        private readonly byte[] distance;

        public ShoreMap(EarthPlanetField field)
        {
            this.field = field;
            var world = field.Baked;
            if (world == null) return;
            size = world.FaceSize / Step;
            int row = size + 1;
            body = new sbyte[6 * row * row];
            distance = new byte[body.Length];
            Parallel.For(0, 6 * row, line =>
            {
                int face = line / row, j = line % row;
                for (int i = 0; i < row; i++)
                {
                    int at = (face * row + j) * row + i;
                    Vector3 up = BakedWorld.SampleDirection(face, i, j, size);
                    body[at] = (sbyte)Nearest(up, out float metres);
                    distance[at] = (byte)Mathf.RoundToInt(metres / Reach * 255);
                }
            });
        }

        private int Nearest(Vector3 up, out float metres)
        {
            metres = 0;
            int own = Wet(up);
            if (own >= 0) return own;
            Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 forward = Vector3.Cross(right, up);
            for (int ring = 1; ring <= Rings; ring++)
            {
                metres = Reach * ring / Rings;
                for (int s = 0; s < Spokes; s++)
                {
                    float angle = s * (Mathf.PI * 2 / Spokes);
                    Vector3 away = (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * (metres / field.Radius);
                    int found = Wet((up + away).normalized);
                    if (found >= 0) return found;
                }
            }
            metres = Reach;
            return -1;
        }

        private int Wet(Vector3 up)
        {
            int at = field.WaterBodyAt(up);
            return at >= 0 && field.SurfaceRadius(up) < field.LevelOf(at) ? at : -1;
        }

        /// <summary>
        /// Height of a planet-local point over the original water line of the shore it belongs to; <see cref="Highest"/>
        /// where there is no shore. Towards the inland end of the shore the value rises, so a flat beach ends softly.
        /// </summary>
        public float Height(Vector3 local)
        {
            if (body == null) return Highest;
            float radius = local.magnitude;
            if (radius < 1) return Highest;
            BakedWorld.Project(local / radius, size, out int face, out float x, out float y);
            int row = size + 1, i = Mathf.Min((int)x, size - 1), j = Mathf.Min((int)y, size - 1);
            int at = (face * row + j) * row + i;
            int near = -1;
            for (int k = 0; k < 4 && near < 0; k++) near = body[at + (k & 1) + (k >> 1) * row];
            if (near < 0) return Highest;
            float fx = x - i, fy = y - j;
            float inland = Mathf.Lerp(Mathf.Lerp(distance[at], distance[at + 1], fx), Mathf.Lerp(distance[at + row], distance[at + row + 1], fx), fy) / 255f;
            float height = radius - field.LevelOf(near) + 7 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f, 1, inland));
            return Mathf.Clamp(height, Lowest, Highest);
        }

        /// <summary>Irregular upper edge of the bare sand (metres over the water line) at a planet-local point.</summary>
        public static float SandTop(Vector3 local) => BeachTop + .9f * GrassField.Patch(local * .45f);

        public static float Encode(float height) => Mathf.InverseLerp(Lowest, Highest, height);
        public static float Decode(float alpha) => Mathf.Lerp(Lowest, Highest, alpha);
    }
}
