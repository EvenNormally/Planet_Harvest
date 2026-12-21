using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// Parking places of the seven vehicles in the test world (there is one vehicle per type in the game, so the stations
    /// share them). The leviathan does not fit into the yard and lies at its basin.
    /// </summary>
    public static class VehicleHomes
    {
        /// <summary>Place in a plot; the front points away from the elevator.</summary>
        public static (TestPlot plot, float x, float z) Of(VehicleKind kind)
        {
            var yard = TestWorldLayout.Plot("21");
            switch (kind)
            {
                case VehicleKind.HoverBike: return (yard, 0, -17);
                case VehicleKind.HoverHauler: return (yard, 7, -16);
                case VehicleKind.DriftCollector: return (yard, -7, -16);
                case VehicleKind.GiantDrill: return (yard, 15, 2);
                case VehicleKind.CrystalCrawler: return (yard, 1, 4);
                case VehicleKind.BucketWheel: return (yard, -14, -2);
                default: return (TestWorldLayout.Plot("28"), 0, -34);
            }
        }

        /// <summary>Planet-local direction a vehicle at this place looks.</summary>
        public static Vector3 Facing(in TestPlot plot, float x, float z)
        {
            Vector3 n = TestWorldLayout.Point(plot, x, z), away = TestWorldLayout.Point(plot, x, z + 1) - n;
            return Vector3.ProjectOnPlane(away, n).normalized;
        }
    }
}
