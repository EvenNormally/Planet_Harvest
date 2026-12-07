using System;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Acceptance cases for later stages (Docs/QA/Gameplay-Abnahme.md). Several are expected to be red until the
    /// stage is built; they must not be weakened or skipped.
    /// </summary>
    public class FutureStageAcceptanceTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void Bld11_ARobotSaveWithAnInvalidZoneIsRejectedBeforeAnythingIsApplied()
        {
            // A tile outside the cube face: digging there would read past the grid's border table after other state was applied.
            var grid = new ZoneGrid(61);
            var state = new RobotSnapshot
            {
                kind = (int)RobotClass.Precision, face = 0, band = 2, side = 2, u = 64, v = 0, shell = 300, state = RobotState.Stopped,
                stand = Vector3.right * 300, facing = Vector3.up, hopper = new long[HarvestInventory.MaterialSlots]
            };
            Assert.Throws<System.IO.InvalidDataException>(() => MiningRobot.Validate(state, RobotCatalog.Precision, grid));
            state.u = 63;
            Assert.DoesNotThrow(() => MiningRobot.Validate(state, RobotCatalog.Precision, grid), "the last tile of the face is valid");
        }

        [Test]
        public void Tls02_TheCatalogHasMoreStagesWithDifferentCutShapes()
        {
            Assert.GreaterOrEqual(MiningTools.Count, 10, "deutlich größerer Werkzeugkatalog");
            var shapes = Enum.GetNames(typeof(DrillProfile));
            var missing = new[] { "Slot", "Mill", "Core" }.Where(n => !shapes.Contains(n)).ToArray();
            Assert.IsEmpty(missing, "Schnittformen fehlen: " + string.Join(", ", missing));
        }

        [Test]
        public void Veh02_MiningVehiclesExist()
        {
            var names = Enum.GetNames(typeof(VehicleKind));
            var missing = new[] { "GiantDrill", "BucketWheel" }.Where(n => !names.Contains(n)).ToArray();
            Assert.IsEmpty(missing, "Abbaufahrzeuge fehlen: " + string.Join(", ", missing));
        }

        [TestCase("PlanetHarvest.Station.ScrapballGame", TestName = "Min01_ScrapballGameExists")]
        [TestCase("PlanetHarvest.Station.CargoSorterGame", TestName = "Min02_CargoSorterGameExists")]
        public void Min_ShipMinigamesExist(string type)
        {
            var found = typeof(HarvestInventory).Assembly.GetType(type);
            Assert.IsNotNull(found, $"Minispiel {type} fehlt");
        }
    }
}
