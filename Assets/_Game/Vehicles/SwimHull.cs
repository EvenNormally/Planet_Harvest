using System;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// The hull of the leviathan against the ground (#579), pure. Feelers run from the spine of the body outwards to its
    /// skin, in rings along its length and over both rounded ends. The driver asks the voxels how far each one is free
    /// (<see cref="Feel"/>); from that follows how far the body may move and turn (<see cref="Slide"/>,
    /// <see cref="Turn"/>) and how it frees itself where ground stands in it (<see cref="Ease"/>). All in the frame of the
    /// body: origin at its keel in the middle, z ahead, y away from the planet, metres.
    /// </summary>
    public sealed class SwimHull
    {
        /// <summary>A feeler: from the spine to the skin.</summary>
        public readonly struct Feeler
        {
            public readonly Vector3 From, Way;
            public readonly float Length;
            /// <summary>In the round of the head, which the maw clears for it.</summary>
            public readonly bool Head;

            public Feeler(Vector3 from, Vector3 way, float length, bool head)
            {
                From = from;
                Way = way;
                Length = length;
                Head = head;
            }
        }

        /// <summary>The skin lies this far inside the outer size of the body (m): it rests on the ground without touching it.</summary>
        public const float Inset = .5f;
        /// <summary>Ground deeper in the body than this (m) only holds it, it is not pushed out: the maw has to free it.</summary>
        public const float EaseDepth = 4;
        /// <summary>Seconds in which the body frees itself from ground that stands in it, and its fastest pace while it does (m/s).</summary>
        public const float EaseTime = .15f, EaseSpeed = 8;
        /// <summary>Share of an upright component below which a feeler does not count while the depth is held.</summary>
        private const float LevelLeast = .35f;
        private const int Rings = 5, Around = 12, Passes = 16;

        private readonly Feeler[] feelers;
        private readonly float[] gaps;

        public SwimHull(Vector3 size)
        {
            float wide = size.x * .5f - Inset, high = size.y * .5f - Inset, round = Mathf.Min(wide, high) * .7f;
            float middle = size.y * .5f, end = size.z * .5f - round;
            var list = new System.Collections.Generic.List<Feeler>();
            for (int ring = 0; ring < Rings; ring++)
            {
                float z = Mathf.Lerp(-end, end, ring / (Rings - 1f));
                for (int i = 0; i < Around; i++) Add(list, z, 0, i, Around, wide, high, round, middle, ring == Rings - 1);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                bool head = side > 0;
                for (int i = 0; i < Around; i++) Add(list, end * side, 30 * side, i, Around, wide, high, round, middle, head);
                for (int i = 0; i < Around / 2; i++) Add(list, end * side, 60 * side, i, Around / 2, wide, high, round, middle, head);
                Add(list, end * side, 90 * side, 0, 1, wide, high, round, middle, head);
            }
            feelers = list.ToArray();
            gaps = new float[feelers.Length];
            Array.Fill(gaps, float.MaxValue);
        }

        /// <summary>A feeler round the spine at <paramref name="z"/>, leaning <paramref name="lean"/> degrees ahead, to the ellipsoid of the skin.</summary>
        private static void Add(System.Collections.Generic.List<Feeler> list, float z, float lean, int index, int count, float wide, float high,
            float round, float middle, bool head)
        {
            float turn = index * Mathf.PI * 2 / count, across = Mathf.Cos(lean * Mathf.Deg2Rad);
            var way = new Vector3(Mathf.Sin(turn) * across, Mathf.Cos(turn) * across, Mathf.Sin(lean * Mathf.Deg2Rad)).normalized;
            float x = way.x / wide, y = way.y / high, l = way.z / round;
            list.Add(new Feeler(new Vector3(0, middle, z), way, 1 / Mathf.Sqrt(x * x + y * y + l * l), head));
        }

        public int Count => feelers.Length;
        public Feeler this[int index] => feelers[index];

        /// <summary>
        /// What a feeler found: metres from the spine to the first ground (<see cref="float.MaxValue"/>: none in reach). With
        /// <paramref name="eating"/> only the head counts: the maw makes way for it, the body follows through its bites.
        /// </summary>
        public void Feel(int index, float free, bool eating) =>
            gaps[index] = eating && !feelers[index].Head || free >= float.MaxValue ? float.MaxValue : free - feelers[index].Length;

        /// <summary>Metres the ground stands in the body at the worst feeler (0: it is free).</summary>
        public float Depth
        {
            get
            {
                float worst = 0;
                for (int i = 0; i < gaps.Length; i++) worst = Mathf.Max(worst, -gaps[i]);
                return worst;
            }
        }

        /// <summary>
        /// The part of a move the ground allows: what would push a feeler into it is taken off, the rest slides along. With
        /// <paramref name="level"/> (the held depth) nothing is turned into rising or sinking.
        /// </summary>
        public Vector3 Slide(Vector3 move, bool level = false)
        {
            // The worst feeler first: on flat ground that is the one straight below, and the move is not bent aside.
            for (int pass = 0; pass < Passes; pass++)
            {
                float worst = 1e-5f;
                Vector3 take = default;
                for (int i = 0; i < gaps.Length; i++)
                {
                    if (gaps[i] >= float.MaxValue) continue;
                    Vector3 way = feelers[i].Way;
                    if (level)
                    {
                        way.y = 0;
                        if (way.sqrMagnitude < LevelLeast * LevelLeast) continue;
                    }
                    float over = Vector3.Dot(move, way) - Mathf.Max(0, gaps[i]);
                    if (over <= worst) continue;
                    worst = over;
                    take = way * (over / way.sqrMagnitude);
                }
                if (worst <= 1e-5f) return move;
                move -= take;
            }
            // Wedged from several sides: no move at all is better than one into the ground.
            for (int i = 0; i < gaps.Length; i++)
            {
                if (gaps[i] >= float.MaxValue) continue;
                Vector3 way = feelers[i].Way;
                if (level) way.y = 0;
                if (level && way.sqrMagnitude < LevelLeast * LevelLeast) continue;
                float into = Vector3.Dot(move, way), room = Mathf.Max(0, gaps[i]);
                if (into > room + .01f) move *= room / into;
            }
            return move;
        }

        /// <summary>
        /// The part of a turn (degrees about <paramref name="axis"/> through the origin of the body) the ground allows, and in
        /// <paramref name="aside"/> the move that would make room for the rest: the body rolls off a wall instead of
        /// sticking to it.
        /// </summary>
        public float Turn(float degrees, Vector3 axis, out Vector3 aside)
        {
            aside = default;
            float angle = degrees * Mathf.Deg2Rad, allowed = angle;
            for (int i = 0; i < gaps.Length; i++)
            {
                if (gaps[i] >= float.MaxValue) continue;
                var feeler = feelers[i];
                float arm = Vector3.Dot(Vector3.Cross(axis, feeler.From + feeler.Way * feeler.Length), feeler.Way), room = Mathf.Max(0, gaps[i]);
                float over = arm * angle - room;
                if (over <= 1e-5f) continue;
                float part = room / arm;
                if (Mathf.Abs(part) < Mathf.Abs(allowed)) allowed = part;
                if (over * over > aside.sqrMagnitude) aside = -feeler.Way * over;
            }
            return allowed * Mathf.Rad2Deg;
        }

        /// <summary>The move that frees the body from ground that stands in it; from both sides at once it keeps to the middle.</summary>
        public Vector3 Ease(float seconds)
        {
            Vector3 most = default, least = default;
            for (int i = 0; i < gaps.Length; i++)
            {
                if (gaps[i] >= 0 || gaps[i] < -EaseDepth) continue;
                Vector3 push = feelers[i].Way * gaps[i];
                most = Vector3.Max(most, push);
                least = Vector3.Min(least, push);
            }
            return Vector3.ClampMagnitude((most + least) * (1 - Mathf.Exp(-Mathf.Max(0, seconds) / EaseTime)), EaseSpeed * Mathf.Max(0, seconds));
        }
    }
}
