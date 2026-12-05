using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>Descriptions of the demolish mode (<see cref="DemolishRules"/>): refund, content destination, locks, notes.</summary>
    public class DemolishRulesTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void ContentGoesToTheBackpackOrAlsoIntoACapsule()
        {
            Assert.AreEqual(ContentDestination.None, DemolishRules.Destination(0, 100 * Unit));
            Assert.AreEqual(ContentDestination.Backpack, DemolishRules.Destination(100 * Unit, 100 * Unit), "exactly fits");
            Assert.AreEqual(ContentDestination.BackpackAndCapsule, DemolishRules.Destination(100 * Unit + 1, 100 * Unit));
            Assert.AreEqual(ContentDestination.BackpackAndCapsule, DemolishRules.Destination(Unit, 0), "full backpack");
            Assert.AreEqual(ContentDestination.BackpackAndCapsule, DemolishRules.Destination(Unit, -5));
        }

        [Test]
        public void ABuildingRefundsItsInvestedCredits()
        {
            var buffer = BuildingCatalog.Get(BuildingKind.Buffer);
            var target = DemolishRules.ForBuilding(7, buffer, 2, 500 * Unit, 120 * Unit, 0);
            Assert.AreEqual(DemolishKind.Building, target.Kind);
            Assert.AreEqual(7, target.Id);
            Assert.AreEqual(buffer.NameKey, target.NameKey);
            Assert.AreEqual(buffer.Invested(2), target.Refund);
            Assert.AreEqual(buffer.Price(0) + buffer.Price(1) + buffer.Price(2), target.Refund);
            Assert.AreEqual(500 * Unit, target.Content);
            Assert.AreEqual(ContentDestination.BackpackAndCapsule, target.Destination);
            Assert.IsTrue(target.Allowed);
            Assert.IsNull(target.NoteKey);

            target = DemolishRules.ForBuilding(7, buffer, 0, 0, 0, 0);
            Assert.AreEqual(buffer.Price(0), target.Refund);
            Assert.AreEqual(ContentDestination.None, target.Destination);

            Assert.AreEqual(DemolishKind.None, DemolishRules.ForBuilding(1, null, 0, 0, 0, 0).Kind);
            Assert.IsFalse(DemolishRules.ForBuilding(1, null, 0, 0, 0, 0).Allowed);
        }

        [Test]
        public void BuildingsNameTheirConsequences()
        {
            var depot = DemolishRules.ForBuilding(3, BuildingCatalog.Get(BuildingKind.Depot), 1, 0, 0, 4);
            Assert.AreEqual(DemolishRules.RobotsStayKey, depot.NoteKey);
            Assert.AreEqual(4, depot.NoteArgument);
            Assert.IsTrue(depot.Allowed, "a note is no lock");
            Assert.IsNull(DemolishRules.ForBuilding(3, BuildingCatalog.Get(BuildingKind.Depot), 0, 0, 0, 0).NoteKey, "no robots, no note");
            Assert.AreEqual(DemolishRules.OrdersToBaseKey, DemolishRules.ForBuilding(4, BuildingCatalog.Get(BuildingKind.Workshop), 0, 0, 0, 0).NoteKey);
            Assert.AreEqual(DemolishRules.PumpSlowerKey, DemolishRules.ForBuilding(5, BuildingCatalog.Get(BuildingKind.PumpHub), 1, 0, 0, 0).NoteKey);
            Assert.IsNull(DemolishRules.ForBuilding(6, BuildingCatalog.Get(BuildingKind.Sorter), 0, 0, 0, 0).NoteKey);
            Assert.AreSame(DemolishRules.Box(4), DemolishRules.Box(4), "small arguments are boxed once");
        }

        [Test]
        public void AHopperWithMastsIsLocked()
        {
            var hopper = DemolishRules.ForNode(2, 0, true, 3, 30, 4 * Unit, 10 * Unit);
            Assert.AreEqual(DemolishKind.BeamNode, hopper.Kind);
            Assert.AreEqual(2, hopper.Line);
            Assert.AreEqual(0, hopper.Node);
            Assert.AreEqual("building.hopper", hopper.NameKey);
            Assert.AreEqual(DemolishRules.RemoveMastsFirstKey, hopper.LockReason);
            Assert.AreEqual(3, hopper.LockArgument);
            Assert.IsFalse(hopper.Allowed);
            Assert.AreEqual(30, hopper.Refund, "the refund is still shown");

            var alone = DemolishRules.ForNode(2, 0, true, 0, 30, 4 * Unit, 10 * Unit);
            Assert.IsTrue(alone.Allowed);
            Assert.AreEqual(ContentDestination.Backpack, alone.Destination);

            var mast = DemolishRules.ForNode(2, 3, false, 3, 160, 20 * Unit, 10 * Unit);
            Assert.IsTrue(mast.Allowed, "masts go one by one");
            Assert.AreEqual("building.mast", mast.NameKey);
            Assert.AreEqual(3, mast.Node);
            Assert.AreEqual(ContentDestination.BackpackAndCapsule, mast.Destination);
        }

        [Test]
        public void RobotsModulesPumpAndProtectedObjects()
        {
            var robot = DemolishRules.ForRobot(1, 2, 3, "build.robot", 80, 6 * Unit, 6 * Unit);
            Assert.AreEqual(DemolishKind.Robot, robot.Kind);
            Assert.AreEqual(1, robot.Fleet);
            Assert.AreEqual(2, robot.Index);
            Assert.AreEqual(3, robot.ExpectedCount);
            Assert.AreEqual(80, robot.Refund);
            Assert.AreEqual(ContentDestination.Backpack, robot.Destination);
            Assert.IsTrue(robot.Allowed);

            var module = DemolishRules.ForModule(9, "module.wall", 40, null, 5);
            Assert.AreEqual(DemolishKind.Module, module.Kind);
            Assert.AreEqual(9, module.Id);
            Assert.IsTrue(module.Allowed);
            Assert.IsNull(module.LockArgument, "no argument without a reason");
            var carrying = DemolishRules.ForModule(9, "module.wall", 40, "construction.carries", 2);
            Assert.IsFalse(carrying.Allowed);
            Assert.AreEqual("construction.carries", carrying.LockReason);
            Assert.AreEqual(2, carrying.LockArgument);

            var pump = DemolishRules.ForPump(60, 10 * Unit, 0);
            Assert.AreEqual(DemolishKind.Pump, pump.Kind);
            Assert.AreEqual("building.pump", pump.NameKey);
            Assert.AreEqual(10 * Unit, pump.Content);
            Assert.AreEqual(ContentDestination.BackpackAndCapsule, pump.Destination);
            Assert.AreEqual(ContentDestination.None, DemolishRules.ForPump(60, 0, 0).Destination);

            var elevator = DemolishRules.Protected("building.elevatorBase");
            Assert.AreEqual(DemolishKind.Protected, elevator.Kind);
            Assert.AreEqual("building.elevatorBase", elevator.NameKey);
            Assert.AreEqual(DemolishRules.ProtectedKey, elevator.LockReason);
            Assert.IsFalse(elevator.Allowed);
            Assert.IsFalse(default(DemolishTarget).Allowed);
        }

        [Test]
        public void ARobotRemovalIsNotRepeatedAfterTheFleetChanged()
        {
            var robot = DemolishRules.ForRobot(0, 2, 3, "build.robot", 80, 0, 0);
            Assert.IsTrue(DemolishRules.StillValid(robot, 3));
            Assert.IsFalse(DemolishRules.StillValid(robot, 2), "another removal came first");
            Assert.IsFalse(DemolishRules.StillValid(robot, 4), "a robot was added meanwhile");
            var last = DemolishRules.ForRobot(0, 3, 3, "build.robot", 80, 0, 0);
            Assert.IsFalse(DemolishRules.StillValid(last, 3), "index outside the fleet");
            Assert.IsFalse(DemolishRules.StillValid(default, 0));
            var building = DemolishRules.ForBuilding(1, BuildingCatalog.Get(BuildingKind.Buffer), 0, 0, 0, 0);
            Assert.IsTrue(DemolishRules.StillValid(building, 0), "only robots depend on the count");
        }
    }
}
