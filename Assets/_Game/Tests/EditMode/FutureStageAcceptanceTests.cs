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
        public void Bld11_ARobotSaveWithAnInvalidCentreIsRejectedBeforeAnythingIsApplied()
        {
            // The cell (-1,-1,-1) has no usable "up": RobotWorkArea throws on it during Apply, after other state was applied.
            var state = new RobotSnapshot
            {
                placed = true, centre = new Vector3Int(-1, -1, -1), state = RobotState.Stopped,
                hopper = new long[HarvestInventory.MaterialSlots]
            };
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RobotWorkArea(state.centre, 8, 8, 4));
            Assert.Throws<System.IO.InvalidDataException>(() => DrillRobot.Validate(state, 100 * Unit, 1));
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
