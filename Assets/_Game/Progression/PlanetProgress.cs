using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Global extraction state. The campaign goal is the mined share of the minable planet
    /// (<see cref="MinedFraction"/>, ENTSCHEIDUNGEN.md #104); the volume that arrived in orbit is still reported for
    /// the HUD and the ending statistics, as are cargo on the loader arm, in the barrel, in stage containers and in backpacks.
    /// Volumes in cm³, cells in 1-m³ terrain cells.
    /// </summary>
    public readonly struct PlanetProgress
    {
        public readonly long InitialVolume;
        public readonly long InOrbit;
        public readonly long InFlight;
        public readonly long AtElevator;
        public readonly long Carried;
        /// <summary>Solid cells of the generated planet (the indestructible heart is not counted).</summary>
        public readonly int InitialCells;
        /// <summary>Cells removed so far (by hand, machines, dynamite, the sinking platform).</summary>
        public readonly int RemovedCells;
        /// <summary>Solid cells that can never be mined right now: the foundation of a teleporter on the ground.</summary>
        public readonly int UnminableCells;

        public PlanetProgress(long initialVolume, long inOrbit, long inFlight, long atElevator, long carried,
            int initialCells = 0, int removedCells = 0, int unminableCells = 0)
        {
            InitialVolume = initialVolume;
            InOrbit = inOrbit;
            InFlight = inFlight;
            AtElevator = atElevator;
            Carried = carried;
            InitialCells = initialCells;
            RemovedCells = removedCells;
            UnminableCells = unminableCells;
        }

        /// <summary>Share of the original solid planet that reached orbit, 0..1 (HUD, statistics; not the goal).</summary>
        public double OrbitFraction => InitialVolume <= 0 ? 0 : System.Math.Min(1, (double)InOrbit / InitialVolume);

        /// <summary>Cells that can be mined at all: the planet without the protected zones.</summary>
        public int MinableCells => System.Math.Max(0, InitialCells - UnminableCells);

        /// <summary>Mined share of the minable planet, 0..1: the finale starts at <see cref="ExpeditionEnding.MinedThreshold"/>.</summary>
        public double MinedFraction => Mined(InitialCells, RemovedCells, UnminableCells);

        /// <summary>Allocation-free form of <see cref="MinedFraction"/> for per-frame callers.</summary>
        public static double Mined(int initialCells, int removedCells, int unminableCells)
        {
            int minable = initialCells - unminableCells;
            return minable <= 0 ? 0 : System.Math.Min(1, System.Math.Max(0, (double)removedCells / minable));
        }

        /// <summary>Water and biomass are delivered too but do not count towards the solid-planet quota.</summary>
        public static PlanetProgress Measure(int initialSolidCells, EarthFreight freight, long carried) =>
            Measure(initialSolidCells, 0, 0, freight, carried);

        /// <summary>Full measurement including the mined share (<paramref name="unminableCells"/> still solid and protected).</summary>
        public static PlanetProgress Measure(int initialSolidCells, int removedCells, int unminableCells, EarthFreight freight, long carried)
        {
            long terrain = 0;
            foreach (var material in freight.Program.Materials)
                if (material.Id.IsTerrain()) terrain += freight.Delivered(material.Id);
            return new PlanetProgress((long)initialSolidCells * HarvestInventory.CubicMetre, terrain,
                freight.InFlight, freight.AtDock, carried, initialSolidCells, removedCells, unminableCells);
        }
    }
}
