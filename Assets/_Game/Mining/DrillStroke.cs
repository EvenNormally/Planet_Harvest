using System;
using System.Collections.Generic;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Cut shapes. Bowl, Bore and Disc are the player's choice for the stroke tools (save and net data, only 0–2 there);
    /// the rest are the fixed shapes of the alien tools. Append only.
    /// </summary>
    public enum DrillProfile { Bowl, Bore, Disc, Slot, Mill, Core, Cone, Vein, Sphere }

    public static class DrillStroke
    {
        /// <summary>Profiles the player can choose for the stroke tools (Bowl, Bore, Disc).</summary>
        public const int ChoosableProfiles = 3;

        public static string Name(DrillProfile profile) => profile switch
        {
            DrillProfile.Bore => "Tunnel",
            DrillProfile.Disc => "Scheibe",
            DrillProfile.Slot => "Graben",
            DrillProfile.Mill => "Röhre",
            DrillProfile.Core => "Pfropfen",
            DrillProfile.Cone => "Kegel",
            DrillProfile.Vein => "Ader",
            DrillProfile.Sphere => "Krater",
            _ => "Mulde"
        };

        // Each solid sample represents one cubic metre in the prototype ledger.
        public static void Cut(VoxelPlanet moon, HarvestInventory pack, Vector3Int contact, Vector3 axis,
            DrillProfile profile, float scale, Predicate<Vector3Int> protectedCell, List<Vector3Int> changed)
        {
            changed.Clear();
            if (!moon.Data.IsSolid(contact) || axis.sqrMagnitude < .1f || pack.Free < HarvestInventory.CubicMetre) return;
            axis.Normalize();
            int extent = Mathf.CeilToInt(3 * scale);
            for (int x = -extent; x <= extent; x++)
            for (int y = -extent; y <= extent; y++)
            for (int z = -extent; z <= extent; z++)
            {
                var offset = new Vector3Int(x, y, z);
                Vector3 p = (Vector3)offset / scale;
                float along = Vector3.Dot(p, axis);
                float radial = Mathf.Max(0, p.sqrMagnitude - along * along);
                bool inside = profile switch
                {
                    DrillProfile.Bore => along >= -.4f && along <= 2.8f && radial <= 1.1f,
                    DrillProfile.Disc => Mathf.Abs(along) <= .65f && radial <= 3.1f,
                    _ => p.sqrMagnitude <= 2.1f
                };
                var cell = contact + offset;
                if (!inside || protectedCell(cell) || !pack.TryMine(moon.Data, cell, HarvestInventory.CubicMetre, out _)) continue;
                moon.Changed(cell, true);
                changed.Add(cell);
                if (pack.Free < HarvestInventory.CubicMetre) return;
            }
        }
    }
}
