using System.Collections.Generic;
using PlanetHarvest.TestWorld.Stations;

namespace PlanetHarvest.TestWorld
{
    /// <summary>Every station of the test world in the order they are built and listed. A new station is one line here.</summary>
    public static class TestWorldCatalog
    {
        public static List<TestStation> Create() => new List<TestStation>
        {
            new StartStation(),
            new EquipmentStation(),
            new OrbitStation(),
            new YardStation(),
            new TrackStation(),
            new RampStation(),
            new StepStation(),
            new VehicleMiningStation(),
            new TransferStation(),
            new DockStation(),
            new DugGroundStation(),
            new LeviathanStation(),
            new GardenStation(),
            new LayerStation(),
            new WallStation(),
            new TunnelStation(),
            new ChunkStation(),
            new RobotStation(),
            new UndermineStation(),
            new CollectorStationTest(),
            new CoreStation(),
            new DirectChainStation(),
            new LongChainStation(),
            new TierStation(),
            new SorterStation(),
            new ShareStation(),
            new MergerStation(),
            new JunctionStation(),
            new BacklogStation(),
            new InterruptStation(),
            new CourierStation(),
            new WaterStation(),
            new TrunkStation(),
            new OverflowStation(),
            new BlockadeStation(),
            new RouteStation(),
            new RebuildStation(),
            new MeadowStation(),
            new TerraceStation(),
            new InvalidStation(),
            new ConstructionStation(),
            new DemolitionStation(),
            new StoreStation(),
            new SharedStoreStation(),
            new ElevatorStation(),
            new ReservedStation("65"),
            new ReserveStation(),
            new BigStoreStation(),
            new FailureStation(),
            new ReservedStation("72"),
            new WholeChainStation(),
            new WholeNetworkStation(),
            new CrewStation(),
            new SaveStation(),
            new LoadStation(),
        };
    }
}
