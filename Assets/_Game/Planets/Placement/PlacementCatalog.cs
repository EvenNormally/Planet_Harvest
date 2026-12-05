using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>Everything the player or the game places on the planet.</summary>
    public enum PlaceableKind
    {
        ElevatorBase, TeleportPad, Pump, BeamHopper, TractorMast, DrillRobot, Vehicle, Landmark, Container, GiantRobot,
        /// <summary>Heavy vehicles: parking sites with their track or body footprint.</summary>
        TunnelBorer, Excavator, Crawler, Leviathan,
        /// <summary>Area sweeper (robot fleet of plan §5.1, 3 × 3 m body). Appended: values are never renumbered.</summary>
        Sweeper
    }

    /// <summary>
    /// Footprints and rules per placeable type. Field initialisers are the shipped defaults, so a missing asset
    /// (tests, older prefabs) still yields the same rules. Undergound rules: see DECISIONS.md.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Platzierungsregeln")]
    public sealed class PlacementCatalog : ScriptableObject
    {
        [SerializeField] private PlacementFootprint elevatorBase = new PlacementFootprint("Space Elevator", FootprintShape.Circle,
            new Vector2(35f, 35f), maxSlope: 18, maxFoundation: 8, clearance: 0, sink: .1f, bodyHeight: 3,
            underground: UndergroundRule.KeepWithSupports);
        [SerializeField] private PlacementFootprint teleportPad = new PlacementFootprint("Teleporter", FootprintShape.Rectangle,
            new Vector2(2.9f, 2.9f), maxSlope: 20, maxFoundation: 1.8f, clearance: 30, bodyHeight: 1,
            underground: UndergroundRule.KeepWithSupports);
        [SerializeField] private PlacementFootprint pump = new PlacementFootprint("Pumpe", FootprintShape.Rectangle,
            new Vector2(2.2f, 2.2f), maxSlope: 24, maxFoundation: 2.5f, clearance: 30, bodyHeight: 1.6f,
            underground: UndergroundRule.KeepWithSupports);
        [SerializeField] private PlacementFootprint beamHopper = new PlacementFootprint("Sammeltrichter", FootprintShape.Rectangle,
            new Vector2(1.8f, 1.8f), maxSlope: 26, maxFoundation: 1.4f, clearance: 30, bodyHeight: 1.2f);
        [SerializeField] private PlacementFootprint tractorMast = new PlacementFootprint("Traktormast", FootprintShape.Rectangle,
            new Vector2(1f, 1f), maxSlope: 30, maxFoundation: 1.4f, clearance: 30, bodyHeight: 2.6f);
        [SerializeField] private PlacementFootprint drillRobot = new PlacementFootprint("Bohrroboter", FootprintShape.Rectangle,
            new Vector2(1.4f, 1.6f), maxSlope: 28, maxFoundation: .6f, foundation: false, clearance: 30,
            bodyHeight: 1.3f, underground: UndergroundRule.Remove);
        [SerializeField] private PlacementFootprint vehicle = new PlacementFootprint("Fahrzeug", FootprintShape.Rectangle,
            new Vector2(1.6f, 2.6f), maxSlope: 30, maxFoundation: 1.2f, foundation: false, align: PlacementAlign.SurfaceNormal,
            clearance: 1.6f, sink: .05f, bodyHeight: 1.2f, underground: UndergroundRule.Hover);
        [SerializeField] private PlacementFootprint landmark = new PlacementFootprint("Deko", FootprintShape.Rectangle,
            new Vector2(.8f, .8f), maxSlope: 35, maxFoundation: .8f, foundation: false, align: PlacementAlign.SurfaceNormal,
            clearance: 0, sink: .08f, bodyHeight: 1, underground: UndergroundRule.Remove);

        [SerializeField] private PlacementFootprint container = new PlacementFootprint("Materialcontainer", FootprintShape.Rectangle,
            new Vector2(1.6f, 1.5f), maxSlope: 32, maxFoundation: 5, clearance: 0, sink: .08f, bodyHeight: 1.5f,
            underground: UndergroundRule.KeepWithSupports);

        // Giant mining robot (Großmaschinen): large body, no foundation, the ground under it is dug away later.
        [SerializeField] private PlacementFootprint giantRobot = new PlacementFootprint("Großroboter", FootprintShape.Rectangle,
            new Vector2(7f, 7f), maxSlope: 30, maxFoundation: 2.5f, foundation: false, clearance: 30, sink: .15f,
            bodyHeight: 8, underground: UndergroundRule.Remove);

        // Heavy vehicles (parking): track or body footprint; the excavator needs a level site (its bench rule).
        [SerializeField] private PlacementFootprint tunnelBorer = TunnelBorerDefault();
        [SerializeField] private PlacementFootprint excavator = ExcavatorDefault();
        [SerializeField] private PlacementFootprint crawler = CrawlerDefault();
        [SerializeField] private PlacementFootprint leviathan = LeviathanDefault();

        // Area sweeper: 3 × 3 m body like a small giant robot (no foundation, floats on ground loss, decision #14).
        [SerializeField] private PlacementFootprint sweeper = SweeperDefault();

        private static PlacementFootprint SweeperDefault() => new PlacementFootprint("Flächenräumer", FootprintShape.Rectangle,
            new Vector2(3f, 3f), maxSlope: 30, maxFoundation: 2f, foundation: false, clearance: 30, sink: .15f,
            bodyHeight: 3.5f, underground: UndergroundRule.Remove);

        private static PlacementFootprint TunnelBorerDefault() => new PlacementFootprint("Riesenbohrer", FootprintShape.Rectangle,
            new Vector2(5f, 9f), maxSlope: 25, maxFoundation: 1.2f, foundation: false, clearance: 4, sink: .1f,
            bodyHeight: 4.5f, underground: UndergroundRule.Hover);
        private static PlacementFootprint ExcavatorDefault() => new PlacementFootprint("Schaufelradbagger", FootprintShape.Rectangle,
            new Vector2(9f, 12f), maxSlope: 15, maxFoundation: 1.2f, foundation: false, clearance: 4, sink: .1f,
            bodyHeight: 8, underground: UndergroundRule.Hover);
        private static PlacementFootprint CrawlerDefault() => new PlacementFootprint("Kristall-Krabbler", FootprintShape.Rectangle,
            new Vector2(9f, 10f), maxSlope: 30, maxFoundation: 3, foundation: false, clearance: 4, sink: .1f,
            bodyHeight: 4.5f, underground: UndergroundRule.Hover);
        private static PlacementFootprint LeviathanDefault() => new PlacementFootprint("Leviathan", FootprintShape.Rectangle,
            new Vector2(12f, 24f), maxSlope: 35, maxFoundation: 4, foundation: false, clearance: 4, sink: .1f,
            bodyHeight: 8, underground: UndergroundRule.Hover);

        public PlacementFootprint Footprint(PlaceableKind kind) => kind switch
        {
            PlaceableKind.ElevatorBase => elevatorBase,
            PlaceableKind.TeleportPad => teleportPad,
            PlaceableKind.Pump => pump,
            PlaceableKind.BeamHopper => beamHopper,
            PlaceableKind.TractorMast => tractorMast,
            PlaceableKind.DrillRobot => drillRobot,
            PlaceableKind.Vehicle => vehicle,
            PlaceableKind.GiantRobot => giantRobot ?? new PlacementFootprint("Großroboter", FootprintShape.Rectangle,
                new Vector2(7f, 7f), maxSlope: 30, maxFoundation: 2.5f, foundation: false, clearance: 30, sink: .15f,
                bodyHeight: 8, underground: UndergroundRule.Remove),
            PlaceableKind.Container => container ?? new PlacementFootprint("Materialcontainer", FootprintShape.Rectangle,
                new Vector2(1.6f, 1.5f), maxSlope: 32, maxFoundation: 5, clearance: 0, sink: .08f, bodyHeight: 1.5f,
                underground: UndergroundRule.KeepWithSupports),
            PlaceableKind.TunnelBorer => tunnelBorer ?? TunnelBorerDefault(),
            PlaceableKind.Excavator => excavator ?? ExcavatorDefault(),
            PlaceableKind.Crawler => crawler ?? CrawlerDefault(),
            PlaceableKind.Leviathan => leviathan ?? LeviathanDefault(),
            PlaceableKind.Sweeper => sweeper ?? SweeperDefault(),
            _ => landmark
        };

        private static PlacementCatalog defaults;

        /// <summary>Shipped rules for code paths without an asset reference. Created once per session.</summary>
        public static PlacementCatalog Defaults
        {
            get
            {
                if (!defaults)
                {
                    defaults = CreateInstance<PlacementCatalog>();
                    defaults.name = "Platzierungsregeln (Standard)";
                    defaults.hideFlags = HideFlags.DontSave;
                }
                return defaults;
            }
        }
    }
}
