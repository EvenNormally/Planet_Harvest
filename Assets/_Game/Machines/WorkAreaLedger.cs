using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Reservations of robot work areas (pure logic, Plan 5.3): no two active orders may share a cell. A reservation
    /// belongs to an owner (the robot object) and lasts while the robot has an order: placing reserves, "finished",
    /// recall and removal release (<see cref="Track"/> follows <c>Reserves</c> of the robots). Reservations are derived
    /// from the robots' state and never saved; after loading the units track them again.
    /// Overlap is decided per cell (a cell belongs to an area by its centre, <see cref="RobotWorkArea.Contains"/>), so
    /// areas of different orientation are compared exactly; bounding spheres, a separating-axis test of the two boxes
    /// and the intersection of their cell bounds keep the cell scan small.
    /// </summary>
    public sealed class WorkAreaLedger
    {
        private struct Entry
        {
            public object Owner;
            public RobotWorkArea Area;
        }

        private readonly List<Entry> entries = new List<Entry>(16);

        public int Count => entries.Count;
        /// <summary>Changes whenever a reservation is added, moved or released.</summary>
        public int Revision { get; private set; }
        /// <summary>Area that blocked the last <see cref="Overlaps(RobotWorkArea, object)"/> call (null if none), for the red overlay.</summary>
        public RobotWorkArea Conflict { get; private set; }
        /// <summary>A cell both areas of the last conflict share (planet-local).</summary>
        public Vector3Int ConflictCell { get; private set; }

        public RobotWorkArea Area(int index) => entries[index].Area;
        public object Owner(int index) => entries[index].Owner;

        private int IndexOf(object owner)
        {
            for (int i = 0; i < entries.Count; i++) if (ReferenceEquals(entries[i].Owner, owner)) return i;
            return -1;
        }

        public bool IsReserved(object owner) => owner != null && IndexOf(owner) >= 0;

        /// <summary>The area an owner reserves, or null.</summary>
        public RobotWorkArea AreaOf(object owner)
        {
            int index = owner == null ? -1 : IndexOf(owner);
            return index < 0 ? null : entries[index].Area;
        }

        /// <summary>Reserves (or moves) the owner's area without an overlap test (restoring saved robots).</summary>
        public void Reserve(object owner, RobotWorkArea area)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (area == null) throw new ArgumentNullException(nameof(area));
            int index = IndexOf(owner);
            if (index >= 0)
            {
                if (ReferenceEquals(entries[index].Area, area)) return;
                entries[index] = new Entry { Owner = owner, Area = area };
            }
            else entries.Add(new Entry { Owner = owner, Area = area });
            Revision++;
        }

        /// <summary>Reserves the area if no other owner's area shares a cell with it; false (nothing changed) otherwise.</summary>
        public bool TryReserve(object owner, RobotWorkArea area)
        {
            if (Overlaps(area, owner)) return false;
            Reserve(owner, area);
            return true;
        }

        /// <summary>Ends the owner's reservation; false if it had none.</summary>
        public bool Release(object owner)
        {
            int index = owner == null ? -1 : IndexOf(owner);
            if (index < 0) return false;
            entries.RemoveAt(index);
            Revision++;
            return true;
        }

        /// <summary>
        /// Follows a robot: reserves <paramref name="area"/> while <paramref name="active"/> (the robot's <c>Reserves</c>),
        /// releases otherwise. Cheap when nothing changed (no allocation).
        /// </summary>
        public void Track(object owner, RobotWorkArea area, bool active)
        {
            if (owner == null) return;
            if (active && area != null) Reserve(owner, area);
            else Release(owner);
        }

        public void Clear()
        {
            if (entries.Count == 0) return;
            entries.Clear();
            Revision++;
        }

        /// <summary>True if any reservation other than <paramref name="ignore"/>'s shares a cell with <paramref name="area"/>.</summary>
        public bool Overlaps(RobotWorkArea area, object ignore = null) => Overlaps(area, ignore, out _, out _);

        /// <summary>
        /// Same as <see cref="Overlaps(RobotWorkArea, object)"/>; <paramref name="taken"/> is the reserved area in the way and
        /// <paramref name="cell"/> a cell both share (also kept in <see cref="Conflict"/> / <see cref="ConflictCell"/>).
        /// </summary>
        public bool Overlaps(RobotWorkArea area, object ignore, out RobotWorkArea taken, out Vector3Int cell)
        {
            taken = null;
            cell = default;
            Conflict = null;
            if (area == null) return false;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (ignore != null && ReferenceEquals(entry.Owner, ignore)) continue;
                if (!Intersect(area, entry.Area, out cell)) continue;
                taken = entry.Area;
                Conflict = taken;
                ConflictCell = cell;
                return true;
            }
            cell = default;
            return false;
        }

        /// <summary>True if two work areas share at least one cell; <paramref name="cell"/> is one of them. No allocation.</summary>
        public static bool Intersect(RobotWorkArea a, RobotWorkArea b, out Vector3Int cell)
        {
            cell = default;
            if (a == null || b == null) return false;
            Vector3 ca = a.BoxCentre, cb = b.BoxCentre, ha = a.HalfExtents, hb = b.HalfExtents;
            float reach = ha.magnitude + hb.magnitude + 1;
            if ((cb - ca).sqrMagnitude > reach * reach) return false;
            if (Separated(ca, ha, a.Right, a.Forward, a.Up, cb, hb, b.Right, b.Forward, b.Up)) return false;
            a.CellBounds(out var minA, out var maxA);
            b.CellBounds(out var minB, out var maxB);
            var min = Vector3Int.Max(minA, minB);
            var max = Vector3Int.Min(maxA, maxB);
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var candidate = new Vector3Int(x, y, z);
                if (!a.Contains(candidate) || !b.Contains(candidate)) continue;
                cell = candidate;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Separating-axis test of two oriented boxes (15 axes) with a small margin: true only if the boxes are certainly
        /// apart, so no cell centre can lie in both.
        /// </summary>
        private static bool Separated(Vector3 ca, Vector3 ha, Vector3 a0, Vector3 a1, Vector3 a2,
            Vector3 cb, Vector3 hb, Vector3 b0, Vector3 b1, Vector3 b2)
        {
            Vector3 t = cb - ca;
            return Apart(t, a0, ha, a0, a1, a2, hb, b0, b1, b2) || Apart(t, a1, ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, a2, ha, a0, a1, a2, hb, b0, b1, b2) || Apart(t, b0, ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, b1, ha, a0, a1, a2, hb, b0, b1, b2) || Apart(t, b2, ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a0, b0), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a0, b1), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a0, b2), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a1, b0), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a1, b1), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a1, b2), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a2, b0), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a2, b1), ha, a0, a1, a2, hb, b0, b1, b2) ||
                Apart(t, Vector3.Cross(a2, b2), ha, a0, a1, a2, hb, b0, b1, b2);
        }

        private static bool Apart(Vector3 t, Vector3 axis, Vector3 ha, Vector3 a0, Vector3 a1, Vector3 a2,
            Vector3 hb, Vector3 b0, Vector3 b1, Vector3 b2)
        {
            float length = axis.sqrMagnitude;
            // Nearly parallel edge pairs give no usable axis; the face axes cover that case.
            if (length < 1e-6f) return false;
            axis /= Mathf.Sqrt(length);
            float ra = ha.x * Mathf.Abs(Vector3.Dot(a0, axis)) + ha.y * Mathf.Abs(Vector3.Dot(a1, axis)) + ha.z * Mathf.Abs(Vector3.Dot(a2, axis));
            float rb = hb.x * Mathf.Abs(Vector3.Dot(b0, axis)) + hb.y * Mathf.Abs(Vector3.Dot(b1, axis)) + hb.z * Mathf.Abs(Vector3.Dot(b2, axis));
            return Mathf.Abs(Vector3.Dot(t, axis)) > ra + rb + .01f;
        }
    }
}
