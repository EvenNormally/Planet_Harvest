using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Heavy mining vehicles: the pure parts (catalog, cargo in save and balance).</summary>
    public class HeavyMachineTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void MiningVehiclesAreHeavyWithBigHoldsAndUnlockLate()
        {
            Assert.AreEqual(2, (int)VehicleKind.GiantDrill, "Vehicle ids are save data: append only.");
            Assert.AreEqual(3, (int)VehicleKind.BucketWheel);
            Assert.AreEqual(System.Enum.GetValues(typeof(VehicleKind)).Length, VehicleBay.Count, "one catalogue entry per vehicle id");
            var drill = VehicleBay.Spec(VehicleKind.GiantDrill);
            var wheel = VehicleBay.Spec(VehicleKind.BucketWheel);
            var hauler = VehicleBay.Spec(VehicleKind.HoverHauler);
            Assert.IsFalse(VehicleBay.Spec(VehicleKind.HoverBike).Heavy);
            Assert.IsFalse(hauler.Heavy);
            // Plan 3.4: the hauler carries 1500 m³ from stage 0 (it had no hold before v17).
            Assert.AreEqual(1500 * Unit, hauler.CargoCapacity);
            Assert.IsTrue(drill.Heavy);
            Assert.IsTrue(wheel.Heavy);
            Assert.AreEqual(VehicleDig.Tunnel, drill.Dig);
            Assert.AreEqual(VehicleDig.Strip, wheel.Dig);
            Assert.AreEqual(1500 * Unit, drill.CargoCapacity);
            // Plan 3.4: the 1:1 excavator holds 6000 m³ at stage 0 (v16: 4000 m³).
            Assert.AreEqual(6000 * Unit, wheel.CargoCapacity);
            Assert.Greater(drill.Price, hauler.Price, "Mid/late game: expensive.");
            Assert.Greater(wheel.Price, drill.Price);
            Assert.Greater(drill.RequiredContracts, VehicleBay.Spec(VehicleKind.HoverBike).RequiredContracts);
            Assert.GreaterOrEqual(drill.CutRadius, 3.5f, "Tunnel of about 8 m.");
            // Plan 3.4: wheel Ø 10 m at stage 0, Ø 13 m from stage 3; the width of the cut comes from the slew.
            Assert.AreEqual(5f, wheel.CutRadius, 1e-4f, "Wheel of 10 m.");
            Assert.AreEqual(6.5f, wheel.CutRadiusAt(3), 1e-4f, "Wheel of 13 m from stage 3.");
            Assert.AreEqual(new Vector2(9, 12), wheel.Footprint, "Tracks 9 x 12 m.");
            Assert.Greater(drill.MountReach, VehicleBay.MountReach, "Big bodies are boarded from further away.");
            Assert.Less(drill.DigSpeed, drill.DriveSpeed);
        }

        [Test]
        public void VehicleCargoIsValidatedAndCountsInTheBalance()
        {
            long[] Cargo(long stone)
            {
                var cargo = new long[HarvestInventory.MaterialSlots];
                cargo[(int)MaterialId.Stone] = stone;
                return cargo;
            }
            var owned = new VehicleSnapshot { owned = true, position = Vector3.up * 100 };
            var vehicles = new[] { new VehicleSnapshot(), new VehicleSnapshot(), owned, new VehicleSnapshot() };
            Assert.DoesNotThrow(() => VehicleBay.Validate(vehicles), "No cargo (older saves) is valid.");
            owned.cargo = new long[0];
            Assert.DoesNotThrow(() => VehicleBay.Validate(vehicles), "An empty array (JSON null) is an empty hold.");
            owned.cargo = Cargo(1500 * Unit);
            Assert.DoesNotThrow(() => VehicleBay.Validate(vehicles));
            Assert.AreEqual(1500 * Unit, VehicleBay.Holding(vehicles, MaterialId.Stone));
            Assert.AreEqual(0, VehicleBay.Holding(vehicles, MaterialId.IronOre));
            Assert.AreEqual(0, VehicleBay.Holding(null, MaterialId.Stone));
            owned.cargo = Cargo(1501 * Unit);
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(vehicles), "More than the hold.");
            owned.cargo = Cargo(-Unit);
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(vehicles));
            owned.cargo = Cargo(Unit);
            owned.owned = false;
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(vehicles), "Cargo without a vehicle.");
            var bike = new VehicleSnapshot { owned = true, position = Vector3.up * 100, cargo = Cargo(Unit) };
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(new[] { bike }), "Hover vehicles carry nothing.");
            var roundtrip = JsonUtility.FromJson<VehicleSnapshot>(JsonUtility.ToJson(new VehicleSnapshot { owned = true }));
            Assert.IsTrue(roundtrip.cargo == null || roundtrip.cargo.Length == 0);
        }
    }
}
