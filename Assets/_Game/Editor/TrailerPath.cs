using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>Where the trailer camera is in one picture. <see cref="Up"/> zero = away from the planet centre.</summary>
    public struct Cam
    {
        public Vector3 Eye, Target, Up;
        public float Fov, Roll;

        public static Cam Look(Vector3 eye, Vector3 target, float fov = 55, float roll = 0) =>
            new Cam { Eye = eye, Target = target, Fov = fov, Roll = roll };

        public Cam WithUp(Vector3 up) { Up = up; return this; }
    }

    /// <summary>
    /// Camera move through keys in time (pure): eye, target, field of view and roll each follow a cubic spline over the key
    /// times, so position, speed and acceleration are continuous in every picture. An end can rest (speed 0) or be cut
    /// while moving. Evaluated from the time alone, so a shot is the same every time it is taken.
    /// </summary>
    public sealed class TrailerPath
    {
        private readonly List<float> times = new List<float>();
        private readonly List<float[]> keys = new List<float[]>();
        private float[][] bend;
        private bool restStart, restEnd;
        private const int Channels = 8;

        public float Start => times.Count > 0 ? times[0] : 0;
        public float End => times.Count > 0 ? times[times.Count - 1] : 0;

        public TrailerPath Key(float time, Vector3 eye, Vector3 target, float fov = 55, float roll = 0)
        {
            if (times.Count > 0 && time <= times[times.Count - 1]) throw new ArgumentException("keys must rise in time");
            times.Add(time);
            keys.Add(new[] { eye.x, eye.y, eye.z, target.x, target.y, target.z, fov, roll });
            bend = null;
            return this;
        }

        /// <summary>The move starts and/or ends at rest instead of being cut while it moves.</summary>
        public TrailerPath Rest(bool start, bool end)
        {
            restStart = start;
            restEnd = end;
            bend = null;
            return this;
        }

        public Cam At(float time)
        {
            if (times.Count == 0) throw new InvalidOperationException("no keys");
            if (times.Count == 1) return Of(keys[0]);
            if (bend == null) Solve();
            time = Mathf.Clamp(time, Start, End);
            int i = 0;
            while (i < times.Count - 2 && time > times[i + 1]) i++;
            float h = times[i + 1] - times[i], a = (times[i + 1] - time) / h, b = (time - times[i]) / h;
            var value = new float[Channels];
            for (int c = 0; c < Channels; c++)
                value[c] = a * keys[i][c] + b * keys[i + 1][c] +
                    ((a * a * a - a) * bend[c][i] + (b * b * b - b) * bend[c][i + 1]) * h * h / 6;
            return Of(value);
        }

        private static Cam Of(float[] v) => new Cam
        {
            Eye = new Vector3(v[0], v[1], v[2]), Target = new Vector3(v[3], v[4], v[5]), Fov = v[6], Roll = v[7]
        };

        // Second derivatives of the spline at the keys (tridiagonal system; natural or clamped ends).
        private void Solve()
        {
            int n = times.Count;
            bend = new float[Channels][];
            var lower = new double[n];
            var diagonal = new double[n];
            var upper = new double[n];
            var right = new double[n];
            for (int c = 0; c < Channels; c++)
            {
                for (int i = 1; i < n - 1; i++)
                {
                    double h0 = times[i] - times[i - 1], h1 = times[i + 1] - times[i];
                    lower[i] = h0;
                    diagonal[i] = 2 * (h0 + h1);
                    upper[i] = h1;
                    right[i] = 6 * ((keys[i + 1][c] - keys[i][c]) / h1 - (keys[i][c] - keys[i - 1][c]) / h0);
                }
                double first = times[1] - times[0], last = times[n - 1] - times[n - 2];
                if (restStart) { diagonal[0] = 2 * first; upper[0] = first; right[0] = 6 * (keys[1][c] - keys[0][c]) / first; }
                else { diagonal[0] = 1; upper[0] = 0; right[0] = 0; }
                if (restEnd) { lower[n - 1] = last; diagonal[n - 1] = 2 * last; right[n - 1] = -6 * (keys[n - 1][c] - keys[n - 2][c]) / last; }
                else { lower[n - 1] = 0; diagonal[n - 1] = 1; right[n - 1] = 0; }
                var d = (double[])diagonal.Clone();
                var r = (double[])right.Clone();
                for (int i = 1; i < n; i++)
                {
                    double w = lower[i] / d[i - 1];
                    d[i] -= w * upper[i - 1];
                    r[i] -= w * r[i - 1];
                }
                var m = new float[n];
                double next = 0;
                for (int i = n - 1; i >= 0; i--)
                {
                    next = (r[i] - (i < n - 1 ? upper[i] * next : 0)) / d[i];
                    m[i] = (float)next;
                }
                bend[c] = m;
            }
        }

        /// <summary>Smooth start and stop, 0..1, with no jump in speed or acceleration (quintic).</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6 - 15) + 10);
        }

        /// <summary>
        /// Numbers of a move for the record: fastest eye speed (m/s), strongest acceleration (m/s²) and jerk (m/s³), fastest
        /// turn of the view (°/s) and the strongest change of that turn from one picture to the next (°/s per picture).
        /// </summary>
        public struct Motion
        {
            public float Speed, Acceleration, Jerk, Turn, TurnStep;

            public override string ToString() => string.Format(CultureInfo.InvariantCulture,
                "v {0:0.0} m/s, a {1:0.0} m/s², j {2:0} m/s³, Schwenk {3:0.0} °/s, Schwenkänderung {4:0.00} °/s je Bild",
                Speed, Acceleration, Jerk, Turn, TurnStep);
        }

        public static Motion Measure(Func<float, Cam> camera, float seconds, int fps)
        {
            var result = new Motion();
            int frames = Mathf.Max(4, Mathf.RoundToInt(seconds * fps));
            float dt = 1f / fps;
            Vector3 eye0 = default, velocity0 = default, acceleration0 = default, look0 = default;
            float turn0 = 0;
            for (int i = 0; i < frames; i++)
            {
                var cam = camera(i * dt);
                Vector3 look = (cam.Target - cam.Eye).normalized;
                if (i > 0)
                {
                    Vector3 velocity = (cam.Eye - eye0) / dt;
                    // Not Vector3.Angle: its arc cosine cannot tell angles below a fortieth of a degree apart.
                    float turn = Mathf.Atan2(Vector3.Cross(look0, look).magnitude, Vector3.Dot(look0, look)) * Mathf.Rad2Deg / dt;
                    result.Speed = Mathf.Max(result.Speed, velocity.magnitude);
                    result.Turn = Mathf.Max(result.Turn, turn);
                    if (i > 1)
                    {
                        Vector3 acceleration = (velocity - velocity0) / dt;
                        result.Acceleration = Mathf.Max(result.Acceleration, acceleration.magnitude);
                        result.TurnStep = Mathf.Max(result.TurnStep, Mathf.Abs(turn - turn0));
                        if (i > 2) result.Jerk = Mathf.Max(result.Jerk, ((acceleration - acceleration0) / dt).magnitude);
                        acceleration0 = acceleration;
                    }
                    velocity0 = velocity;
                    turn0 = turn;
                }
                eye0 = cam.Eye;
                look0 = look;
            }
            return result;
        }
    }
}
