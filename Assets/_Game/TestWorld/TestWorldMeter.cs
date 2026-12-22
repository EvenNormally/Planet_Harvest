using System;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.Profiling;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// Frame times of the test world over the last frames (real time between frames, so with everything the editor or the
    /// graphics card add), the measured time of the single systems, memory, collections and the crew link. Collecting costs
    /// no allocation; the percentiles are computed when somebody looks.
    /// </summary>
    public sealed class TestWorldMeter
    {
        public const int Capacity = 1800;

        private readonly float[] frames = new float[Capacity], sorted = new float[Capacity];
        private readonly EarthMining miner;
        private int next, count, collections;
        private double meshBefore, meshSum, meshPeak, beams, robots, buildings;
        private long bytesBefore, bytes;
        private float seconds;

        /// <summary>Where the long frames come from (profiler markers of the phases and of the game's own systems).</summary>
        public FrameSpikes Spikes { get; } = new FrameSpikes();

        public TestWorldMeter(EarthMining owner)
        {
            miner = owner;
            Restart();
        }

        public int Frames => count;
        /// <summary>Milliseconds per frame.</summary>
        public double Mean { get; private set; }
        public double P95 { get; private set; }
        public double P99 { get; private set; }
        public double Worst { get; private set; }
        /// <summary>Rebuilding terrain meshes: mean and highest milliseconds per frame.</summary>
        public double MeshMean => count > 0 ? meshSum / Math.Max(1, total) : 0;
        public double MeshPeak => meshPeak;
        public double BeamMean => beams / Math.Max(1, total);
        public double RobotMean => robots / Math.Max(1, total);
        public double BuildingMean => buildings / Math.Max(1, total);
        public int Collections => GC.CollectionCount(0) - collections;
        public double MemoryMegabytes { get; private set; }
        public double KilobytesPerSecond => seconds > 0 ? bytes / 1024.0 / seconds : 0;
        public float Seconds => seconds;
        private int total;

        /// <summary>Forgets everything measured so far.</summary>
        public void Restart()
        {
            next = count = total = 0;
            meshSum = meshPeak = beams = robots = buildings = 0;
            seconds = 0;
            bytes = 0;
            collections = GC.CollectionCount(0);
            Spikes.Restart();
            meshBefore = miner.Planet.RebuildMilliseconds;
            bytesBefore = Bytes();
        }

        internal void Tick(float frameSeconds)
        {
            frames[next] = frameSeconds * 1000;
            Spikes.Tick(frameSeconds * 1000);
            next = (next + 1) % Capacity;
            if (count < Capacity) count++;
            total++;
            seconds += frameSeconds;
            double mesh = miner.Planet.RebuildMilliseconds, spent = Math.Max(0, mesh - meshBefore);
            meshBefore = mesh;
            meshSum += spent;
            meshPeak = Math.Max(meshPeak, spent);
            beams += miner.Beams.LastFrameMs;
            buildings += miner.Buildings.LastFrameMs;
            for (int i = 0; i < StationKit.Fleets.Length; i++)
            {
                var fleet = miner.FleetOf(StationKit.Fleets[i]);
                if (fleet) robots += fleet.LastFrameMs;
            }
            long now = Bytes();
            // A new session starts its counters again.
            bytes += Math.Max(0, now - bytesBefore);
            bytesBefore = now;
        }

        private long Bytes() => miner.Crew ? miner.Crew.NetworkBytesSent + miner.Crew.NetworkBytesReceived : 0;

        /// <summary>Computes mean and percentiles of the kept frames.</summary>
        public void Evaluate()
        {
            MemoryMegabytes = Profiler.GetTotalAllocatedMemoryLong() / 1048576.0;
            Mean = P95 = P99 = Worst = 0;
            if (count == 0) return;
            Array.Copy(frames, sorted, count);
            Array.Sort(sorted, 0, count);
            double sum = 0;
            for (int i = 0; i < count; i++) sum += sorted[i];
            Mean = sum / count;
            P95 = Percentile(sorted, count, .95);
            P99 = Percentile(sorted, count, .99);
            Worst = sorted[count - 1];
        }

        /// <summary>Smallest value that at least the share <paramref name="share"/> of the sorted values does not exceed.</summary>
        public static float Percentile(float[] ascending, int length, double share) =>
            length <= 0 ? 0 : ascending[Mathf.Clamp((int)Math.Ceiling(length * share) - 1, 0, length - 1)];

        /// <summary>One line for the log and the report.</summary>
        public string Describe()
        {
            Evaluate();
            return FormattableString.Invariant($"{count} Bilder · Mittel {Mean:F2} ms · P95 {P95:F2} · P99 {P99:F2} · Spitze {Worst:F1} · Meshing {MeshMean:F2}/{MeshPeak:F1} · Ketten {BeamMean:F2} · Roboter {RobotMean:F2} · Gebäude {BuildingMean:F2} · GC {Collections} · Speicher {MemoryMegabytes:F0} MB · Netz {KilobytesPerSecond:F1} KB/s");
        }
    }
}
