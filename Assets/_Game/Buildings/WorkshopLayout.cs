using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Geometry of the vehicle workshop (plan §4.1), derived from its address and site only: operating point at the
    /// middle of the front edge, exit of 4 × 3 cells on its left side (−right), delivery point in the middle of the exit
    /// facing outward, and the radius of the delivery site for heavy vehicles. Planet-local results.
    /// </summary>
    public static class WorkshopLayout
    {
        /// <summary>Exit cells outward from the side and along it.</summary>
        public const int ExitDepth = 4, ExitWidth = 3;
        /// <summary>Heavy vehicles: the player sets their delivery site within this distance of the workshop (metres).</summary>
        public const float HeavyDeliveryRadius = 80;

        private static Vector2Int Cells => BuildingCatalog.Get(BuildingKind.Workshop).Cells;

        /// <summary>Exit cells of a workshop address.</summary>
        public static RectInt Exit(GridAddress address) => BuildingCatalog.ReservedCells(BuildingKind.Workshop, address);

        /// <summary>Where the player stands for E: middle of the front edge at the foot height (planet-local).</summary>
        public static Vector3 OperatorPoint(in BuildSite site, GridAddress address, float foot) =>
            SurfaceGrid.FrontCentre(site, address, Cells, foot);

        /// <summary>Middle of the exit at the foot height (planet-local): where hover vehicles appear.</summary>
        public static Vector3 DeliveryPoint(in BuildSite site, GridAddress address, float foot)
        {
            RectInt exit = Exit(address);
            var centre = new Vector2((exit.xMin + exit.width * .5f) * SurfaceGrid.CellSize,
                (exit.yMin + exit.height * .5f) * SurfaceGrid.CellSize);
            return SurfaceGrid.PointOnPlane(site, centre, foot);
        }

        /// <summary>Direction a delivered vehicle faces: out of the exit, away from the building (planet-local unit vector).</summary>
        public static Vector3 DeliveryForward(in BuildSite site, GridAddress address) => -SurfaceGrid.Right(site, address.Turns);

        /// <summary>True if no other building stands in the exit (their kept-free areas may overlap it).</summary>
        public static bool ExitFree(BuildingLedger ledger, GridAddress address, int workshopId) =>
            ledger == null || ledger.Overlapping(address.Site, Exit(address), workshopId, false) == null;

        /// <summary>Whether a heavy-vehicle delivery site (planet-local) lies within <see cref="HeavyDeliveryRadius"/> of the workshop.</summary>
        public static bool InHeavyRange(Vector3 workshopLocal, Vector3 siteLocal) =>
            (siteLocal - workshopLocal).sqrMagnitude <= HeavyDeliveryRadius * HeavyDeliveryRadius;
    }
}
