using System.Diagnostics;
using UnityEngine.Profiling;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Measures the frame work of one system for the frame benchmark (QA-010): wall time always, and the number of
    /// managed allocations while <see cref="CountAllocations"/> is on. The count comes from the profiler recorder
    /// "GC.Alloc" of the current thread, which only exists in the editor and in development builds; elsewhere it stays 0
    /// and <see cref="AllocationsValid"/> is false. Windows must not be nested.
    /// </summary>
    public static class FrameMeter
    {
        private static Recorder allocations;

        /// <summary>The benchmark switches the allocation count on for its measurement window (off costs nothing).</summary>
        public static bool CountAllocations { get; set; }

        /// <summary>The allocation recorder exists in this player (editor or development build).</summary>
        public static bool AllocationsValid
        {
            get
            {
                // A release player hands out a valid recorder that never samples: only trust it in a debug build.
                if (!UnityEngine.Debug.isDebugBuild) return false;
                Bind();
                return allocations.isValid;
            }
        }

        private static void Bind()
        {
            if (allocations != null) return;
            allocations = Recorder.Get("GC.Alloc");
            allocations.enabled = false;
            allocations.FilterToCurrentThread();
        }

        /// <summary>Opens a window; pass the result to <see cref="End"/>.</summary>
        public static long Begin()
        {
            if (CountAllocations)
            {
                Bind();
                allocations.enabled = true;
            }
            return Stopwatch.GetTimestamp();
        }

        /// <summary>Closes the window: milliseconds since <see cref="Begin"/> and the allocations inside it.</summary>
        public static double End(long started, out int allocated)
        {
            long ticks = Stopwatch.GetTimestamp() - started;
            allocated = 0;
            if (CountAllocations && allocations != null)
            {
                allocations.enabled = false;
                allocated = allocations.sampleBlockCount;
            }
            return ticks * 1000.0 / Stopwatch.Frequency;
        }
    }
}
