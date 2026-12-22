using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// 91: co-op. The scenario lets a probe guest join over a local link (<see cref="GuestProbe"/>): late join into a changed
    /// world, building, a doubled request, mining, leaving and coming back. Two real game windows stay a check by hand.
    /// </summary>
    internal sealed class CrewStation : DigStation
    {
        /// <summary>Own port: the crew port may be held by another running game.</summary>
        private const int ProbePort = 24797;
        private const string ProbeId = "testwelt-probe";

        private readonly List<(string key, bool ok)> steps = new List<(string, bool)>();
        private GuestProbe probe;
        private double expectedCells = -1, cells, expectedBuildings, buildings, worldKilobytes;

        public CrewStation() : base("91")
        {
            Scenario("probe", Probe);
            Scenario("host", () => { if (!Miner.Crew.Hosting) Miner.Crew.Host(); });
            Scenario("stop", Stop);
        }

        internal override void OnBuild()
        {
            steps.Clear();
            expectedCells = -1;
        }

        internal override void OnClear() => End();

        private void End()
        {
            probe?.Dispose();
            probe = null;
        }

        private void Stop()
        {
            End();
            if (Miner.Crew.Hosting) Miner.Crew.StopSession();
        }

        private IEnumerator Wait(Func<bool> until, float seconds)
        {
            for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end && !until();)
            {
                probe?.Tick();
                yield return null;
            }
        }

        private bool Count(int count) => Miner.Crew.GuestCount == count;

        private IEnumerator Probe()
        {
            if (Miner.Crew.Hosting) { Notes.Add("Es läuft schon eine Sitzung"); yield break; }
            OnBuild();
            End();
            RefillGround();
            // Changed before anybody joins: a late guest has to get it.
            Dig(new ExcavationShape(Local(4, 0, 2), Local(4, -2, 2), 2));
            Miner.Crew.Host(ProbePort);
            if (!Miner.Crew.Hosting) { Notes.Add("Port " + ProbePort + " ist belegt"); yield break; }
            probe = new GuestProbe(Kit.Planet, ProbeId, Kit.Miner.Beams.Settings);
            probe.Join(ProbePort);
            for (var wait = Wait(() => probe.Ready, 15); wait.MoveNext();) yield return null;
            steps.Add(("joined", probe.Ready && Count(1)));
            if (!probe.Ready) { Stop(); yield break; }
            int seat = probe.Seat;
            worldKilobytes = Miner.Crew.LastWorldBytes / 1024.0;

            // The guest builds on the meadow; the same request again must not build twice.
            var meadow = TestWorldLayout.Plot("51");
            Vector3 place = Kit.At(meadow, 0, -8), feet = Kit.At(meadow, 0, -13), up = Kit.Up(feet);
            int before = Kit.Buildings.Count;
            void Aim(CrewPacket p)
            {
                p.choice = (int)BuildingKind.Survey;
                p.target = Kit.Local(place);
                p.points = new[] { Kit.ToElevator(p.target).normalized, Vector3.zero };
            }
            probe.Send("building_place", feet, up, place - feet - up, Aim);
            probe.Send("building_place", feet, up, place - feet - up, Aim);
            for (var wait = Wait(() => Kit.Buildings.Count > before && probe.Buildings?.buildings?.Length > before && probe.Notice != null, 5); wait.MoveNext();) yield return null;
            steps.Add(("guestBuilt", Kit.Buildings.Count == before + 1));
            steps.Add(("doubleRefused", probe.Notice != null && probe.Notice.StartsWith("place.", StringComparison.Ordinal)));

            // The guest mines a cell; the host's cut at the same cell comes too late and books nothing.
            Vector3 stand = At(-4, -3), down = -Kit.Up(stand);
            Vector3Int cell = default;
            bool aimed = Physics.Raycast(stand - down * 1.7f, down, out var hit, 4, PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
            if (aimed) cell = Kit.Planet.CellAt(hit);
            var pack = Miner.Crew.PackOnPlanet(seat, out _);
            long had = pack?.Amount ?? 0;
            probe.Send("cut", stand, -down, down, p => p.contact = cell);
            for (var wait = Wait(() => !Data.IsSolid(cell) && probe.Cells.Contains(cell), 5); wait.MoveNext();) yield return null;
            var late = NewBin();
            Dig(ExcavationShape.Sphere((Vector3)cell + Vector3.one * .5f, .4f), All, late);
            pack = Miner.Crew.PackOnPlanet(seat, out _);
            steps.Add(("guestMined", aimed && !Data.IsSolid(cell) && pack != null && pack.Amount > had));
            steps.Add(("noDoubleCut", late.Amount == 0));

            // Everything the host has mined and built is known to the guest.
            for (var wait = Wait(() => probe.Cells.Count == Data.RemovedCount, 5); wait.MoveNext();) yield return null;
            expectedCells = Data.RemovedCount;
            cells = probe.Cells.Count;
            expectedBuildings = Kit.Buildings.Count;
            buildings = probe.Buildings?.buildings?.Length ?? 0;

            // Leaves and comes back: same seat, same backpack.
            long carried = pack?.Amount ?? 0;
            End();
            for (var wait = Wait(() => Count(0), 10); wait.MoveNext();) yield return null;
            steps.Add(("guestLeft", Count(0)));
            probe = new GuestProbe(Kit.Planet, ProbeId, Kit.Miner.Beams.Settings);
            probe.Join(ProbePort);
            for (var wait = Wait(() => probe.Ready, 15); wait.MoveNext();) yield return null;
            pack = Miner.Crew.PackOnPlanet(seat, out _);
            steps.Add(("seatKept", probe.Ready && probe.Seat == seat && pack != null && pack.Amount == carried));

            var built = Kit.Find(new[] { meadow }, BuildingKind.Survey, 1);
            if (built != null) Miner.Buildings.RemoveFor(built.Id, NewBin(), Miner.RiderId);
            Stop();
        }

        internal override void OnTick(float seconds) => probe?.Tick();

        internal override void Collect(StationReport report)
        {
            report.Info("testworld.row.hosting", Miner.Crew.Hosting ? 1 : 0, StationUnit.YesNo);
            report.Info("testworld.row.guests", Miner.Crew.GuestCount);
            foreach (var (key, ok) in steps) report.Check("testworld.row." + key, ok);
            if (expectedCells < 0) return;
            report.Compare("testworld.row.guestCells", expectedCells, cells, StationUnit.None);
            report.Compare("testworld.row.guestBuildings", expectedBuildings, buildings, StationUnit.None);
            report.Info("testworld.row.joinSize", worldKilobytes);
        }
    }

    /// <summary>101: saves, changes the world, loads and compares every part of the state with the saved one.</summary>
    internal sealed class SaveStation : DigStation
    {
        private readonly List<(string key, bool same)> parts = new List<(string, bool)>();
        private bool changed;

        public SaveStation() : base("101") => Scenario("roundtrip", RoundTrip);

        internal override void OnBuild() => parts.Clear();

        private static string FilePath => Path.Combine(TestGround.SaveFolder, "rundlauf.json");

        private void RoundTrip()
        {
            parts.Clear();
            var crew = Miner.Crew;
            crew.Save(FilePath);
            if (crew.Status != UI.Localization.Text("crew.saved")) { Notes.Add("Speichern: " + crew.Status); return; }
            var saved = ExpeditionSnapshot.Read(FilePath);
            int removed = Data.RemovedCount;

            // Something of every kind: ground, a vehicle, a building switched off, a chain's load, credits.
            Dig(new ExcavationShape(Local(2, 0, 1), Local(2, -2, 1), 2));
            Kit.PutVehicle(VehicleKind.HoverBike, At(-3, -1), Kit.Planet.transform.forward, -1, World.Ledger);
            for (int i = 0; i < Kit.Buildings.Count; i++)
                if (Kit.Buildings[i].Kind == BuildingKind.Buffer) { Miner.Buildings.SwitchFor(Kit.Buildings[i].Id, true, Miner.RiderId); break; }
            foreach (var line in Kit.Beams.Lines) if (line.Chain.Hopper.Amount > 0) { line.Chain.Hopper.Empty(); break; }
            Kit.Freight.Spend(1000);
            var other = crew.Capture(true);
            changed = Data.RemovedCount > removed && !Same(saved.vehicles, other.vehicles) && !Same(saved.buildings, other.buildings) &&
                !Same(saved.freight, other.freight);

            crew.Load(FilePath);
            if (crew.Status != UI.Localization.Text("crew.loaded")) { Notes.Add("Laden: " + crew.Status); return; }
            var loaded = crew.Capture(true);
            Add("ground", Data.RemovedCount == removed && saved.terrain == loaded.terrain);
            Add("vehicles", Same(saved.vehicles, loaded.vehicles));
            Add("buildings", Same(saved.buildings, loaded.buildings));
            Add("chains", Same(saved.logistics, loaded.logistics));
            Add("robots", Same(saved.fleet, loaded.fleet) && Same(saved.precision, loaded.precision) && Same(saved.sweepers, loaded.sweepers));
            Add("freight", Same(saved.freight, loaded.freight));
            Add("rest", Same(saved.capsules, loaded.capsules) && Same(saved.waterWorks, loaded.waterWorks) && Same(saved.sites, loaded.sites) &&
                saved.modules?.Length == loaded.modules?.Length && Same(saved.host, loaded.host));
            Add("ownWorld", saved.world.StartsWith("testwelt/", StringComparison.Ordinal));
        }

        private void Add(string key, bool same) => parts.Add((key, same));

        internal override void Collect(StationReport report)
        {
            if (parts.Count == 0) return;
            report.Check("testworld.row.saved.changed", changed);
            foreach (var (key, same) in parts) report.Check("testworld.row.saved." + key, same);
        }

        // ------------------------------------------------------------------ comparison

        private bool Same<T>(T[] a, T[] b)
        {
            int count = a?.Length ?? 0;
            if (count != (b?.Length ?? 0)) return false;
            for (int i = 0; i < count; i++) if (!Same((object)a[i], b[i])) return false;
            return true;
        }

        private bool Same(object a, object b)
        {
            if (a == null || b == null) return a == b;
            string x = JsonUtility.ToJson(a), y = JsonUtility.ToJson(b);
            int at = Difference(x, y);
            if (at >= 0) Debug.Log($"[Testwelt] {a.GetType().Name}: …{Cut(x, at)}… statt …{Cut(y, at)}…");
            return at < 0;
        }

        private static string Cut(string s, int at) => s.Substring(Mathf.Max(0, at - 60), Mathf.Min(120, s.Length - Mathf.Max(0, at - 60)));

        /// <summary>First place where two JSON texts differ by more than rounding, -1 = equal.</summary>
        private static int Difference(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (Digit(a[i]) && Digit(b[j]))
                {
                    int from = i, other = j;
                    while (i < a.Length && Digit(a[i])) i++;
                    while (j < b.Length && Digit(b[j])) j++;
                    if (string.CompareOrdinal(a, from, b, other, Mathf.Max(i - from, j - other)) == 0) continue;
                    if (!double.TryParse(a.Substring(from, i - from), NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ||
                        !double.TryParse(b.Substring(other, j - other), NumberStyles.Float, CultureInfo.InvariantCulture, out double y) ||
                        Math.Abs(x - y) > 2e-3) return from;
                }
                else if (a[i++] != b[j++]) return i - 1;
            }
            return i == a.Length && j == b.Length ? -1 : i;
        }

        private static bool Digit(char c) => c >= '0' && c <= '9' || c == '-' || c == '.' || c == 'e' || c == 'E' || c == '+';
    }
}
