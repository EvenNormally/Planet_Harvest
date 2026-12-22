using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Industry scene of the frame benchmark (<c>-ph-benchmark-industrie</c>, Plan §11): a large pit with about 200
    /// floating islands, 12 grid buildings, six giant robots, three precision robots, two area sweepers, twelve beam
    /// chains with 64 masts of mixed tiers and the drones of two level-3 hangars. Everything is built through the public
    /// game systems (campaign and credits through <see cref="DeveloperMode"/>, buildings through the registry, chains
    /// through the beam network, robots through their fleets), so the measurement runs the real simulation. What cannot
    /// be placed is counted and named; the report lists every deviation from the plan. Host or solo only, developer
    /// session (tainted): the real save is never loaded or written.
    /// </summary>
    internal sealed class IndustryScenario
    {
        public const int TargetBuildings = 12, TargetGiants = 6, TargetPrecision = 3, TargetSweepers = 2, TargetChains = 12,
            TargetMasts = 64, TargetDrones = 12, TargetIslands = 200;
        /// <summary>Plan §11 asks for 70 % of the planet mined; the scene digs the showcase pit instead (see the report).</summary>
        public const double TargetMinedShare = .70;
        /// <summary>Island cubes (2 × 2 × 2 cells) on a lattice inside the first bench: spacing, radius and depth of the cube centre (m).</summary>
        private const float IslandSpacing = 5, IslandRadius = 42, IslandDepth = 5;
        /// <summary>Giants stand on the second bench floor; their buffers and first masts on the first bench, 9 m higher.</summary>
        private const float GiantRho = 56, TakerRho = 66;
        /// <summary>No building or chain within this angle of the parked bucket-wheel excavator (frame right, 0°).</summary>
        private const float ExcavatorClearDegrees = 28;
        private static readonly float[] GiantAngles = { 30, 90, 150, 210, 270, 330 };
        /// <summary>Giants 0–3 unload into a buffer store next to them; the boxes of giants 4 and 5 feed a chain that ends at buffer 3 / 0.</summary>
        private const int BufferedGiants = 4;
        private static readonly int[] ChainTargetBuffer = { 3, 0 };
        /// <summary>Distance of the precision robot and sweeper from the first mast of their chain (m).</summary>
        private const float PrecisionOffset = 6, SweeperOffset = 11.5f;
        private const long Unit = HarvestInventory.CubicMetre;

        private readonly EarthMining miner;
        private readonly VoxelPlanet planet;
        private Vector3 origin;
        private Quaternion frame;
        private float reference;
        private readonly ScenarioKit kit;

        public readonly List<string> Deviations = new List<string>();
        public readonly List<string> Notes = new List<string>();
        /// <summary>Volume delivered by the campaign cheat (booked, never mined), per <see cref="MaterialId"/>.</summary>
        public readonly long[] Injected = new long[HarvestInventory.MaterialSlots];
        public bool Built { get; private set; }
        public bool DeveloperPath { get; private set; }
        public float SetupSeconds { get; private set; }
        public string PitReport { get; private set; } = "–";
        public int IslandCubes { get; private set; }
        public int IslandCells { get; private set; }

        private readonly int[] giantRobot = { -1, -1, -1, -1, -1, -1 };
        private readonly int[] giantBuffer = new int[GiantAngles.Length];
        private readonly Dictionary<int, Vector3> buildingPoses = new Dictionary<int, Vector3>();

        /// <summary>One chain the scene built: line, the robots meant to feed it and the planned tiers.</summary>
        private sealed class ChainPlan
        {
            public BeamLine Line;
            public string Role;
            public Vector3 Outward;
            public MaterialId Material;
        }

        private readonly List<ChainPlan> chains = new List<ChainPlan>();

        // Measurement window: state at its start (robot work, islands).
        private string robotsAtStart = "–", islandsAtStart = "–";

        private IndustryScenario(EarthMining miner)
        {
            this.miner = miner;
            planet = miner.Planet;
            kit = new ScenarioKit(miner);
        }

        private EarthFreight Freight => miner.Elevator.Freight;

        /// <summary>Builds the scene once (first frame of the benchmark). Never throws; failures are listed in <see cref="Notes"/>.</summary>
        public static IndustryScenario Prepare(EarthMining miner)
        {
            var run = new IndustryScenario(miner);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try { run.Build(); }
            catch (Exception e)
            {
                run.Notes.Add("Aufbau abgebrochen: " + e.GetType().Name + " · " + e.Message);
                Debug.LogException(e);
            }
            run.SetupSeconds = clock.ElapsedMilliseconds / 1000f;
            return run;
        }

        private void Build()
        {
            if (miner.Crew != null && miner.Crew.IsGuest) { Notes.Add("Gast-Sitzung: kein Aufbau"); return; }
            if (!ShowcaseScenario.TryPitFrame(miner, out origin, out frame)) { Notes.Add("kein Grubenort gefunden"); return; }
            reference = origin.magnitude;
            Campaign();
            Licences();
            DigPit();
            PlaceBuildings();
            PlaceGiants();
            PitChains();
            BaseChains();
            PlaceSorter();
            BaseRobots();
            Built = true;
            long share = (long)(planet.Data.InitialCount * TargetMinedShare);
            Deviations.Add($"Abbau: Schaugrube (Bänke r 90/62/34 m, je 9 m) statt {TargetMinedShare:P0} des Planeten; erreicht {miner.MinedFraction:P3}. " +
                $"Grund: 70 % wären {share} Zellen; Aufbau und vor allem ExpeditionSnapshot.Validate(full) (Feld plus HashSet aller " +
                "entfernten Zellen beim Speichern und Beitritt) wären damit nicht in vertretbarer Zeit und Speichergröße herstellbar.");
            Deviations.Add("Roboter starten erst, wenn der Inselindex die Inseln veröffentlicht hat (Messbereitschaft), damit ihre " +
                "Arbeitsfelder nicht schon vor dem Messfenster leer sind.");
        }

        // ------------------------------------------------------------------ campaign, credits, licences

        private void Campaign()
        {
            var freight = Freight;
            long[] before = (long[])freight.Capture().deliveredByMaterial.Clone();
            int target = freight.Program.Contracts.Count;
            var dev = miner.GetComponent<DeveloperMode>();
            DeveloperPath = DeveloperMode.Allowed && dev && dev.SetCampaignStage(target) && dev.SetCredits(1000000000L);
            if (!DeveloperPath)
            {
                // Release build without -ph-dev (or a refused cheat): the same steps as DeveloperMode.SetCampaignStage /
                // SetCredits, directly on the freight. The loop is a no-op for contracts the developer call already did.
                for (int guard = 0; freight.CompletedContracts < target && guard < 1000; guard++)
                {
                    var contract = freight.Contracts.Current;
                    if (contract == null) break;
                    foreach (var requirement in contract.Requirements)
                    {
                        long missing = requirement.Volume - freight.Contracts.Progress(requirement.Material);
                        if (missing > 0) freight.DeliverDirect(requirement.Material, missing);
                    }
                }
                freight.SetCredits(1000000000L);
                DeveloperMode.Tainted = true;
                Deviations.Add("Entwicklermodus nicht verfügbar (Release-Build ohne -ph-dev) oder Cheat abgelehnt: Kampagne und Credits " +
                    "wie DeveloperMode direkt über EarthFreight gesetzt.");
            }
            foreach (var spec in freight.Program.Materials) freight.Unlocks.Unlock(spec.Id);
            long[] after = freight.Capture().deliveredByMaterial;
            for (int m = 0; m < Injected.Length && m < after.Length && m < before.Length; m++) Injected[m] = after[m] - before[m];
        }

        private void Licences()
        {
            var beams = miner.Beams;
            // Up to Mk III: the measured scenario stays comparable to QA-010 (Mk IV has its own case, QA-012).
            for (int i = 0; i < BeamTiers.MkIII && beams.License < BeamTiers.MkIII; i++)
                if (!beams.TryBuyLicense(Freight, out string reason)) Notes.Add("Strahllizenz: " + reason);
        }

        // ------------------------------------------------------------------ pit and islands

        /// <summary>Planet-local point in the pit frame at a radius from the pit axis and an angle (degrees from frame right).</summary>
        private Vector3 PitPoint(float rho, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return origin + frame * new Vector3(rho * Mathf.Cos(a), 0, rho * Mathf.Sin(a));
        }

        private void DigPit()
        {
            var keep = new HashSet<Vector3Int>();
            int planned = 0;
            for (float u = -IslandRadius; u <= IslandRadius + .01f && planned < TargetIslands; u += IslandSpacing)
            for (float v = -IslandRadius; v <= IslandRadius + .01f && planned < TargetIslands; v += IslandSpacing)
            {
                if (u * u + v * v > IslandRadius * IslandRadius) continue;
                Vector3 direction = (origin + frame * new Vector3(u, 0, v)).normalized;
                Vector3Int low = Vector3Int.FloorToInt(direction * (reference - IslandDepth)) - Vector3Int.one;
                int solid = 0;
                for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                for (int z = 0; z < 2; z++)
                {
                    var cell = low + new Vector3Int(x, y, z);
                    if (!planet.Data.IsSolid(cell) || miner.IsFoundation(cell)) continue;
                    keep.Add(cell);
                    solid++;
                }
                if (solid > 0) planned++;
            }
            IslandCubes = planned;
            IslandCells = keep.Count;
            PitReport = ShowcaseScenario.Prepare(miner, keep.Contains);
            if (planned < TargetIslands)
                Deviations.Add($"Inseln: {planned} Würfel angelegt (Ziel ≈ {TargetIslands}); Würfel ohne festes Gestein entfallen.");
        }

        // ------------------------------------------------------------------ grid buildings

        private List<Vector3> PitRing(float[] radii, float step)
        {
            var points = new List<Vector3>();
            foreach (float rho in radii)
                for (float angle = ExcavatorClearDegrees; angle <= 360 - ExcavatorClearDegrees; angle += step)
                    points.Add(PitPoint(rho, angle));
            return points;
        }

        /// <summary>Ring of points around the elevator (planet-local), distances in metres from its axis.</summary>
        private List<Vector3> BaseRing(float[] distances, float step)
        {
            var points = new List<Vector3>();
            Vector3 centre = planet.transform.InverseTransformPoint(miner.Elevator.transform.position);
            Vector3 up = centre.normalized;
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(up, side);
            foreach (float d in distances)
                for (float angle = 0; angle < 360; angle += step)
                {
                    float a = angle * Mathf.Deg2Rad;
                    points.Add(centre + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * d);
                }
            return points;
        }

        /// <summary>Places a grid building at the first candidate that the registry accepts; 0 if none.</summary>
        private int PlaceBuilding(BuildingKind kind, List<Vector3> candidates)
        {
            kit.LastReason = null;
            foreach (var local in candidates)
            {
                int id = PlaceBuildingAt(kind, local);
                if (id > 0) return id;
            }
            Notes.Add($"{kind}: kein gültiger Platz ({kit.LastReason ?? "kein Boden"})");
            return 0;
        }

        private int PlaceBuildingAt(BuildingKind kind, Vector3 local)
        {
            int id = kit.PlaceBuildingAt(kind, local, frame * Vector3.forward, out var pose);
            if (id > 0) buildingPoses[id] = pose;
            return id;
        }

        private void PlaceBuildings()
        {
            // Buffer stores first: giants 0–3 unload into them (9 m above their stand, within 16 m).
            float[] radii = { TakerRho, TakerRho + 1, TakerRho - 1, TakerRho + 2 };
            float[] turns = { 0, 2, -2, 4, -4 };
            for (int k = 0; k < BufferedGiants; k++)
            {
                var candidates = new List<Vector3>();
                foreach (float rho in radii)
                    foreach (float turn in turns) candidates.Add(PitPoint(rho, GiantAngles[k] + turn));
                giantBuffer[k] = PlaceBuilding(BuildingKind.Buffer, candidates);
            }
            var ring = PitRing(new float[] { 80, 76, 84 }, 9);
            int depot = PlaceBuilding(BuildingKind.Depot, ring);
            int hangarA = PlaceBuilding(BuildingKind.Hangar, ring);
            int hangarB = PlaceBuilding(BuildingKind.Hangar, ring);
            PlaceBuilding(BuildingKind.Workshop, ring);
            PlaceBuilding(BuildingKind.Teleporter, ring);
            int survey = PlaceBuilding(BuildingKind.Survey, ring);
            int hub = PlaceBuilding(BuildingKind.PumpHub, ring);

            int owner = miner.RiderId;
            for (int k = 0; k < BufferedGiants; k++) Upgrade(giantBuffer[k], 2, owner);
            Upgrade(hangarA, 2, owner);
            Upgrade(hangarB, 2, owner);
            Upgrade(depot, 1, owner);
            Upgrade(survey, 1, owner);
            Upgrade(hub, 1, owner);
        }

        /// <summary>
        /// The sorter stands near the platform (it works on its own since #238, the spot only keeps the benchmark scene
        /// comparable to earlier measurements). It is placed after the base chains, so it never takes the site of a mast.
        /// </summary>
        private void PlaceSorter()
        {
            var sites = BaseRing(new float[] { 21, 24, 27, 30, 34 }, 15);
            sites.AddRange(PitRing(new float[] { 80, 76, 84 }, 9));
            PlaceBuilding(BuildingKind.Sorter, sites);
            int standing = miner.Buildings.Ledger.Count;
            if (standing < TargetBuildings) Deviations.Add($"Gebäude: {standing} von {TargetBuildings} platziert.");
        }

        private void Upgrade(int id, int steps, int owner)
        {
            if (id <= 0) return;
            for (int i = 0; i < steps; i++)
                if (!miner.Buildings.UpgradeFor(id, -1, owner))
                {
                    var building = miner.Buildings.Ledger.Find(id);
                    Notes.Add($"{(building != null ? building.Kind.ToString() : "Gebäude")} {id}: Aufwertung {i + 1} abgelehnt");
                    return;
                }
        }

        // ------------------------------------------------------------------ robots

        private void PlaceGiants()
        {
            var fleet = miner.Fleet;
            if (!fleet) { Notes.Add("Großroboter-Flotte fehlt"); return; }
            fleet.Choose(8, 16, MaterialFilter.All);
            float[] radii = { GiantRho, GiantRho - 1, GiantRho + 1, GiantRho - 2 };
            float[] turns = { 0, 2, -2 };
            for (int k = 0; k < GiantAngles.Length; k++)
            {
                string reason = null;
                foreach (float rho in radii)
                {
                    foreach (float turn in turns)
                    {
                        if (!miner.Placement.Surface(PitPoint(rho, GiantAngles[k] + turn).normalized, out var world, out var normal)) continue;
                        if (TryPlace(fleet, world, normal, out reason))
                        {
                            giantRobot[k] = fleet.Count - 1;
                            break;
                        }
                    }
                    if (giantRobot[k] >= 0) break;
                }
                if (giantRobot[k] < 0) { Notes.Add($"Großroboter {k + 1}: nicht platziert ({reason ?? "kein Boden"})"); continue; }
                if (k < BufferedGiants && giantBuffer[k] > 0 && buildingPoses.TryGetValue(giantBuffer[k], out var buffer))
                {
                    float distance = Aside(fleet, giantRobot[k], buffer);
                    if (distance > Mathf.Max(BufferRules.IntakeRadius, fleet.Spec.UnloadRange))
                        Notes.Add($"Großroboter {k + 1}: Pufferlager {distance:F1} m vom Zonenrand, außer Reichweite {fleet.Spec.UnloadRange:F0} m");
                }
            }
            if (fleet.Count < TargetGiants) Deviations.Add($"Großroboter: {fleet.Count} von {TargetGiants} platziert.");
        }

        /// <summary>Precision robots and sweepers next to the first masts of the base chains, which draw from their boxes.</summary>
        private void BaseRobots()
        {
            var sweepers = miner.Sweepers;
            var precision = miner.Precision;
            var soil = ChainOf(MaterialId.Soil, null);
            if (sweepers && soil != null)
            {
                // Sweepers have no material filter and the soil chain takes soil only: the rest goes into salvage capsules.
                Vector3 head = FirstFoot(soil.Line);
                Vector3 side = Vector3.Cross(Up(head), soil.Outward).normalized;
                for (int i = 0; i < TargetSweepers; i++)
                {
                    Vector3 site = head + side * (i == 0 ? SweeperOffset : -SweeperOffset);
                    sweepers.Choose(4, sweepers.Spec.Depths[0], MaterialFilter.All);
                    PlaceRobotNear(sweepers, site, side, "Flächenräumer", soil.Line);
                }
            }
            else Notes.Add(sweepers ? "Flächenräumer: keine Erde-Kette am Elevator" : "Flächenräumer-Flotte fehlt");
            if (sweepers && sweepers.Count < TargetSweepers) Deviations.Add($"Flächenräumer: {sweepers.Count} von {TargetSweepers} platziert.");

            if (!precision) { Notes.Add("Präzisionsroboter-Flotte fehlt"); return; }
            var used = new List<ChainPlan>();
            if (soil != null) used.Add(soil);
            for (int i = 0; i < TargetPrecision; i++)
            {
                // The chain whose port material is most common in the 8 × 8 × 8 m area in front of its first mast; the
                // filter keeps the robot on that material, so it never waits with a load the chain refuses.
                ChainPlan chain = null;
                float best = 0;
                foreach (var candidate in chains)
                {
                    if (candidate.Role != "Basis" || used.Contains(candidate) || !candidate.Material.IsTerrain()) continue;
                    float share = Share(FirstFoot(candidate.Line) + candidate.Outward * PrecisionOffset, 4, 8, candidate.Material);
                    if (share > best) { best = share; chain = candidate; }
                }
                if (chain == null) { Notes.Add($"Präzisionsroboter {i + 1}: keine Kette, deren Material vor dem ersten Mast ansteht"); break; }
                used.Add(chain);
                precision.Choose(2, 8, MaterialFilter.Only(chain.Material));
                Vector3 head = FirstFoot(chain.Line);
                PlaceRobotNear(precision, head + chain.Outward * PrecisionOffset, Vector3.Cross(Up(head), chain.Outward).normalized,
                    $"Präzisionsroboter {chain.Material} ({best:P0} im Feld)", chain.Line);
            }
            if (precision.Count < TargetPrecision) Deviations.Add($"Präzisionsroboter: {precision.Count} von {TargetPrecision} platziert.");
        }

        /// <summary>
        /// Share of <paramref name="material"/> among the solid cells of a square area (half side, depth in metres) below
        /// the ground under <paramref name="world"/>; sampled on a 1-m grid along the radial up (set-up only).
        /// </summary>
        private float Share(Vector3 world, int half, int depth, MaterialId material)
        {
            Vector3 local = planet.transform.InverseTransformPoint(world);
            if (miner.Placement.Surface(local.normalized, out var ground, out _)) local = planet.transform.InverseTransformPoint(ground);
            Vector3 up = local.normalized;
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(up, side);
            int solid = 0, hits = 0;
            for (int a = -half; a < half; a++)
            for (int b = -half; b < half; b++)
            for (int d = 0; d < depth; d++)
            {
                var cell = Vector3Int.FloorToInt(local + side * (a + .5f) + other * (b + .5f) - up * (d + .5f));
                var found = planet.Data.MaterialAt(cell);
                if (found == MaterialId.None) continue;
                solid++;
                if (found == material) hits++;
            }
            return solid > 0 ? hits / (float)solid : 0;
        }

        /// <summary>Places a robot with the planned order in the zone under a ground point.</summary>
        private bool TryPlace(MiningRobotFleet fleet, Vector3 ground, Vector3 normal, out string reason)
        {
            bool placed = kit.PlaceRobot(fleet, ground, normal);
            reason = kit.LastReason;
            return placed;
        }

        /// <summary>Sideways distance from a robot's zone to a world point (what its unload range measures).</summary>
        private float Aside(MiningRobotFleet fleet, int index, Vector3 world)
        {
            var zone = fleet.Robot(index).Zone;
            return fleet.Grid.Distance(in zone, planet.transform.InverseTransformPoint(world));
        }

        private void PlaceRobotNear(MiningRobotFleet fleet, Vector3 world, Vector3 lateral, string name, BeamLine feeds)
        {
            float[] shifts = { 0, 1.2f, -1.2f };
            string reason = null;
            foreach (float shift in shifts)
            {
                Vector3 local = planet.transform.InverseTransformPoint(world + lateral * shift);
                if (!miner.Placement.Surface(local.normalized, out var ground, out var normal)) continue;
                if (!TryPlace(fleet, ground, normal, out reason)) continue;
                if (!LinkBox(fleet, fleet.Count - 1, feeds, out string refused)) Notes.Add($"{name}: Kiste nicht verbunden ({refused})");
                return;
            }
            Notes.Add($"{name}: nicht platziert ({reason ?? "kein Boden"})");
        }

        /// <summary>
        /// The chain draws from the robot's box: nothing links by itself. A box out of reach of the first mast is set down
        /// beside it (<see cref="RobotBox.MaxDistance"/> m from the zone at most).
        /// </summary>
        private bool LinkBox(MiningRobotFleet fleet, int index, BeamLine feeds, out string reason)
        {
            if (miner.Beams.TryLinkFeeder(feeds, fleet.BoxLink(index), out reason)) return true;
            if (reason != "link.tooFar") return false;
            Vector3 mast = FirstFoot(feeds), way = Vector3.ProjectOnPlane(fleet.BoxWorld(index) - mast, Up(mast)).normalized;
            foreach (float away in new float[] { 6, 4, 8 })
            {
                Vector3 local = planet.transform.InverseTransformPoint(mast + way * away);
                if (miner.Placement.Surface(local.normalized, out var ground, out _) && fleet.TryMoveBox(index, ground, out _) &&
                    miner.Beams.TryLinkFeeder(feeds, fleet.BoxLink(index), out reason)) return true;
            }
            return false;
        }

        private ChainPlan ChainOf(MaterialId material, List<ChainPlan> skip)
        {
            foreach (var chain in chains)
            {
                if (chain.Role != "Basis" || (skip != null && skip.Contains(chain))) continue;
                if (material == MaterialId.None || chain.Material == material) return chain;
            }
            return null;
        }

        /// <summary>Starts every placed robot (called once when the measurement gets ready).</summary>
        public void StartRobots()
        {
            if (!Built) return;
            Start(RobotFleet.Giant, miner.Fleet);
            Start(RobotFleet.Precision, miner.Precision);
            Start(RobotFleet.Sweeper, miner.Sweepers);
        }

        private void Start(RobotFleet type, MiningRobotFleet fleet)
        {
            if (!fleet) return;
            for (int i = 0; i < fleet.Count; i++)
                if (fleet.Robot(i).State == RobotState.Stopped) miner.SwitchRobot(type, i, miner.RiderId);
        }

        // ------------------------------------------------------------------ beam chains

        private Vector3 Up(Vector3 world) => kit.Up(world);

        private Vector3 FirstFoot(BeamLine line) => planet.transform.TransformPoint(line.NodeLocal(0));

        /// <summary>Builds the next node on the ground below <paramref name="world"/> (its planet-local direction); see <see cref="ScenarioKit.BuildNode"/>.</summary>
        private bool BuildNode(Vector3 world, int aimedPort, BeamPart part, BeamLinkRef source = default, int aimedEndpoint = 0) =>
            kit.BuildNode(world, aimedPort, part, source, aimedEndpoint);

        /// <summary>Tears down an unconnected chain (refund). False if it stays open: then no further chain may be started.</summary>
        private bool Abandon(BeamLine line) => kit.Abandon(line);

        /// <summary>
        /// Chains of the giants 4 and 5: the giant's box is set down on the first bench, a Mk III mast next to it draws from
        /// it, and masts along the bench (Mk III / Mk II alternating) lead to the buffer store of another giant, which the
        /// last one in reach is bound to.
        /// </summary>
        private void PitChains()
        {
            var beams = miner.Beams;
            for (int c = 0; c < ChainTargetBuffer.Length; c++)
            {
                int k = BufferedGiants + c;
                int target = ChainTargetBuffer[c];
                if (giantRobot[k] < 0 || giantBuffer[target] <= 0) { Notes.Add($"Grubenkette {c + 1}: Großroboter oder Ziel-Puffer fehlt"); continue; }
                beams.BuildTier = BeamTiers.MkIII;
                float from = GiantAngles[k], to = GiantAngles[target];
                float sweep = Mathf.DeltaAngle(from, to);
                // The box stands on the pit floor beside the giant: up to the bench with it, a few metres behind the first mast.
                foreach (float back in new float[] { 5, 7, 3 })
                    if (miner.Placement.Surface(PitPoint(TakerRho, from - back * Mathf.Sign(sweep)).normalized, out var boxSite, out _) &&
                        miner.Fleet.TryMoveBox(giantRobot[k], boxSite, out _)) break;
                var box = miner.Fleet.BoxLink(giantRobot[k]);
                bool started = false;
                foreach (float turn in new float[] { 0, 2, -2, 4 })
                    if (BuildNode(planet.transform.TransformPoint(PitPoint(TakerRho, from + turn)), 0, BeamPart.Mast, box, giantBuffer[target])) { started = true; break; }
                if (!started) { Notes.Add($"Grubenkette {c + 1}: kein Mast an der Kiste ({kit.LastReason})"); continue; }
                var line = beams.LastBuilt;
                float angle = from;
                for (int m = 0; m < 12 && beams.Active == line && beams.TotalMasts < TargetMasts; m++)
                {
                    int sender = line.Tier(line.MastCount);
                    beams.BuildTier = m % 2 == 0 ? BeamTiers.MkIII : BeamTiers.MkII;
                    float reach = beams.RangeOf(sender);
                    bool built = false;
                    foreach (float share in new[] { .85f, .65f, .45f })
                    {
                        float step = 2 * Mathf.Asin(Mathf.Clamp01(reach * share / (2 * TakerRho))) * Mathf.Rad2Deg * Mathf.Sign(sweep);
                        if (BuildNode(planet.transform.TransformPoint(PitPoint(TakerRho, angle + step)), 0, BeamPart.Mast, default, giantBuffer[target]))
                        {
                            angle += step;
                            built = true;
                            break;
                        }
                    }
                    if (!built) break;
                }
                if (beams.Active == line)
                {
                    Notes.Add($"Grubenkette {c + 1}: nicht verbunden ({kit.LastReason}), abgebaut");
                    if (!Abandon(line)) { Notes.Add("Offene Kette ließ sich nicht abbauen: weitere Ketten entfallen"); return; }
                    continue;
                }
                chains.Add(new ChainPlan { Line = line, Role = "Grube", Material = MaterialId.None });
            }
        }

        /// <summary>One chain per free port of the elevator (radially outwards), the remaining masts split evenly.</summary>
        private void BaseChains()
        {
            var beams = miner.Beams;
            var freight = Freight;
            var ports = new List<int>();
            for (int port = 1; port <= beams.PortCount; port++)
            {
                var material = beams.PortMaterial(port);
                if (material != MaterialId.None && freight.Unlocks.IsUnlocked(material) && beams.LineAt(port) == null) ports.Add(port);
            }
            int wanted = Mathf.Min(ports.Count, TargetChains - chains.Count);
            if (ports.Count < TargetChains - chains.Count)
                Deviations.Add($"Ketten am Elevator: nur {ports.Count} freie Material-Ports für {TargetChains - chains.Count} Ketten.");
            int built = 0;
            for (int k = 0; k < ports.Count && built < wanted; k++)
            {
                int masts = TargetMasts - beams.TotalMasts;
                int left = wanted - built;
                if (masts < left) { Notes.Add($"Masten: nur noch {masts} für {left} Ketten"); break; }
                int planned = Mathf.Max(1, Mathf.RoundToInt(masts / (float)left));
                int result = PortChain(ports[k], k, planned);
                if (result < 0) return;
                if (result > 0) built++;
            }
        }

        /// <summary>1 = built, 0 = skipped, -1 = an open chain stays (stop building chains).</summary>
        private int PortChain(int port, int index, int planned)
        {
            var beams = miner.Beams;
            // The chain starts with a mast of its own; without a source yet (BaseRobots links the boxes).
            int masts = Mathf.Max(1, planned - 1);
            Vector3 portPoint = beams.PortPoint(port);
            Vector3 axis = miner.Elevator.transform.position;
            Vector3 outward = Vector3.ProjectOnPlane(portPoint - axis, Up(axis));
            if (outward.sqrMagnitude < 1e-4f) { Notes.Add($"Port {port}: keine Richtung"); return 0; }
            outward.Normalize();
            // Mixed tiers along every chain (Plan §11): node i of chain k has tier (k + i) mod 3.
            var tiers = new int[masts + 1];
            for (int i = 0; i <= masts; i++) tiers[i] = (index + i) % (BeamTiers.MkIII + 1);
            float distance = .5f * beams.PortRangeOf(tiers[masts]);
            for (int i = 0; i < masts; i++) distance += .85f * beams.RangeOf(tiers[i]);
            Vector3 side = Vector3.Cross(Up(portPoint), outward).normalized;
            beams.BuildTier = tiers[0];
            bool started = false;
            foreach (float shift in new float[] { 0, 3, -3, 6, -6 })
                if (BuildNode(portPoint + outward * distance + side * shift, 0, BeamPart.Mast)) { started = true; break; }
            if (!started) { Notes.Add($"Port {port}: kein erster Mast ({kit.LastReason})"); return 0; }
            var line = beams.LastBuilt;
            for (int i = 1; i <= masts + 2 && beams.Active == line && beams.TotalMasts < TargetMasts; i++)
            {
                beams.BuildTier = tiers[Mathf.Min(i, masts)];
                if (i >= masts && PortMast(port)) continue;
                Vector3 last = beams.LastFoot;
                Vector3 toward = Vector3.ProjectOnPlane(portPoint - last, Up(last));
                if (toward.sqrMagnitude < 1e-4f) break;
                toward.Normalize();
                float reach = beams.RangeOf(line.Tier(line.MastCount));
                bool built = false;
                foreach (float share in new[] { .85f, .65f, .45f })
                    if (BuildNode(last + toward * reach * share, port, BeamPart.Mast)) { built = true; break; }
                if (!built && PortMast(port)) built = true;
                if (!built) break;
            }
            if (beams.Active == line)
            {
                Notes.Add($"Port {port}: Kette nicht verbunden ({kit.LastReason}), abgebaut");
                if (!Abandon(line)) { Notes.Add("Offene Kette ließ sich nicht abbauen: weitere Ketten entfallen"); return -1; }
                return 0;
            }
            chains.Add(new ChainPlan { Line = line, Role = "Basis", Outward = outward, Material = beams.PortMaterial(line.Port) });
            return 1;
        }

        private bool PortMast(int port) => kit.PortMast(port);

        // ------------------------------------------------------------------ measurement window

        /// <summary>
        /// True once the island index has published its islands (the pit is dug in one frame, the index works it off in
        /// time slices): released islands exist and most are released, or the wait has run out.
        /// </summary>
        public bool Ready(float waited)
        {
            if (waited > 90) return true;
            var index = miner.Drones ? miner.Drones.Islands : null;
            if (index == null) return waited > 5;
            int found = index.Islands.Count, released = index.Released.Count;
            return released > 0 && (released * 10 >= found * 9 || waited > 30);
        }

        public void CaptureStart()
        {
            robotsAtStart = RobotSummary();
            islandsAtStart = IslandSummary();
        }

        private string RobotSummary()
        {
            var text = new StringBuilder();
            Summarise(text, "Groß", miner.Fleet);
            Summarise(text, "Präzision", miner.Precision);
            Summarise(text, "Räumer", miner.Sweepers);
            return text.ToString();
        }

        private static void Summarise(StringBuilder text, string name, MiningRobotFleet fleet)
        {
            if (text.Length > 0) text.Append(" · ");
            if (!fleet) { text.Append(name).Append(": –"); return; }
            int working = 0, backlog = 0, noTaker = 0, finished = 0, stopped = 0;
            for (int i = 0; i < fleet.Count; i++)
            {
                var robot = fleet.Robot(i);
                switch (robot.Status)
                {
                    case RobotStatus.Working: working++; break;
                    case RobotStatus.Backlog: backlog++; break;
                    case RobotStatus.NoTaker: noTaker++; break;
                    case RobotStatus.Finished:
                    case RobotStatus.FinishedWithRest:
                    case RobotStatus.Shared:
                    case RobotStatus.AtCore: finished++; break;
                    default: stopped++; break;
                }
            }
            text.Append($"{name} {fleet.Count}: arbeitet {working}, Rückstau {backlog}, kein Abnehmer {noTaker}, fertig {finished}, gestoppt {stopped}");
        }

        private string IslandSummary()
        {
            var index = miner.Drones ? miner.Drones.Islands : null;
            if (index == null) return "kein Inselindex";
            return $"erkannt {index.Islands.Count} · freigegeben {index.Released.Count} · Komponenten {index.Components} · " +
                $"beschäftigt {(index.Busy ? "ja" : "nein")} · unvollständig {(index.Incomplete ? "ja" : "nein")} · " +
                $"gekappt {(index.Truncated ? "ja" : "nein")} · Speicher {index.MemoryBytes / 1024} KB";
        }

        // ------------------------------------------------------------------ report

        /// <summary>Scene, deviations, chains, robots, islands and drones as text (after the measurement).</summary>
        public void AppendScene(StringBuilder text, CultureInfo c)
        {
            var beams = miner.Beams;
            var ledger = miner.Buildings.Ledger;
            text.AppendLine("## Szenario Industrie (Plan §11) · erreicht / Ziel");
            text.AppendLine($"Aufbau {SetupSeconds.ToString("F1", c)} s · {(DeveloperPath ? "über DeveloperMode" : "ohne Entwicklermodus (direkt über EarthFreight)")} · " +
                $"Aufträge {Freight.CompletedContracts}/{Freight.Program.Contracts.Count} · Lizenz Mk {BeamTiers.Numeral(beams.License)} · Grube: {PitReport}");
            text.AppendLine($"Abgebauter Anteil: {miner.MinedFraction.ToString("P3", c)} (Ziel {TargetMinedShare.ToString("P0", c)}) · entfernte Zellen {planet.Data.RemovedCount} von {planet.Data.InitialCount}");
            text.AppendLine($"Gebäude: {ledger.Count}/{TargetBuildings} · " + BuildingList(ledger));
            text.AppendLine($"Roboter: Groß {Count(miner.Fleet)}/{TargetGiants} · Präzision {Count(miner.Precision)}/{TargetPrecision} · Flächenräumer {Count(miner.Sweepers)}/{TargetSweepers}");
            int connected = 0;
            foreach (var line in beams.Lines) if (beams.IsConnected(line)) connected++;
            text.AppendLine($"Ketten: {beams.Lines.Count}/{TargetChains} (verbunden {connected}) · Masten {beams.TotalMasts}/{TargetMasts}");
            var drones = miner.Drones;
            int droneCount = drones ? drones.State.Count : 0;
            text.AppendLine($"Drohnen: {droneCount}/{TargetDrones} · " + DroneSummary());
            text.AppendLine($"Inseln angelegt: {IslandCubes} Würfel ({IslandCells} Zellen, Ziel ≈ {TargetIslands})");
            text.AppendLine($"Inselindex zu Messbeginn: {islandsAtStart}");
            text.AppendLine($"Inselindex am Ende: {IslandSummary()}");
            text.AppendLine($"Roboter zu Messbeginn: {robotsAtStart}");
            text.AppendLine($"Roboter am Ende: {RobotSummary()}");
            text.AppendLine("Ketten je Strang (Status am Ende):");
            for (int i = 0; i < beams.Lines.Count; i++)
            {
                var line = beams.Lines[i];
                var status = beams.Status(line);
                var tiers = new StringBuilder();
                for (int n = 0; n <= line.MastCount; n++) tiers.Append(n == 0 ? "" : "-").Append(BeamTiers.Numeral(line.Tier(n)));
                string target = status.Port > 0 ? $"Port {status.Port} ({status.Material})" : status.Endpoint > 0 ? $"Endpunkt {status.Endpoint}" : "ohne Ziel";
                text.AppendLine($"- Kette {i + 1} [{RoleOf(line)}]: {target} · Masten {status.Masts} · Stufen {tiers} · " +
                    $"{(status.Connected ? "verbunden" : "unterbrochen")} · {status.CubicMetresPerMinute.ToString("F0", c)} m³/min · " +
                    $"Engpass {status.Bottleneck}{(status.BottleneckNode >= 0 ? $" (Knoten {status.BottleneckNode}, Mk {BeamTiers.Numeral(status.BottleneckTier)})" : "")} · " +
                    $"Rückstau {status.Backlog / Unit} m³");
            }
            if (Deviations.Count > 0)
            {
                text.AppendLine("Abweichungen vom Plan:");
                foreach (var line in Deviations) text.AppendLine("- " + line);
            }
            if (Notes.Count > 0)
            {
                text.AppendLine("Hinweise aus dem Aufbau:");
                foreach (var line in Notes) text.AppendLine("- " + line);
            }
        }

        private string RoleOf(BeamLine line)
        {
            foreach (var chain in chains) if (chain.Line == line) return chain.Role;
            return "–";
        }

        private static int Count(MiningRobotFleet fleet) => fleet ? fleet.Count : 0;

        private static string BuildingList(BuildingLedger ledger)
        {
            var text = new StringBuilder();
            for (int i = 0; i < ledger.Count; i++)
            {
                var building = ledger[i];
                if (i > 0) text.Append(", ");
                text.Append(building.Kind).Append(" St. ").Append(building.Level + 1);
                if (building.Support != SupportState.Carries) text.Append(" (").Append(building.Support).Append(')');
                if (building.Kind == BuildingKind.Sorter) text.Append(" Regeln ").Append(UI.SorterText.Summary(building.Config, null));
            }
            return text.ToString();
        }

        private string DroneSummary()
        {
            var drones = miner.Drones;
            if (!drones) return "keine Drohnenflotte";
            var counts = new int[16];
            long held = 0;
            for (int i = 0; i < drones.State.Count; i++)
            {
                var drone = drones.State[i];
                int state = (int)drone.State;
                if (state >= 0 && state < counts.Length) counts[state]++;
                held += drone.Buffer.Amount;
            }
            var text = new StringBuilder();
            for (int s = 0; s < counts.Length; s++)
                if (counts[s] > 0) text.Append(text.Length > 0 ? ", " : "").Append((global::PlanetHarvest.Drones.DroneState)s).Append(' ').Append(counts[s]);
            text.Append(text.Length > 0 ? " · " : "").Append("Puffer ").Append(held / Unit).Append(" m³");
            return text.ToString();
        }

        /// <summary>
        /// After the measurement: writes a full save to the temporary cache (never the player's save path), measures its
        /// size, the size of the co-op join (terrain packets + world packet as <see cref="ExpeditionCrew"/> sends them) and
        /// recomputes the material balance from the written state. All files are deleted afterwards.
        /// </summary>
        public void AppendSaveAndBalance(StringBuilder text, CultureInfo c)
        {
            string file = Path.Combine(Application.temporaryCachePath, "benchmark-industrie-save.json.gz");
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                miner.Crew.Save(file);
                long saveMs = clock.ElapsedMilliseconds;
                if (!File.Exists(file)) { text.AppendLine("Spielstand: nicht geschrieben · " + miner.Crew.Status); return; }
                long bytes = new FileInfo(file).Length;
                clock.Restart();
                var state = ExpeditionSnapshot.Read(file);
                long readMs = clock.ElapsedMilliseconds;
                text.AppendLine($"Spielstand (gzip): {bytes} B ({bytes / 1024} KB) · schreiben inkl. Prüfung {saveMs} ms · lesen {readMs} ms · Version {state.version}");
                AppendBalance(text, state);
                AppendJoin(text, state);
            }
            catch (Exception e) { text.AppendLine("Spielstand/Bilanz: Fehler " + e.GetType().Name + " · " + e.Message); }
            finally
            {
                foreach (var left in Directory.GetFiles(Application.temporaryCachePath, "benchmark-industrie-save*")) File.Delete(left);
            }
        }

        /// <summary>
        /// Material balance, recomputed although the session is a developer session (the save skips it there): per program
        /// material booked = extracted (mined cells by original material, water drawn, plants) + delivered by the campaign
        /// cheat (<see cref="Injected"/>). The showcase pit delivers what it digs, so it is balanced by itself.
        /// </summary>
        private void AppendBalance(StringBuilder text, ExpeditionSnapshot state)
        {
            int slots = HarvestInventory.MaterialSlots;
            var extracted = new long[slots];
            var cells = state.Cells(planet);
            if (cells != null)
                foreach (var cell in cells)
                {
                    int m = (int)planet.Data.OriginalMaterial(cell);
                    if (m >= 0 && m < slots) extracted[m] += Unit;
                }
            var water = miner.Elevator.WaterSettings;
            if (water)
            {
                extracted[(int)MaterialId.Water] += WaterWorks.Drawn(state.waterWorks);
                extracted[(int)MaterialId.Biomass] += (state.plants != null ? state.plants.Length : 0) * (long)water.BiomassPerPlant * Unit;
            }
            var differences = new StringBuilder();
            long injected = 0, booked = 0, mined = 0;
            foreach (var spec in Freight.Program.Materials)
            {
                int m = (int)spec.Id;
                long b = state.Booked(spec.Id);
                long expected = extracted[m] + Injected[m];
                booked += b;
                mined += extracted[m];
                injected += Injected[m];
                if (b != expected)
                    differences.Append(differences.Length > 0 ? ", " : "").Append(spec.Id).Append(' ')
                        .Append((b - expected) / (double)Unit >= 0 ? "+" : "").Append(((b - expected) / (double)Unit).ToString("F3", CultureInfo.InvariantCulture)).Append(" m³");
            }
            text.AppendLine($"Materialbilanz (nachgerechnet, Programm-Materialien): gebucht {booked / Unit} m³ = abgebaut {mined / Unit} m³ + Kampagnen-Cheat {injected / Unit} m³ → " +
                (differences.Length == 0 ? "Bilanz: stimmt" : "Bilanz: Differenz " + differences));
            text.AppendLine("  (Verglichen wird je Material: Booked(m) gegen Abbau aus den entfernten Zellen + gepumptes Wasser + Pflanzen + die " +
                "durch den Kampagnensprung direkt gelieferte Menge, die nie abgebaut wurde. Nicht-Programm-Material der Schaugrube wird verworfen und nicht verglichen.)");
        }

        /// <summary>Join size as <c>ExpeditionCrew.SendWorld</c> computes it: base64 terrain parts plus the JSON world packet.</summary>
        private void AppendJoin(StringBuilder text, ExpeditionSnapshot state)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var parts = ChunkDeltaCodec.EncodeParts(planet.Data.CellsPerChunk, planet.Data.Removed, ExpeditionCrew.ChunksPerTerrainPacket);
            long terrain = 0;
            foreach (var part in parts) terrain += 4L * ((part.Length + 2) / 3);
            state.terrain = null;
            state.terrainParts = parts.Count;
            var views = new List<global::PlanetHarvest.Drones.DroneView>();
            if (miner.Drones) miner.Drones.CaptureViews(views);
            var packet = new CrewPacket { kind = "world", epoch = 1, state = state, drones = views.ToArray(), droneFrame = 1 };
            long world = JsonUtility.ToJson(packet).Length;
            text.AppendLine($"Koop-Beitritt: {terrain + world} B gesamt ({(terrain + world) / 1024} KB) · Terrain {parts.Count} Pakete {terrain} B · " +
                $"Weltpaket {world} B · aufbereitet in {clock.ElapsedMilliseconds} ms (unkomprimiert, wie ExpeditionCrew.SendWorld zählt)");
        }
    }

    /// <summary>
    /// Per-frame samples of the industry benchmark without allocation: GC allocation per frame and count
    /// (<see cref="ProfilerRecorder"/>, development builds), GC runs, memory, and the frame time of systems that expose
    /// an optional <c>public double LastFrameMs { get; }</c> (bound once by reflection; "nicht gemessen" otherwise).
    /// </summary>
    internal sealed class IndustryProbe
    {
        private const int Capacity = 1 << 15;
        private readonly long[] allocated = new long[Capacity];
        private readonly long[] allocations = new long[Capacity];
        private int count, skip = 2;
        private ProfilerRecorder allocRecorder, countRecorder;
        private int gcStart, gcEnd;
        private long totalStart, reservedStart, monoStart, heapStart, totalEnd, reservedEnd, monoEnd, heapEnd;

        private sealed class Timer
        {
            public string Name, Source;
            public Func<double> Read;
            public Func<int> ReadAllocations;
            public double Sum, Max;
            public long Allocations;
            public int AllocatingFrames, MaxAllocations;
        }

        private readonly List<Timer> timers = new List<Timer>();

        public void Begin(EarthMining miner)
        {
            // Allocation counts per system: profiler recorder "GC.Alloc" (editor and development builds only).
            FrameMeter.CountAllocations = FrameMeter.AllocationsValid;
            allocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            countRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count");
            Bind("Inselindex + Drohnen", "DroneFleet", miner.Drones);
            Bind("Strahlnetz", "BeamNetwork", miner.Beams);
            Bind("Halt-Prüfung / Gebäude", "BuildingRegistry", miner.Buildings);
            Bind("Großroboter", "MiningRobotFleet (Groß)", miner.Fleet);
            Bind("Präzisionsroboter", "MiningRobotFleet (Präzision)", miner.Precision);
            Bind("Flächenräumer", "MiningRobotFleet (Räumer)", miner.Sweepers);
            gcStart = GC.CollectionCount(0);
            totalStart = Profiler.GetTotalAllocatedMemoryLong();
            reservedStart = Profiler.GetTotalReservedMemoryLong();
            monoStart = Profiler.GetMonoUsedSizeLong();
            heapStart = Profiler.GetMonoHeapSizeLong();
        }

        private void Bind(string name, string source, UnityEngine.Object target)
        {
            Func<double> read = null;
            if (target)
            {
                var property = target.GetType().GetProperty("LastFrameMs", BindingFlags.Public | BindingFlags.Instance);
                var getter = property != null && property.PropertyType == typeof(double) ? property.GetGetMethod() : null;
                if (getter != null) read = (Func<double>)Delegate.CreateDelegate(typeof(Func<double>), target, getter);
            }
            Func<int> allocations = null;
            if (target)
            {
                var property = target.GetType().GetProperty("LastFrameAllocations", BindingFlags.Public | BindingFlags.Instance);
                var getter = property != null && property.PropertyType == typeof(int) ? property.GetGetMethod() : null;
                if (getter != null) allocations = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), target, getter);
            }
            timers.Add(new Timer { Name = name, Source = source, Read = read, ReadAllocations = allocations });
        }

        /// <summary>
        /// One frame of the measurement window; no allocation. The recorders report the previous frame, so the first two
        /// calls are skipped: they would still show the set-up of the window (reflection binding, start summaries).
        /// </summary>
        public void Sample()
        {
            if (skip > 0) { skip--; return; }
            if (count < Capacity)
            {
                allocated[count] = allocRecorder.Valid ? allocRecorder.LastValue : -1;
                allocations[count] = countRecorder.Valid ? countRecorder.LastValue : -1;
                count++;
            }
            for (int i = 0; i < timers.Count; i++)
            {
                var timer = timers[i];
                if (timer.Read == null) continue;
                double ms = timer.Read();
                timer.Sum += ms;
                if (ms > timer.Max) timer.Max = ms;
                if (timer.ReadAllocations == null) continue;
                int allocated = timer.ReadAllocations();
                timer.Allocations += allocated;
                if (allocated > 0) timer.AllocatingFrames++;
                if (allocated > timer.MaxAllocations) timer.MaxAllocations = allocated;
            }
        }

        public void End()
        {
            FrameMeter.CountAllocations = false;
            gcEnd = GC.CollectionCount(0);
            totalEnd = Profiler.GetTotalAllocatedMemoryLong();
            reservedEnd = Profiler.GetTotalReservedMemoryLong();
            monoEnd = Profiler.GetMonoUsedSizeLong();
            heapEnd = Profiler.GetMonoHeapSizeLong();
            allocRecorder.Dispose();
            countRecorder.Dispose();
        }

        public void Append(StringBuilder text, CultureInfo c)
        {
            const double MB = 1048576.0;
            bool valid = count > 0 && allocated[0] >= 0;
            if (valid)
            {
                var sorted = new long[count];
                Array.Copy(allocated, sorted, count);
                Array.Sort(sorted);
                long sum = 0, frames = 0, calls = 0;
                for (int i = 0; i < count; i++)
                {
                    sum += allocated[i];
                    if (allocated[i] > 0) frames++;
                    if (allocations[i] > 0) calls += allocations[i];
                }
                long p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(.95f * count) - 1, 0, count - 1)];
                text.AppendLine($"GC-Allokation je Frame: Mittel {(sum / (double)count).ToString("F0", c)} B · P95 {p95} B · Max {sorted[count - 1]} B · " +
                    $"Frames mit Allokation {frames} von {count} · Allokationen gesamt {calls} (ProfilerRecorder \"GC Allocated In Frame\")");
            }
            else text.AppendLine("GC-Allokation je Frame: nicht gemessen (ProfilerRecorder \"GC Allocated In Frame\" ungültig; nur im Development-Build verfügbar)");
            text.AppendLine($"GC-Läufe (Generation 0) im Messfenster: {gcEnd - gcStart}");
            text.AppendLine($"Speicher Start → Ende: Unity belegt {(totalStart / MB).ToString("F0", c)} → {(totalEnd / MB).ToString("F0", c)} MB · " +
                $"reserviert {(reservedStart / MB).ToString("F0", c)} → {(reservedEnd / MB).ToString("F0", c)} MB · " +
                $"Mono genutzt {(monoStart / MB).ToString("F1", c)} → {(monoEnd / MB).ToString("F1", c)} MB · Mono-Heap {(heapStart / MB).ToString("F1", c)} → {(heapEnd / MB).ToString("F1", c)} MB");
            int frames2 = Mathf.Max(1, count);
            bool counted = FrameMeter.AllocationsValid;
            foreach (var timer in timers)
            {
                if (timer.Read == null)
                {
                    text.AppendLine($"Zeit {timer.Name}: nicht gemessen ({timer.Source} fehlt oder hat keine Eigenschaft LastFrameMs)");
                    continue;
                }
                string allocations = timer.ReadAllocations == null ? "Allokationen nicht gemessen"
                    : !counted ? "Allokationen nicht gemessen (nur im Development-Build)"
                    : $"Allokationen {timer.Allocations} in {timer.AllocatingFrames} Frames, höchstens {timer.MaxAllocations} je Frame";
                text.AppendLine($"Zeit {timer.Name}: Mittel {(timer.Sum / frames2).ToString("F3", c)} ms · Max {timer.Max.ToString("F3", c)} ms je Frame · {allocations}");
            }
            if (count >= Capacity) text.AppendLine($"Hinweis: Allokationspuffer voll nach {Capacity} Frames; spätere Frames ohne GC-Wert.");
        }
    }
}
