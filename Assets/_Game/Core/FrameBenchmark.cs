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
        private static bool aboard, inventory, tunnel, onBase, harbour, pit;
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
            if (!aboard && !inventory && !tunnel && !onBase && !harbour && !pit && !System.Array.Exists(args, a => a == Switch)) return;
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
                    Vector3 local = origin + frame * new Vector3(25, 0, -43);
                    Vector3 up = local.normalized;
                    local = up * (earth.SurfaceRadius(up) + .2f);
                    mining.Place(Station.CrewLocation.Planet, mining.Planet.transform.TransformPoint(local),
                        Quaternion.LookRotation(mining.Planet.transform.TransformDirection(frame * Vector3.forward), mining.Planet.transform.TransformDirection(up)));
                }
                sink = new HarvestInventory(1_000_000L * HarvestInventory.CubicMetre);
            }
            if (inventory) { if (mining.Menu != FieldMenu.Inventory) mining.OpenMenu(FieldMenu.Inventory); }
            else if (mining.Menu != FieldMenu.Closed) mining.CloseMenu();
            float elapsed = Time.unscaledTime - started;
            var view = Camera.main;
            if (view) view.transform.Rotate(0, 18 * Time.unscaledDeltaTime, 0, Space.Self);
            if (elapsed >= WarmUp && frames.Count == 0)
            {
                startRebuilds = mining.Planet.MeshRebuilds;
                startRebuildMs = mining.Planet.RebuildMilliseconds;
            }
            // The first frames after loading (shader and mesh upload) are startup, not frame time: reported separately.
            warmFrames++;
            if (warmFrames <= 3) firstFrames = Mathf.Max(firstFrames, Time.unscaledDeltaTime);
            if (warmFrames <= 30) started = Time.unscaledTime;
            if (elapsed >= WarmUp && warmFrames > 30) frames.Add(Time.unscaledDeltaTime * 1000);
            // The overhaul scenes measure the look, not digging next to the spawn.
            if (!harbour && !pit && Time.unscaledTime >= nextDig) Dig();
            if (elapsed >= WarmUp + Duration) Finish();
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
            text.AppendLine($"Ort: {(aboard ? "Raumstation (Planet durch die Kuppel)" : inventory ? "Planetenoberfläche, Inventar offen (3D-Vorschau)" : tunnel ? "Startgalerie (unter Tage)" : onBase ? "Elevator-Plattform (Deck)" : harbour ? "Hafen (Kai, Türme, Wasser, 3D-Gras)" : pit ? "Schaugrube mit Schaufelradbagger" : "Planetenoberfläche")}");
            text.AppendLine($"Laden bis Szene: {loadSeconds.ToString("F1", c)} s · längster der ersten Frames {firstFrames.ToString("F1", c)} s · Speicher (Unity) {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB · " +
                $"Chunks mit Daten {mining.Planet.Data.SampledChunks} · Planet {mining.Planet.Data.InitialCount} Zellen");
            text.AppendLine($"Szenario: {WarmUp:0} s Aufwärmen, {Duration:0} s Messung, Kamera schwenkt, alle {DigInterval.ToString(c)} s ein Bohrloch (r≈2 m).");
            text.AppendLine($"Frames: {frames.Count} · Mittel {mean.ToString("F2", c)} ms ({(mean > 0 ? 1000 / mean : 0).ToString("F0", c)} FPS) · " +
                $"Median {Pct(.5f).ToString("F2", c)} · P95 {Pct(.95f).ToString("F2", c)} · P99 {Pct(.99f).ToString("F2", c)} · Max {Pct(1).ToString("F2", c)} ms");
            text.AppendLine($"Frames über 16,7 ms: {sorted.FindAll(f => f > 1000f / 60).Count}");
            text.AppendLine($"Abgebaute Zellen: {cellsMined} · Chunk-Rebuilds: {rebuilds} · Meshing {(rebuilds > 0 ? rebuildMs / rebuilds : 0).ToString("F2", c)} ms je Chunk");
            string path = Path.Combine(Application.persistentDataPath, aboard ? "benchmark-station.txt" : inventory ? "benchmark-inventory.txt"
                : tunnel ? "benchmark-tunnel.txt" : onBase ? "benchmark-base.txt" : harbour ? "benchmark-harbor.txt" : pit ? "benchmark-pit.txt" : "benchmark.txt");
            File.WriteAllText(path, text.ToString());
            Debug.Log("[Benchmark] " + text);
            Application.Quit();
        }
    }
}
