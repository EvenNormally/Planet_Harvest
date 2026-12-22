using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// Host tools of the test stations: places everything through the same calls as a player's build
    /// (<see cref="ScenarioKit"/>), finds the parts of a station by their position in its plots (so they survive a load)
    /// and clears a plot for a reset. What a rule refuses is written to <see cref="Notes"/> of the station being built.
    /// </summary>
    internal sealed class StationKit : ScenarioKit
    {
        public const long Unit = HarvestInventory.CubicMetre;
        private const long BinCapacity = 1000000000L * Unit;

        /// <summary>Refusals of the running step (the list of the station being built).</summary>
        public List<string> Notes = new List<string>();

        public StationKit(EarthMining miner) : base(miner) { }

        public BeamNetwork Beams => Miner.Beams;
        public BuildingLedger Buildings => Miner.Buildings.Ledger;

        // ------------------------------------------------------------------ places

        /// <summary>World ground point of a plot (x right, z away from the elevator); the baked surface where no ground is meshed.</summary>
        public Vector3 At(in TestPlot plot, float x, float z)
        {
            Vector3 n = TestWorldLayout.Point(plot, x, z);
            return Ground(n, out var world, out _) ? world : World(n * Planet.Earth.SurfaceRadius(n));
        }

        /// <summary>The planet-local point lies over one of the plots, at any depth.</summary>
        public static bool Inside(IReadOnlyList<TestPlot> plots, Vector3 local, float margin = 1)
        {
            if (local.sqrMagnitude < 1) return false;
            for (int i = 0; i < plots.Count; i++) if (TestWorldLayout.Contains(plots[i], local, margin)) return true;
            return false;
        }

        /// <summary>Planet-local direction from a point of the ground towards the elevator (front of most buildings).</summary>
        public Vector3 ToElevator(Vector3 local) => Vector3.ProjectOnPlane(TestWorldLayout.Centre * local.magnitude - local, local.normalized);

        /// <summary>
        /// Places a grid building at a point of the plot, its front towards the elevator or along
        /// <paramref name="facing"/> (planet-local); tries the neighbouring cells when the first one is refused, further out
        /// where two building sites meet. 0 = refused.
        /// </summary>
        public int Place(BuildingKind kind, in TestPlot plot, float x, float z, Vector3 facing = default)
        {
            string reason = null;
            for (int k = 0; k < 33; k++)
            {
                float a = (k - 1) * Mathf.PI / 4, d = Ring(k, 1.5f);
                Vector3 local = TestWorldLayout.Point(plot, x + Mathf.Cos(a) * d, z + Mathf.Sin(a) * d) * TestWorldLayout.Radius;
                int id = PlaceBuildingAt(kind, local, facing.sqrMagnitude > 1e-6f ? facing : ToElevator(local), out _);
                if (id > 0)
                {
                    Unlink(BeamDevice.Building, id);
                    return id;
                }
                reason ??= LastReason;
            }
            Notes.Add($"{plot.Id} {kind}: {reason}");
            return 0;
        }

        /// <summary>What the game would say to a building aimed at a planet-local point; nothing is built.</summary>
        public BuildCheck Preview(BuildingKind kind, Vector3 aim, Vector3 facing = default)
        {
            Vector3 tangent = Vector3.ProjectOnPlane(facing.sqrMagnitude > 1e-6f ? facing : ToElevator(aim), aim.normalized).normalized;
            return Miner.Buildings.Preview(new BuildQuery { Kind = kind, Aim = aim, Direction = tangent }, World(aim), 0);
        }

        /// <summary>Distance of try <paramref name="k"/>: the point itself, then eight directions per ring.</summary>
        private static float Ring(int k, float step) => k == 0 ? 0 : ((k - 1) / 8 + 1) * step;

        /// <summary>
        /// A new source proposes itself to every hopper in reach (#233), also to those of the neighbouring station: taken
        /// back, the stations link their chains themselves.
        /// </summary>
        public void Unlink(BeamDevice device, int id)
        {
            foreach (var line in Beams.Lines)
                for (int f = line.FeederList.Count - 1; f >= 0; f--)
                    if (line.FeederList[f].device == (int)device && line.FeederList[f].id == id) Beams.TryUnlinkFeeder(line, line.FeederList[f]);
        }

        public Building Find(IReadOnlyList<TestPlot> plots, BuildingKind kind, int index = 0)
        {
            var ledger = Buildings;
            for (int i = 0; i < ledger.Count; i++)
                if (ledger[i].Kind == kind && Inside(plots, FootOf(ledger[i].Id)) && index-- == 0) return ledger[i];
            return null;
        }

        /// <summary>Planet-local foot of a building (zero when it has no body).</summary>
        public Vector3 FootOf(int id)
        {
            var root = Miner.Buildings.RootOf(id);
            return root ? Local(root.position) : Vector3.zero;
        }

        /// <summary>Planet-local middle of a building's footprint at its foot (its body starts at the front edge).</summary>
        public Vector3 CentreOf(Building building) =>
            BuildRules.TryPose(building, Miner.Sites, Planet.transform.localToWorldMatrix, out var pose) ? Local(pose.position) : FootOf(building.Id);

        public IBeamSource Source(int id, int outlet = 0)
        {
            foreach (var source in Beams.Sources)
                if (source.Device == BeamDevice.Building && source.SourceId == id && source.Outlet == outlet) return source;
            return null;
        }

        public int PortOf(MaterialId material)
        {
            int port = Freight.Program.IndexOf(material) + 1;
            return port > 0 && port <= Beams.PortCount ? port : 0;
        }

        // ------------------------------------------------------------------ chains

        /// <summary>
        /// Builds a chain from a hopper at <paramref name="hopperAt"/> over the optional <paramref name="via"/> points to a
        /// port or to a building, every node at <paramref name="tier"/>, drawing only from <paramref name="feeder"/>. Null
        /// (and a note) when it could not be connected; the open chain is then taken down again.
        /// </summary>
        public BeamLine Chain(string name, Vector3 hopperAt, int port, int endpoint, IBeamSource feeder = null, int tier = BeamTiers.MkIII,
            bool water = false, params Vector3[] via)
        {
            var beams = Beams;
            if (beams.Active != null && !Abandon(beams.Active)) { Notes.Add(name + ": offene Kette blockiert"); return null; }
            var target = endpoint > 0 ? beams.FindEndpoint(endpoint) : null;
            if (port <= 0 && target == null) { Notes.Add(name + ": kein Ziel"); return null; }
            Vector3 aim = target != null ? target.InletPosition : beams.PortPoint(port);
            int ownTier = beams.BuildTier;
            bool ownWater = beams.BuildWater;
            beams.BuildTier = tier;
            beams.BuildWater = water;
            try
            {
                Vector3 toward = Flat(hopperAt, via.Length > 0 ? via[0] : aim).normalized;
                Vector3 across = Vector3.Cross(Up(hopperAt), toward);
                bool hopper = false;
                foreach (float shift in Shifts)
                    if (BuildNode(hopperAt + across * shift, 0)) { hopper = true; break; }
                if (!hopper) { Notes.Add($"{name}: Trichter abgelehnt ({LastReason})"); return null; }
                var line = beams.Lines[beams.Lines.Count - 1];
                // Only the wanted source: the proposals for sources in reach (#233) are taken back.
                for (int f = line.FeederList.Count - 1; f >= 0; f--) beams.TryUnlinkFeeder(line, line.FeederList[f]);
                foreach (var point in via)
                    for (int i = 0; i < 12 && Open(line, port, endpoint); i++)
                    {
                        float left = Flat(beams.LastFoot, point).magnitude;
                        if (left < beams.Settings.MinimumSpacing) break;
                        if (!Step(line, point, left, 0)) break;
                    }
                for (int i = 0; i < 20 && Open(line, port, endpoint); i++)
                {
                    float distance = Flat(beams.LastFoot, aim).magnitude, portRange = beams.PortRangeOf(tier);
                    if (port > 0 && distance <= beams.RangeOf(line.Tier(line.MastCount)) + portRange && PortMast(port)) continue;
                    if (target != null && line.MastCount > 0 && distance <= portRange * .8f && beams.TryConnectEndpoint(line, endpoint, out _)) break;
                    if (Step(line, aim, target != null ? distance - 4 : distance - 2, port)) continue;
                    if (port <= 0 || !PortMast(port)) break;
                }
                if (beams.Active == line)
                {
                    Notes.Add($"{name}: nicht verbunden ({LastReason})");
                    RemoveLine(line, new HarvestInventory(BinCapacity));
                    return null;
                }
                if ((line.Port != Mathf.Max(0, port) || line.EndpointId != Mathf.Max(0, endpoint)) &&
                    !beams.TrySetTarget(line, port, endpoint, out string reason, out _))
                    Notes.Add($"{name}: falsches Ziel (Port {line.Port}, Gebäude {line.EndpointId}): {reason}");
                // Last: while it was built the chain may have met its own source as the nearest inlet, which drops the link.
                if (feeder != null && !beams.TryLinkFeeder(line, BeamNetwork.LinkOf(feeder), out string refusal))
                    Notes.Add($"{name}: Quelle nicht verknüpft ({refusal})");
                return line;
            }
            finally
            {
                beams.BuildTier = ownTier;
                beams.BuildWater = ownWater;
            }
        }

        /// <summary>
        /// The chain still needs masts. A new mast connects to any inlet or port in its reach by itself: where that is not
        /// the wanted target and the wanted one is still too far away, the chain is opened again and goes on.
        /// </summary>
        private bool Open(BeamLine line, int port, int endpoint)
        {
            if (Beams.Active == line) return true;
            if (line.Port == Mathf.Max(0, port) && line.EndpointId == Mathf.Max(0, endpoint)) return false;
            if (Beams.TrySetTarget(line, port, endpoint, out _, out _)) return false;
            return Beams.TryClearTarget(line) && Beams.TrySelect(line);
        }

        /// <summary>Places beside the direct way when something stands on it.</summary>
        private static readonly float[] Shifts = { 0, 1.5f, -1.5f, 3, -3 };

        private bool Step(BeamLine line, Vector3 aim, float longest, int port)
        {
            var beams = Beams;
            Vector3 last = beams.LastFoot, way = Flat(last, aim).normalized, across = Vector3.Cross(Up(last), way);
            float reach = beams.RangeOf(line.Tier(line.MastCount));
            foreach (float share in new[] { .9f, .7f, .5f })
            {
                float step = Mathf.Max(beams.Settings.MinimumSpacing + .3f, Mathf.Min(reach * share, longest));
                foreach (float shift in Shifts) if (BuildNode(last + way * step + across * shift, port)) return true;
            }
            return false;
        }

        /// <summary>Chain from an outlet of a building: the hopper stands <paramref name="ahead"/> metres in front of it towards the target.</summary>
        public BeamLine ChainFrom(string name, int building, int outlet, int port, int endpoint, int tier = BeamTiers.MkIII, float ahead = 4,
            bool water = false, params Vector3[] via)
        {
            var source = Source(building, outlet);
            if (source == null) { Notes.Add(name + ": Ausgang fehlt"); return null; }
            Vector3 aim = via.Length > 0 ? via[0] : port > 0 ? Beams.PortPoint(port) : Beams.FindEndpoint(endpoint)?.InletPosition ?? source.OutletPosition;
            // The outlet may lie behind the building's own body: a little further out there is room.
            int notes = Notes.Count;
            foreach (float extra in new[] { 0f, 1.5f, 3, 4.5f })
            {
                if (Notes.Count > notes) Notes.RemoveRange(notes, Notes.Count - notes);
                var line = Chain(name, source.OutletPosition + Flat(source.OutletPosition, aim).normalized * (ahead + extra), port, endpoint, source, tier, water, via);
                if (line != null) return line;
            }
            return null;
        }

        /// <summary>Chain from the box of a placed robot into a building.</summary>
        public BeamLine ChainFromBox(string name, MiningRobotFleet fleet, int robot, int endpoint, int tier = BeamTiers.MkIII)
        {
            var source = Beams.FindSource(fleet.BoxLink(robot));
            var target = Beams.FindEndpoint(endpoint);
            if (source == null || target == null) { Notes.Add(name + ": Kiste oder Ziel fehlt"); return null; }
            Vector3 way = Flat(source.OutletPosition, target.InletPosition).normalized;
            int notes = Notes.Count;
            foreach (float ahead in new[] { 3f, 5, 7 })
            {
                if (Notes.Count > notes) Notes.RemoveRange(notes, Notes.Count - notes);
                var line = Chain(name, source.OutletPosition + way * ahead, 0, endpoint, source, tier);
                if (line != null) return line;
            }
            return null;
        }

        /// <summary>The chain whose hopper stands nearest to a world point, within <paramref name="range"/> metres.</summary>
        public BeamLine LineAt(Vector3 world, float range = 4)
        {
            BeamLine best = null;
            float nearest = range * range;
            foreach (var line in Beams.Lines)
            {
                float d = (World(line.NodeLocal(0)) - world).sqrMagnitude;
                if (d < nearest) { nearest = d; best = line; }
            }
            return best;
        }

        /// <summary>
        /// The chain belongs to the plots: its hopper stands there, or a building there feeds it (the hopper of a chain that
        /// leads away may stand just outside).
        /// </summary>
        public bool Owns(IReadOnlyList<TestPlot> plots, BeamLine line)
        {
            if (Inside(plots, line.NodeLocal(0))) return true;
            for (int f = 0; f < line.FeederList.Count; f++)
                if (line.FeederList[f].device == (int)BeamDevice.Building && Inside(plots, FootOf(line.FeederList[f].id))) return true;
            return false;
        }

        /// <summary>Lowest tier of all nodes: what the whole chain can carry.</summary>
        public static int SlowestTier(BeamLine line)
        {
            int tier = BeamTiers.Highest;
            for (int i = 0; i < line.NodeCount; i++) tier = Mathf.Min(tier, line.Tier(i));
            return tier;
        }

        /// <summary>
        /// A second chain from mast <paramref name="node"/> of a standing one (junction mast, #292) over one mast at
        /// <paramref name="via"/> into a building. Null and a note when the game refuses.
        /// </summary>
        public BeamLine Branch(string name, BeamLine from, int node, Vector3 via, int endpoint, int tier = BeamTiers.MkIII)
        {
            if (from == null || !Beams.TryBranch(from, node, Freight, out LastReason)) { Notes.Add($"{name}: kein Abzweig ({LastReason})"); return null; }
            var line = Beams.Active;
            int ownTier = Beams.BuildTier;
            Beams.BuildTier = tier;
            try
            {
                foreach (float shift in Shifts)
                    if (BuildNode(via + Vector3.Cross(Up(via), Flat(via, Beams.LastFoot).normalized) * shift, 0)) break;
                if (line.EndpointId == endpoint || Beams.TryConnectEndpoint(line, endpoint, out LastReason)) return line;
                Notes.Add($"{name}: nicht verbunden ({LastReason})");
                return null;
            }
            finally { Beams.BuildTier = ownTier; }
        }

        /// <summary>
        /// A hand-filled chain from a hopper that joins mast <paramref name="node"/> of a standing one (#292). Null and a note
        /// when the game refuses.
        /// </summary>
        public BeamLine Merge(string name, Vector3 hopperAt, BeamLine into, int node, int tier = BeamTiers.MkIII)
        {
            if (into == null || node >= into.NodeCount) { Notes.Add(name + ": keine Strecke zum Einmünden"); return null; }
            if (Beams.Active != null && !Abandon(Beams.Active)) { Notes.Add(name + ": offene Kette blockiert"); return null; }
            int ownTier = Beams.BuildTier;
            Beams.BuildTier = tier;
            try
            {
                if (!BuildNode(hopperAt, 0)) { Notes.Add($"{name}: Trichter abgelehnt ({LastReason})"); return null; }
                // The chain being built (it need not be the last in the list once others were taken down).
                var line = Beams.Active ?? Beams.Lines[Beams.Lines.Count - 1];
                for (int f = line.FeederList.Count - 1; f >= 0; f--) Beams.TryUnlinkFeeder(line, line.FeederList[f]);
                for (int i = 0; i < 12; i++)
                {
                    if (Beams.TryMerge(line, into, node, Freight, out LastReason)) return line;
                    if (Beams.Active != line) break;
                    Vector3 goal = World(into.NodeLocal(node));
                    float left = Flat(Beams.LastFoot, goal).magnitude;
                    if (Beams.Active != line || left < Beams.RangeOf(tier) * .8f || !Step(line, goal, left - 3, 0)) break;
                }
                Notes.Add($"{name}: mündet nicht ein ({LastReason}; Port {line.Port}, Ziel {line.EndpointId}, Knoten {line.NodeCount}, aktiv {Beams.Active == line})");
                RemoveLine(line, new HarvestInventory(BinCapacity));
                return null;
            }
            finally { Beams.BuildTier = ownTier; }
        }

        /// <summary>Takes a junction mast down with everything that leaves it; one arriving chain stays as an open one.</summary>
        private bool RemoveJunction(JunctionMast junction, HarvestInventory bin)
        {
            foreach (var line in new List<BeamLine>(junction.LeavingLines))
            {
                if (line.Into != null && !Beams.TryCut(line, bin, out LastReason)) return false;
                if (Beams.FindLine(line.Id) != line) continue;
                // Its masts from the far end, then the empty branch itself.
                for (int node = line.MastCount; node >= 0; node--)
                    if (!Beams.TryRemoveNode(line, node, Freight, bin, out LastReason)) return false;
            }
            for (int i = junction.ArrivingLines.Count - 1; i > 0; i--)
                if (!Beams.TryCut(junction.ArrivingLines[i], bin, out LastReason)) return false;
            if (junction.ArrivingLines.Count == 0) return Beams.FindJunction(junction.Id) == null;
            var last = junction.ArrivingLines[0];
            return Beams.TryRemoveNode(last, last.MastCount, Freight, bin, out LastReason);
        }

        public bool RemoveLine(BeamLine line, HarvestInventory bin)
        {
            for (int node = line.MastCount; node >= 0; node--)
                if (!Beams.TryRemoveNode(line, node, Freight, bin, out LastReason)) { Notes.Add("Kette bleibt stehen: " + LastReason); return false; }
            return true;
        }

        // ------------------------------------------------------------------ material

        /// <summary>Conjures material into a store as far as it fits; returns the volume (cm³).</summary>
        public static long Fill(HarvestInventory store, MaterialId material, long volume)
        {
            if (store == null) return 0;
            volume = Math.Min(volume, store.FreeFor(material));
            return volume > 0 && store.TryAdd(material, volume) ? volume : 0;
        }

        /// <summary>Everything of the station that holds material; chains into a port also count what they delivered.</summary>
        public void Count(IReadOnlyList<TestPlot> plots, StationAudit audit)
        {
            foreach (var line in Beams.Lines)
            {
                if (!Owns(plots, line)) continue;
                audit.Count(line.Chain.Hopper);
                audit.Count(line.Chain.Lane);
                if (line.Port > 0) audit.Count(Beams.PortMaterial(line.Port), line.Chain.Delivered);
            }
            foreach (var junction in Beams.Junctions) if (Inside(plots, junction.Local)) audit.Count(junction.Logic.Loop);
            var ledger = Buildings;
            for (int i = 0; i < ledger.Count; i++) if (Inside(plots, FootOf(ledger[i].Id))) audit.Count(ledger[i].Content);
            for (int i = 0; i < ledger.Couriers.Count; i++)
                if (Inside(plots, FootOf(ledger.Couriers[i].Sender))) audit.Count(ledger.Couriers[i].Cargo);
            for (int i = 0; i < ledger.Collectors.Count; i++)
                if (Inside(plots, FootOf(ledger.Collectors[i].Station))) audit.Count(ledger.Collectors[i].Cargo);
            foreach (var type in Fleets)
            {
                var fleet = Miner.FleetOf(type);
                for (int i = 0; fleet && i < fleet.Count; i++) if (Inside(plots, fleet.Robot(i).Stand)) audit.Count(fleet.Robot(i).Hopper);
            }
            var capsules = Miner.Capsules;
            for (int i = 0; i < capsules.Count; i++)
                if (Inside(plots, capsules.Position(i)))
                    for (int m = 1; m < HarvestInventory.MaterialSlots; m++) audit.Count((MaterialId)m, capsules.AmountOf(i, (MaterialId)m));
        }

        // ------------------------------------------------------------------ robots

        /// <summary>Places a robot of a fleet at a point of the plot; -1 when every spot is refused.</summary>
        public int Robot(MiningRobotFleet fleet, in TestPlot plot, float x, float z, int side, int depth, int filter = MaterialFilter.All)
        {
            fleet.Choose(Nearest(fleet.Spec.Sides, side), Nearest(fleet.Spec.Depths, depth), filter);
            string reason = null;
            for (int k = 0; k < 25; k++)
            {
                float a = (k - 1) * Mathf.PI / 4, d = Ring(k, 3);
                if (!Ground(TestWorldLayout.Point(plot, x + Mathf.Cos(a) * d, z + Mathf.Sin(a) * d), out var ground, out var normal)) continue;
                if (PlaceRobot(fleet, ground, normal))
                {
                    Unlink(BeamDevice.RobotBox, fleet.BoxLink(fleet.Count - 1).id);
                    return fleet.Count - 1;
                }
                reason ??= LastReason;
            }
            Notes.Add($"{plot.Id} {fleet.Spec.Class}: {reason ?? "kein Boden"}");
            return -1;
        }

        /// <summary>The cell lies in the zone of a robot that stands in one of the plots.</summary>
        public bool InRobotZone(IReadOnlyList<TestPlot> plots, Vector3Int cell)
        {
            foreach (var type in Fleets)
            {
                var fleet = Miner.FleetOf(type);
                for (int i = 0; fleet && i < fleet.Count; i++)
                    if (fleet.Grid.Contains(fleet.Robot(i).Zone, cell) && Inside(plots, fleet.Robot(i).Stand)) return true;
            }
            return false;
        }

        private static int Nearest(IReadOnlyList<int> values, int wanted)
        {
            int best = values[0];
            foreach (int v in values) if (Mathf.Abs(v - wanted) < Mathf.Abs(best - wanted)) best = v;
            return best;
        }

        public static readonly RobotFleet[] Fleets = { RobotFleet.Precision, RobotFleet.Sweeper, RobotFleet.Giant };

        // ------------------------------------------------------------------ vehicles

        /// <summary>
        /// Parks a vehicle at a ground point, front along <paramref name="forward"/> (world). Whoever rides it gets off
        /// first; its hold is emptied into the account. <paramref name="level"/> &lt; 0 keeps the stage.
        /// </summary>
        public void PutVehicle(VehicleKind kind, Vector3 ground, Vector3 forward, int level, TestWorldLedger account)
        {
            var bay = Miner.Vehicles;
            bay.SetOwned(kind, true);
            int rider = bay.Rider(kind);
            if (rider >= 0)
            {
                bay.Pose(kind, out var at, out var turn);
                bay.Dismount(rider, at + Up(at) * 1.1f, turn);
            }
            var driver = bay.Driver(kind);
            if (Miner.Excavations) Miner.Excavations.CompleteAll();
            if (driver) driver.ResetAfterLoad();
            var hold = bay.Cargo(kind);
            if (hold != null)
            {
                account.Discard(hold);
                hold.Empty();
            }
            Vector3 up = Up(ground);
            bay.SetWorkLevel(kind, 0);
            bay.SetMode(kind, HeavyMode.Drive);
            bay.SetPattern(kind, HeavyControl.Default(kind));
            bay.SetAim(kind, 0);
            bay.SetPose(kind, ground, Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up).normalized, up));
            // Also counts up the revision: guests get the new place.
            bay.SetLevel(kind, level >= 0 ? level : bay.Level(kind));
        }

        /// <summary>Planet-local place of a vehicle.</summary>
        public Vector3 VehicleAt(VehicleKind kind)
        {
            Miner.Vehicles.Pose(kind, out var at, out _);
            return Local(at);
        }

        // ------------------------------------------------------------------ reset

        /// <summary>
        /// Takes everything out of the plots that a player or a station put there and restores the mined ground. The
        /// material goes to nobody: a station conjures its own again.
        /// </summary>
        public void Clear(IReadOnlyList<TestPlot> plots, TestWorldLedger account)
        {
            var bin = new HarvestInventory(BinCapacity);
            if (Miner.Excavations) Miner.Excavations.CompleteAll();
            for (int i = Beams.Junctions.Count - 1; i >= 0; i--)
                if (i < Beams.Junctions.Count && Inside(plots, Beams.Junctions[i].Local) && !RemoveJunction(Beams.Junctions[i], bin))
                    Notes.Add("Knotenmast bleibt stehen: " + LastReason);
            for (int i = Beams.Lines.Count - 1; i >= 0; i--)
                if (i < Beams.Lines.Count && Owns(plots, Beams.Lines[i])) RemoveLine(Beams.Lines[i], bin);
            foreach (var type in Fleets)
            {
                var fleet = Miner.FleetOf(type);
                if (!fleet) continue;
                for (int i = fleet.Count - 1; i >= 0; i--)
                    if (Inside(plots, fleet.Robot(i).Stand)) fleet.TryRemove(i, bin);
            }
            var ledger = Buildings;
            // Drones under way belong to their sender: it could not be removed while they are away.
            for (int i = ledger.Couriers.Count - 1; i >= 0; i--)
                if (Inside(plots, FootOf(ledger.Couriers[i].Sender)))
                {
                    account.Discard(ledger.Couriers[i].Cargo);
                    ledger.CourierList.RemoveAt(i);
                    ledger.CourierChanged();
                }
            for (int i = ledger.Count - 1; i >= 0; i--)
            {
                if (i >= ledger.Count || !Inside(plots, FootOf(ledger[i].Id))) continue;
                int id = ledger[i].Id;
                if (ledger[i].Moving) Miner.Buildings.CancelMove(id);
                if (!Miner.Buildings.RemoveFor(id, bin, Miner.RiderId)) Notes.Add($"{ledger.Find(id)?.Kind} bleibt stehen: {Miner.Buildings.LastReason}");
            }
            if (Miner.Modules)
                for (bool any = true; any;)
                {
                    any = false;
                    var parts = Miner.Modules.Ledger.All;
                    for (int i = parts.Count - 1; i >= 0; i--)
                    {
                        if (i >= parts.Count) continue;
                        var root = Miner.Modules.RootOf(parts[i].Id);
                        if (root && Inside(plots, Local(root.position))) any |= Miner.Modules.RemoveFor(parts[i].Id, Miner.RiderId);
                    }
                }
            for (int i = Miner.Capsules.Count - 1; i >= 0; i--)
                if (Inside(plots, Miner.Capsules.Position(i))) Miner.Capsules.Take(Miner.Capsules.Id(i), bin);
            account.Discard(bin);
            foreach (var plot in plots) Planet.RestoreColumn(TestWorldLayout.Direction(plot), plot.Radius + 1, account.Restore);
            // Whatever is built next is checked against colliders: the restored ground has to be there.
            Planet.FlushAllNow();
            Physics.SyncTransforms();
        }
    }
}
