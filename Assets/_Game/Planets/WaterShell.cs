using System;
using System.Threading.Tasks;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// The ground that holds the water (pure rule, ENTSCHEIDUNGEN.md #556): round every water body a bank of
    /// <see cref="Bank"/> metres and a crust of <see cref="Crust"/> metres under its bed cannot be mined while the water
    /// stands there. In the bank only what lies above the current water line may go, so no pit ever opens below the line
    /// next to the water. The crust ends below: the rock deep under a lake or the sea is mined like any other.
    /// <para>One number per direction and body carries the whole rule: the lowest original bed within the bank's reach.
    /// While the water line stands above it, the cells between that bed (minus the crust) and the line stay. A sinking level
    /// therefore only ever frees ground. Built once from the original ground (on worker threads), so host and guest agree; nothing is saved or
    /// sent. Fields without a baked world have no shell.</para>
    /// </summary>
    public sealed class WaterShell
    {
        /// <summary>Width of the bank beside the water and thickness of the crust under the bed (m).</summary>
        public const float Bank = 8, Crust = 6;
        /// <summary>
        /// Cells whose centre lies less than this over the line stay too: their lower half would open below it.
        /// </summary>
        public const float Freeboard = .5f;
        private const int Step = 4, Rings = 4, Spokes = 16;
        private readonly int size;
        /// <summary>Lowest original bed within reach per body and direction (radius); infinite where no water is near.</summary>
        private readonly float[][] low;
        private readonly float highest;
        private float lowest = float.PositiveInfinity;
        /// <summary>The probing runs beside the loading (about half a second of work); the first question waits for it.</summary>
        private Task building;

        public WaterShell(EarthPlanetField field)
        {
            if (field == null) throw new ArgumentNullException(nameof(field));
            var world = field.Baked;
            if (world == null) return;
            size = world.FaceSize / Step;
            int row = size + 1, count = field.Lakes.Count;
            low = new float[count][];
            for (int l = 0; l < count; l++)
            {
                low[l] = new float[6 * row * row];
                highest = Mathf.Max(highest, field.LevelOf(l));
            }
            building = Task.Run(() => Build(field));
        }

        private void Build(EarthPlanetField field)
        {
            int row = size + 1, count = low.Length;
            Parallel.For(0, 6 * row, line =>
            {
                int face = line / row, j = line % row;
                for (int i = 0; i < row; i++)
                {
                    int at = (face * row + j) * row + i;
                    for (int l = 0; l < count; l++) low[l][at] = float.PositiveInfinity;
                    Vector3 up = BakedWorld.SampleDirection(face, i, j, size);
                    Probe(field, up, at);
                    Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
                    Vector3 forward = Vector3.Cross(right, up);
                    for (int ring = 1; ring <= Rings; ring++)
                    for (int s = 0; s < Spokes; s++)
                    {
                        float angle = s * (Mathf.PI * 2 / Spokes), away = Bank * ring / Rings / field.Radius;
                        Probe(field, (up + (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * away).normalized, at);
                    }
                }
            });
            foreach (var body in low)
                foreach (float bed in body) lowest = Mathf.Min(lowest, bed);
        }

        private void Probe(EarthPlanetField field, Vector3 direction, int at)
        {
            int body = field.WaterBodyAt(direction);
            if (body < 0) return;
            float ground = field.SurfaceRadius(direction);
            if (ground < field.LevelOf(body) && ground < low[body][at]) low[body][at] = ground;
        }

        /// <summary>
        /// True if the ground at a planet-local point (centre of a cell) holds water back at the current levels and has to
        /// stay. Allocation-free; asked for every cell a cut touches.
        /// </summary>
        public bool Holds(Vector3 local, WaterLevels water)
        {
            if (low == null || water == null) return false;
            Ready();
            float radius = local.magnitude;
            if (radius >= highest + Freeboard || radius <= lowest - Crust || radius < 1) return false;
            int at = At(local / radius);
            for (int body = 0; body < low.Length; body++)
            {
                float bed = low[body][at];
                if (radius <= bed - Crust || water.Empty(body)) continue;
                float line = water.Level(body);
                if (bed < line && radius < line + Freeboard) return true;
            }
            return false;
        }

        /// <summary>
        /// True if a planet-local point lies below the crust of every water body over it: no water reaches it, whatever is
        /// dug there (#557). The answer depends on the place only, so it cannot change from frame to frame like a rule that
        /// looks for a roof (#552).
        /// </summary>
        public bool Dry(Vector3 local)
        {
            if (low == null) return false;
            Ready();
            float radius = local.magnitude;
            if (radius < 1 || radius <= lowest - Crust) return true;
            if (radius >= highest) return false;
            int at = At(local / radius);
            for (int body = 0; body < low.Length; body++)
                if (radius > low[body][at] - Crust) return false;
            return true;
        }

        private void Ready()
        {
            if (building == null) return;
            building.Wait();
            building = null;
        }

        private int At(Vector3 direction)
        {
            BakedWorld.Project(direction, size, out int face, out float x, out float y);
            int row = size + 1;
            return (face * row + Mathf.Clamp(Mathf.RoundToInt(y), 0, size)) * row + Mathf.Clamp(Mathf.RoundToInt(x), 0, size);
        }
    }
}
