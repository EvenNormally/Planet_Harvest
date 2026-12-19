using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>Stations of the test ground (<see cref="TestGroundScenario"/>), in the order of the panel.</summary>
    public enum TestStation
    {
        Transport = 0,
        Sorter = 1,
        Merger = 2,
        Courier = 3,
        Robots = 4,
        Vehicles = 5,
        Buildings = 6
    }

    /// <summary>
    /// The test ground (<see cref="TestGround"/>): unlocks everything through the developer cheats and builds ready-made
    /// stations around the elevator through the real host calls (registry, beam network, robot fleets, courier rules), so
    /// every station follows the game's rules and the user can try each mechanic at once: a chain into a buffer store and
    /// from there to the stone port, a sorter splitting stone and soil (soil to its port, stone on to a merger that a
    /// second chain also feeds), a drone courier route, one robot of each type at a depot, every vehicle parked at the
    /// base and the other grid buildings. Stores and hoppers are filled with conjured material (developer session, the
    /// save would skip the balance check; the test ground never saves anyway). What a rule refuses is listed in
    /// <see cref="Notes"/>. Host or solo only. Deterministic: the layout follows the elevator's ports and fixed angles.
    /// </summary>
    public sealed class TestGroundScenario
    {
        /// <summary>A station: its main point and where a teleport puts the player (both planet-local).</summary>
        public sealed class Site
        {
            public TestStation Station;
            public Vector3 Anchor;
            public bool Placed;
        }

        private const long Unit = HarvestInventory.CubicMetre;
        /// <summary>Distance of the stations from the elevator axis (m).</summary>
        private const float PortStationDistance = 34, CourierNear = 46, CourierFar = 92, RobotDistance = 62, GiantDistance = 104,
            BuildingsStart = 40, BuildingsStep = 15;

        private readonly EarthMining miner;
        private readonly ScenarioKit kit;
        private Vector3 centre, up, side, other;
        private readonly Site[] sites = new Site[7];

        public readonly List<string> Notes = new List<string>();
        public IReadOnlyList<Site> Sites => sites;
        public bool Built { get; private set; }
        public bool DeveloperPath { get; private set; }
        public float SetupSeconds { get; private set; }

        public int BufferId { get; private set; }
        public int SorterId { get; private set; }
        public int MergerId { get; private set; }
        public int SenderId { get; private set; }
        public int ReceiverId { get; private set; }
        public int DepotId { get; private set; }
        public readonly List<int> OtherBuildings = new List<int>();
        public BeamLine IntoBuffer { get; private set; }
        public BeamLine BufferToPort { get; private set; }
        public BeamLine IntoSorter { get; private set; }
        public BeamLine SoilToPort { get; private set; }
        public BeamLine StoneToMerger { get; private set; }
        public BeamLine IntoMerger { get; private set; }
        public int StonePort { get; private set; }
        public int SoilPort { get; private set; }

        private TestGroundScenario(EarthMining miner)
        {
            this.miner = miner;
            kit = new ScenarioKit(miner);
            for (int i = 0; i < sites.Length; i++) sites[i] = new Site { Station = (TestStation)i };
        }

        public EarthMining Miner => miner;
        private EarthFreight Freight => miner.Elevator.Freight;
        private BeamNetwork Beams => miner.Beams;

        public Site SiteOf(TestStation station) => sites[(int)station];

        /// <summary>Builds the test ground once. Never throws; failures are listed in <see cref="Notes"/>.</summary>
        public static TestGroundScenario Build(EarthMining miner)
        {
            var run = new TestGroundScenario(miner);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try { run.BuildAll(); }
            catch (Exception e)
            {
                run.Notes.Add("Aufbau abgebrochen: " + e.GetType().Name + " · " + e.Message);
                Debug.LogException(e);
            }
            run.SetupSeconds = clock.ElapsedMilliseconds / 1000f;
            return run;
        }

        private void BuildAll()
        {
            if (miner.Crew != null && miner.Crew.IsGuest) { Notes.Add("Gast-Sitzung: kein Aufbau"); return; }
            DeveloperMode.Tainted = true;
            Unlock();
            Frame();
            TransportStation();
            SorterStation();
            CourierStation();
            RobotStation();
            VehicleStation();
            BuildingStation();
            StartRobots();
            Refill();
            DeveloperMode.Tainted = true;
            Built = true;
        }

        // ------------------------------------------------------------------ unlocks

        private void Unlock()
        {
            var freight = Freight;
            var dev = miner.GetComponent<DeveloperMode>();
            DeveloperPath = DeveloperMode.Allowed && dev;
            if (!DeveloperPath) { Notes.Add("Entwicklermodus nicht erlaubt: keine Freischaltungen"); return; }
            dev.UnlockBuildings();
            // Robots unlock by contracts too; the giant is not part of the building unlock.
            int needed = Mathf.Max(miner.Fleet ? miner.Fleet.Spec.UnlockAfterContracts : 0,
                Mathf.Max(miner.Sweepers ? miner.Sweepers.Spec.UnlockAfterContracts : 0, miner.Precision ? miner.Precision.Spec.UnlockAfterContracts : 0));
            needed = Mathf.Min(needed, freight.Program.Contracts.Count);
            if (needed > freight.CompletedContracts && !dev.SetCampaignStage(needed)) Notes.Add($"Kampagnenstufe {needed} abgelehnt");
            foreach (var spec in freight.Program.Materials) freight.Unlocks.Unlock(spec.Id);
            if (!dev.SetCredits(1000000000L)) Notes.Add("Credits abgelehnt");
            for (int v = 0; v < VehicleBay.Count; v++)
                if (!dev.UnlockVehicle((VehicleKind)v)) Notes.Add($"Fahrzeug {(VehicleKind)v} abgelehnt");
            for (int t = 1; t < MiningTools.Count; t++) dev.SetToolOwned((MiningTool)t, true);
            var catalog = miner.Equipment.UpgradeCatalog;
            for (int a = 0; a < UpgradeCatalog.AxisCount; a++) dev.SetUpgradeLevel((UpgradeAxis)a, catalog.MaxLevel((UpgradeAxis)a));
            dev.GrantAllSkills();
            var beams = Beams;
            for (int i = 0; i < BeamTiers.Highest && beams.License < BeamTiers.Highest; i++)
                if (!beams.TryBuyLicense(freight, out string reason)) { Notes.Add("Strahllizenz: " + reason); break; }
            beams.BuildTier = beams.License;
        }

        // ------------------------------------------------------------------ layout

        /// <summary>Frame at the elevator axis (planet-local): radial up and two ground directions.</summary>
        private void Frame()
        {
            centre = kit.Local(miner.Elevator.transform.position);
            up = centre.normalized;
            side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            other = Vector3.Cross(up, side);
            StonePort = PortOf(MaterialId.Stone);
            SoilPort = PortOf(MaterialId.Soil);
        }

        /// <summary>Planet-local point at a distance from the elevator axis and an angle (degrees from the frame's side).</summary>
        private Vector3 Around(float degrees, float distance)
        {
            float a = degrees * Mathf.Deg2Rad;
            return centre + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * distance;
        }

        /// <summary>Angle of a planet-local point around the elevator axis (degrees).</summary>
        private float AngleOf(Vector3 local)
        {
            Vector3 flat = Vector3.ProjectOnPlane(local - centre, up);
            return Mathf.Atan2(Vector3.Dot(flat, other), Vector3.Dot(flat, side)) * Mathf.Rad2Deg;
        }

        private int PortOf(MaterialId material)
        {
            int port = Freight.Program.IndexOf(material) + 1;
            if (port <= 0 || port > Beams.PortCount) { Notes.Add($"Kein Port für {material}"); return 0; }
            return port;
        }

        private float PortAngle(int port, float fallback) => port > 0 ? AngleOf(kit.Local(Beams.PortPoint(port))) : fallback;

        /// <summary>The first of the fixed angles that keeps 40° from every angle already used.</summary>
        private float FreeAngle(List<float> used)
        {
            float start = used.Count > 0 ? used[0] : 0;
            for (int step = 1; step < 12; step++)
                foreach (int sign in new[] { 1, -1 })
                {
                    float candidate = start + sign * step * 30;
                    bool clear = true;
                    foreach (float taken in used) clear &= Mathf.Abs(Mathf.DeltaAngle(candidate, taken)) >= 40;
                    if (!clear) continue;
                    used.Add(candidate);
                    return candidate;
                }
            float last = start + 180;
            used.Add(last);
            return last;
        }

        private readonly List<float> usedAngles = new List<float>();

        /// <summary>Places a grid building near a planet-local point (spiral of candidates); 0 if every spot is refused.</summary>
        private int PlaceNear(BuildingKind kind, Vector3 local, Vector3 facing)
        {
            Vector3 n = local.normalized;
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 b = Vector3.Cross(n, a);
            string reason = null;
            for (int ring = 0; ring <= 5; ring++)
            {
                int count = ring == 0 ? 1 : 8;
                for (int k = 0; k < count; k++)
                {
                    float angle = k * Mathf.PI / 4 + ring * .4f;
                    Vector3 spot = local + (a * Mathf.Cos(angle) + b * Mathf.Sin(angle)) * ring * 3.5f;
                    int id = kit.PlaceBuildingAt(kind, spot, facing, out _);
                    if (id > 0) return id;
                    reason ??= kit.LastReason;
                }
            }
            Notes.Add($"{kind}: abgelehnt ({reason ?? "kein Boden"})");
            return 0;
        }

        private Vector3 FacingElevator(Vector3 local) => Vector3.ProjectOnPlane(centre - local, local.normalized);

        private Vector3 RootOf(int id)
        {
            var root = miner.Buildings.RootOf(id);
            return root ? kit.Local(root.position) : Vector3.zero;
        }

        private void Mark(TestStation station, Vector3 local)
        {
            var site = sites[(int)station];
            site.Anchor = local;
            site.Placed = true;
        }

        private IBeamSource SourceOf(int id, int outlet)
        {
            foreach (var source in Beams.Sources)
                if (source.Device == BeamDevice.Building && source.SourceId == id && source.Outlet == outlet) return source;
            return null;
        }

        // ------------------------------------------------------------------ chains

        /// <summary>
        /// A chain from a hopper at <paramref name="hopperAt"/> (world) to port <paramref name="port"/> or the inlet of
        /// building <paramref name="endpoint"/>: masts towards the target until the last one binds. The hopper draws only
        /// from <paramref name="feeder"/> (or from nothing when null: filled by hand). Null when it could not be connected
        /// (the open chain is taken down again).
        /// </summary>
        private BeamLine BuildChain(string name, Vector3 hopperAt, int port, int endpoint, IBeamSource feeder)
        {
            var beams = Beams;
            if (beams.Active != null && !kit.Abandon(beams.Active)) { Notes.Add(name + ": offene Kette blockiert"); return null; }
            if (port <= 0 && endpoint <= 0) { Notes.Add(name + ": kein Ziel"); return null; }
            var target = endpoint > 0 ? beams.FindEndpoint(endpoint) : null;
            if (endpoint > 0 && target == null) { Notes.Add(name + ": Ziel nimmt keine Kette"); return null; }
            Vector3 aim = target != null ? target.InletPosition : beams.PortPoint(port);
            beams.BuildTier = beams.License;
            Vector3 toward = kit.Flat(hopperAt, aim).normalized;
            Vector3 across = Vector3.Cross(kit.Up(hopperAt), toward);
            bool hopper = false;
            foreach (float shift in new[] { 0f, 2, -2, 4, -4 })
                if (kit.BuildNode(hopperAt + across * shift, 0)) { hopper = true; break; }
            if (!hopper) { Notes.Add($"{name}: Trichter abgelehnt ({kit.LastReason})"); return null; }
            var line = beams.Lines[beams.Lines.Count - 1];
            // Only the wanted source: the hopper's proposals (#233) are taken back.
            for (int f = line.FeederList.Count - 1; f >= 0; f--) beams.TryUnlinkFeeder(line, line.FeederList[f]);
            if (feeder != null && !beams.TryLinkFeeder(line, BeamNetwork.LinkOf(feeder), out string refusal))
                Notes.Add($"{name}: Quelle nicht verknüpft ({refusal})");
            for (int i = 0; i < 20 && beams.Active == line; i++)
            {
                Vector3 last = beams.LastFoot;
                Vector3 way = kit.Flat(last, aim);
                float distance = way.magnitude;
                float reach = beams.RangeOf(line.Tier(line.MastCount));
                float portRange = beams.PortRangeOf(beams.BuildTier);
                if (port > 0 && distance <= reach + portRange && kit.PortMast(port)) continue;
                if (target != null && line.MastCount > 0 && distance <= portRange * .8f && beams.TryConnectEndpoint(line, endpoint, out _)) break;
                bool built = false;
                // Towards the target; the last step stops a few metres short of an inlet (in reach of the last emitter).
                float rest = target != null ? distance - 4 : distance - 2;
                foreach (float share in new[] { .85f, .65f, .45f })
                {
                    float step = Mathf.Max(beams.Settings.MinimumSpacing + .5f, Mathf.Min(reach * share, rest));
                    if (kit.BuildNode(last + way.normalized * step, port)) { built = true; break; }
                }
                if (!built && port > 0 && kit.PortMast(port)) built = true;
                if (!built) break;
            }
            if (beams.Active == line)
            {
                Notes.Add($"{name}: nicht verbunden ({kit.LastReason}), abgebaut");
                kit.Abandon(line);
                return null;
            }
            if ((port > 0 && line.Port != port) || (endpoint > 0 && line.EndpointId != endpoint))
            {
                if (!beams.TrySetTarget(line, port, endpoint, out string reason, out _))
                    Notes.Add($"{name}: falsches Ziel (Port {line.Port}, Gebäude {line.EndpointId}): {reason}");
            }
            return line;
        }

        /// <summary>A hand-filled chain into building <paramref name="id"/>: hopper 13 m behind the inlet, away from the building.</summary>
        private BeamLine ChainInto(string name, int id, Vector3 away)
        {
            var endpoint = Beams.FindEndpoint(id);
            if (endpoint == null) { Notes.Add(name + ": Gebäude ohne Einlass"); return null; }
            Vector3 inlet = endpoint.InletPosition;
            Vector3 root = kit.World(RootOf(id));
            Vector3 outward = kit.Flat(root, inlet);
            if (outward.sqrMagnitude < .25f) outward = away;
            Vector3 lift = kit.Up(inlet);
            // Several sides of the inlet; only the refusals of the last try stay in the notes when every side fails.
            int notes = Notes.Count;
            foreach (var direction in new[] { outward.normalized, away.normalized, Vector3.Cross(lift, away).normalized, -Vector3.Cross(lift, away).normalized })
            {
                if (Notes.Count > notes) Notes.RemoveRange(notes, Notes.Count - notes);
                var line = BuildChain(name, inlet + direction * 13, 0, id, null);
                if (line != null) return line;
            }
            return null;
        }

        // ------------------------------------------------------------------ stations

        /// <summary>a) Item transport: hopper → mast → buffer store; buffer outlet → chain → stone port.</summary>
        private void TransportStation()
        {
            float angle = PortAngle(StonePort, 0);
            usedAngles.Add(angle);
            Vector3 spot = Around(angle, PortStationDistance);
            BufferId = PlaceNear(BuildingKind.Buffer, spot, FacingElevator(spot));
            if (BufferId <= 0) return;
            Vector3 root = RootOf(BufferId);
            Mark(TestStation.Transport, root);
            Vector3 away = kit.World(root) - miner.Elevator.transform.position;
            IntoBuffer = ChainInto("Kette in das Pufferlager", BufferId, away);
            var source = SourceOf(BufferId, 0);
            if (source == null) { Notes.Add("Pufferlager: kein Ausgang"); return; }
            if (StonePort <= 0) return;
            Vector3 toPort = kit.Flat(source.OutletPosition, Beams.PortPoint(StonePort)).normalized;
            BufferToPort = BuildChain("Kette Puffer → Stein-Port", source.OutletPosition + toPort * 4, StonePort, 0, source);
        }

        /// <summary>b) Sorter: a mixed chain in; A stone → merger, B soil → soil port. Merger: a second chain joins.</summary>
        private void SorterStation()
        {
            float angle = PortAngle(SoilPort, usedAngles.Count > 0 ? usedAngles[0] + 90 : 90);
            if (Mathf.Abs(Mathf.DeltaAngle(angle, usedAngles[0])) < 40) angle = usedAngles[0] + 60;
            usedAngles.Add(angle);
            Vector3 spot = Around(angle, PortStationDistance + 4);
            SorterId = PlaceNear(BuildingKind.Sorter, spot, FacingElevator(spot));
            if (SorterId <= 0) return;
            Vector3 root = RootOf(SorterId);
            Mark(TestStation.Sorter, root);
            var rules = SorterRules.With(SorterRules.Default(), 0, SorterMode.Filter, SorterRules.Bit(MaterialId.Stone), 1);
            rules = SorterRules.With(rules, 1, SorterMode.Filter, SorterRules.Bit(MaterialId.Soil), 1);
            rules = SorterRules.With(rules, 2, SorterMode.Rest, 0, 1);
            if (rules == null || !miner.ConfigureSorter(SorterId, rules, miner.RiderId)) Notes.Add("Sortierer: Regeln abgelehnt");
            Vector3 away = kit.World(root) - miner.Elevator.transform.position;
            IntoSorter = ChainInto("Kette in den Sortierer", SorterId, away);

            var soil = SourceOf(SorterId, 1);
            if (soil != null && SoilPort > 0)
            {
                Vector3 toPort = kit.Flat(soil.OutletPosition, Beams.PortPoint(SoilPort)).normalized;
                SoilToPort = BuildChain("Sortierer B (Erde) → Erde-Port", soil.OutletPosition + toPort * 4, SoilPort, 0, soil);
            }
            else Notes.Add("Sortierer: Ausgang B fehlt");

            // Merger further out beside the sorter; outlet A (stone) and a hand-filled hopper deliver into it.
            float mergerAngle = angle + (Mathf.DeltaAngle(usedAngles[0], angle) >= 0 ? 22 : -22);
            Vector3 mergerSpot = Around(mergerAngle, PortStationDistance + 30);
            MergerId = PlaceNear(BuildingKind.Merger, mergerSpot, FacingElevator(mergerSpot));
            if (MergerId <= 0) return;
            Vector3 mergerRoot = RootOf(MergerId);
            Mark(TestStation.Merger, mergerRoot);
            var stone = SourceOf(SorterId, 0);
            if (stone != null)
            {
                Vector3 toMerger = kit.Flat(stone.OutletPosition, kit.World(mergerRoot)).normalized;
                StoneToMerger = BuildChain("Sortierer A (Stein) → Zusammenführer", stone.OutletPosition + toMerger * 4, 0, MergerId, stone);
            }
            else Notes.Add("Sortierer: Ausgang A fehlt");
            Vector3 outward = kit.World(mergerRoot) - miner.Elevator.transform.position;
            IntoMerger = ChainInto("Zweite Kette in den Zusammenführer", MergerId, outward);
        }

        /// <summary>c) Drone courier: sender (level 2, two drones) near the base, receiver 46 m further out.</summary>
        private void CourierStation()
        {
            float angle = FreeAngle(usedAngles);
            Vector3 near = Around(angle, CourierNear), far = Around(angle, CourierFar);
            SenderId = PlaceNear(BuildingKind.DroneSender, near, FacingElevator(near));
            ReceiverId = PlaceNear(BuildingKind.DroneReceiver, far, FacingElevator(far));
            if (SenderId > 0) Mark(TestStation.Courier, RootOf(SenderId));
            if (SenderId <= 0 || ReceiverId <= 0) return;
            if (!kit.Upgrade(SenderId, 1)) Notes.Add($"Drohnensender: Aufwertung abgelehnt ({kit.LastReason})");
            if (!kit.Upgrade(ReceiverId, 1)) Notes.Add($"Drohnenempfänger: Aufwertung abgelehnt ({kit.LastReason})");
            var route = CourierRules.With(CourierRules.Default(), CourierRules.TargetField, ReceiverId);
            route = CourierRules.With(route, CourierRules.StartField, (int)CourierStart.MinLoad);
            route = CourierRules.With(route, CourierRules.ThresholdField, 5);
            if (!miner.ConfigureCourier(SenderId, route, miner.RiderId)) Notes.Add("Drohnensender: Route abgelehnt");
        }

        /// <summary>d) Robots: a depot, then one precision robot, one area sweeper and one giant robot beside it.</summary>
        private void RobotStation()
        {
            float angle = FreeAngle(usedAngles);
            Vector3 spot = Around(angle, RobotDistance - 14);
            DepotId = PlaceNear(BuildingKind.Depot, spot, FacingElevator(spot));
            Mark(TestStation.Robots, DepotId > 0 ? RootOf(DepotId) : spot);
            PlaceRobot(miner.Precision, "Präzisionsroboter", Around(angle - 14, RobotDistance), 2, 8);
            PlaceRobot(miner.Sweepers, "Flächenräumer", Around(angle + 14, RobotDistance + 6), 4, 0);
            PlaceRobot(miner.Fleet, "Großroboter", Around(angle, GiantDistance), 8, 16);
        }

        private void PlaceRobot(MiningRobotFleet fleet, string name, Vector3 local, int side, int depth)
        {
            if (!fleet) { Notes.Add(name + ": Flotte fehlt"); return; }
            var spec = fleet.Spec;
            if (!Contains(spec.Sides, side)) side = spec.Sides[0];
            if (!Contains(spec.Depths, depth)) depth = spec.Depths[0];
            fleet.Choose(side, depth, MaterialFilter.All);
            Vector3 n = local.normalized;
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 b = Vector3.Cross(n, a);
            string reason = null;
            for (int ring = 0; ring <= 4; ring++)
                for (int k = 0; k < (ring == 0 ? 1 : 8); k++)
                {
                    float turn = k * Mathf.PI / 4;
                    Vector3 spot = local + (a * Mathf.Cos(turn) + b * Mathf.Sin(turn)) * ring * 4;
                    if (!kit.Ground(spot, out var ground, out var normal)) continue;
                    if (kit.PlaceRobot(fleet, ground, normal)) return;
                    reason ??= kit.LastReason;
                }
            Notes.Add($"{name}: abgelehnt ({reason ?? "kein Boden"})");
        }

        private static bool Contains(IReadOnlyList<int> values, int value)
        {
            for (int i = 0; i < values.Count; i++) if (values[i] == value) return true;
            return false;
        }

        private void StartRobots()
        {
            Start(RobotFleet.Precision, miner.Precision);
            Start(RobotFleet.Sweeper, miner.Sweepers);
            Start(RobotFleet.Giant, miner.Fleet);
        }

        private void Start(RobotFleet type, MiningRobotFleet fleet)
        {
            if (!fleet) return;
            for (int i = 0; i < fleet.Count; i++)
                if (fleet.Robot(i).State == RobotState.Stopped) miner.SwitchRobot(type, i, miner.RiderId);
        }

        /// <summary>e) Vehicles: every type is owned (developer cheat) and parks at its base spot.</summary>
        private void VehicleStation()
        {
            var bay = miner.Vehicles;
            if (!bay) { Notes.Add("Fahrzeuge: Hangar fehlt"); return; }
            for (int v = 0; v < VehicleBay.Count; v++)
            {
                var kind = (VehicleKind)v;
                if (!bay.Owned(kind)) Notes.Add($"Fahrzeug {kind}: nicht freigeschaltet");
                else if (!bay.ParkedPosition(kind, out _)) Notes.Add($"Fahrzeug {kind}: nicht geparkt");
            }
            if (bay.ParkedPosition(VehicleKind.HoverBike, out var bike)) Mark(TestStation.Vehicles, kit.Local(bike));
        }

        /// <summary>f) Workshop, hangar, teleporter, survey station and pump hub in a row.</summary>
        private void BuildingStation()
        {
            float angle = FreeAngle(usedAngles);
            var kinds = new[] { BuildingKind.Workshop, BuildingKind.Hangar, BuildingKind.Teleporter, BuildingKind.Survey, BuildingKind.PumpHub };
            for (int k = 0; k < kinds.Length; k++)
            {
                Vector3 spot = Around(angle + (k % 2 == 0 ? -6 : 6), BuildingsStart + k * BuildingsStep);
                int id = PlaceNear(kinds[k], spot, FacingElevator(spot));
                if (id <= 0) continue;
                OtherBuildings.Add(id);
                if (!sites[(int)TestStation.Buildings].Placed) Mark(TestStation.Buildings, RootOf(id));
            }
        }

        // ------------------------------------------------------------------ material

        /// <summary>
        /// Tops up the stores and hand-filled hoppers with conjured material (developer session): buffer and sender with
        /// stone, the sorter with stone and soil, the hoppers with what their target takes. Host or solo only.
        /// </summary>
        public void Refill()
        {
            if (miner.Crew != null && miner.Crew.IsGuest) return;
            var ledger = miner.Buildings.Ledger;
            Top(ledger.Find(BufferId)?.Content, MaterialId.Stone, 160);
            Top(ledger.Find(SorterId)?.Content, MaterialId.Stone, 40);
            Top(ledger.Find(SorterId)?.Content, MaterialId.Soil, 40);
            Top(ledger.Find(SenderId)?.Content, MaterialId.Stone, 200);
            Hopper(IntoBuffer, MaterialId.Stone, 1);
            Hopper(IntoSorter, MaterialId.Soil, .5f);
            Hopper(IntoSorter, MaterialId.Stone, 1);
            Hopper(IntoMerger, MaterialId.Stone, 1);
            DeveloperMode.Tainted = true;
        }

        private static void Top(HarvestInventory store, MaterialId material, int cubicMetres)
        {
            if (store == null) return;
            long wanted = Math.Min(cubicMetres * Unit - store.AmountOf(material), store.Free);
            if (wanted <= 0) return;
            var supply = new HarvestInventory(wanted);
            if (supply.TryAdd(material, wanted)) supply.TransferTo(store, material, wanted);
        }

        private void Hopper(BeamLine line, MaterialId material, float share)
        {
            if (line == null || !Contains(Beams.Lines, line)) return;
            long room = (long)(line.Chain.Hopper.Free * (double)share);
            if (room <= 0) return;
            var supply = new HarvestInventory(room);
            if (supply.TryAdd(material, room)) Beams.LoadHopper(supply, line);
        }

        private static bool Contains(IReadOnlyList<BeamLine> lines, BeamLine line)
        {
            for (int i = 0; i < lines.Count; i++) if (lines[i] == line) return true;
            return false;
        }

        /// <summary>Puts 50 m³ of every solid program material into the backpack (developer cheat).</summary>
        public int FillBackpack()
        {
            var dev = miner.GetComponent<DeveloperMode>();
            if (!dev) return 0;
            int given = 0;
            foreach (var spec in Freight.Program.Materials)
                if (spec.Id != MaterialId.Water && dev.GiveMaterial(spec.Id, 50 * Unit)) given++;
            return given;
        }

        // ------------------------------------------------------------------ teleport

        /// <summary>Puts the local player 12 m in front of a station (towards the elevator), looking at it.</summary>
        public bool Teleport(TestStation station)
        {
            var site = sites[(int)station];
            if (!site.Placed) return false;
            Vector3 anchor = site.Anchor;
            Vector3 toward = Vector3.ProjectOnPlane(centre - anchor, anchor.normalized);
            if (toward.sqrMagnitude < 1) toward = Vector3.ProjectOnPlane(side, anchor.normalized);
            Vector3 stand = anchor + toward.normalized * 12;
            if (!kit.Ground(stand, out var ground, out _)) return false;
            Vector3 lift = kit.Up(ground);
            Vector3 look = Vector3.ProjectOnPlane(kit.World(anchor) - ground, lift);
            if (look.sqrMagnitude < 1e-4f) look = Vector3.ProjectOnPlane(miner.Planet.transform.forward, lift);
            miner.Place(Station.CrewLocation.Planet, ground + lift * 1.3f, Quaternion.LookRotation(look.normalized, lift));
            return true;
        }

        /// <summary>Developer summary for the log and the tests.</summary>
        public string Summary()
        {
            var text = new System.Text.StringBuilder();
            text.Append($"Testgelände in {SetupSeconds:F1} s · Gebäude {miner.Buildings.Ledger.Count} · Ketten {Beams.Lines.Count} · ");
            text.Append($"Roboter {Count(miner.Precision)}/{Count(miner.Sweepers)}/{Count(miner.Fleet)} · Hinweise {Notes.Count} · ");
            text.Append($"Spawn {Vector3.Distance(miner.Planet.SpawnPosition(), miner.Elevator.transform.position):F0} m vom Elevator");
            foreach (var site in sites)
            {
                text.Append("\n- ").Append(site.Station).Append(site.Placed ? "" : " (fehlt)");
                if (site.Placed)
                    text.Append($" {Vector3.Distance(kit.World(site.Anchor), miner.Elevator.transform.position):F0} m vom Elevator");
            }
            foreach (var note in Notes) text.Append("\n! ").Append(note);
            return text.ToString();
        }

        private static int Count(MiningRobotFleet fleet) => fleet ? fleet.Count : 0;
    }
}
