using System;
using System.Collections.Generic;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Zones of the active robots (pure logic): no two orders may share a cell. A reservation belongs to an owner (the robot
    /// object) and lasts while the robot has an order: placing reserves, "finished", recall and removal release
    /// (<see cref="Track"/> follows <c>Reserves</c> of the robots). Reservations are derived from the robots' state and never
    /// saved. Zones are addresses of one <see cref="ZoneGrid"/>, so an overlap is a comparison of whole numbers.
    /// </summary>
    public sealed class ZoneLedger
    {
        private struct Entry
        {
            public object Owner;
            public RobotZone Zone;
        }

        private readonly List<Entry> entries = new List<Entry>(16);

        public int Count => entries.Count;
        /// <summary>Changes whenever a reservation is added, moved or released.</summary>
        public int Revision { get; private set; }

        public RobotZone Zone(int index) => entries[index].Zone;
        public object Owner(int index) => entries[index].Owner;

        private int IndexOf(object owner)
        {
            for (int i = 0; i < entries.Count; i++) if (ReferenceEquals(entries[i].Owner, owner)) return i;
            return -1;
        }

        public bool IsReserved(object owner) => owner != null && IndexOf(owner) >= 0;

        /// <summary>The zone an owner reserves; no zone (<see cref="RobotZone.Valid"/> false) without a reservation.</summary>
        public RobotZone ZoneOf(object owner)
        {
            int index = owner == null ? -1 : IndexOf(owner);
            return index < 0 ? default : entries[index].Zone;
        }

        /// <summary>Reserves (or moves) the owner's zone without an overlap test (restoring saved robots).</summary>
        public void Reserve(object owner, in RobotZone zone)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (!zone.Valid) throw new ArgumentException("No zone.", nameof(zone));
            int index = IndexOf(owner);
            if (index >= 0)
            {
                if (entries[index].Zone == zone) return;
                entries[index] = new Entry { Owner = owner, Zone = zone };
            }
            else entries.Add(new Entry { Owner = owner, Zone = zone });
            Revision++;
        }

        /// <summary>Reserves the zone if no other owner's zone shares a cell with it; false (nothing changed) otherwise.</summary>
        public bool TryReserve(object owner, in RobotZone zone)
        {
            if (Taken(in zone, owner)) return false;
            Reserve(owner, in zone);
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

        /// <summary>Follows a robot: reserves its zone while <paramref name="active"/>, releases otherwise. No allocation.</summary>
        public void Track(object owner, in RobotZone zone, bool active)
        {
            if (owner == null) return;
            if (active && zone.Valid) Reserve(owner, in zone);
            else Release(owner);
        }

        public void Clear()
        {
            if (entries.Count == 0) return;
            entries.Clear();
            Revision++;
        }

        /// <summary>True if a zone of another owner than <paramref name="ignore"/> shares a cell with <paramref name="zone"/>.</summary>
        public bool Taken(in RobotZone zone, object ignore = null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (ignore != null && ReferenceEquals(entry.Owner, ignore)) continue;
                if (entry.Zone.Overlaps(in zone)) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether <paramref name="owner"/> may continue in <paramref name="below"/>, the wider zone under its own: nobody
        /// else works in it, and no robot above it is still on its way down there. So of up to four robots that share the zone
        /// below, the last one goes on; a stopped one and one that ends above the border do not hold the others up.
        /// </summary>
        public bool MayDescend(object owner, in RobotZone below)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (ReferenceEquals(entry.Owner, owner) || entry.Zone.Band < below.Band) continue;
                if (!entry.Zone.SharesColumn(in below)) continue;
                if (entry.Zone.Band > below.Band && entry.Owner is MiningRobot robot && !robot.DigsInto(below.Band)) continue;
                return false;
            }
            return true;
        }
    }
}
