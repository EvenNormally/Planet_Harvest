using System;
using UnityEngine;

namespace PlanetHarvest.Drones
{
    /// <summary>One drone in a save: mission state, planet-local position, target as a cell (island ids are not saved).</summary>
    [Serializable]
    public sealed class DroneSnapshot
    {
        /// <summary>Building id of the hangar.</summary>
        public int hangar;
        /// <summary>Place in the hangar (0 .. drones of the level − 1).</summary>
        public int slot;
        /// <summary><see cref="DroneState"/> value.</summary>
        public int state;
        public Vector3 position;
        /// <summary><see cref="DroneTargetKind"/> value.</summary>
        public int target;
        /// <summary>A cell of the target island (resolved through the rebuilt index after loading).</summary>
        public Vector3Int targetCell;
        /// <summary>Salvage capsule id when <see cref="target"/> is a capsule (capsule ids are saved and stable).</summary>
        public int capsule;
        public Vector3 hover;
        public Vector3 approach;
        public float cruise;
        /// <summary>Flight leg inside the state (descent: 0 to the approach point, 1 to the hover point; return: 0–2).</summary>
        public int leg;
        /// <summary>Destination of a return flight (planet-local).</summary>
        public Vector3 home;
        /// <summary>True if the return flight ends at the elevator park point.</summary>
        public bool parkHome;
        /// <summary>Buffer content indexed by material id (cm³); null or empty = empty buffer.</summary>
        public long[] content;
    }

    /// <summary>A target lock in a save (unreachable wait, too hard, foreign material).</summary>
    [Serializable]
    public sealed class DroneLockSnapshot
    {
        /// <summary><see cref="DroneTargetKind"/> value.</summary>
        public int target;
        /// <summary>Capsule id (capsules); 0 for islands, which are found again by <see cref="cell"/>.</summary>
        public int id;
        public Vector3Int cell;
        /// <summary><see cref="DroneLockReason"/> value.</summary>
        public int reason;
        /// <summary>Seconds left of an unreachable wait.</summary>
        public float remaining;
        public int failures;
        public int hardness;
        /// <summary>Hangar level index at the lock (too hard: free again above it).</summary>
        public int level;
    }

    /// <summary>The drone fleet of a world (<c>drones</c> in the save); null = no drones.</summary>
    [Serializable]
    public sealed class DroneFleetSnapshot
    {
        /// <summary>True after the finale stopped the fleet.</summary>
        public bool stopped;
        public DroneSnapshot[] drones;
        public DroneLockSnapshot[] locks;
    }

    /// <summary>Compact per-drone state for the guest display (host → guest every sync).</summary>
    [Serializable]
    public struct DroneView
    {
        public int hangar;
        public byte slot;
        /// <summary><see cref="DroneState"/> value.</summary>
        public byte state;
        /// <summary><see cref="DroneTargetKind"/> value.</summary>
        public byte target;
        public Vector3 position;
        /// <summary>Where the drone is heading or working (hover point; home when returning).</summary>
        public Vector3 aim;
    }
}
