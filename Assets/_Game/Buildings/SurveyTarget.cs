using System;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>The deposit cell the player marked from a survey find (compass marker). Default = no target.</summary>
    public readonly struct SurveyTarget
    {
        /// <summary>Rising id per <see cref="SurveyTargets.Set"/>; kept while the target follows its deposit.</summary>
        public readonly int Id;
        public readonly MaterialId Material;
        /// <summary>Planet-local cell (its centre is cell + 0.5).</summary>
        public readonly Vector3Int Cell;

        public SurveyTarget(int id, MaterialId material, Vector3Int cell)
        {
            Id = id;
            Material = material;
            Cell = cell;
        }

        public bool Valid => Id > 0 && Material != MaterialId.None;

        /// <summary>Planet-local centre of the cell for a cell size of 1 m (scale it for other sizes).</summary>
        public Vector3 Centre => new Vector3(Cell.x + .5f, Cell.y + .5f, Cell.z + .5f);

        public override string ToString() => Valid ? $"target {Id} {Material} at {Cell}" : "no target";
    }

    /// <summary>
    /// Next cell of a deposit after <paramref name="mined"/> was mined: true with <paramref name="next"/> = another cell
    /// of <paramref name="material"/> connected to it (scene: a small neighbourhood search like <c>ResidueSearch</c>),
    /// false when the deposit is exhausted. Cache the delegate instance; do not build a closure per call.
    /// </summary>
    public delegate bool DepositStep(MaterialId material, Vector3Int mined, out Vector3Int next);

    /// <summary>
    /// The one marked survey target of a player (pure). <see cref="OnCellMined"/> follows the deposit: when the marked
    /// cell is mined, the target moves to the next cell of the same deposit and keeps its id (the marker does not blink),
    /// or clears when nothing of it is left. <see cref="Revision"/> changes with every change (display, network).
    /// </summary>
    public sealed class SurveyTargets
    {
        private int nextId = 1;

        public SurveyTarget Current { get; private set; }
        public int Revision { get; private set; }

        /// <summary>Marks a new target with a new rising id (<see cref="MaterialId.None"/> clears instead).</summary>
        public SurveyTarget Set(MaterialId material, Vector3Int cell)
        {
            if (material == MaterialId.None)
            {
                Clear();
                return Current;
            }
            Current = new SurveyTarget(nextId++, material, cell);
            Revision++;
            return Current;
        }

        /// <summary>Removes the target (no change when there is none).</summary>
        public void Clear()
        {
            if (!Current.Valid) return;
            Current = default;
            Revision++;
        }

        /// <summary>
        /// Call for every mined cell (or only for the target's cell). Nothing happens for other cells or when
        /// <paramref name="materialAt"/> still reports the target material there. Otherwise the target moves to the cell
        /// <paramref name="nextOfDeposit"/> names (it must still hold the material) keeping its id, or clears. True if
        /// anything changed.
        /// </summary>
        public bool OnCellMined(Vector3Int cell, Func<Vector3Int, MaterialId> materialAt, DepositStep nextOfDeposit)
        {
            if (!Hit(cell, materialAt)) return false;
            bool found = false;
            Vector3Int next = default;
            if (nextOfDeposit != null) found = nextOfDeposit(Current.Material, cell, out next);
            return Follow(found, next, materialAt);
        }

        /// <summary>Same as the <see cref="DepositStep"/> overload with the value-tuple shape of the plan.</summary>
        public bool OnCellMined(Vector3Int cell, Func<Vector3Int, MaterialId> materialAt,
            Func<MaterialId, Vector3Int, (bool found, Vector3Int cell)> nextOfDeposit)
        {
            if (!Hit(cell, materialAt)) return false;
            var result = nextOfDeposit != null ? nextOfDeposit(Current.Material, cell) : default;
            return Follow(result.found, result.cell, materialAt);
        }

        private bool Hit(Vector3Int cell, Func<Vector3Int, MaterialId> materialAt)
        {
            var current = Current;
            if (!current.Valid || cell != current.Cell) return false;
            return materialAt == null || materialAt(cell) != current.Material;
        }

        private bool Follow(bool found, Vector3Int next, Func<Vector3Int, MaterialId> materialAt)
        {
            var current = Current;
            if (found && next != current.Cell && (materialAt == null || materialAt(next) == current.Material))
                Current = new SurveyTarget(current.Id, current.Material, next);
            else
                Current = default;
            Revision++;
            return true;
        }
    }

    /// <summary>
    /// Compass strip maths of the HUD (<c>EarthHud.UpdateCompass</c>): headings and bearings on the sphere, measured in
    /// the local horizon around <c>up</c> from north (the planet axis projected into the horizon), clockwise seen from
    /// above (<see cref="Vector3.SignedAngle"/>), and the strip offset <c>DeltaAngle(heading, bearing) / 90 × halfWidth</c>.
    /// Frame-free: pass every vector in the same space (world or planet-local). Degenerate projections never give NaN.
    /// </summary>
    public static class CompassMath
    {
        /// <summary>Squared length below which a projected unit direction counts as vertical (HUD value).</summary>
        public const float MinProjection = 1e-4f;

        /// <summary>
        /// North in the horizon of <paramref name="up"/>: <paramref name="axis"/> (planet up) projected, or
        /// <paramref name="fallbackAxis"/> (planet forward) at the poles – exactly like the HUD.
        /// </summary>
        public static Vector3 North(Vector3 up, Vector3 axis, Vector3 fallbackAxis)
        {
            Vector3 north = Vector3.ProjectOnPlane(axis, up);
            if (north.sqrMagnitude < MinProjection) north = Vector3.ProjectOnPlane(fallbackAxis, up);
            return north;
        }

        /// <summary>Heading of <paramref name="facing"/> in degrees (−180..180, 0 = north, 90 = east); 0 when undefined.</summary>
        public static float Heading(Vector3 up, Vector3 north, Vector3 facing) =>
            TryHeading(up, north, facing, out float heading) ? heading : 0;

        /// <summary>False when north or the facing has no horizontal part (looking straight up or down).</summary>
        public static bool TryHeading(Vector3 up, Vector3 north, Vector3 facing, out float heading)
        {
            heading = 0;
            Vector3 n = Vector3.ProjectOnPlane(north, up);
            Vector3 f = Vector3.ProjectOnPlane(facing.normalized, up);
            if (!(n.sqrMagnitude >= MinProjection * MinProjection) || !(f.sqrMagnitude >= MinProjection)) return false;
            heading = Vector3.SignedAngle(n, f, up);
            if (float.IsNaN(heading)) heading = 0;
            return true;
        }

        /// <summary>Bearing from <paramref name="from"/> to <paramref name="to"/> in degrees; 0 when the target is straight above or below.</summary>
        public static float Bearing(Vector3 up, Vector3 north, Vector3 from, Vector3 to) =>
            TryBearing(up, north, from, to, out float bearing) ? bearing : 0;

        /// <summary>False when the target lies (almost) on the vertical through <paramref name="from"/> or north is undefined.</summary>
        public static bool TryBearing(Vector3 up, Vector3 north, Vector3 from, Vector3 to, out float bearing)
        {
            Vector3 offset = to - from;
            float length = offset.magnitude;
            if (!(length > 1e-5f))
            {
                bearing = 0;
                return false;
            }
            return TryHeading(up, north, offset / length, out bearing);
        }

        /// <summary>
        /// Offset on the strip (pixels or any unit of <paramref name="halfWidth"/>; + = right) of a bearing seen with a
        /// heading, clamped to ±(<paramref name="halfWidth"/> − <paramref name="margin"/>); <paramref name="clamped"/> is
        /// set when it lay outside (the marker sits at the edge of the shorter turn; exactly behind counts as right).
        /// </summary>
        public static float Offset(float heading, float bearing, float halfWidth, float margin, out bool clamped)
        {
            clamped = false;
            float offset = Mathf.DeltaAngle(heading, bearing) / 90f * halfWidth;
            if (float.IsNaN(offset)) return 0;
            float limit = Mathf.Max(0, halfWidth - margin);
            if (offset > limit)
            {
                clamped = true;
                return limit;
            }
            if (offset < -limit)
            {
                clamped = true;
                return -limit;
            }
            return offset;
        }

        /// <summary>
        /// How far <paramref name="target"/> lies below <paramref name="surfacePoint"/> along the radius (metres; negative
        /// = above), measured from the planet centre.
        /// </summary>
        public static float Depth(Vector3 planetCentre, Vector3 surfacePoint, Vector3 target) =>
            (surfacePoint - planetCentre).magnitude - (target - planetCentre).magnitude;
    }
}
