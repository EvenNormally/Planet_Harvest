using System;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Time rules of the logistics (pure). Order of one frame, set by the execution orders of the components: producers and
    /// the lift (0), then the beam network (<see cref="NetworkOrder"/>), then the buildings with pumps and couriers
    /// (<see cref="BuildingOrder"/>).
    /// </summary>
    public static class LogisticsClock
    {
        public const int NetworkOrder = 10, BuildingOrder = 20;

        /// <summary>Most simulation steps made up for in one frame; time beyond them is dropped, not caught up.</summary>
        public const int MaxStepsPerFrame = 4;

        /// <summary>Frame time the simulation may use: after a hitch at most <see cref="MaxStepsPerFrame"/> steps.</summary>
        public static float Limit(float frameSeconds, float stepSeconds) =>
            frameSeconds > 0 && stepSeconds > 0 ? Math.Min(frameSeconds, MaxStepsPerFrame * stepSeconds) : 0;
    }
}
