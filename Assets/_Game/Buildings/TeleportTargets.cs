using System.Collections.Generic;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>One row of the base teleporter's destination list.</summary>
    public struct TeleportTarget
    {
        /// <summary>Building id of the field teleporter.</summary>
        public int Id;
        /// <summary>1-based display number ("Feldteleporter 2"): rank by rising building id among all teleporters.</summary>
        public int Number;
        /// <summary>Distance from the asking point to the pad centre (metres; 0 when its site is missing).</summary>
        public float Distance;
        public bool Usable;
        /// <summary>Localization key why it cannot be used, or null.</summary>
        public string ReasonKey;
        /// <summary>Footprint centre at the foot height (planet-local).</summary>
        public Vector3 CentreLocal;
    }

    /// <summary>
    /// Destinations of the base teleporter: every built field teleporter, usable or with the reason it is not (pure).
    /// <para>Numbering: a teleporter's number is its rank by building id among the teleporters of the ledger. Ids rise and
    /// are never reused, so a new pad always gets the next number and the numbers of standing pads never change while the
    /// list is open – except when a pad with a lower id disappears, which moves the higher ones down by one.</para>
    /// <para>Keys: <c>teleport.gone</c>, <c>teleport.moving</c>, <c>teleport.off</c>, <c>teleport.noSupport</c>.</para>
    /// </summary>
    public static class TeleportTargets
    {
        public const string GoneKey = "teleport.gone";
        public const string MovingKey = "teleport.moving";
        public const string OffKey = "teleport.off";
        public const string NoSupportKey = "teleport.noSupport";

        /// <summary>
        /// Clears <paramref name="into"/> and fills it with one row per field teleporter, ordered by number. Returns the
        /// row count. No allocation besides the list's own growth.
        /// </summary>
        public static int List(BuildingLedger ledger, BuildSites sites, Vector3 fromLocal, List<TeleportTarget> into)
        {
            if (into == null) return 0;
            into.Clear();
            if (ledger == null) return 0;
            int number = 0;
            for (int i = 0; i < ledger.Count; i++)
            {
                var building = ledger[i];
                if (building.Kind != BuildingKind.Teleporter) continue;
                var row = new TeleportTarget { Id = building.Id, Number = ++number, ReasonKey = Problem(building) };
                if (sites != null && sites.TryGet(building.Address.Site, out var site))
                {
                    row.CentreLocal = SurfaceGrid.Centre(site, building.Address, building.Cells, building.Foot);
                    row.Distance = Vector3.Distance(fromLocal, row.CentreLocal);
                }
                else if (row.ReasonKey == null) row.ReasonKey = GoneKey;
                row.Usable = row.ReasonKey == null;
                into.Add(row);
            }
            return into.Count;
        }

        /// <summary>
        /// Checks a chosen destination again right before the jump: true if it exists, is a field teleporter, is not being
        /// moved, not switched off and has not lost its support. <paramref name="reason"/> = the key otherwise.
        /// </summary>
        public static bool Resolve(int id, BuildingLedger ledger, out string reason)
        {
            var building = ledger?.Find(id);
            reason = building == null || building.Kind != BuildingKind.Teleporter ? GoneKey : Problem(building);
            return reason == null;
        }

        private static string Problem(Building building)
        {
            if (building.Moving) return MovingKey;
            if (building.SwitchedOff) return OffKey;
            if (building.Support == SupportState.Lost) return NoSupportKey;
            return null;
        }
    }
}
