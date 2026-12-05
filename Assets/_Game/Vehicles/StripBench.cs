using System;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>Outcome of <see cref="StripBench.Decide"/> when the excavator starts digging (or confirms a new level).</summary>
    public enum BenchDecision : byte
    {
        /// <summary>The working level stays: the stand is within <see cref="StripBench.Tolerance"/> of it.</summary>
        Keep,
        /// <summary>No level yet and the stand is even: the level is set to the stand.</summary>
        SetFirst,
        /// <summary>The stand differs by more than the tolerance, the move was confirmed and the stand is even.</summary>
        Relevel,
        /// <summary>The stand differs by more than the tolerance and nobody confirmed the new level: no digging.</summary>
        RefuseNeedsConfirm,
        /// <summary>Too few track probes hit the ground or they scatter too much: no digging.</summary>
        RefuseUneven
    }

    /// <summary>
    /// Working level of the bucket-wheel excavator (Plan 3.4, "Sohlenregel"; pure, no Unity objects). The level is a fixed
    /// distance from the planet centre (planet-local metres): gravity is radial, so the bench floor is a sphere, never a
    /// world plane. A cell may be removed only while the radius of its centre is at least the level
    /// (<see cref="MayRemove"/>), whatever the wheel size or shape. The level is set once on an even stand and kept on
    /// restart, steering, loading and a full hold while the stand stays within <see cref="Tolerance"/>; a new level needs
    /// a deliberate confirmation on an even stand. It is never advanced per frame, so the machine cannot spiral down:
    /// its own floor lies at most half a cell diagonal plus one probe step (0.97 m) below the level.
    /// </summary>
    public sealed class StripBench
    {
        /// <summary>Ground probes under the tracks: four corners and the two side centres.</summary>
        public const int ProbeCount = 6;
        /// <summary>Probes that must hit the ground for an even stand, and the largest spread between them (m).</summary>
        public const int MinProbes = 4;
        public const float MaxSpread = 1.2f;
        /// <summary>Largest difference between stand and level that keeps the level (m).</summary>
        public const float Tolerance = 1.5f;
        /// <summary>Seconds the lift-down input must be held (standing, not digging) to confirm a new level.</summary>
        public const float ConfirmSeconds = 1;
        /// <summary>Step of the radial ground probes (m).</summary>
        public const float ProbeStep = .1f;

        private readonly float[] scratch = new float[ProbeCount];

        /// <summary>Working level (distance from the planet centre, m); 0 while none is set.</summary>
        public float Level { get; private set; }
        public bool HasLevel => Level > 0;
        /// <summary>Last measured stand (median radius of the hits), spread and number of hits.</summary>
        public float Stand { get; private set; }
        public float Spread { get; private set; }
        public int Hits { get; private set; }
        public BenchDecision LastDecision { get; private set; } = BenchDecision.Keep;
        /// <summary>How often the level was set or changed since this bench was created (benchmark, tests).</summary>
        public int LevelChanges { get; private set; }

        /// <summary>A stored level is plausible: 0 (unset) or finite and positive.</summary>
        public static bool IsPlausible(float level) => level == 0 || (level > 0 && !float.IsInfinity(level) && !float.IsNaN(level));

        /// <summary>Takes a level from the save or the network (implausible values clear it).</summary>
        public void Assign(float level) => Level = IsPlausible(level) ? level : 0;

        public void Clear() => Level = 0;

        /// <summary>The rule for every cell the wheel may touch: the radius of the cell centre is at least the level.</summary>
        public static bool MayRemove(Vector3Int cell, float level, float cellSize) =>
            (((Vector3)cell + Vector3.one * .5f) * cellSize).magnitude >= level;

        /// <summary>
        /// Pure decision when digging starts or a new level is confirmed. <paramref name="probes"/> are the ground radii
        /// under the tracks (0, negative or not finite = no ground found); <paramref name="scratch"/> needs room for
        /// <paramref name="count"/> values (no allocation).
        /// </summary>
        public static BenchDecision Decide(float level, float[] probes, int count, bool confirmed, float[] scratch,
            out float stand, out float spread, out int hits)
        {
            hits = 0;
            float low = float.MaxValue, high = float.MinValue;
            int n = Math.Min(count, Math.Min(probes != null ? probes.Length : 0, scratch != null ? scratch.Length : 0));
            for (int i = 0; i < n; i++)
            {
                float r = probes[i];
                if (!(r > 0) || float.IsInfinity(r)) continue;
                // Insertion into the sorted prefix of scratch (at most six values).
                int k = hits++;
                while (k > 0 && scratch[k - 1] > r) { scratch[k] = scratch[k - 1]; k--; }
                scratch[k] = r;
                if (r < low) low = r;
                if (r > high) high = r;
            }
            if (hits == 0)
            {
                stand = 0;
                spread = 0;
                return BenchDecision.RefuseUneven;
            }
            stand = hits % 2 == 1 ? scratch[hits / 2] : (scratch[hits / 2 - 1] + scratch[hits / 2]) * .5f;
            spread = high - low;
            bool even = hits >= MinProbes && spread <= MaxSpread;
            if (!(level > 0)) return even ? BenchDecision.SetFirst : BenchDecision.RefuseUneven;
            if (Mathf.Abs(stand - level) <= Tolerance) return BenchDecision.Keep;
            if (!even) return BenchDecision.RefuseUneven;
            return confirmed ? BenchDecision.Relevel : BenchDecision.RefuseNeedsConfirm;
        }

        /// <summary>True for the two refusals (no digging).</summary>
        public static bool Refused(BenchDecision decision) =>
            decision == BenchDecision.RefuseNeedsConfirm || decision == BenchDecision.RefuseUneven;

        /// <summary>Decides with the current level and applies a new level (first or confirmed one).</summary>
        public BenchDecision Engage(float[] probes, int count, bool confirmed)
        {
            var decision = Decide(Level, probes, count, confirmed, scratch, out float stand, out float spread, out int hits);
            Stand = stand;
            Spread = spread;
            Hits = hits;
            if (decision == BenchDecision.SetFirst || decision == BenchDecision.Relevel)
            {
                Level = stand;
                LevelChanges++;
            }
            LastDecision = decision;
            return decision;
        }

        /// <summary>
        /// Radius of the ground below a planet-local point (metres): marches radially down from <paramref name="above"/>
        /// metres above the point to <paramref name="below"/> metres below it in <see cref="ProbeStep"/> steps and
        /// returns the radius of the first sample inside a solid cell, 0 if there is none. A sample that is solid at
        /// once (buried start) returns the start radius.
        /// </summary>
        public static float ProbeGround(VoxelData data, float cellSize, Vector3 point, float above, float below)
        {
            if (data == null || !(cellSize > 0)) return 0;
            float radius = point.magnitude;
            if (!(radius > 1e-4f)) return 0;
            Vector3 up = point / radius;
            int steps = Mathf.CeilToInt((above + below) / ProbeStep);
            for (int k = 0; k <= steps; k++)
            {
                float offset = above - k * ProbeStep;
                Vector3 sample = point + up * offset;
                if (data.IsSolid(Vector3Int.FloorToInt(sample / cellSize))) return radius + offset;
            }
            return 0;
        }

        /// <summary>
        /// Ground radii under the track footprint (<paramref name="tracks"/>: x gauge, y length, metres) of a vehicle
        /// standing at a planet-local <paramref name="position"/> facing <paramref name="heading"/>: corners first, then
        /// the two side centres. Returns the number of hits; <paramref name="into"/> needs <see cref="ProbeCount"/> slots.
        /// </summary>
        public static int Measure(VoxelData data, float cellSize, Vector3 position, Vector3 heading, Vector2 tracks,
            float above, float below, float[] into)
        {
            Vector3 up = position.sqrMagnitude > 1e-8f ? position.normalized : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(heading, up);
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right);
            forward.Normalize();
            Vector3 right = Vector3.Cross(up, forward).normalized;
            float halfGauge = tracks.x * .5f, halfLength = tracks.y * .5f;
            int hits = 0;
            for (int i = 0; i < ProbeCount && i < into.Length; i++)
            {
                float side = i % 2 == 0 ? -halfGauge : halfGauge;
                float along = i < 2 ? -halfLength : i < 4 ? halfLength : 0;
                float r = ProbeGround(data, cellSize, position + right * side + forward * along, above, below);
                into[i] = r;
                if (r > 0) hits++;
            }
            return hits;
        }
    }
}
