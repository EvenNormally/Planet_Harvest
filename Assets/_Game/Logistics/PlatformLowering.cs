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
    /// <summary>Answer of the lowering button (ENTSCHEIDUNGEN.md #255).</summary>
    public enum LowerCheck : byte
    {
        /// <summary>Everything under the deck, the balcony and both ramps is mined deep enough: the button lowers.</summary>
        Ready,
        /// <summary>Rock under the deck or the balcony stops the slab.</summary>
        Rock,
        /// <summary>The deck is free, but rock under a ramp (the stairs) is still higher.</summary>
        StairsRock,
        /// <summary>The platform already rests on the planet heart.</summary>
        OnHeart,
        /// <summary>The platform is warning or sinking right now.</summary>
        Busy,
    }

    public static class PlatformLowering
    {
        /// <summary>Half width of the bridge corridor that has to be mined with the platform (model: bridge 6 m wide).</summary>
        public const float StairsHalfWidth = 3f;

        /// <summary>
        /// #255: the platform never sinks by itself. The button lowers it only when the ground under the deck and the
        /// balcony (<paramref name="deckDrop"/>) and under both ramps (<paramref name="stairsDrop"/>) is mined at least
        /// a whole step deep (or down to the heart); the slab then sinks onto the highest rock left under all of it.
        /// </summary>
        public static LowerCheck Check(float deckDrop, float stairsDrop, float remaining, float minimumDrop)
        {
            if (remaining <= HeartTolerance) return LowerCheck.OnHeart;
            if (WorthSinking(Mathf.Min(deckDrop, stairsDrop), remaining, minimumDrop)) return LowerCheck.Ready;
            return stairsDrop < deckDrop ? LowerCheck.StairsRock : LowerCheck.Rock;
        }

        /// <summary>
        /// True for a platform-local point inside the corridor of a ramp turned by <paramref name="yaw"/> degrees: within
        /// <see cref="StairsHalfWidth"/> of its axis, from <paramref name="from"/> to <paramref name="to"/> m out from the
        /// tower axis. Height is not checked here.
        /// </summary>
        public static bool InStairs(Vector3 local, float yaw, float from, float to, float margin = 0)
        {
            Vector3 frame = Quaternion.Euler(0, -yaw, 0) * local;
            return Mathf.Abs(frame.x) <= StairsHalfWidth + margin && frame.z >= from - margin && frame.z <= to + margin;
        }

        /// <summary>The slab ends this far above the ideal heart sphere (m).</summary>
        public const float HeartClearance = .05f;
        /// <summary>
        /// The platform counts as resting on the heart within this distance (m): the voxel surface of the heart may stand
        /// a few decimetres above the ideal sphere.
        /// </summary>
        public const float HeartTolerance = .6f;
        /// <summary>Smallest sink of the final approach (m).</summary>
        public const float FinalStep = .1f;

        /// <summary>
        /// How far an origin that landed <paramref name="landingRadius"/> m from the planet centre may sink until the slab
        /// bottom (<paramref name="slabBottom"/> above the origin) rests on the heart.
        /// </summary>
        public static float DropToHeart(float landingRadius, float heartRadius, float slabBottom) =>
            Mathf.Max(0, landingRadius + slabBottom - heartRadius - HeartClearance);

        /// <summary>
        /// Is a possible sink worth the alarm? At least the minimum drop, or anything that ends on the heart.
        /// </summary>
        public static bool WorthSinking(float drop, float remaining, float minimumDrop) =>
            drop >= minimumDrop || drop >= FinalStep && remaining > HeartTolerance && remaining - drop <= HeartTolerance;

        /// <summary>
        /// How far the platform may sink: until its slab bottom (<paramref name="slabBottom"/> above the origin) rests
        /// just above the highest ground left under the footprint – never into a hill, a ledge or a pillar of rock,
        /// never below <paramref name="maximumDrop"/> (planet heart). Samples without ground are holes and ignored; with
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
            /// <summary>
        /// B-09: does the sinking slab reach a body? <paramref name="local"/> is the body's base point in platform space
        /// (feet of a player, track bottom of a vehicle), <paramref name="height"/> its height above that point and
        /// <paramref name="halfWidth"/> its half footprint. True if it stands inside the slab footprint, not on the deck,
        /// and its top lies within 0.3 m of the slab underside or above it.
        /// </summary>
        public static bool UnderSlab(Vector3 local, float height, float halfWidth, float slabBottom, float radius)
        {
            float flat = new Vector2(local.x, local.z).magnitude;
            if (flat > radius + halfWidth - .2f) return false;
            return local.y <= slabBottom + .2f && local.y + height >= slabBottom - .3f;
        }

        /// <summary>
        /// B-09: where a body caught under the slab goes: onto the deck straight above it, outside the tower foot (and
        /// inside the rim) by its half footprint. Base point in platform space, <paramref name="lift"/> above the deck.
        /// </summary>
        public static Vector3 DeckSpot(Vector3 local, float halfWidth, float deckHeight, float towerFoot, float radius, float lift)
        {
            var flat = new Vector2(local.x, local.z);
            float distance = flat.magnitude;
            var direction = distance > .01f ? flat / distance : Vector2.up;
            float inner = towerFoot + halfWidth + .8f, outer = Mathf.Max(inner, radius - halfWidth - .3f);
            float r = Mathf.Clamp(distance, inner, outer);
            return new Vector3(direction.x * r, deckHeight + lift, direction.y * r);
        }

        /// <summary>
        /// A heading along the ground for a body with up axis <paramref name="up"/>: the preferred direction projected onto
        /// the ground plane, otherwise the fallback projected, otherwise any axis that is not parallel to up (B-20 b:
        /// never a zero vector, also where up is world x).
        /// </summary>
        public static Vector3 SafeHeading(Vector3 up, Vector3 preferred, Vector3 fallback)
        {
            up = up.sqrMagnitude > 1e-8f ? up.normalized : Vector3.up;
            Vector3 heading = Vector3.ProjectOnPlane(preferred, up);
            if (heading.sqrMagnitude > 1e-6f) return heading.normalized;
            heading = Vector3.ProjectOnPlane(fallback, up);
            if (heading.sqrMagnitude > 1e-6f) return heading.normalized;
            Vector3 axis = Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward;
            return Vector3.Cross(up, axis).normalized;
        }
    }
}
