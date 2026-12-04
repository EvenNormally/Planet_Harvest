using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>One salvage capsule in a save: stable id, planet-local position and content per material.</summary>
    [Serializable]
    public sealed class SalvageCapsuleSnapshot
    {
        public int id;
        /// <summary>Planet-local position (save and network convention).</summary>
        public Vector3 position;
        /// <summary>Content indexed by <see cref="MaterialId"/> in cm³ units of <see cref="HarvestInventory"/>.</summary>
        public long[] content;
    }

    /// <summary>All salvage capsules of a world; null or empty = none.</summary>
    [Serializable]
    public sealed class SalvageCapsulesSnapshot
    {
        /// <summary>Id the next new capsule gets (ids grow and are never reused).</summary>
        public int nextId;
        public SalvageCapsuleSnapshot[] capsules;
    }

    /// <summary>
    /// Salvage capsules (Plan 3.4, pure logic without scene objects or display): stationary containers that hold
    /// material whose container lost its place (dismantled building, robot or mast whose load did not fit the backpack).
    /// They float where they were dropped and need no ground. Material only moves between a <see cref="HarvestInventory"/>
    /// and a capsule as a whole booking per material, so every cubic metre stays booked exactly once; the capsules are a
    /// line of their own in the material balance (<see cref="Holding(SalvageCapsulesSnapshot, MaterialId)"/>).
    /// Ids are stable and ascending. The host owns the list; a guest shows the replicated state.
    /// </summary>
    public sealed class SalvageCapsules
    {
        /// <summary>Most capsules on a planet (save validation; a drop beyond it is refused and the material stays).</summary>
        public const int Limit = 256;
        /// <summary>A drop within this distance (m) of a capsule goes into that capsule instead of a new one.</summary>
        public const float MergeRadius = 1;
        /// <summary>Largest total content of one capsule (sanity limit of the validation; far above any planet).</summary>
        public const long MaxContent = long.MaxValue / 4;

        private sealed class Capsule
        {
            public int Id;
            public Vector3 Position;
            public readonly long[] Content = new long[HarvestInventory.MaterialSlots];
            public long Amount;
        }

        private readonly List<Capsule> capsules = new List<Capsule>();
        private int nextId = 1;

        /// <summary>Changes whenever a capsule is added, changed or removed (network, display).</summary>
        public int Revision { get; private set; }
        public int Count => capsules.Count;
        public int Id(int index) => capsules[index].Id;
        /// <summary>Planet-local position of the capsule at <paramref name="index"/>.</summary>
        public Vector3 Position(int index) => capsules[index].Position;
        public long Amount(int index) => capsules[index].Amount;
        public long AmountOf(int index, MaterialId material) =>
            HarvestInventory.IsResource(material) ? capsules[index].Content[(int)material] : 0;

        /// <summary>Index of the capsule with this id, or -1.</summary>
        public int IndexOf(int id)
        {
            for (int i = 0; i < capsules.Count; i++) if (capsules[i].Id == id) return i;
            return -1;
        }

        /// <summary>Material held by all capsules (live counterpart of the balance line).</summary>
        public long Holding(MaterialId material)
        {
            if (!HarvestInventory.IsResource(material)) return 0;
            long total = 0;
            foreach (var capsule in capsules) total += capsule.Content[(int)material];
            return total;
        }

        /// <summary>
        /// Whether a drop at this planet-local position would be accepted (a capsule to merge into, or room for a new
        /// one). Check it before emptying a container whose remainder must go into a capsule.
        /// </summary>
        public bool CanDrop(Vector3 position) => Finite(position) && (capsules.Count < Limit || Nearest(position, MergeRadius) >= 0);

        /// <summary>
        /// Moves the whole content of <paramref name="source"/> into a capsule at the planet-local
        /// <paramref name="position"/>: into the nearest capsule within <see cref="MergeRadius"/>, else into a new one.
        /// Returns the capsule id, or -1 when nothing was moved (empty or busy source, invalid position, or
        /// <see cref="Limit"/> reached without a capsule to merge into; the material then stays in the source).
        /// </summary>
        public int Drop(Vector3 position, HarvestInventory source)
        {
            if (source == null || source.Amount == 0 || source.InTransit || !Finite(position)) return -1;
            int index = Nearest(position, MergeRadius);
            Capsule target;
            if (index >= 0) target = capsules[index];
            else
            {
                if (capsules.Count >= Limit) return -1;
                target = new Capsule { Id = nextId++, Position = position };
                capsules.Add(target);
            }
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = source.AmountOf((MaterialId)m);
                if (amount <= 0) continue;
                target.Content[m] += amount;
                target.Amount += amount;
            }
            // The whole content changed its container in one step: emptying the source completes the booking.
            source.Empty();
            Revision++;
            return target.Id;
        }

        /// <summary>
        /// Moves as much of capsule <paramref name="id"/> as fits into <paramref name="target"/> (material by material,
        /// partial amounts allowed) and removes the capsule once it is empty. Returns the moved volume.
        /// </summary>
        public long Take(int id, HarvestInventory target)
        {
            int index = IndexOf(id);
            if (index < 0 || target == null || target.InTransit) return 0;
            var capsule = capsules[index];
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = capsule.Content[m];
                if (amount <= 0) continue;
                var material = (MaterialId)m;
                long fits = Math.Min(amount, target.FreeFor(material));
                if (fits <= 0 || !target.TryAdd(material, fits)) continue;
                capsule.Content[m] -= fits;
                capsule.Amount -= fits;
                moved += fits;
            }
            if (capsule.Amount == 0) capsules.RemoveAt(index);
            if (moved > 0 || capsule.Amount == 0) Revision++;
            return moved;
        }

        /// <summary>
        /// Finale settlement (Plan §8 F1): moves the content of every capsule whose material is in
        /// <paramref name="program"/> (null: every resource) into <paramref name="target"/> as far as it fits; other
        /// materials stay in their capsule. Capsules that end up empty are removed. Returns the moved volume (cm³).
        /// </summary>
        public long DrainTo(HarvestInventory target, FreightProgram program)
        {
            if (target == null || target.InTransit) return 0;
            long moved = 0;
            for (int i = capsules.Count - 1; i >= 0; i--)
            {
                var capsule = capsules[i];
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                {
                    long amount = capsule.Content[m];
                    var material = (MaterialId)m;
                    if (amount <= 0 || (program != null ? !program.Contains(material) : !HarvestInventory.IsResource(material))) continue;
                    long fits = Math.Min(amount, target.FreeFor(material));
                    if (fits <= 0 || !target.TryAdd(material, fits)) continue;
                    capsule.Content[m] -= fits;
                    capsule.Amount -= fits;
                    moved += fits;
                }
                if (capsule.Amount == 0) capsules.RemoveAt(i);
            }
            if (moved > 0) Revision++;
            return moved;
        }

        /// <summary>Index of the nearest capsule within <paramref name="range"/> of a planet-local point, or -1. No allocation.</summary>
        public int Nearest(Vector3 position, float range)
        {
            int best = -1;
            float bestDistance = range * range;
            for (int i = 0; i < capsules.Count; i++)
            {
                float d = (capsules[i].Position - position).sqrMagnitude;
                if (d <= bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>Id of the nearest capsule within <paramref name="range"/> of a planet-local point, or -1.</summary>
        public int NearestId(Vector3 position, float range)
        {
            int index = Nearest(position, range);
            return index >= 0 ? capsules[index].Id : -1;
        }

        public SalvageCapsulesSnapshot Capture()
        {
            var state = new SalvageCapsulesSnapshot { nextId = nextId, capsules = new SalvageCapsuleSnapshot[capsules.Count] };
            for (int i = 0; i < capsules.Count; i++)
                state.capsules[i] = new SalvageCapsuleSnapshot
                {
                    id = capsules[i].Id, position = capsules[i].Position, content = (long[])capsules[i].Content.Clone()
                };
            return state;
        }

        /// <summary>Applies a validated state (load, join, host updates on a guest). Empty capsules are dropped.</summary>
        public void Restore(SalvageCapsulesSnapshot state)
        {
            capsules.Clear();
            int highest = 0;
            if (state?.capsules != null)
                foreach (var saved in state.capsules)
                {
                    if (saved == null) continue;
                    highest = Math.Max(highest, saved.id);
                    var capsule = new Capsule { Id = saved.id, Position = saved.position };
                    if (saved.content != null)
                        for (int m = 1; m < saved.content.Length && m < HarvestInventory.MaterialSlots; m++)
                        {
                            capsule.Content[m] = Math.Max(0, saved.content[m]);
                            capsule.Amount += capsule.Content[m];
                        }
                    if (capsule.Amount > 0) capsules.Add(capsule);
                }
            // Ids are never reused, also when the saved counter is missing (0) or behind.
            nextId = Math.Max(Math.Max(1, state?.nextId ?? 1), highest + 1);
            Revision++;
        }

        /// <summary>
        /// Save and network validation: at most <see cref="Limit"/> capsules, unique positive ids, finite positions within
        /// twice the planet radius of the centre, content arrays of the inventory's slot count without negative amounts and
        /// only with materials of the freight program (null program: any resource). Null and empty are valid.
        /// </summary>
        public static void Validate(SalvageCapsulesSnapshot state, float planetRadius, FreightProgram program)
        {
            if (state == null || state.capsules == null) return;
            if (state.nextId < 0 || state.capsules.Length > Limit) throw new InvalidDataException("Ungültige Frachtkapseln.");
            float reach = Math.Max(1, planetRadius) * 2;
            for (int i = 0; i < state.capsules.Length; i++)
            {
                var capsule = state.capsules[i];
                if (capsule == null || capsule.id <= 0 || !Finite(capsule.position) || capsule.position.sqrMagnitude > reach * reach)
                    throw new InvalidDataException("Ungültige Frachtkapsel.");
                for (int j = 0; j < i; j++)
                    if (state.capsules[j].id == capsule.id) throw new InvalidDataException("Doppelte Frachtkapsel.");
                if (capsule.content == null) continue;
                if (capsule.content.Length != HarvestInventory.MaterialSlots || capsule.content[0] != 0)
                    throw new InvalidDataException("Ungültiger Kapselinhalt.");
                long total = 0;
                for (int m = 1; m < capsule.content.Length; m++)
                {
                    long amount = capsule.content[m];
                    bool allowed = program != null ? program.Contains((MaterialId)m) : HarvestInventory.IsResource((MaterialId)m);
                    if (amount < 0 || amount > MaxContent - total || (amount > 0 && !allowed))
                        throw new InvalidDataException("Ungültiger Kapselinhalt.");
                    total += amount;
                }
            }
        }

        /// <summary>Material held by all capsules of a snapshot (material balance).</summary>
        public static long Holding(SalvageCapsulesSnapshot state, MaterialId material)
        {
            if (state?.capsules == null) return 0;
            long total = 0;
            foreach (var capsule in state.capsules)
                if (capsule?.content != null && (int)material >= 0 && (int)material < capsule.content.Length)
                    total += capsule.content[(int)material];
            return total;
        }

        private static bool Finite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }
}
