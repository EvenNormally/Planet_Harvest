using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>The configuration a saved or received expedition state is checked against.</summary>
    public sealed class ExpeditionRules
    {
        public FreightProgram Program { get; }
        public UpgradeCatalog Upgrades { get; }
        public BeamSettings Beams { get; }
        public RobotSettings Robots { get; }
        public WaterSettings Water { get; }
        /// <summary>True for keys of plants that exist in this world.</summary>
        public Func<Vector3Int, bool> IsPlant { get; }

        public ExpeditionRules(FreightProgram program, UpgradeCatalog upgrades, BeamSettings beams, RobotSettings robots,
            WaterSettings water, Func<Vector3Int, bool> isPlant)
        {
            Program = program ?? throw new ArgumentNullException(nameof(program));
            Upgrades = upgrades ?? throw new ArgumentNullException(nameof(upgrades));
            Beams = beams ? beams : throw new ArgumentNullException(nameof(beams));
            Robots = robots ? robots : throw new ArgumentNullException(nameof(robots));
            Water = water ? water : throw new ArgumentNullException(nameof(water));
            IsPlant = isPlant ?? (_ => false);
        }

        private static readonly long[] NoWater = new long[0];
        private Planets.EarthPlanetField capacitiesOf;
        private long[] capacities;

        /// <summary>
        /// Nominal volume (cm³) of every water body of a field in the order of its lakes (cached per field; empty without
        /// a field). The state check of saves and network updates reads it.
        /// </summary>
        public long[] WaterCapacities(Planets.EarthPlanetField field)
        {
            if (field == null) return NoWater;
            if (capacities == null || !ReferenceEquals(capacitiesOf, field))
            {
                capacities = Water.Capacities(field);
                capacitiesOf = field;
            }
            return capacities;
        }
    }
}
