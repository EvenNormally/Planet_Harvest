using System.Collections.Generic;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Runs every large excavation (dynamite, heavy vehicles, giant robots) under one shared per-frame budget, round
    /// robin, so any number of machines can dig at once without frame spikes. Host and solo only: a guest sends intents
    /// and receives the mined cells as chunk deltas. Meshing of the touched chunks stays under the planet's own budget;
    /// each shape job (<see cref="ExcavationJob"/>) is one cut of the planet, so its hole appears in one piece. Paced jobs
    /// (nanite swarm, robots, drones) take a few cells at a time and show them at once.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class ExcavationScheduler : MonoBehaviour
    {
        /// <summary>Wall-clock budget per frame for all jobs together.</summary>
        public const double FrameBudgetMs = 1.5;
        /// <summary>Work units per frame regardless of the clock (visit = 1, removal = 1 + <see cref="ExcavationJob.MineCost"/>).</summary>
        public const int FrameWorkUnits = 60000;
        /// <summary>Work units one job gets per round before the next job's turn.</summary>
        private const int Slice = 512;
        /// <summary>Upper bound of queued jobs; further requests are refused (the caller keeps its charge or retries).</summary>
        public const int MaxJobs = 64;

        private readonly List<IExcavation> jobs = new List<IExcavation>(16);
        private readonly List<Vector3Int> mined = new List<Vector3Int>(4096);
        private VoxelPlanet planet;
        private int next;
        private readonly Dictionary<IExcavation, System.Threading.Tasks.Task> prefetch =
            new Dictionary<IExcavation, System.Threading.Tasks.Task>();
        /// <summary>Open cuts of the queued shape jobs.</summary>
        private readonly Dictionary<IExcavation, VoxelPlanet.Cut> cuts = new Dictionary<IExcavation, VoxelPlanet.Cut>();

        public int Active => jobs.Count;
        /// <summary>Cells removed by scheduled jobs since start (diagnostics, QA).</summary>
        public long TotalMined { get; private set; }
        /// <summary>Milliseconds spent in the last frame (diagnostics).</summary>
        public double LastFrameMs { get; private set; }

        public void Initialize(VoxelPlanet owner) => planet = owner;

        /// <summary>Queues a job; false if the queue is full (nothing happens then).</summary>
        public bool Enqueue(IExcavation job)
        {
            if (job == null || !job.Running || jobs.Count >= MaxJobs || jobs.Contains(job)) return false;
            jobs.Add(job);
            // Sample the job's chunks on a worker thread (the field is immutable): the main thread then only removes.
            if (planet != null)
            {
                if (job is ExcavationJob) cuts[job] = planet.BeginCut();
                var keys = new List<Vector3Int>();
                int size = planet.Data.CellsPerChunk;
                Vector3Int lo = VoxelData.ChunkOf(job.Min, size), hi = VoxelData.ChunkOf(job.Max, size);
                for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                for (int z = lo.z; z <= hi.z; z++) keys.Add(new Vector3Int(x, y, z));
                var data = planet.Data;
                prefetch[job] = System.Threading.Tasks.Task.Run(() => data.Prefetch(keys));
            }
            return true;
        }

        /// <summary>The job digs no more (ended, cancelled): its cut shows as soon as its chunks are meshed.</summary>
        private void Close(IExcavation job)
        {
            if (cuts.Remove(job, out var cut)) planet.EndCut(cut);
        }

        /// <summary>Fallback when the queue is full: runs one job to its end at once (rare, one frame spike).</summary>
        public void RunNow(IExcavation job)
        {
            if (planet == null || job == null) return;
            job.Tick(float.PositiveInfinity);
            var cut = planet.BeginCut();
            using (planet.Batch())
                while (job.Running)
                {
                    mined.Clear();
                    job.Step(planet.Data, 1 << 20, mined);
                    Remove(job, cut);
                    TotalMined += mined.Count;
                }
            planet.EndCut(cut);
            mined.Clear();
        }

        /// <summary>Tells the planet about the cells of one step, and how the ground of this job comes apart.</summary>
        private void Remove(IExcavation job, VoxelPlanet.Cut cut)
        {
            if (mined.Count == 0) return;
            var source = job is IBreaksGround known ? known.Break
                : job is VeinJob vein ? new BreakSource(BreakStyle.Nanites, (Vector3)vein.Head + Vector3.one * .5f) : default;
            // Robots, drones and swarms take one piece per step: its cells are the whole break.
            if (source.Cells <= 0) source = source.For(mined.Count);
            using (planet.Breaking(source))
                foreach (var cell in mined) planet.Changed(cell, true, cut);
        }

        /// <summary>Runs all queued jobs to the end right now (tests, saving): no budget.</summary>
        public void CompleteAll()
        {
            while (jobs.Count > 0)
            {
                foreach (var job in jobs) job.Tick(float.PositiveInfinity);
                Run(int.MaxValue, double.MaxValue);
            }
        }

        /// <summary>
        /// B-12: stops every queued job where it is (loading a save). Cells already removed stay booked in the job's pack,
        /// a blast's overflow is settled by its end handler; the loaded state then replaces all balances.
        /// </summary>
        public void CancelAll()
        {
            if (jobs.Count == 0) return;
            var running = jobs.ToArray();
            jobs.Clear();
            prefetch.Clear();
            next = 0;
            foreach (var job in running)
            {
                Close(job);
                job.Cancel();
            }
        }

        private void Update()
        {
            if (planet == null || jobs.Count == 0) { LastFrameMs = 0; return; }
            for (int i = 0; i < jobs.Count; i++) jobs[i].Tick(Time.deltaTime);
            Run(FrameWorkUnits, FrameBudgetMs);
        }

        private void Run(int units, double milliseconds)
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            long limit = milliseconds >= double.MaxValue ? long.MaxValue
                : started + (long)(milliseconds * System.Diagnostics.Stopwatch.Frequency / 1000);
            int spent = 0, waited = 0;
            using (planet.Batch())
            {
                while (jobs.Count > 0 && spent < units)
                {
                    if (next >= jobs.Count) next = 0;
                    var job = jobs[next];
                    // Wait (without blocking) until the job's chunks are sampled; forced runs wait for it.
                    if (prefetch.TryGetValue(job, out var sampling))
                    {
                        if (!sampling.IsCompleted && milliseconds < double.MaxValue)
                        {
                            if (++waited >= jobs.Count) break;
                            next++;
                            continue;
                        }
                        sampling.Wait();
                        prefetch.Remove(job);
                    }
                    mined.Clear();
                    int used = job.Step(planet.Data, Mathf.Min(Slice, units - spent), mined);
                    spent += used;
                    cuts.TryGetValue(job, out var cut);
                    Remove(job, cut);
                    TotalMined += mined.Count;
                    if (used == 0 && job.Running)
                    {
                        // A paced job (nanite swarm) waits for its next allowance; stop once every job waits.
                        if (++waited >= jobs.Count) break;
                        next++;
                        continue;
                    }
                    waited = 0;
                    if (!job.Running)
                    {
                        jobs.RemoveAt(next);
                        Close(job);
                    }
                    else next++;
                    if (System.Diagnostics.Stopwatch.GetTimestamp() > limit) break;
                }
            }
            LastFrameMs = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        /// <summary>
        /// Hands everything in <paramref name="pack"/> to the cannon without a way over the deck, like the platform's
        /// anchor release: what the running stage still needs fills its containers, the rest counts as delivered at
        /// once (ENTSCHEIDUNGEN.md #367), so the overflow of an excavation stays in the material balance.
        /// Tool deliveries (dynamite, singularity) pay no volume credits (B-06, ENTSCHEIDUNGEN.md #124), not even with
        /// the shot; contracts, their bonus and the quota count as usual. Returns the volume handed over in cm³.
        /// </summary>
        public static long DeliverAll(HarvestInventory pack, EarthFreight freight)
        {
            if (pack == null || freight == null || pack.Amount == 0) return 0;
            long delivered = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long amount = pack.AmountOf(material);
                if (amount <= 0 || !freight.Program.Contains(material)) continue;
                // Leaves the pack through a transfer: materials outside the program stay booked in the pack.
                if (pack.TransferTo(new HarvestInventory(amount), material) != amount) continue;
                freight.DeliverDirect(material, amount, false);
                delivered += amount;
            }
            return delivered;
        }

        private void OnDestroy()
        {
            foreach (var job in jobs) job.Cancel();
            jobs.Clear();
            prefetch.Clear();
            cuts.Clear();
        }
    }
}
