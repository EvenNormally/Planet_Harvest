using System.Collections;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>51: level ground for building by hand; a survey station runs through every step of a building's life.</summary>
    internal sealed class MeadowStation : TestStation
    {
        private int steps = -1;
        private long creditsBefore, creditsAfter;
        private int kinds = -1;

        public MeadowStation() : base("51")
        {
            Scenario("life", Life);
            Scenario("kinds", Kinds);
        }

        public override StationBudget Budget => new StationBudget().Build(BuildingKind.Workshop).Build(BuildingKind.Survey).Build(BuildingKind.Teleporter);

        internal override void OnBuild()
        {
            steps = kinds = -1;
            Kit.Place(BuildingKind.Workshop, Place, -9, 9);
            Kit.Place(BuildingKind.Survey, Place, 2, 10);
            Kit.Place(BuildingKind.Teleporter, Place, 11, 9);
        }

        /// <summary>Build, raise, move, switch, dismantle: every step has to work and the credits have to come back in full.</summary>
        private void Life()
        {
            steps = 0;
            var registry = Miner.Buildings;
            int me = Miner.RiderId;
            creditsBefore = Kit.Freight.Credits;
            int id = Kit.Place(BuildingKind.Survey, Place, 0, -8);
            if (id <= 0) return;
            steps++;
            if (Kit.Upgrade(id, 1)) steps++;
            Vector3 aim = Kit.Local(At(8, -8));
            bool moved = registry.BeginMove(id);
            moved &= registry.MoveFor(id, new BuildQuery { Kind = BuildingKind.Survey, Aim = aim, Direction = Kit.ToElevator(aim).normalized, MovingId = id }, Kit.World(aim), 0, me, out var check);
            if (moved) steps++;
            else Notes.Add("Versetzen: " + check.Reason);
            if (registry.SwitchFor(id, true, me) && Kit.Buildings.Find(id).Paused && registry.SwitchFor(id, false, me) && !Kit.Buildings.Find(id).Paused) steps++;
            if (registry.RemoveFor(id, new HarvestInventory(StationKit.Unit), me)) steps++;
            creditsAfter = Kit.Freight.Credits;
        }

        /// <summary>Previews of all kinds: on level ground only the limit, missing water or the floating pump may say no.</summary>
        private void Kinds()
        {
            kinds = 0;
            Vector3 aim = Kit.Local(At(0, -10));
            foreach (var entry in BuildingCatalog.Entries)
            {
                if (entry.Kind == BuildingKind.None) continue;
                var check = Kit.Preview(entry.Kind, aim);
                bool full = Miner.Buildings.CountOf(entry) >= Miner.Buildings.LimitOf(entry);
                string wanted = full ? "place.limit" : PumpRules.Floats(entry.Kind) ? "place.needsDeepWater" : PumpRules.IsPump(entry.Kind) ? "place.needsWater" : null;
                if (check.Reason == wanted) kinds++;
                else Notes.Add($"{entry.Kind}: {check.Reason ?? "gültig"} statt {wanted ?? "gültig"}");
            }
        }

        internal override void Collect(StationReport report)
        {
            report.Check("testworld.row.meadow", Kit.Find(Plots, BuildingKind.Workshop) != null && Kit.Find(Plots, BuildingKind.Survey) != null &&
                Kit.Find(Plots, BuildingKind.Teleporter) != null);
            if (steps >= 0)
            {
                report.Compare("testworld.row.lifeSteps", 5, steps, StationUnit.None);
                report.Compare("testworld.row.refund", 0, creditsBefore - creditsAfter, StationUnit.None);
            }
            if (kinds >= 0) report.Compare("testworld.row.kinds", GridKinds, kinds, StationUnit.None);
        }

        internal static int GridKinds
        {
            get
            {
                int count = 0;
                foreach (var entry in BuildingCatalog.Entries) if (entry.Kind != BuildingKind.None) count++;
                return count;
            }
        }
    }

    /// <summary>52: terraces from 10 to 30 degrees; every building kind up to its own limit.</summary>
    internal sealed class TerraceStation : TestStation
    {
        private int tried = -1, right;

        public TerraceStation() : base("52") => Scenario("tour", Tour);

        internal override void OnBuild() => tried = -1;

        private void Tour()
        {
            tried = right = 0;
            foreach (var terrace in TestWorldLayout.Terraces)
            {
                Vector3 aim = Kit.Local(At(terrace.x, terrace.z));
                foreach (var entry in BuildingCatalog.Entries)
                {
                    if (entry.Kind == BuildingKind.None || PumpRules.IsPump(entry.Kind) || PumpRules.Floats(entry.Kind)) continue;
                    // The limit of a kind is named first; the ground was checked all the same.
                    var ground = Kit.Preview(entry.Kind, aim).Placement;
                    // One-metre cells make a slope a little uneven: at the limit itself either answer is fine.
                    float limit = entry.Footprint.MaxSlope;
                    if (Mathf.Abs(terrace.degrees - limit) <= 2.5f) continue;
                    tried++;
                    // A large body on a steep terrace may already fail at its foundation or hang over the edge.
                    bool refused = ground.Reason == "place.slope" || ground.Reason == "place.foundation" || ground.Reason == "place.overhang";
                    if (terrace.degrees > limit ? refused : ground.Reason != "place.slope") right++;
                    else Notes.Add($"{entry.Kind} auf {terrace.degrees}°: {ground.Reason ?? "gültig"}, gemessen {ground.SlopeDegrees:F1}°, Grenze {limit}°");
                }
            }
        }

        internal override void Collect(StationReport report)
        {
            float worst = 0;
            foreach (var terrace in TestWorldLayout.Terraces)
            {
                Vector3 low = At(terrace.x, terrace.z - 4), high = At(terrace.x, terrace.z + 4);
                float rise = Vector3.Dot(high - low, Kit.Up(low)), run = Vector3.ProjectOnPlane(high - low, Kit.Up(low)).magnitude;
                worst = Mathf.Max(worst, Mathf.Abs(Mathf.Atan2(rise, run) * Mathf.Rad2Deg - terrace.degrees));
            }
            report.Compare("testworld.row.terraceError", 0, worst, StationUnit.Degrees, 4);
            if (tried >= 0) report.Compare("testworld.row.decisions", tried, right, StationUnit.None);
        }
    }

    /// <summary>53: places that must be refused, each with its own reason.</summary>
    internal sealed class InvalidStation : TestStation
    {
        private readonly List<(string key, string wanted, string got)> results = new List<(string, string, string)>();

        public InvalidStation() : base("53") => Scenario("tour", Tour);

        internal override void OnBuild() => results.Clear();

        private void Try(string key, string wanted, BuildingKind kind, Vector3 aim) => results.Add((key, wanted, Kit.Preview(kind, aim).Reason));

        private void Tour()
        {
            results.Clear();
            // A kind that is not used up: its limit would be named before the ground.
            const BuildingKind kind = BuildingKind.Survey;
            Vector3 Point(TestPlot plot, float x, float height, float z) => TestWorldLayout.Point(plot, x, z) * (TestWorldLayout.Radius + height);
            Try("ceiling", "place.ceiling", kind, Point(Place, TestWorldLayout.NicheX, .1f, 0));
            // Into the foot of the free wall.
            Try("wall", "place.noGround", kind, Kit.Local(At(TestWorldLayout.FreeWallX - 1.5f, 0)));
            var pond = TestWorldLayout.Plot("4B");
            Try("water", "place.water", kind, Point(pond, 0, TestWorldLayout.PondLevel, -22));
            Try("protected", "place.protected", kind, Kit.Local(At(new TestPlot("elevator", TestZone.Start, 90, 12, 1), 0, 0)));
            Building standing = null;
            for (int i = 0; i < Kit.Buildings.Count && standing == null; i++) if (Kit.Buildings[i].Kind == BuildingKind.Workshop) standing = Kit.Buildings[i];
            if (standing != null) Try("occupied", "place.blocked", kind, Kit.FootOf(standing.Id));
            // Between three building grids (see TestWorldLayout.Sites).
            Try("edge", "place.siteEdge", kind, Kit.Local(Kit.At(TestWorldLayout.Plot("81"), 0, 8)));
            Vector3 meadow = Kit.Local(Kit.At(TestWorldLayout.Plot("51"), 0, -10));
            Try("dryPump", "place.needsWater", BuildingKind.SuctionTower, meadow);
            var dev = Miner.GetComponent<DeveloperMode>();
            long credits = Kit.Freight.Credits;
            if (dev && dev.SetCredits(0))
            {
                Try("credits", "place.credits", kind, meadow);
                dev.SetCredits(credits);
            }
        }

        private Vector3 At(in TestPlot plot, float x, float z) => Kit.At(plot, x, z);

        internal override void Collect(StationReport report)
        {
            foreach (var (key, wanted, got) in results)
            {
                report.Check("testworld.row.refused." + key, got == wanted);
                if (got != wanted && Notes.Count < 12)
                {
                    string note = $"{key}: {got ?? "gültig"} statt {wanted}";
                    if (!Notes.Contains(note)) Notes.Add(note);
                }
            }
        }
    }

    /// <summary>
    /// 54: a small house from all eight modules in the 4 m raster (#476): four plates, walls and a door frame all round, a
    /// platform as roof with railings, stairs and a ramp up to it. Its deck carries only the kinds made for it.
    /// </summary>
    internal sealed class ConstructionStation : TestStation
    {
        private int level, deckTried = -1, deckRight;
        private string tooHigh;

        public ConstructionStation() : base("54")
        {
            Scenario("deck", Deck);
            Scenario("height", Height);
        }

        /// <summary>
        /// The frame of the house (before its first part: the one that part founds in the middle of the plot), with the module
        /// level just above the highest ground.
        /// </summary>
        private bool Site(out BuildSite site, out Vector2Int origin)
        {
            origin = default;
            Vector3 centre = Kit.Local(At(0, 0));
            int id = ModuleRules.FindSite(Miner.Sites, Miner.Modules.Ledger, centre);
            if (!Miner.Sites.TryGet(id, out site)) site = Miner.Modules.Check(new ModuleQuery { Kind = ModuleKind.Floor, Aim = centre }).SiteGrid;
            if (site.Id < 0 || !site.IsFrame) return false;
            origin = SurfaceGrid.CellOf(site, centre);
            // The corner of the house lies on the module raster of the site (its first plate has the frame's origin in its middle).
            Vector2Int phase = Miner.Modules.Ledger.PhaseAt(site.Id, origin.x + .5, origin.y + .5);
            origin -= new Vector2Int(ModuleLedger.Residue(origin.x - phase.x), ModuleLedger.Residue(origin.y - phase.y));
            float highest = float.MinValue;
            for (int i = 0; i < 9; i++)
            {
                Vector3 local = Kit.Local(At((i % 3 - 1) * 7, (i / 3 - 1) * 7));
                highest = Mathf.Max(highest, SurfaceGrid.HeightAbovePlane(site, local));
            }
            level = Mathf.CeilToInt(highest);
            return true;
        }

        internal override void OnBuild()
        {
            deckTried = -1;
            tooHigh = null;
            if (!Site(out var site, out var o)) { Notes.Add("kein Baugitter"); return; }
            const int roof = ConstructionCatalog.Storey;
            // The first plate founds the frame of the house: it is aimed at the frame's origin, the middle of that plate.
            var first = Query(site, ModuleKind.Floor, o, 0, 0, 0);
            first.Aim = Kit.Local(At(0, 0));
            if (Miner.Modules.PlaceFor(first, Miner.RiderId, out var founding) == 0 || !Site(out site, out o))
            {
                Notes.Add($"{ModuleKind.Floor}: {founding.Reason}");
                return;
            }
            // Ground floor: four plates (cells 0 … 4 both ways), aimed anywhere inside their module.
            for (int i = 1; i < 4; i++) Module(site, ModuleKind.Floor, o, 1 + i % 2 * 2, 1 + i / 2 * 2, 0);
            // Walls all round, each on the side of the module it is aimed in; the door looks south (−y).
            Module(site, ModuleKind.DoorFrame, o, 1, .2f, 0, 2);
            Module(site, ModuleKind.Wall, o, 3, .2f, 0, 2);
            Module(site, ModuleKind.Wall, o, 1, 3.8f, 0);
            Module(site, ModuleKind.Wall, o, 3, 3.8f, 0);
            Module(site, ModuleKind.Wall, o, .2f, 1, 0, 3);
            Module(site, ModuleKind.Wall, o, .2f, 3, 0, 3);
            Module(site, ModuleKind.Wall, o, 3.8f, 1, 0, 1);
            Module(site, ModuleKind.Wall, o, 3.8f, 3, 0, 1);
            // The roof: one platform over the four plates, railings where neither stairs nor ramp arrive.
            Module(site, ModuleKind.Platform, o, 2, 2, roof);
            Module(site, ModuleKind.Railing, o, 1, .2f, roof, 2);
            Module(site, ModuleKind.Railing, o, 3, .2f, roof, 2);
            Module(site, ModuleKind.Railing, o, 1, 3.8f, roof);
            Module(site, ModuleKind.Railing, o, 3, 3.8f, roof);
            Module(site, ModuleKind.Railing, o, .2f, 1, roof, 3);
            Module(site, ModuleKind.Railing, o, 3.8f, 3, roof, 1);
            Module(site, ModuleKind.Corner, o, 0, 0, roof);
            // Stairs from the east and a ramp from the west, aimed at their feet; their upper edges end on the edge of the roof.
            Module(site, ModuleKind.Stairs, o, 6.9f, .5f, 0, 3);
            Module(site, ModuleKind.Ramp, o, -3.9f, 3, 0, 1);
        }

        /// <summary>
        /// Aims a module at a point of the grid (cells from the corner of the house) and builds it; <paramref name="turns"/>
        /// is its forward (the high end of stairs and ramp, the front of an edge part).
        /// </summary>
        private int Module(in BuildSite site, ModuleKind kind, Vector2Int origin, float x, float y, int above, int turns = 0)
        {
            var query = Query(site, kind, origin, x, y, above);
            query.Turns = turns;
            int id = Miner.Modules.PlaceFor(query, Miner.RiderId, out var check);
            if (id == 0) Notes.Add($"{kind}: {check.Reason}");
            return id;
        }

        private ModuleQuery Query(in BuildSite site, ModuleKind kind, Vector2Int origin, float x, float y, int above) => new ModuleQuery
        {
            Kind = kind, Level = level + above,
            Aim = SurfaceGrid.PointOnPlane(site, new Vector2(origin.x + x, origin.y + y) * SurfaceGrid.CellSize, level + above)
        };

        /// <summary>Every kind on the platform, and one that only half fits.</summary>
        private void Deck()
        {
            deckTried = deckRight = 0;
            if (!Site(out var site, out var o)) return;
            float top = level + ConstructionCatalog.Storey;
            foreach (var entry in BuildingCatalog.Entries)
            {
                if (entry.Kind == BuildingKind.None || PumpRules.IsPump(entry.Kind) || entry.Cells.x > 3 || entry.Cells.y > 3) continue;
                if (Miner.Buildings.CountOf(entry) >= Miner.Buildings.LimitOf(entry)) continue;
                // Front edge near the far side of the roof: the footprint (at most 3 × 3 cells) grows back over the platform
                // and stays inside its railings.
                var check = Kit.Preview(entry.Kind, SurfaceGrid.PointOnPlane(site, new Vector2(o.x + 2, o.y + 3.4f) * SurfaceGrid.CellSize, top), -site.Tangent);
                deckTried++;
                if (BuildRules.AllowedOnDeck(entry.Kind) ? check.OnDeck && check.Reason != "place.deckOnly" : check.Reason == "place.deckOnly") deckRight++;
                else Notes.Add($"{entry.Kind} auf dem Deck: {check.Reason ?? "gültig"}");
            }
        }

        private void Height()
        {
            if (!Site(out var site, out var o)) return;
            var check = Miner.Modules.Check(Query(site, ModuleKind.Floor, o, 1, 1, 200));
            tooHigh = check.Reason ?? "gültig";
        }

        internal override void Collect(StationReport report)
        {
            int kinds = 0, count = 0;
            var parts = Miner.Modules ? Miner.Modules.Ledger.All : null;
            for (int i = 0; parts != null && i < parts.Count; i++)
            {
                var root = Miner.Modules.RootOf(parts[i].Id);
                if (!root || !StationKit.Inside(Plots, Kit.Local(root.position))) continue;
                count++;
                kinds |= 1 << (int)parts[i].Kind;
            }
            int different = 0;
            for (; kinds != 0; kinds &= kinds - 1) different++;
            report.Compare("testworld.row.moduleKinds", ConstructionCatalog.Entries.Count, different, StationUnit.None);
            report.Info("testworld.row.modules", count);
            report.Info("testworld.row.posts", Miner.Modules ? Miner.Modules.PostCount : 0);
            if (deckTried >= 0) report.Compare("testworld.row.deck", deckTried, deckRight, StationUnit.None);
            if (tooHigh != null) report.Check("testworld.row.tooHigh", tooHigh == "place.tooHigh");
        }
    }

    /// <summary>55: a running chain with a store and drones; parts are dismantled, switched off and moved while it works.</summary>
    internal sealed class DemolitionStation : ChainStation
    {
        private bool sinkGone, sourceGone, senderGone;
        private string senderReason;
        private bool fed;

        public DemolitionStation() : base("55")
        {
            Scenario("refill", Refill);
            Scenario("sink", RemoveSink);
            Scenario("source", RemoveSource);
            Scenario("mast", RemoveMast);
            Scenario("sender", RemoveSender);
            Scenario("off", () => Switch(true));
            Scenario("on", () => Switch(false));
        }

        public override StationBudget Budget => new StationBudget().Beam(2, 3).Build(BuildingKind.Buffer).Build(BuildingKind.Merger)
            .Build(BuildingKind.DroneSender).Build(BuildingKind.DroneReceiver);

        internal override void OnBuild()
        {
            sinkGone = sourceGone = senderGone = false;
            senderReason = null;
            int store = Kit.Place(BuildingKind.Buffer, Place, -3, 5), sink = Kit.Place(BuildingKind.Merger, Place, -3, -9);
            int sender = Kit.Place(BuildingKind.DroneSender, Place, 9, 7), receiver = Kit.Place(BuildingKind.DroneReceiver, Place, 9, -7);
            if (sink > 0 && !Kit.Upgrade(sink, 1)) Notes.Add("Zusammenführer: " + Kit.LastReason);
            Into("Kette ins Lager", Kit.Buildings.Find(store), -11, 9);
            if (store > 0 && sink > 0) Kit.ChainFrom("Lager → Senke", store, 0, 0, sink, BeamTiers.MkII, 3);
            if (sender > 0 && receiver > 0)
            {
                var route = CourierRules.With(Kit.Buildings.Find(sender).Config, CourierRules.TargetField, receiver);
                route = CourierRules.With(route, CourierRules.StartField, (int)CourierStart.MinLoad);
                route = CourierRules.With(route, CourierRules.ThresholdField, 5);
                if (!Miner.ConfigureCourier(sender, route, Miner.RiderId)) Notes.Add("Sender: Route abgelehnt");
            }
            Refill();
        }

        private void Refill()
        {
            Feed(Line(-11, 9), MaterialId.Stone, 90);
            Feed(Find(BuildingKind.DroneSender)?.Content, MaterialId.Quartz, 60);
        }

        /// <summary>The smallest possible backpack: the content has to go into a capsule.</summary>
        private bool Dismantle(Building building)
        {
            var pack = new HarvestInventory(1);
            bool gone = building != null && Miner.Buildings.RemoveFor(building.Id, pack, Miner.RiderId);
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) Audit.Feed((MaterialId)m, -pack.AmountOf((MaterialId)m));
            World.Ledger.Discard(pack);
            return gone;
        }

        private void RemoveSink() => sinkGone = Dismantle(Find(BuildingKind.Merger));
        private void RemoveSource() => sourceGone = Dismantle(Find(BuildingKind.Buffer));

        private void RemoveMast()
        {
            var line = LineFrom(Find(BuildingKind.Buffer));
            // The last mast, also when it is the only one: then the whole chain is gone.
            if (line == null || !line.HasMast) return;
            var bin = new HarvestInventory(long.MaxValue / 4);
            if (!Kit.Beams.TryRemoveNode(line, line.MastCount, Kit.Freight, bin, out string reason)) Notes.Add("Mast: " + reason);
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) Audit.Feed((MaterialId)m, -bin.AmountOf((MaterialId)m));
            World.Ledger.Discard(bin);
        }

        /// <summary>With drones in the air the sender has to stay.</summary>
        private IEnumerator RemoveSender()
        {
            var sender = Find(BuildingKind.DroneSender);
            if (sender == null) yield break;
            Feed(sender.Content, MaterialId.Quartz, 40);
            for (float end = Time.time + 20; Time.time < end && CourierRules.Away(Kit.Buildings.Couriers, sender.Id) == 0;) yield return null;
            senderGone = Dismantle(sender);
            senderReason = senderGone ? null : Miner.Buildings.LastReason;
        }

        private void Switch(bool off)
        {
            var store = Find(BuildingKind.Buffer);
            if (store != null) Miner.Buildings.SwitchFor(store.Id, off, Miner.RiderId);
        }

        internal override void Collect(StationReport report)
        {
            Building store = Find(BuildingKind.Buffer), sink = Find(BuildingKind.Merger);
            report.Compare("testworld.row.storeStands", sourceGone ? 0 : 1, store != null ? 1 : 0, StationUnit.YesNo);
            report.Compare("testworld.row.sinkStands", sinkGone ? 0 : 1, sink != null ? 1 : 0, StationUnit.YesNo);
            if (store != null)
            {
                report.Info("testworld.row.inStore", Metres(store.Content.Amount), StationUnit.CubicMetres);
                report.Compare("testworld.row.pausedWhenOff", store.SwitchedOff ? 1 : 0, store.Paused ? 1 : 0, StationUnit.YesNo);
            }
            if (sink != null) report.Info("testworld.row.inSink", Metres(sink.Content.Amount), StationUnit.CubicMetres);
            int capsules = 0;
            for (int i = 0; i < Miner.Capsules.Count; i++) if (StationKit.Inside(Plots, Miner.Capsules.Position(i))) capsules++;
            report.Info("testworld.row.capsules", capsules);
            if (senderReason != null || senderGone) report.Check("testworld.row.senderStays", !senderGone && senderReason != null);
            Balance(report);
        }
    }
}
