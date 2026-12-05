using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>New purchases of the hub round: tool tiers and the hover bike, bought only at the station bank.</summary>
    public class VehiclePlayTests
    {
        private static IEnumerator Prepare(EarthMining mining, int contracts, long credits)
        {
            var freight = mining.Elevator.Freight;
            var program = freight.Program;
            for (int c = 0; c < contracts; c++)
                foreach (var need in program.Contracts[c].Requirements)
                {
                    long missing = need.Volume - freight.Contracts.Progress(need.Material);
                    if (missing <= 0) continue;
                    EarthEquipmentTests.Harvest(mining.Planet, mining.Inventory, need.Material, missing / HarvestInventory.CubicMetre);
                    while (mining.Inventory.AmountOf(need.Material) > 0)
                    {
                        freight.Load(mining.Inventory, need.Material);
                        freight.Ship(need.Material);
                        freight.Advance(EarthFreight.LegSeconds * 2);
                    }
                }
            var state = freight.Capture();
            state.credits = credits;
            freight.Restore(state);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HoverBikeIsBoughtAtTheBankParkedAtTheBaseAndRidden()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.3f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            yield return Prepare(mining, 2, 500);
            Assert.GreaterOrEqual(mining.Elevator.Freight.CompletedContracts, 2);
            Assert.IsFalse(mining.ChooseVehicle(VehicleKind.HoverBike), "Not outside the bank");
            yield return EarthEquipmentTests.TeleportToBank(mining);
            mining.OpenMenu(FieldMenu.Workshop);
            Assert.IsFalse(mining.ChooseVehicle(VehicleKind.HoverHauler), "Hauler unlocks later (Akt 4)");
            Assert.IsTrue(mining.ChooseVehicle(VehicleKind.HoverBike));
            Assert.IsTrue(mining.Vehicles.Owned(VehicleKind.HoverBike));
            Assert.AreEqual(500 - VehicleBay.Spec(VehicleKind.HoverBike).Price, mining.Elevator.Freight.Credits);
            // Tool tier bought at the same bank: the laser pick is unlocked from the start.
            Assert.IsTrue(mining.ChooseTool(MiningTool.ProspectingPick));
            Assert.IsFalse(mining.ChooseTool(MiningTool.TwinRotorDrill), "Twin rotor needs seven contracts (Plan 3.3)");
            mining.CloseMenu();
            mining.ArriveAt(CrewLocation.Planet);
            yield return new WaitForSeconds(.5f);

            var bike = mining.Vehicles.Body(VehicleKind.HoverBike);
            Assert.NotNull(bike);
            Assert.Less(Vector3.Distance(bike.position, mining.ParkingAnchor.position), 10, "Parked at the base parking area");
            var body = mining.GetComponent<Rigidbody>();
            Vector3 up = (bike.position - mining.Planet.transform.position).normalized;
            mining.Place(CrewLocation.Planet, bike.position + up * 1.3f + bike.forward * .5f, Quaternion.LookRotation(bike.forward, up));
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(VehicleKind.HoverBike, mining.Vehicles.Nearby(mining.transform.position));
            Assert.IsTrue(mining.Vehicles.TryMount(VehicleKind.HoverBike, mining.RiderId, mining.transform.position));
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(VehicleKind.HoverBike, mining.Riding);
            Assert.AreEqual(VehicleBay.Spec(VehicleKind.HoverBike).SpeedFactor, mining.GetComponent<RadialPlayer>().SpeedFactor);
            Assert.Less(Vector3.Distance(bike.position, mining.transform.position), 1.6f, "The bike hovers under the rider");
            mining.Travel();
            Assert.AreEqual(CrewLocation.Planet, mining.Location, "No teleport while riding");
            Assert.IsTrue(mining.Vehicles.Dismount(mining.RiderId, mining.transform.position, mining.transform.rotation));
            yield return null;
            Assert.IsNull(mining.Riding);
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(1f, mining.GetComponent<RadialPlayer>().SpeedFactor);
        }
    }
}
