using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// Runs the backpack uplink of ONE crew slot (create one driver per backpack: host/solo and guest). Host or solo only:
    /// the guest never runs it, the host moves the guest's backpack with the same rule. Plain class without Unity objects,
    /// so frame time, stage and location come in as arguments. Owns its <see cref="UplinkClock"/> (reset off the planet and
    /// at stage 0) and the order buffer, so a tick allocates nothing. After every tick it sends a container that already
    /// holds the whole contract rest (<see cref="PackUplink.ContractRemainderReady"/> → <see cref="EarthFreight.Ship"/>);
    /// Ship never queues a material twice.
    /// </summary>
    public sealed class PackUplinkDriver
    {
        private readonly UplinkClock clock = new UplinkClock();
        private readonly MaterialId[] order = PackUplink.CreateScratch();

        /// <summary>Volume moved in the last call (all its ticks together).</summary>
        public long LastMoved { get; private set; }
        /// <summary>First blocked material of the last tick, or None.</summary>
        public MaterialId LastBlocked { get; private set; }
        /// <summary>Material whose contract rest the last call sent up (toast), or None.</summary>
        public MaterialId LastShipped { get; private set; }
        /// <summary>Total volume this driver moved since its creation (diagnostics, tests).</summary>
        public long TotalMoved { get; private set; }

        /// <summary>
        /// One frame. <paramref name="onPlanet"/> false (station, teleport, loading) pauses and resets the clock; stage 0
        /// switches the uplink off. Returns the HUD state after the frame.
        /// </summary>
        public UplinkStatus Tick(float dt, bool onPlanet, int level, HarvestInventory pack, EarthFreight freight)
        {
            LastMoved = 0;
            LastBlocked = MaterialId.None;
            LastShipped = MaterialId.None;
            if (level <= 0 || pack == null || freight == null)
            {
                clock.Reset();
                return UplinkStatus.Off;
            }
            if (!onPlanet)
            {
                clock.Reset();
                return UplinkStatus.Paused;
            }
            int ticks = clock.Ticks(dt);
            long budget = PackUplink.BudgetPerTick(level);
            for (int i = 0; i < ticks; i++)
            {
                var result = PackUplink.Step(pack, freight, budget, order);
                LastMoved += result.Moved;
                LastBlocked = result.Blocked;
                if (result.NothingDeliverable) break;
            }
            TotalMoved += LastMoved;
            if (ticks > 0)
            {
                var ready = PackUplink.ContractRemainderReady(freight);
                if (ready != MaterialId.None && freight.Ship(ready)) LastShipped = ready;
            }
            return PackUplink.Status(pack, freight, level);
        }

        /// <summary>Drops the collected time (load, teleport, crew change). Holds no material, so nothing is lost.</summary>
        public void Reset()
        {
            clock.Reset();
            LastMoved = 0;
            LastBlocked = MaterialId.None;
            LastShipped = MaterialId.None;
        }
    }
}
