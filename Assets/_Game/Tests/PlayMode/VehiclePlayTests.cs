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
    /// <summary>The station sells tools but no vehicles; a hover bike delivered to the base is parked there and ridden.</summary>
    public class VehiclePlayTests
    {
        private static IEnumerator Prepare(EarthMining mining, int contracts, long credits)
        {
            var freight = mining.Elevator.Freight;
            DrillRobotPlayTests.FulfilContracts(mining, contracts);
            var state = freight.Capture();
            state.credits = credits;
            freight.Restore(state);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheStationSellsNoVehicleAndABikeOrderedToTheBaseIsParkedAndRidden()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.3f);
            var mining = Object.FindFirstObjectByType<EarthMining>();
            int gate = VehicleBay.Spec(VehicleKind.HoverBike).RequiredContracts;
            yield return Prepare(mining, gate, 500);
            Assert.GreaterOrEqual(mining.Elevator.Freight.CompletedContracts, gate);
            Assert.IsFalse(mining.OrderVehicle(VehicleKind.HoverBike), "Only at a workshop");
            yield return EarthEquipmentTests.TeleportToBank(mining, StationDesk.Vehicles);
            mining.OpenDesk(StationDesk.Vehicles);
            Assert.IsFalse(mining.OrderVehicle(VehicleKind.HoverBike), "The station sells no vehicles");
            Assert.IsFalse(mining.Vehicles.Owned(VehicleKind.HoverBike));
            Assert.IsFalse(mining.Vehicles.OrderOpen(VehicleKind.HoverBike));
            Assert.AreEqual(500, mining.Elevator.Freight.Credits);
            // The order at the workshop itself is played in BuildPanelPlayTests (Wrk01); here the vehicle goes to the base.
            Assert.IsTrue(mining.Vehicles.TryOrder(VehicleKind.HoverBike, mining.Elevator.Freight, true, 0, true));
            Assert.AreEqual(500 - VehicleBay.Spec(VehicleKind.HoverBike).Price, mining.Elevator.Freight.Credits);
            for (float end = Time.time + 3; Time.time < end && !mining.Vehicles.Owned(VehicleKind.HoverBike);) yield return null;
            Assert.IsTrue(mining.Vehicles.Owned(VehicleKind.HoverBike));
            // Tool bought at the tool wall, which has no window (the one of the vehicle desk closes first): the laser pick
            // came with the tool forge.
            mining.CloseMenu();
            EarthEquipmentTests.StandAt(mining, StationDesk.Tools);
            Assert.IsTrue(mining.UseMount((int)MiningTool.ProspectingPick));
            Assert.IsFalse(mining.UseMount((int)MiningTool.TwinRotorDrill), "Twin rotor comes with the open pit");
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
