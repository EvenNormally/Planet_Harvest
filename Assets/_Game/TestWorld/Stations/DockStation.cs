using System.Collections;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// 29: cargo dock (ENTSCHEIDUNGEN.md #305). A dock with a chain from its outlet into a buffer store; the hauler is put on
    /// its pad. Unload, load, unload with a rider on it (#474), drive away (leaving the pad ends the transfer at once) and a
    /// full buffer that holds the rest in the hold. Hold, buffer, chain and port must always add up to what was conjured.
    /// </summary>
    internal sealed class DockStation : DriveStation
    {
        private const VehicleKind Hauler = VehicleKind.HoverHauler;
        private const MaterialId Titanium = MaterialId.Titanium;
        private double unloaded = -1, loaded = -1, keptAway = -1, keptFull = -1, ridden = -1, toLoad;
        private bool stopsAway, blocked, shownRidden;

        public DockStation() : base("29")
        {
            Scenario("unload", Unload);
            Scenario("load", Load);
            Scenario("ridden", Ridden);
            Scenario("away", Away);
            Scenario("full", Full);
        }

        public override StationBudget Budget => new StationBudget().Beam(1, 4).Build(BuildingKind.CargoDock).Build(BuildingKind.Buffer);

        private Building Dock => Kit.Find(Plots, BuildingKind.CargoDock, 0);

        internal override void OnBuild()
        {
            unloaded = loaded = keptAway = keptFull = ridden = -1;
            int id = Kit.Place(BuildingKind.CargoDock, Place, -2, 0);
            if (id == 0) { Notes.Add("Frachtdock abgelehnt: " + Kit.LastReason); return; }
            int store = Kit.Place(BuildingKind.Buffer, Place, 11, -4);
            if (store == 0) { Notes.Add("Pufferlager abgelehnt: " + Kit.LastReason); return; }
            Kit.ChainFrom("Frachtdock → Pufferlager", id, 0, 0, store);
            Rebase();
        }

        private void Rebase()
        {
            Audit.BeginCount();
            Kit.Count(Plots, Audit);
            Audit.Count(Bay.Cargo(Hauler));
            Audit.Rebase();
        }

        private bool Mode(DockMode mode)
        {
            var dock = Dock;
            if (dock == null) return false;
            if (DockRules.Mode(dock.Config) == mode) return true;
            if (Kit.Buildings.SetConfig(dock.Id, DockRules.WithMode(dock.Config, mode))) return true;
            Notes.Add("Betriebsart abgelehnt");
            return false;
        }

        /// <summary>Puts the hauler in the middle of the dock's pad with <paramref name="cubicMetres"/> of titanium aboard.</summary>
        private bool Park(double cubicMetres)
        {
            var dock = Dock;
            if (dock == null || !Miner.Buildings.TryPadCentre(dock.Id, out var pad)) { Notes.Add("Standfläche fehlt"); return false; }
            Vector2 at = TestWorldLayout.Local(Place, pad);
            Put(Hauler, at.x, at.y, 90);
            Rebase();
            if (cubicMetres > 0) Feed(Bay.Cargo(Hauler), Titanium, cubicMetres);
            if (Miner.Buildings.TryDocked(dock, out var kind) && kind == Hauler) return true;
            Notes.Add("Transporter steht nicht auf der Standfläche");
            return false;
        }

        private IEnumerator Unload()
        {
            if (!Mode(DockMode.Unload) || !Park(600)) yield break;
            var hold = Bay.Cargo(Hauler);
            for (float end = Time.time + 20; Time.time < end && hold.Amount > 0;) yield return null;
            unloaded = 600 - Metres(hold.Amount);
        }

        private IEnumerator Load()
        {
            var dock = Dock;
            if (dock == null || !Mode(DockMode.Load) || !Park(0)) yield break;
            Feed(dock.Content, Titanium, 400);
            // A rest from unloading goes aboard as well.
            toLoad = Metres(dock.Content.AmountOf(Titanium));
            var hold = Bay.Cargo(Hauler);
            for (float end = Time.time + 20; Time.time < end && dock.Content.AmountOf(Titanium) > 0;) yield return null;
            loaded = Metres(hold.AmountOf(Titanium));
            Mode(DockMode.Unload);
        }

        /// <summary>A hauler somebody sits on is unloaded like a parked one, and the dock shows that it works.</summary>
        private IEnumerator Ridden()
        {
            if (!Mode(DockMode.Unload) || !Park(300)) yield break;
            var hold = Bay.Cargo(Hauler);
            int seat = Board(Hauler);
            if (seat < 0) yield break;
            shownRidden = false;
            for (float end = Time.time + 20; Time.time < end && hold.Amount > 0;)
            {
                shownRidden |= Miner.Buildings.DockingOf(Hauler) == DockActivity.Unloading && Miner.Buildings.DockLumps > 0;
                yield return null;
            }
            ridden = 300 - Metres(hold.Amount);
            Bay.Pose(Hauler, out var at, out var turn);
            Bay.Dismount(seat, at + Kit.Up(at) * 1.1f, turn);
        }

        /// <summary>Leaving the pad ends the transfer: the hold keeps what it still has.</summary>
        private IEnumerator Away()
        {
            if (!Mode(DockMode.Unload) || !Park(1200)) yield break;
            var hold = Bay.Cargo(Hauler);
            for (float end = Time.time + .6f; Time.time < end;) yield return null;
            // Twelve metres beside the pad, as if driven off (its hold stays as it is).
            Vector2 at = Where(Hauler);
            Bay.Pose(Hauler, out var pose, out var turn);
            Bay.SetPose(Hauler, pose + At(at.x - 12, at.y) - At(at.x, at.y), turn);
            yield return null;
            long left = hold.Amount;
            for (float end = Time.time + 2; Time.time < end;) yield return null;
            stopsAway = hold.Amount == left && left > 0 && Miner.Buildings.DockingOf(Hauler) == DockActivity.Idle;
            keptAway = Metres(hold.Amount);
        }

        /// <summary>A nearly full buffer: the dock fills it, then the rest waits in the hold.</summary>
        private IEnumerator Full()
        {
            var dock = Dock;
            if (dock == null || !Mode(DockMode.Unload)) yield break;
            Kit.Buildings.SetSwitchedOff(dock.Id, true);
            if (!Park(400)) yield break;
            Feed(dock.Content, Titanium, Metres(dock.Content.Free) - 100);
            Kit.Buildings.SetSwitchedOff(dock.Id, false);
            var hold = Bay.Cargo(Hauler);
            for (float end = Time.time + 3; Time.time < end && dock.Content.Free > 0;) yield return null;
            // The chain draws a little meanwhile: what is left aboard waits for room.
            blocked = DockRules.Blocked(dock, hold, Miner.Elevator.Freight.Program) || hold.Amount == 0;
            keptFull = Metres(hold.Amount);
        }

        internal override void Collect(StationReport report)
        {
            var dock = Dock;
            report.Check("testworld.row.dockStands", dock != null);
            var line = dock != null ? Kit.Beams.Lines.Count > 0 ? FromDock(dock) : null : null;
            report.Check("testworld.row.connected", line != null && Kit.Beams.IsConnected(line));
            Audit.BeginCount();
            Kit.Count(Plots, Audit);
            Audit.Count(Bay.Cargo(Hauler));
            Audit.Report(report, "testworld.row.balance");
            if (dock != null) report.Info("testworld.row.dockBuffer", Metres(dock.Content.Amount), StationUnit.CubicMetres);
            report.Info("testworld.row.inHold", Metres(Bay.Cargo(Hauler).Amount), StationUnit.CubicMetres);
            if (unloaded >= 0) report.Compare("testworld.row.dockUnloaded", 600, unloaded);
            if (loaded >= 0) report.Compare("testworld.row.dockLoaded", toLoad, loaded);
            if (ridden >= 0)
            {
                report.Compare("testworld.row.dockUnloadedRidden", 300, ridden);
                report.Check("testworld.row.dockShowsWork", shownRidden);
            }
            if (keptAway >= 0) report.Check("testworld.row.dockStopsAway", stopsAway);
            if (keptFull >= 0) report.Check("testworld.row.dockWaitsFull", blocked);
        }

        private BeamLine FromDock(Building dock)
        {
            var link = new BeamLinkRef(BeamDevice.Building, dock.Id, 0);
            foreach (var line in Kit.Beams.Lines) if (line.Feeds(link)) return line;
            return null;
        }
    }
}
