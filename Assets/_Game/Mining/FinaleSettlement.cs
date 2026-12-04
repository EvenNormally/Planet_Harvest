using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.Machines;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Finale settlement (Plan §8 F1), host and solo only, once right before the finale sequence: no new drone targets,
    /// drones and robots stop, running excavations end (a forced run ends drone cuts, every removed cell is booked
    /// already), open workshop orders are delivered, then every buffer of the automation is settled once through the
    /// direct delivery (<see cref="ExcavationScheduler.DeliverAll"/>: counts for statistics, contracts and the quota,
    /// no volume credits). Settled are drone buffers, robot hoppers (drill robot and every fleet), packets and hoppers of
    /// every beam chain, building stores, salvage capsules and vehicle holds. Backpacks, elevator containers and the cabin
    /// stay as they are (the finale never touched them). Material outside the freight program stays booked where it is.
    /// Every settled cubic metre leaves its container and lands in the delivered line, so the material balance holds;
    /// a second run finds nothing left to book. A guest never settles; it receives the result through the normal sync.
    /// </summary>
    public static class FinaleSettlement
    {
        /// <summary>
        /// Pure core: delivers the freight-program material of every buffer straight to orbit (no volume credits) and
        /// returns the delivered volume (cm³). Other materials stay in their buffer. Null entries are skipped.
        /// </summary>
        public static long Settle(EarthFreight freight, IReadOnlyList<HarvestInventory> buffers)
        {
            if (freight == null || buffers == null) return 0;
            long delivered = 0;
            for (int i = 0; i < buffers.Count; i++)
                if (buffers[i] != null) delivered += ExcavationScheduler.DeliverAll(buffers[i], freight);
            return delivered;
        }

        /// <summary>
        /// Moves the freight-program material of the beam chains, building stores and salvage capsules into
        /// <paramref name="catcher"/> (each may be null), adds every directly held buffer, and settles everything with
        /// <see cref="Settle"/>. Returns the delivered volume (cm³). Whatever the catcher could not deliver stays in it
        /// (cannot happen: it only takes program material); the caller decides where such a rest goes.
        /// </summary>
        public static long SettleAll(EarthFreight freight, List<HarvestInventory> buffers, HarvestInventory catcher,
            Logistics.BeamNetwork beams, Buildings.BuildingLedger buildings, Logistics.SalvageCapsules capsules)
        {
            if (freight == null) return 0;
            buffers ??= new List<HarvestInventory>();
            var program = freight.Program;
            if (catcher != null)
            {
                if (beams) beams.DrainAll(catcher, program);
                buildings?.DrainContents(catcher, program);
                capsules?.DrainTo(catcher, program);
                buffers.Add(catcher);
            }
            return Settle(freight, buffers);
        }

        /// <summary>Scene entry (<c>EarthMining.StartFinale</c>, host and solo, once before <c>Crew.AnnounceFinale</c>).</summary>
        public static void Run(EarthMining miner)
        {
            if (!miner || miner.Elevator == null) return;
            if (miner.Crew != null && miner.Crew.IsGuest) return;
            var freight = miner.Elevator.Freight;

            // 1. Stop: no new drone targets, robots halt (a halted giant robot cancels its stroke job).
            bool active = false;
            var drones = miner.Drones;
            if (drones)
            {
                active |= drones.Active;
                drones.StopForFinale();
            }
            if (miner.Robot && miner.Robot.Robot != null) active |= Halt(miner.Robot.Robot);
            active |= HaltFleet(miner.Fleet);
            active |= HaltFleet(miner.Precision);
            active |= HaltFleet(miner.Sweepers);

            // 2. Running excavations end now (dynamite, vehicles, swarms run to their end; drone cuts end at once).
            if (miner.Excavations) miner.Excavations.CompleteAll();
            // 3. Open workshop orders count as delivered.
            if (miner.Vehicles) miner.Vehicles.CompleteOrders();

            // 4. One settlement of every buffer through the direct delivery.
            var buffers = new List<HarvestInventory>(32);
            if (drones)
                for (int i = 0; i < drones.State.Count; i++) buffers.Add(drones.State[i].Buffer);
            if (miner.Robot && miner.Robot.Robot != null) buffers.Add(miner.Robot.Robot.Hopper);
            AddFleet(buffers, miner.Fleet);
            AddFleet(buffers, miner.Precision);
            AddFleet(buffers, miner.Sweepers);
            if (miner.Vehicles)
                for (int k = 0; k < VehicleBay.Count; k++)
                {
                    var hold = miner.Vehicles.Cargo((VehicleKind)k);
                    if (hold != null) buffers.Add(hold);
                }
            var catcher = new HarvestInventory(MinerSnapshot.DeveloperPackLimit);
            SettleAll(freight, buffers, catcher, miner.Beams, miner.Buildings ? miner.Buildings.Ledger : null, miner.Capsules);
            // Never expected (the catcher only takes program material): a rest would otherwise leave the balance.
            if (catcher.Amount > 0) miner.Capsules.Drop(miner.Elevator.FootLocal, catcher);

            if (active) miner.Notify(UI.Localization.Text(global::PlanetHarvest.Drones.DroneSettings.FleetReturnsKey));
        }

        /// <summary>Stops a working or waiting (full) robot; true if it was active.</summary>
        private static bool Halt(DrillRobot robot)
        {
            if (robot == null || (robot.State != RobotState.Working && robot.State != RobotState.Full)) return false;
            robot.Toggle();
            return true;
        }

        private static bool HaltFleet(GiantRobotFleet fleet)
        {
            if (!fleet || fleet.Replica) return false;
            bool active = false;
            for (int i = 0; i < fleet.Count; i++)
            {
                var robot = fleet.Robot(i);
                if (robot == null || (robot.State != RobotState.Working && robot.State != RobotState.Full)) continue;
                robot.Toggle();
                active = true;
            }
            return active;
        }

        private static void AddFleet(List<HarvestInventory> buffers, GiantRobotFleet fleet)
        {
            if (!fleet) return;
            for (int i = 0; i < fleet.Count; i++)
            {
                var robot = fleet.Robot(i);
                if (robot != null) buffers.Add(robot.Hopper);
            }
        }
    }
}
