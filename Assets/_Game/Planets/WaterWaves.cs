using System;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// The swell of all water surfaces: a sum of <see cref="Count"/> sine waves that only moves the surface along the
    /// radial. Each wave has a 3-D wave vector K; its phase is K · (direction · planet radius) − ω t, so the pattern has
    /// no seam anywhere on the sphere. The vectors lie in the tangent plane of the <c>centre</c> direction (the sea), so
    /// the waves are true to their length there; 90° away, where a wave would stretch, lies land.
    /// <para>This class is the single source of the wave parameters: the water shader reads <see cref="Vectors"/> and
    /// <see cref="Amplitudes"/> as globals (<c>Art/Shaders/WaterWaves.hlsl</c> repeats <see cref="Height"/>), swimming
    /// and floating bodies call <see cref="Height"/> with the same time.</para>
    /// </summary>
    public sealed class WaterWaves
    {
        public const int Count = 4;
        /// <summary>Amplitude factor of the sea and of lakes.</summary>
        public const float SeaScale = 1, LakeScale = .25f;
        /// <summary>Water depth (m) from which the swell has its full height; it fades to zero at the shore line.</summary>
        public const float FullDepth = 1.5f;

        // Wavelength (m, at least four quads of the 2.5-m water grid), amplitude (m) and heading (degrees) per wave.
        private static readonly float[] Lengths = { 34, 21, 13, 10 };
        private static readonly float[] Heights = { .09f, .06f, .04f, .03f };
        private static readonly float[] Headings = { 12, 97, 151, 228 };
        // A little slower than deep-water waves of that length: a calm, readable swell.
        private const float Pace = .8f;

        private readonly Vector4[] vectors = new Vector4[Count];
        private readonly float[] amplitudes = new float[Count];
        private readonly float radius;

        /// <summary>xyz = wave vector (rad/m), w = angular speed (rad/s).</summary>
        public Vector4[] Vectors => vectors;
        /// <summary>Amplitude per wave in metres (before the body scale).</summary>
        public float[] Amplitudes => amplitudes;
        /// <summary>Planet radius the phases refer to.</summary>
        public float Radius => radius;
        /// <summary>Highest crest above the still water line (m) at scale 1.</summary>
        public float MaxHeight { get; }

        public WaterWaves(Vector3 centre, float planetRadius)
        {
            if (!(planetRadius > 0)) throw new ArgumentOutOfRangeException(nameof(planetRadius));
            radius = planetRadius;
            Vector3 up = centre.sqrMagnitude > 1e-6f ? centre.normalized : Vector3.up;
            Vector3 e1 = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 e2 = Vector3.Cross(up, e1);
            float max = 0;
            for (int i = 0; i < Count; i++)
            {
                float k = 2 * Mathf.PI / Lengths[i];
                float heading = Headings[i] * Mathf.Deg2Rad;
                Vector3 direction = e1 * Mathf.Cos(heading) + e2 * Mathf.Sin(heading);
                vectors[i] = new Vector4(direction.x * k, direction.y * k, direction.z * k, Mathf.Sqrt(9.81f * k) * Pace);
                amplitudes[i] = Heights[i];
                max += Heights[i];
            }
            MaxHeight = max;
        }

        /// <summary>
        /// Height of the swell (m, ± around the still water line) over a unit direction at a time, before the body scale
        /// and <see cref="ShoreFade"/>.
        /// </summary>
        public float Height(Vector3 direction, float time)
        {
            float x = direction.x * radius, y = direction.y * radius, z = direction.z * radius, sum = 0;
            for (int i = 0; i < Count; i++)
            {
                var v = vectors[i];
                sum += amplitudes[i] * Mathf.Sin(v.x * x + v.y * y + v.z * z - v.w * time);
            }
            return sum;
        }

        /// <summary>Share of the swell at a still-water depth (m): none at the shore line, all from <see cref="FullDepth"/>.</summary>
        public static float ShoreFade(float depth) => Mathf.Clamp01(depth / FullDepth);

        public static float ScaleOf(WaterKind kind) => kind == WaterKind.Sea ? SeaScale : LakeScale;
    }
}
