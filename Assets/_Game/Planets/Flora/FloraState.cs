using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// Stable name of one plant: its sector on the planet and its slot in that sector. Both follow from the world alone
    /// (<see cref="FloraField"/>), so save game, host and guest mean the same plant by the same id.
    /// </summary>
    public readonly struct PlantId : IEquatable<PlantId>
    {
        public readonly int Sector;
        public readonly ushort Index;

        public PlantId(int sector, int index)
        {
            Sector = sector;
            Index = (ushort)index;
        }

        public bool Equals(PlantId other) => Sector == other.Sector && Index == other.Index;
        public override bool Equals(object other) => other is PlantId id && Equals(id);
        public override int GetHashCode() => unchecked(Sector * 397 ^ Index);
        public override string ToString() => Sector + "/" + Index;
        public static bool operator ==(PlantId a, PlantId b) => a.Equals(b);
        public static bool operator !=(PlantId a, PlantId b) => !a.Equals(b);
    }

    /// <summary>One plant as the rules and the renderer see it (planet-local metres).</summary>
    public struct PlantInfo
    {
        public PlantId Id;
        /// <summary>A <see cref="FloraSpecies"/> value.</summary>
        public int Species;
        /// <summary>Foot of the plant on the ground (planet local).</summary>
        public Vector3 Position;
        /// <summary>Growth direction (planet local, unit): the planet radial with a slight lean.</summary>
        public Vector3 Up;
        public float Scale, Radius, Height;
        /// <summary>Biomass in cubic metres.</summary>
        public float Yield;
        /// <summary>Seconds of cutting with tool speed 1.</summary>
        public float Toughness;
        /// <summary>The plant stands in the way of bodies (trunk, thicket, fallen log).</summary>
        public bool Blocks;
        /// <summary>
        /// Bodies bump into this plant (<see cref="FloraShape.Solid"/>): everything that blocks, and big undergrowth off the
        /// trail and the named places. Follows from the other fields and the map; it never decides what grows.
        /// </summary>
        public bool Solid;
        /// <summary>Mesh variant 0..<see cref="FloraField.Variants"/> - 1 and turn round the growth direction (degrees).</summary>
        public byte Variant;
        public float Yaw;
    }

    /// <summary>Felled plants in a save game or a join snapshot: one base64 bitset per touched sector.</summary>
    [Serializable]
    public sealed class FloraSnapshot
    {
        public int[] sectors;
        public string[] removed;
        /// <summary>Sum of the biomass harvested from plants (m3); written and read by the caller for the material balance.</summary>
        public float biomass;
    }

    /// <summary>Which plants are gone (pure). Everything that is not listed here stands wherever its ground is solid.</summary>
    public sealed class FloraState
    {
        /// <summary>Bytes of one sector's bitset.</summary>
        public const int MaskBytes = (FloraField.SlotsPerSector + 7) / 8;

        private readonly Dictionary<int, byte[]> gone = new Dictionary<int, byte[]>();

        /// <summary>Grows with every change; unchanged revision = nothing to send.</summary>
        public int Revision { get; private set; }
        /// <summary>Number of removed plants.</summary>
        public int RemovedCount { get; private set; }
        /// <summary>Biomass harvested from plants so far (m3). Kept by the caller that books the yield.</summary>
        public float Biomass { get; set; }

        /// <summary>One plant was removed.</summary>
        public event Action<PlantId> Removed;
        /// <summary>The whole set was replaced (<see cref="Restore"/>).</summary>
        public event Action Restored;

        private static bool Valid(PlantId id) => id.Sector >= 0 && id.Index < FloraField.SlotsPerSector;

        public bool IsRemoved(PlantId id) =>
            Valid(id) && gone.TryGetValue(id.Sector, out var mask) && (mask[id.Index >> 3] & (1 << (id.Index & 7))) != 0;

        /// <summary>Removes a plant for good; false if it is already gone or the id is impossible.</summary>
        public bool Remove(PlantId id)
        {
            if (!Valid(id)) return false;
            if (!gone.TryGetValue(id.Sector, out var mask)) gone.Add(id.Sector, mask = new byte[MaskBytes]);
            int bit = 1 << (id.Index & 7);
            if ((mask[id.Index >> 3] & bit) != 0) return false;
            mask[id.Index >> 3] |= (byte)bit;
            RemovedCount++;
            Revision++;
            Removed?.Invoke(id);
            return true;
        }

        public FloraSnapshot Capture()
        {
            var snapshot = new FloraSnapshot { sectors = new int[gone.Count], removed = new string[gone.Count], biomass = Biomass };
            gone.Keys.CopyTo(snapshot.sectors, 0);
            // Sorted, so that the same state always writes the same file.
            Array.Sort(snapshot.sectors);
            for (int i = 0; i < snapshot.sectors.Length; i++)
                snapshot.removed[i] = Convert.ToBase64String(gone[snapshot.sectors[i]]);
            return snapshot;
        }

        /// <summary>Replaces the state; null or damaged entries count as "nothing removed there".</summary>
        public void Restore(FloraSnapshot snapshot)
        {
            gone.Clear();
            RemovedCount = 0;
            Biomass = snapshot != null ? Mathf.Max(0, snapshot.biomass) : 0;
            int count = snapshot?.sectors == null || snapshot.removed == null ? 0
                : Mathf.Min(snapshot.sectors.Length, snapshot.removed.Length);
            for (int i = 0; i < count; i++)
            {
                if (snapshot.sectors[i] < 0 || !TryDecode(snapshot.removed[i], out var mask)) continue;
                gone[snapshot.sectors[i]] = mask;
            }
            foreach (var mask in gone.Values)
                foreach (byte value in mask)
                    for (int bits = value; bits != 0; bits &= bits - 1) RemovedCount++;
            Revision++;
            Restored?.Invoke();
        }

        /// <summary>True if every entry of a snapshot is well formed (save validation).</summary>
        public static bool IsValid(FloraSnapshot snapshot)
        {
            if (snapshot == null) return true;
            int sectors = snapshot.sectors?.Length ?? 0;
            if (sectors != (snapshot.removed?.Length ?? 0) || float.IsNaN(snapshot.biomass) || float.IsInfinity(snapshot.biomass)
                || snapshot.biomass < 0) return false;
            for (int i = 0; i < sectors; i++)
            {
                if (snapshot.sectors[i] < 0 || (i > 0 && snapshot.sectors[i] <= snapshot.sectors[i - 1])) return false;
                if (!TryDecode(snapshot.removed[i], out _)) return false;
            }
            return true;
        }

        private static bool TryDecode(string text, out byte[] mask)
        {
            mask = null;
            if (string.IsNullOrEmpty(text)) return false;
            try { mask = Convert.FromBase64String(text); }
            catch (FormatException) { return false; }
            return mask.Length == MaskBytes;
        }
    }
}
