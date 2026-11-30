using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Pure rules of the sinking platform: when it lowers, how far, and which cells of the narrow anchor pillar the slab
    /// sweeps through on the way (those are removed and delivered straight up the tower, so no mass disappears).
    /// Heights are measured along the platform's up axis relative to its origin (negative = below); the caller samples
    /// the terrain radially, never along world Y.
    /// </summary>
    public static class PlatformLowering
    {
        /// <summary>
        /// True when at least <paramref name="lostShare"/> of the legs stand more than <paramref name="minimumDrop"/>
        /// above the ground they were placed on (the ground under them was mined away). Legs without ground count as lost.
        /// </summary>
        public static bool LegsLostGround(IReadOnlyList<float?> groundNow, IReadOnlyList<float> groundAtRest, float lostShare, float minimumDrop)
        {
            if (groundNow.Count == 0 || groundNow.Count != groundAtRest.Count) return false;
            int lost = 0;
            for (int i = 0; i < groundNow.Count; i++)
                if (groundNow[i] == null || groundAtRest[i] - groundNow[i].Value >= minimumDrop) lost++;
            return lost >= Mathf.CeilToInt(lostShare * groundNow.Count - 1e-4f);
        }

        /// <summary>
        /// How far the platform may sink: until its slab bottom (<paramref name="slabBottom"/> above the origin) rests
        /// just above the highest ground left under the footprint – never into a hill, a ledge or a pillar of rock,
        /// never below <paramref name="maximumDrop"/> (core margin). Samples without ground are holes and ignored; with
        /// no ground at all the platform may sink to the limit.
        /// </summary>
        public static float TargetDrop(IReadOnlyList<float?> footprintGround, float slabBottom, float maximumDrop, float clearance = .05f)
        {
            float highest = float.NegativeInfinity;
            foreach (var ground in footprintGround) if (ground != null) highest = Mathf.Max(highest, ground.Value);
            if (float.IsNegativeInfinity(highest)) return Mathf.Max(0, maximumDrop);
            return Mathf.Clamp(slabBottom - clearance - highest, 0, Mathf.Max(0, maximumDrop));
        }

        /// <summary>
        /// Cells of the anchor pillar (cylinder <paramref name="radius"/> around the platform axis) that the slab sweeps
        /// when the origin moves from <paramref name="fromHeight"/> down to <paramref name="toHeight"/> (both measured as
        /// the slab bottom along the axis, platform frame). <paramref name="platformToPlanet"/> maps platform-local points
        /// at the old pose to planet-local metres; <paramref name="solid"/> tells which cells still exist.
        /// </summary>
        public static void SweptAnchorCells(Matrix4x4 platformToPlanet, float radius, float fromHeight, float toHeight,
            Func<Vector3Int, bool> solid, List<Vector3Int> into)
        {
            into.Clear();
            if (fromHeight <= toHeight) return;
            Matrix4x4 planetToPlatform = platformToPlanet.inverse;
            // Bounding box of the swept cylinder in planet cells.
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = platformToPlanet.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? -radius : radius,
                    (i & 2) == 0 ? toHeight : fromHeight, (i & 4) == 0 ? -radius : radius));
            Vector3 min = corners[0], max = corners[0];
            foreach (var c in corners) { min = Vector3.Min(min, c); max = Vector3.Max(max, c); }
            Vector3Int a = Vector3Int.FloorToInt(min) - Vector3Int.one, b = Vector3Int.CeilToInt(max);
            for (int x = a.x; x <= b.x; x++)
            for (int y = a.y; y <= b.y; y++)
            for (int z = a.z; z <= b.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                Vector3 local = planetToPlatform.MultiplyPoint3x4((Vector3)cell + Vector3.one * .5f);
                if (local.y > fromHeight || local.y < toHeight) continue;
                if (local.x * local.x + local.z * local.z > radius * radius) continue;
                if (solid(cell)) into.Add(cell);
            }
        }
    }
}
