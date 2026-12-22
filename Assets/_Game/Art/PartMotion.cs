using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>How a signal moves a part (<see cref="MoveSpec"/>).</summary>
    public enum Move
    {
        /// <summary>Turns all the time, degrees per second times the signal.</summary>
        Spin,
        /// <summary>Turns to amount × signal (degrees).</summary>
        Turn,
        /// <summary>Slides to amount × signal (metres in the parent's frame).</summary>
        Slide,
        /// <summary>Swings around its place by ± amount (degrees) as strongly as the signal.</summary>
        Sway,
        /// <summary>Moves to and fro around its place by ± amount (metres) as strongly as the signal.</summary>
        Bob,
        /// <summary>Grows by amount × signal (0.2 = a fifth larger), evenly.</summary>
        Swell,
        /// <summary>Grows and shrinks around its size by ± amount as strongly as the signal (heartbeat).</summary>
        Pulse
    }

    /// <summary>What a repeating movement counts its cycles by (<see cref="MoveSpec.Pace"/>).</summary>
    public enum Pace
    {
        /// <summary>Seconds.</summary>
        Time,
        /// <summary>Metres the feet have to cover (<see cref="PartMotion.Step"/>): a body that moves in time with its steps.</summary>
        Way
    }

    /// <summary>
    /// One movement of one model part: which part, how, about which axis (the parent's frame) and by which signal. A name
    /// ending in '*' stands for a numbered row (Name0, Name1 …); <see cref="Delay"/> staggers the row.
    /// </summary>
    public readonly struct MoveSpec
    {
        public readonly string Part;
        public readonly Move Move;
        public readonly Vector3 Axis;
        public readonly float Amount;
        public readonly int Signal;
        /// <summary>Response per second (how fast the part follows its signal).</summary>
        public readonly float Ease;
        /// <summary>Sway and bob: cycles per second.</summary>
        public readonly float Rate;
        /// <summary>
        /// Rows: share of the signal's way after which the next part starts (slats of a gate), for sway and bob the phase
        /// between neighbours (1 = a full cycle).
        /// </summary>
        public readonly float Delay;
        /// <summary>Rows: every second part moves the other way.</summary>
        public readonly bool Mirror;
        /// <summary>Repeating movements: head start in cycles.</summary>
        public readonly float Phase;
        /// <summary>Repeating movements: what <see cref="Rate"/> counts by, cycles per second or per metre.</summary>
        public readonly Pace Pace;

        public MoveSpec(string part, Move move, Vector3 axis, float amount, int signal, float ease = 4, float rate = .5f,
            float delay = 0, bool mirror = false, float phase = 0, Pace pace = Pace.Time)
        {
            Part = part; Move = move; Axis = axis; Amount = amount; Signal = signal; Ease = ease; Rate = rate; Delay = delay;
            Mirror = mirror; Phase = phase; Pace = pace;
        }
    }

    /// <summary>
    /// Plays the movements of a model after a table (ENTSCHEIDUNGEN.md #248): no animator, no clips, no allocation per step.
    /// The caller turns the replicated state into signals (0 … 1, steering -1 … 1); parts follow them smoothly and several
    /// movements of one part add up. Parts missing in the model are skipped, so a table may name upgrade parts.
    /// </summary>
    public sealed class PartMotion
    {
        private sealed class Joint
        {
            public Transform T;
            public Vector3 Place, Scale;
            public Quaternion Turn;
        }

        private struct Track
        {
            public int Joint, Signal;
            public Move Move;
            public Pace Pace;
            public Vector3 Axis;
            public float Amount, Ease, Rate, Start, Span, Phase;
            public float Shown, Angle;
        }

        private readonly List<Joint> joints = new List<Joint>();
        private readonly Track[] tracks;
        private readonly Vector3[] place;
        private readonly Quaternion[] turn;
        private readonly float[] swell;
        private float time, way;

        /// <summary>Metres after which the counted way starts again (keeps its precision); seamless for rates in steps of 0.001.</summary>
        public const float WayLoop = 1000;

        /// <summary>Movements found in the model and parts they move.</summary>
        public int Tracks => tracks.Length;
        public int Parts => joints.Count;

        public PartMotion(Transform model, IReadOnlyList<MoveSpec> specs)
        {
            var byName = new Dictionary<string, Transform>(128, StringComparer.Ordinal);
            if (model)
                foreach (var child in model.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(child.name)) byName.Add(child.name, child);
            var found = new List<Track>();
            for (int s = 0; s < specs.Count; s++)
            {
                var spec = specs[s];
                if (!spec.Part.EndsWith("*", StringComparison.Ordinal))
                {
                    // A single numbered part (Tentakel_L2) keeps the wave phase of its place in the row.
                    if (byName.TryGetValue(spec.Part, out var one)) found.Add(Make(spec, one, 0, 1, Suffix(spec.Part)));
                    continue;
                }
                string prefix = spec.Part.Substring(0, spec.Part.Length - 1);
                int count = 0;
                while (byName.ContainsKey(prefix + count)) count++;
                for (int i = 0; i < count; i++) found.Add(Make(spec, byName[prefix + i], i, count));
            }
            tracks = found.ToArray();
            place = new Vector3[joints.Count];
            turn = new Quaternion[joints.Count];
            swell = new float[joints.Count];
            // Neighbours of the same kind do not move in step.
            time = model ? Mathf.Abs(model.GetInstanceID() % 1000) * .37f : 0;
        }

        /// <summary>Trailing number of a part name (Gondel3 → 3), 0 without one.</summary>
        private static int Suffix(string name)
        {
            int end = name.Length, start = end;
            while (start > 0 && char.IsDigit(name[start - 1])) start--;
            return start < end && int.TryParse(name.Substring(start), out int n) ? n : 0;
        }

        private Track Make(in MoveSpec spec, Transform part, int index, int count, int phaseIndex = -1)
        {
            int joint = joints.FindIndex(j => j.T == part);
            if (joint < 0)
            {
                joint = joints.Count;
                joints.Add(new Joint { T = part, Place = part.localPosition, Turn = part.localRotation, Scale = part.localScale });
            }
            float delay = Mathf.Clamp01(spec.Delay);
            // Staggered rows: part i runs through its way while the signal goes from i × delay' to i × delay' + span.
            float whole = 1 + delay * (count - 1);
            return new Track
            {
                Joint = joint, Signal = spec.Signal, Move = spec.Move, Pace = spec.Pace, Axis = spec.Axis.normalized,
                Amount = spec.Mirror && index % 2 == 1 ? -spec.Amount : spec.Amount,
                Ease = Mathf.Max(.1f, spec.Ease), Rate = spec.Rate,
                Start = delay * index / whole, Span = 1 / whole, Phase = spec.Phase + spec.Delay * (phaseIndex >= 0 ? phaseIndex : index)
            };
        }

        /// <summary>
        /// Moves every part on by <paramref name="seconds"/>; signals are read by their index in the table. The way since the
        /// last step (metres) drives the rows that count by it (<see cref="Pace.Way"/>).
        /// </summary>
        public void Step(float seconds, float[] signals, float walked = 0)
        {
            if (!(seconds > 0) || tracks.Length == 0) return;
            time += seconds;
            way = Mathf.Repeat(way + walked, WayLoop);
            for (int j = 0; j < place.Length; j++) { place[j] = Vector3.zero; turn[j] = Quaternion.identity; swell[j] = 1; }
            for (int i = 0; i < tracks.Length; i++)
            {
                ref var t = ref tracks[i];
                float signal = (uint)t.Signal < (uint)signals.Length ? signals[t.Signal] : 0;
                if (float.IsNaN(signal)) signal = 0;
                bool ranged = t.Move == Move.Turn || t.Move == Move.Slide;
                if (ranged && t.Span < 1) signal = Mathf.Clamp01((signal - t.Start) / t.Span);
                t.Shown = Mathf.Lerp(t.Shown, signal, 1 - Mathf.Exp(-t.Ease * seconds));
                switch (t.Move)
                {
                    case Move.Spin:
                        t.Angle = Mathf.Repeat(t.Angle + t.Amount * t.Shown * seconds, 360);
                        turn[t.Joint] = Quaternion.AngleAxis(t.Angle, t.Axis) * turn[t.Joint];
                        break;
                    case Move.Turn:
                        turn[t.Joint] = Quaternion.AngleAxis(t.Amount * t.Shown, t.Axis) * turn[t.Joint];
                        break;
                    case Move.Sway:
                        turn[t.Joint] = Quaternion.AngleAxis(t.Amount * t.Shown * Wave(t), t.Axis) * turn[t.Joint];
                        break;
                    case Move.Slide:
                        place[t.Joint] += t.Axis * (t.Amount * t.Shown);
                        break;
                    case Move.Bob:
                        place[t.Joint] += t.Axis * (t.Amount * t.Shown * Wave(t));
                        break;
                    case Move.Swell:
                        swell[t.Joint] += t.Amount * t.Shown;
                        break;
                    case Move.Pulse:
                        swell[t.Joint] += t.Amount * t.Shown * Wave(t);
                        break;
                }
            }
            for (int j = 0; j < place.Length; j++)
            {
                var joint = joints[j];
                if (!joint.T) continue;
                joint.T.localPosition = joint.Place + place[j];
                joint.T.localRotation = turn[j] * joint.Turn;
                if (swell[j] != 1) joint.T.localScale = joint.Scale * Mathf.Max(0, swell[j]);
            }
        }

        private float Wave(in Track t) => Mathf.Sin(((t.Pace == Pace.Way ? way : time) * t.Rate + t.Phase) * 2 * Mathf.PI);
    }
}
