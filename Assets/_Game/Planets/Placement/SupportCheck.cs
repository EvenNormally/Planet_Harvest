using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>Support of a placed object after terrain loss (plan §8).</summary>
    public enum SupportState : byte
    {
        /// <summary>At least 75 % of the baseline points still have ground: normal operation.</summary>
        Carries,
        /// <summary>40–75 %: still working, amber lamp, HUD hint.</summary>
        Endangered,
        /// <summary>Below 40 % or no ground under the centre: paused.</summary>
        Lost
    }

    /// <summary>
    /// Support check of a placed footprint (pure, no allocation once warmed up, any <see cref="IPlacementGround"/>).
    /// <para>Probe points are the footprint's <see cref="PlacementFootprint.SamplePoints"/> (which include the
    /// centre), thinned evenly to at most <see cref="MaxPoints"/>, with the centre always last. A point has ground when
    /// a ray along −up of the pose, starting <see cref="ProbeLift"/> above the foot, hits terrain no deeper than the
    /// footprint's allowed foundation height plus <see cref="ExtraReach"/> below the foot.</para>
    /// <para>The baseline (bit i = point i had ground when the object was built) is the reference, so a fresh building
    /// on a slope has 100 %. It must be stored with the object: the ground at build time cannot be recomputed later.
    /// The bit order depends only on the footprint values.</para>
    /// </summary>
    public static class SupportCheck
    {
        public const int MaxPoints = 64;
        public const float CarryShare = .75f, EndangeredShare = .40f;
        /// <summary>Ray start above the foot: above the sunk-in highest contact and above the 1 m voxel staircase.</summary>
        public const float ProbeLift = 1.5f;
        /// <summary>Extra depth below the allowed foundation height (covers voxel versus mesh surface).</summary>
        public const float ExtraReach = .6f;

        [ThreadStatic] private static List<Vector2> raw, probe;

        /// <summary>
        /// Fills <paramref name="points"/> (cleared first) with the probe points in bit order and returns the index of
        /// the centre (always the last point).
        /// </summary>
        public static int Points(PlacementFootprint footprint, List<Vector2> points)
        {
            if (footprint == null) throw new ArgumentNullException(nameof(footprint));
            raw ??= new List<Vector2>(256);
            footprint.SamplePoints(raw);
            points.Clear();
            int others = 0;
            for (int i = 0; i < raw.Count; i++)
                if (!IsCentre(raw[i])) others++;
            const int budget = MaxPoints - 1;
            if (others <= budget)
            {
                for (int i = 0; i < raw.Count; i++)
                    if (!IsCentre(raw[i])) points.Add(raw[i]);
            }
            else
            {
                // Even thinning by index: the k-th kept point is the floor(k * others / budget)-th non-centre point.
                int k = 0, next = 0, index = 0;
                for (int i = 0; i < raw.Count && k < budget; i++)
                {
                    if (IsCentre(raw[i])) continue;
                    if (index == next)
                    {
                        points.Add(raw[i]);
                        k++;
                        next = (int)((long)k * others / budget);
                    }
                    index++;
                }
            }
            points.Add(Vector2.zero);
            return points.Count - 1;
        }

        /// <summary>Bit mask of the probe points that have ground now (call when the object is built).</summary>
        public static ulong Baseline(PlacementFootprint footprint, Pose pose, IPlacementGround ground)
        {
            var points = Scratch();
            Points(footprint, points);
            Vector3 up = pose.rotation * Vector3.up;
            float reach = Reach(footprint);
            ulong mask = 0;
            for (int i = 0; i < points.Count; i++)
                if (Grounded(ground, pose, up, points[i], reach)) mask |= 1UL << i;
            return mask;
        }

        /// <summary>
        /// Share (0..1) of the baseline points that still have ground, and whether the centre still has it. The centre
        /// rule only applies if the centre had ground in the baseline; an empty baseline (object placed in the air)
        /// counts as fully supported.
        /// </summary>
        public static float Share(PlacementFootprint footprint, Pose pose, IPlacementGround ground, ulong baseline,
            out bool centreSupported)
        {
            centreSupported = true;
            if (baseline == 0) return 1;
            var points = Scratch();
            int centre = Points(footprint, points);
            Vector3 up = pose.rotation * Vector3.up;
            float reach = Reach(footprint);
            int total = 0, held = 0;
            for (int i = 0; i < points.Count; i++)
            {
                if ((baseline & (1UL << i)) == 0) continue;
                total++;
                bool grounded = Grounded(ground, pose, up, points[i], reach);
                if (grounded) held++;
                if (i == centre) centreSupported = grounded;
            }
            return total == 0 ? 1 : (float)held / total;
        }

        /// <summary>Carries (≥ 75 %), Endangered (≥ 40 %), Lost (below, or no ground under the centre).</summary>
        public static SupportState Classify(float share, bool centreSupported)
        {
            if (!centreSupported || !(share >= EndangeredShare)) return SupportState.Lost;
            return share >= CarryShare ? SupportState.Carries : SupportState.Endangered;
        }

        /// <summary><see cref="Share"/> and <see cref="Classify"/> in one call.</summary>
        public static SupportState Check(PlacementFootprint footprint, Pose pose, IPlacementGround ground, ulong baseline,
            out float share)
        {
            share = Share(footprint, pose, ground, baseline, out bool centre);
            return Classify(share, centre);
        }

        /// <summary>Ray length below the probe start: lift + allowed foundation height + extra reach.</summary>
        public static float Reach(PlacementFootprint footprint) => ProbeLift + Mathf.Max(0, footprint.MaxFoundation) + ExtraReach;

        private static bool Grounded(IPlacementGround ground, Pose pose, Vector3 up, Vector2 point, float reach)
        {
            Vector3 origin = pose.position + pose.rotation * new Vector3(point.x, ProbeLift, point.y);
            return ground.Cast(origin, -up, reach, out _, out _);
        }

        private static bool IsCentre(Vector2 point) => point.x == 0 && point.y == 0;

        private static List<Vector2> Scratch() => probe ??= new List<Vector2>(MaxPoints);
    }
}
