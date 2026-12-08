using System;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// What the pump rules need to know about the water of a planet (planet-local, radii from the centre). The scene
    /// answers with <see cref="WaterLevels"/>, tests with a few lines.
    /// </summary>
    public interface IWaterBodies
    {
        /// <summary>The body whose basin lies in a direction (unit vector), or -1.</summary>
        int BodyAt(Vector3 direction);
        /// <summary>Ground radius in a direction (the bed under water).</summary>
        float GroundRadius(Vector3 direction);
        /// <summary>Full water line of a body.</summary>
        float Top(int body);
        /// <summary>Deepest point of a body.</summary>
        float Bed(int body);
        /// <summary>Current water line of a body (rules; follows the fill at once).</summary>
        float Level(int body);
        /// <summary>Fill (0..1) at which a body's water line stands at <paramref name="waterLine"/>.</summary>
        float FillAt(int body, float waterLine);
    }

    /// <summary>
    /// The current water line of every water body of a field (planet-local, radius from the centre). The fill of a body
    /// (1 = untouched, 0 = empty) comes from the reservoirs (<c>Logistics.WaterWorks</c>); its level follows the basin
    /// shape (<see cref="WaterBasins"/>). Two levels per body: the <see cref="Level"/> the rules use (placement, pump
    /// intake) changes at once, the <see cref="Shown"/> level of picture and swimming follows it smoothly, so a guest's
    /// surface does not step with every network update. Plain class without scene objects; the landscape owns it and
    /// moves the surfaces.
    /// </summary>
    public sealed class WaterLevels : IWaterBodies
    {
        /// <summary>Share of the remaining level difference the shown surface covers per second (smoothing).</summary>
        private const float Follow = 4;
        /// <summary>A point this far above the water line is still "in the water" for placement (wet shore strip).</summary>
        public const float ShoreMargin = .3f;

        private readonly EarthPlanetField field;
        private readonly float[] fill, level, shown;

        public WaterBasins Basins { get; }
        public WaterWaves Waves { get; }
        public int Count => fill.Length;
        /// <summary>Changes whenever a fill changes (rules: placement previews, pump intakes).</summary>
        public int Revision { get; private set; }
        /// <summary>Changes whenever a shown level moves (surfaces, floating things).</summary>
        public int ShownRevision { get; private set; }

        public WaterLevels(EarthPlanetField field)
        {
            this.field = field ?? throw new ArgumentNullException(nameof(field));
            Basins = new WaterBasins(field);
            Waves = new WaterWaves(field.SeaIndex >= 0 ? field.Lakes[field.SeaIndex].Direction : Vector3.up, field.Radius);
            int count = field.Lakes.Count;
            fill = new float[count];
            level = new float[count];
            shown = new float[count];
            for (int i = 0; i < count; i++)
            {
                fill[i] = 1;
                level[i] = shown[i] = Basins.Top(i);
            }
        }

        private bool Has(int body) => (uint)body < (uint)fill.Length;

        /// <summary>The time the swell is evaluated at (the landscape sets it every frame, the shader gets the same).</summary>
        public float WaveTime { get; set; }
        /// <summary>
        /// Share of the swell that moves the surface (0 = still water: rules, edit mode; 1 = the scene). The rules never
        /// see the swell: <see cref="Level"/> and <see cref="InWater"/> use the still line.
        /// </summary>
        public float Swell { get; set; }

        /// <summary>
        /// Height of the swell (m, ± around the shown line) of a body over a planet-local unit direction whose ground has
        /// radius <paramref name="ground"/>: none at the shore and over dry ground, less on lakes than on the sea.
        /// </summary>
        public float WaveAt(int body, Vector3 direction, float ground)
        {
            if (Swell <= 0 || !Has(body) || fill[body] <= 0) return 0;
            float depth = shown[body] - ground;
            if (depth <= 0) return 0;
            return Waves.Height(direction, WaveTime) * WaterWaves.ScaleOf(field.Lakes[body].Kind) * WaterWaves.ShoreFade(depth) * Swell;
        }

        /// <summary>Radius of the visible surface of a body over a direction (shown line plus swell).</summary>
        public float Surface(int body, Vector3 direction) => shown[body] + WaveAt(body, direction, field.SurfaceRadius(direction));

        /// <summary>Remaining share of a body (0..1).</summary>
        public float Fill(int body) => Has(body) ? fill[body] : 0;
        /// <summary>True once a body holds no water at all: it has no surface any more.</summary>
        public bool Empty(int body) => !Has(body) || fill[body] <= 0;
        /// <summary>Water line the rules use (follows the fill at once).</summary>
        public float Level(int body) => level[body];
        /// <summary>Water line of picture and swimming (follows <see cref="Level"/> smoothly).</summary>
        public float Shown(int body) => shown[body];
        /// <summary>Shown level as a share of the full level: the uniform scale of the body's surface.</summary>
        public float Scale(int body) => shown[body] / Basins.Top(body);

        /// <summary>Sets the remaining share of a body; its rule level follows at once.</summary>
        public void SetFill(int body, float value)
        {
            if (!Has(body)) return;
            value = Mathf.Clamp01(value);
            if (value == fill[body]) return;
            fill[body] = value;
            level[body] = Basins.Level(body, value);
            Revision++;
        }

        /// <summary>The shown levels jump to the rule levels (after loading and on the first snapshot of a guest).</summary>
        public void Snap()
        {
            for (int i = 0; i < shown.Length; i++)
            {
                if (shown[i] == level[i]) continue;
                shown[i] = level[i];
                ShownRevision++;
            }
        }

        /// <summary>Moves the shown levels towards the rule levels. Returns true if any surface moved.</summary>
        public bool Step(float seconds)
        {
            if (!(seconds > 0)) return false;
            bool moved = false;
            float share = 1 - Mathf.Exp(-Follow * seconds);
            for (int i = 0; i < shown.Length; i++)
            {
                float gap = level[i] - shown[i];
                if (gap == 0) continue;
                shown[i] = Mathf.Abs(gap) < .002f ? level[i] : shown[i] + gap * share;
                moved = true;
            }
            if (moved) ShownRevision++;
            return moved;
        }

        /// <summary>
        /// Metres of water above a planet-local point at the shown level (negative above the surface, up to 2 m). False
        /// outside every body, over ground that is dry at this level and for an empty body.
        /// </summary>
        public bool TryDepth(Vector3 local, out float depth)
        {
            depth = 0;
            float radius = local.magnitude;
            if (radius < 1e-3f) return false;
            Vector3 dir = local / radius;
            int body = BodyAt(dir, radius);
            if (body < 0 || fill[body] <= 0) return false;
            float line = shown[body], ground = field.SurfaceRadius(dir);
            if (radius > line + 2 || ground >= line) return false;
            depth = line + WaveAt(body, dir, ground) - radius;
            return true;
        }

        /// <summary>
        /// True if a planet-local point lies in a body below its current water line (placement rule "not in the water").
        /// Ground a sinking level has laid dry is land.
        /// </summary>
        public bool InWater(Vector3 local)
        {
            float radius = local.magnitude;
            if (radius < 1e-3f) return false;
            Vector3 dir = local / radius;
            int body = BodyAt(dir, radius);
            return body >= 0 && fill[body] > 0 && field.SurfaceRadius(dir) < level[body] && radius < level[body] + ShoreMargin;
        }

        // ------------------------------------------------------------------ IWaterBodies (pump intake, placement on water)

        /// <summary>The body whose basin lies in a direction (planet-local unit vector), or -1.</summary>
        public int BodyAt(Vector3 direction) => field.WaterBodyAt(direction);
        public float GroundRadius(Vector3 direction) => field.SurfaceRadius(direction);
        public float Top(int body) => Basins.Top(body);
        public float Bed(int body) => Basins.Bed(body);
        public float FillAt(int body, float waterLine) => Basins.FillAt(body, waterLine);

        /// <summary>The body over a direction, or -1. Baked worlds: the water map; procedural fields: the nearest basin.</summary>
        private int BodyAt(Vector3 dir, float radius)
        {
            if (field.Baked != null) return field.WaterBodyAt(dir);
            // Cheap rejection far above and below the lakes, then the basin of the direction.
            if (radius > field.WaterLevel + 2 || radius < field.WaterLevel - 14) return -1;
            var lakes = field.Lakes;
            for (int i = 0; i < lakes.Count; i++)
                if ((dir - lakes[i].Direction).magnitude * field.Radius <= lakes[i].Radius * 1.6f) return i;
            return -1;
        }
    }
}
