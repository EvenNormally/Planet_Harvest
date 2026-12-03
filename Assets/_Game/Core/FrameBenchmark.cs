using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Real frame-time measurement in a player build with rendering: start the game with <c>-ph-benchmark</c>.
    /// It skips the title, digs a crater ring around the spawn every 0.15 s (terrain rebuilds, particles), pans
    /// the camera, records 20 s of unscaled frame times after a 5 s warm-up, writes
    /// <c>benchmark.txt</c> next to the save games and quits. Inactive without the switch.
    /// </summary>
    public sealed class FrameBenchmark : MonoBehaviour
    {
        public const string Switch = "-ph-benchmark";
        /// <summary>Same measurement while standing in the orbital station (planet seen through the windows).</summary>
        public const string StationSwitch = "-ph-benchmark-station";
        /// <summary>Planet surface with the inventory open (3D crew preview renders every frame).</summary>
        public const string InventorySwitch = "-ph-benchmark-inventory";
        /// <summary>Large world (QA-006): standing in the landing gallery underground.</summary>
        public const string TunnelSwitch = "-ph-benchmark-tunnel";
        /// <summary>Large world (QA-006): on the deck of the elevator platform among the containers and ports.</summary>
        public const string BaseSwitch = "-ph-benchmark-base";
        /// <summary>Visual overhaul (QA-008): on the harbour quay among towers, stairs, water and 3D grass.</summary>
        public const string HarbourSwitch = "-ph-benchmark-harbor";
        /// <summary>Visual overhaul (QA-008): at the rim of the developer showcase pit with the bucket-wheel excavator.</summary>
        public const string PitSwitch = "-ph-benchmark-pit";
        /// <summary>Endgame (QA-008): the leviathan swims a circle 15 m deep with its maw open (autopilot, real simulation).</summary>
        public const string LeviathanSwitch = "-ph-benchmark-leviathan";
        /// <summary>Endgame (QA-008): a singularity of radius 16 m every 8 s, thrown from a meadow 60 m from the base.</summary>
        public const string SingularitySwitch = "-ph-benchmark-singularity";
        /// <summary>
        /// Open-pit mining (Plan 3.4): the bucket-wheel excavator digs the showcase pit's first bench on autopilot for
        /// <see cref="BaggerDuration"/> s (real simulation: bench rule, slew, jobs) and reports the bench check.
        /// </summary>
        public const string BaggerSwitch = "-ph-benchmark-bagger";
        public const float BaggerDuration = 90;
        /// <summary>With <see cref="BaggerSwitch"/>: <c>-ph-bagger-stage N</c> measures upgrade stage N of the excavator (default 0).</summary>
        public const string BaggerStageSwitch = "-ph-bagger-stage";
        private static int baggerStage;
        private const float ThrowInterval = 8, SinkSeconds = 2.5f, BaggerCycle = 8, BaggerAdvance = 1.5f;
        private static bool aboard, inventory, tunnel, onBase, harbour, pit, leviathan, singularity, bagger;
        // Bucket-wheel benchmark: removed cells before the measurement, lowest working level seen, cargo at the start.
        private HashSet<Vector3Int> baggerBefore;
        private float baggerLowestLevel = float.MaxValue;
        private long baggerStartCargo, baggerStartDelivered;
        private int baggerStartChanges;
        private float nextThrow, schedulerTotalMs, schedulerWorstMs;
        private long startMined, startDelivered;
        private int throws;
        private float loadSeconds, firstFrames;
        private int warmFrames;
        private const float WarmUp = 5, Duration = 20, DigInterval = .15f;
        private readonly List<float> frames = new List<float>(4096);
        private EarthMining mining;
        private HarvestInventory sink;
        private float started, nextDig;
        private int digs, cellsMined, startRebuilds;
        private double startRebuildMs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = System.Environment.GetCommandLineArgs();
            aboard = System.Array.Exists(args, a => a == StationSwitch);
            inventory = System.Array.Exists(args, a => a == InventorySwitch);
            tunnel = System.Array.Exists(args, a => a == TunnelSwitch);
            onBase = System.Array.Exists(args, a => a == BaseSwitch);
            harbour = System.Array.Exists(args, a => a == HarbourSwitch);
            pit = System.Array.Exists(args, a => a == PitSwitch);
            leviathan = System.Array.Exists(args, a => a == LeviathanSwitch);
            singularity = System.Array.Exists(args, a => a == SingularitySwitch);
            bagger = System.Array.Exists(args, a => a == BaggerSwitch);
            int stageArg = System.Array.IndexOf(args, BaggerStageSwitch);
            if (stageArg >= 0 && stageArg + 1 < args.Length) int.TryParse(args[stageArg + 1], out baggerStage);
            if (!aboard && !inventory && !tunnel && !onBase && !harbour && !pit && !leviathan && !singularity && !bagger &&
                !System.Array.Exists(args, a => a == Switch)) return;
            DontDestroyOnLoad(new GameObject("Bildraten-Messung").AddComponent<FrameBenchmark>());
        }

        private void Update()
        {
            if (!mining)
            {
                mining = FindFirstObjectByType<EarthMining>();
                if (!mining) return;
                started = Time.unscaledTime;
                loadSeconds = Time.realtimeSinceStartup;
                if (aboard) mining.ArriveAt(Station.CrewLocation.Station);
                var earth = mining.Planet.Earth;
                if (tunnel)
                {
                    // Landing gallery, about 6.5 m below the surface along the descent from the spawn.
                    Vector3 local = new Vector3(0, earth.Radius, 22).normalized;
                    Vector3 point = local * (earth.SurfaceRadius(local) - 6.5f);
                    mining.Place(Station.CrewLocation.Planet, mining.Planet.transform.TransformPoint(point),
                        Quaternion.LookRotation(mining.Planet.transform.forward, local));
                }
                if (onBase)
                {
                    var root = mining.Elevator.transform;
                    var rig = mining.Elevator.Rig;
                    float r = rig != null ? rig.TowerFoot + 2.5f : 8;
                    Vector3 deck = root.TransformPoint(new Vector3(r, (rig != null ? rig.DeckHeight : 3) + 1.2f, 0));
                    mining.Place(Station.CrewLocation.Planet, deck, Quaternion.LookRotation(root.forward, root.up));
                }
                if (harbour && earth.Baked != null && earth.Baked.TryGetSite("harbour.towers", out var site))
                {
                    // Same spot as the comparison view "hafen_treppe" (Docs/Art/Vergleich/ansichten.json).
                    Vector3 local = site.Position + site.Rotation * new Vector3(18, -3.2f, 27.2f);
                    Vector3 up = local.normalized;
                    mining.Place(Station.CrewLocation.Planet, mining.Planet.transform.TransformPoint(local + up * .1f),
                        Quaternion.LookRotation(mining.Planet.transform.TransformDirection(site.Rotation * Vector3.left),
                            mining.Planet.transform.TransformDirection(up)));
                }
                if (pit && ShowcaseScenario.TryPitFrame(mining, out var origin, out var frame))
                {
                    Debug.Log("[Benchmark] " + ShowcaseScenario.Prepare(mining));
                    // Outside the 90-m rim (the original surface height is only valid there), looking across the pit.
                    Vector3 local = origin + frame * new Vector3(40, 0, -100);
                    Vector3 up = local.normalized;
                    local = up * (earth.SurfaceRadius(up) + .2f);
                    mining.Place(Station.CrewLocation.Planet, mining.Planet.transform.TransformPoint(local),
                        Quaternion.LookRotation(mining.Planet.transform.TransformDirection(frame * Vector3.forward), mining.Planet.transform.TransformDirection(up)));
                }
                if (leviathan || singularity) PrepareEndgame();
                if (bagger) PrepareBagger();
                sink = new HarvestInventory(1_000_000L * HarvestInventory.CubicMetre);
            }
            if (inventory) { if (mining.Menu != FieldMenu.Inventory) mining.OpenMenu(FieldMenu.Inventory); }
            else if (mining.Menu != FieldMenu.Closed) mining.CloseMenu();
            float elapsed = Time.unscaledTime - started;
            var view = Camera.main;
            // The excavator's rider camera follows the machine; the other scenes pan.
            if (view && !bagger) view.transform.Rotate(0, 18 * Time.unscaledDeltaTime, 0, Space.Self);
            if (elapsed >= WarmUp && frames.Count == 0)
            {
                startRebuilds = mining.Planet.MeshRebuilds;
                startRebuildMs = mining.Planet.RebuildMilliseconds;
                startMined = mining.Excavations.TotalMined;
                startDelivered = mining.Elevator.Freight.TotalDelivered;
                if (bagger && baggerBefore == null) StartBaggerMeasurement();
            }
            if (elapsed >= WarmUp && warmFrames > 30)
            {
                double ms = mining.Excavations.LastFrameMs;
                schedulerTotalMs += (float)ms;
                schedulerWorstMs = Mathf.Max(schedulerWorstMs, (float)ms);
            }
            if (leviathan) DriveLeviathan(elapsed);
            if (bagger) DriveBagger(elapsed);
            if (singularity && elapsed >= 1 && Time.unscaledTime >= nextThrow) Throw();
            // The first frames after loading (shader and mesh upload) are startup, not frame time: reported separately.
            warmFrames++;
            if (warmFrames <= 3) firstFrames = Mathf.Max(firstFrames, Time.unscaledDeltaTime);
            if (warmFrames <= 30) started = Time.unscaledTime;
            if (elapsed >= WarmUp && warmFrames > 30) frames.Add(Time.unscaledDeltaTime * 1000);
            // The overhaul scenes measure the look, not digging next to the spawn.
            if (!harbour && !pit && !leviathan && !singularity && !bagger && Time.unscaledTime >= nextDig) Dig();
            if (elapsed >= WarmUp + (bagger ? BaggerDuration : Duration)) Finish();
        }

        /// <summary>Showcase pit, the excavator on the first bench in front of the 9-m wall, the player mounted.</summary>
        private void PrepareBagger()
        {
            Debug.Log("[Benchmark] " + ShowcaseScenario.Prepare(mining));
            var kind = Vehicles.VehicleKind.BucketWheel;
            var body = mining.Vehicles.Body(kind);
            if (!mining.Vehicles.Owned(kind) || !body) { Debug.LogWarning("[Benchmark] excavator missing"); return; }
            if (baggerStage > 0) mining.Vehicles.SetLevel(kind, baggerStage);
            Vector3 up = (body.position - mining.Planet.transform.position).normalized;
            mining.Place(Station.CrewLocation.Planet, body.position + up * 1.2f, body.rotation);
            if (!mining.Vehicles.TryMount(kind, mining.RiderId, body.position)) Debug.LogWarning("[Benchmark] excavator mount failed");
        }

        /// <summary>Digs all the time; advances <see cref="BaggerAdvance"/> s in every <see cref="BaggerCycle"/> s, slewing in between.</summary>
        private void DriveBagger(float elapsed)
        {
            var kind = Vehicles.VehicleKind.BucketWheel;
            var driver = mining.Vehicles.Driver(kind);
            if (!driver) return;
            bool advance = elapsed % BaggerCycle < BaggerAdvance;
            driver.Autopilot(new Vector3(0, advance ? 1 : 0, 0), true);
            float level = mining.Vehicles.WorkLevel(kind);
            if (level > 0 && level < baggerLowestLevel) baggerLowestLevel = level;
        }

        private void StartBaggerMeasurement()
        {
            var kind = Vehicles.VehicleKind.BucketWheel;
            baggerBefore = new HashSet<Vector3Int>(mining.Planet.Data.Removed);
            var hold = mining.Vehicles.Cargo(kind);
            baggerStartCargo = hold != null ? hold.Amount : 0;
            baggerStartDelivered = mining.Elevator.Freight.TotalDelivered;
            var driver = mining.Vehicles.Driver(kind);
            baggerStartChanges = driver ? driver.LevelChanges : 0;
        }

        /// <summary>Bench check after the run: removed volume, cells below the level (target 0), smallest centre − level.</summary>
        private string BaggerReport(System.Globalization.CultureInfo c)
        {
            if (!bagger) return "";
            var kind = Vehicles.VehicleKind.BucketWheel;
            var driver = mining.Vehicles.Driver(kind);
            float level = mining.Vehicles.WorkLevel(kind);
            float lowest = baggerLowestLevel < float.MaxValue ? baggerLowestLevel : level;
            int removed = 0, below = 0;
            float closest = float.MaxValue;
            if (baggerBefore != null && lowest > 0)
                foreach (var cell in mining.Planet.Data.Removed)
                {
                    if (baggerBefore.Contains(cell)) continue;
                    removed++;
                    float margin = (((Vector3)cell + Vector3.one * .5f) * mining.Planet.CellSize).magnitude - lowest;
                    if (margin < 0) below++;
                    if (margin < closest) closest = margin;
                }
            var hold = mining.Vehicles.Cargo(kind);
            long cargo = (hold != null ? hold.Amount : 0) - baggerStartCargo;
            int changes = driver ? driver.LevelChanges - baggerStartChanges : 0;
            var stage = mining.Vehicles.Stage(kind);
            return $"Bagger: Stufe {mining.Vehicles.Level(kind)} (Rad r {stage.CutRadius.ToString(c)} m, Schwenk ±{stage.SlewLimit.ToString(c)}°) · Arbeitsebene {level.ToString("F2", c)} m (tiefste {lowest.ToString("F2", c)} m) · entfernt {removed} Zellen = {removed} m³ · " +
                $"Laderaum +{cargo / HarvestInventory.CubicMetre} m³ · Zellen mit Mitte unter der Ebene {below} (Soll 0) · " +
                $"kleinster Abstand Mitte − Ebene {(closest < float.MaxValue ? closest.ToString("F3", c) : "–")} m · " +
                $"Ebenenwechsel in der Messung {changes} · Härte abgewiesen {(driver ? driver.LastRefused : 0)} Zellen (H{(driver ? driver.HardestRefused : 0)})";
        }

        /// <summary>Meadow 60 m from the base (10° on the r 340 m world), looking away from it.</summary>
        private void PrepareEndgame()
        {
            var planet = mining.Planet;
            Vector3 spawn = planet.Earth.SpawnDirection;
            Vector3 n = (Quaternion.AngleAxis(10, Vector3.right) * spawn).normalized;
            Vector3 up = planet.transform.TransformDirection(n);
            Vector3 away = Vector3.ProjectOnPlane(planet.transform.TransformDirection(n - spawn), up).normalized;
            Vector3 ground = planet.transform.TransformPoint(n * planet.Earth.SurfaceRadius(n));
            mining.Place(Station.CrewLocation.Planet, ground + up * 1.2f, Quaternion.LookRotation(away, up));
            if (!leviathan) return;
            var kind = Vehicles.VehicleKind.Leviathan;
            mining.Vehicles.SetOwned(kind, true);
            mining.Vehicles.SetPose(kind, ground + away * 20, Quaternion.LookRotation(away, up));
            if (!mining.Vehicles.TryMount(kind, mining.RiderId, ground + away * 20)) Debug.LogWarning("[Benchmark] leviathan mount failed");
        }

        /// <summary>Sink for the first seconds, then swim a wide circle with the maw open.</summary>
        private void DriveLeviathan(float elapsed)
        {
            var driver = mining.Vehicles.Driver(Vehicles.VehicleKind.Leviathan);
            if (!driver) return;
            bool sinking = elapsed < SinkSeconds;
            driver.Autopilot(sinking ? new Vector3(0, 0, -1) : new Vector3(.15f, 1, 0), !sinking);
        }

        /// <summary>A singularity of radius 16 m, thrown forward and slightly down; the view turns between throws.</summary>
        private void Throw()
        {
            nextThrow = Time.unscaledTime + ThrowInterval;
            var view = Camera.main;
            if (!view) return;
            Vector3 up = (mining.transform.position - mining.Planet.transform.position).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, up).normalized;
            Vector3 aim = Quaternion.AngleAxis(20, Vector3.Cross(up, forward)) * forward;
            if (SingularityCharge.Launch(mining, view.transform.position + forward, SingularityCharge.ThrowVelocity(aim, up), 16, sink) != null) throws++;
        }

        /// <summary>Removes a small sphere of cells on a ring around the spawn, like a player drilling.</summary>
        private void Dig()
        {
            nextDig = Time.unscaledTime + DigInterval;
            var planet = mining.Planet;
            float angle = digs * .55f;
            digs++;
            Vector3 up = planet.Earth.SpawnDirection;
            Vector3 side = Vector3.Cross(up, Vector3.right).normalized;
            Vector3 other = Vector3.Cross(up, side);
            Vector3 direction = (up * planet.Earth.Radius + (side * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * 9).normalized;
            Vector3 centre = direction * (planet.Earth.SurfaceRadius(direction) - 1 - (digs / 12) % 4);
            Vector3Int middle = Vector3Int.FloorToInt(centre);
            using var hole = planet.Batch();
            for (int x = -2; x <= 2; x++)
            for (int y = -2; y <= 2; y++)
            for (int z = -2; z <= 2; z++)
            {
                if (x * x + y * y + z * z > 5) continue;
                if (planet.TryMine(sink, middle + new Vector3Int(x, y, z), out _)) cellsMined++;
            }
        }

        private void Finish()
        {
            enabled = false;
            var sorted = new List<float>(frames);
            sorted.Sort();
            float Pct(float p) => sorted.Count == 0 ? 0 : sorted[Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1)];
            float total = 0;
            foreach (var f in frames) total += f;
            float mean = frames.Count > 0 ? total / frames.Count : 0;
            int rebuilds = mining.Planet.MeshRebuilds - startRebuilds;
            double rebuildMs = mining.Planet.RebuildMilliseconds - startRebuildMs;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine("# Planet Harvest · Bildraten-Messung (Player-Build, Rendering aktiv)");
            text.AppendLine($"Datum: {System.DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC · {SystemInfo.processorType} · {SystemInfo.graphicsDeviceName} · " +
                $"{Screen.width}x{Screen.height} · Qualität {QualitySettings.names[QualitySettings.GetQualityLevel()]} · VSync {QualitySettings.vSyncCount}");
            text.AppendLine($"Ort: {(bagger ? "Schaugrube, Schaufelradbagger auf Bank 1 vor der 9-m-Wand (Autopilot)" : leviathan ? "Leviathan, schwimmt mit offenem Schlund (r 16 m) im Kreis" : singularity ? "Wiese 60 m vor der Basis, Singularität r 16 m alle 8 s" : aboard ? "Raumstation (Planet durch die Kuppel)" : inventory ? "Planetenoberfläche, Inventar offen (3D-Vorschau)" : tunnel ? "Startgalerie (unter Tage)" : onBase ? "Elevator-Plattform (Deck)" : harbour ? "Hafen (Kai, Türme, Wasser, 3D-Gras)" : pit ? "Schaugrube mit Schaufelradbagger" : "Planetenoberfläche")}");
            text.AppendLine($"Laden bis Szene: {loadSeconds.ToString("F1", c)} s · längster der ersten Frames {firstFrames.ToString("F1", c)} s · Speicher (Unity) {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB · " +
                $"Chunks mit Daten {mining.Planet.Data.SampledChunks} · Planet {mining.Planet.Data.InitialCount} Zellen");
            text.AppendLine($"Szenario: {WarmUp:0} s Aufwärmen, {(bagger ? BaggerDuration : Duration):0} s Messung, " + (bagger
                ? $"Bagger gräbt durchgehend und fährt je {BaggerCycle.ToString(c)} s {BaggerAdvance.ToString(c)} s vor (Autopilot, echte Simulation)."
                : "Kamera schwenkt, ") + (bagger ? "" : leviathan
                ? $"Leviathan sinkt {SinkSeconds.ToString(c)} s und frisst dann im Kreis (Autopilot, echte Simulation)."
                : singularity ? $"alle {ThrowInterval:0} s eine Singularität (r 16 m) nach vorn und 20° abwärts."
                : $"alle {DigInterval.ToString(c)} s ein Bohrloch (r≈2 m)."));
            text.AppendLine($"Frames: {frames.Count} · Mittel {mean.ToString("F2", c)} ms ({(mean > 0 ? 1000 / mean : 0).ToString("F0", c)} FPS) · " +
                $"Median {Pct(.5f).ToString("F2", c)} · P95 {Pct(.95f).ToString("F2", c)} · P99 {Pct(.99f).ToString("F2", c)} · Max {Pct(1).ToString("F2", c)} ms");
            text.AppendLine($"Frames über 16,7 ms: {sorted.FindAll(f => f > 1000f / 60).Count}");
            int measured = Mathf.Max(1, frames.Count);
            text.AppendLine($"Scheduler: {(mining.Excavations.TotalMined - startMined)} Zellen in der Messung · Mittel {(schedulerTotalMs / measured).ToString("F2", c)} ms · " +
                $"Max {schedulerWorstMs.ToString("F2", c)} ms je Frame · in den Orbit {(mining.Elevator.Freight.TotalDelivered - startDelivered) / HarvestInventory.CubicMetre} m³ · Würfe {throws}");
            text.AppendLine(SaveSize());
            if (bagger) text.AppendLine(BaggerReport(c));
            text.AppendLine($"Abgebaute Zellen: {cellsMined} · Chunk-Rebuilds: {rebuilds} · Meshing {(rebuilds > 0 ? rebuildMs / rebuilds : 0).ToString("F2", c)} ms je Chunk");
            string path = Path.Combine(Application.persistentDataPath, bagger ? "benchmark-bagger.txt" : leviathan ? "benchmark-leviathan.txt" : singularity ? "benchmark-singularity.txt" : aboard ? "benchmark-station.txt" : inventory ? "benchmark-inventory.txt"
                : tunnel ? "benchmark-tunnel.txt" : onBase ? "benchmark-base.txt" : harbour ? "benchmark-harbor.txt" : pit ? "benchmark-pit.txt" : "benchmark.txt");
            File.WriteAllText(path, text.ToString());
            Debug.Log("[Benchmark] " + text);
            Application.Quit();
        }

        /// <summary>Endgame scenarios: size and time of a full save after the mass excavation (written next to the report, then deleted).</summary>
        private string SaveSize()
        {
            if (!leviathan && !singularity) return "";
            string file = Path.Combine(Application.temporaryCachePath, "benchmark-save.json.gz");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                mining.Crew.Save(file);
                long bytes = new FileInfo(file).Length;
                return $"Spielstand: {bytes / 1024} KB in {clock.ElapsedMilliseconds} ms · abgebaute Zellen gesamt {mining.Planet.Data.RemovedCount}";
            }
            catch (System.Exception e) { return "Spielstand: Fehler " + e.Message; }
            finally { foreach (var left in Directory.GetFiles(Application.temporaryCachePath, "benchmark-save*")) File.Delete(left); }
        }
    }
}
