using UnityEngine.Profiling;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Counts managed allocations of the current thread with the profiler recorder "GC.Alloc".
    /// <c>GC.GetAllocatedBytesForCurrentThread</c> always returns 0 in Unity's Mono, so a test built on it can never fail.
    /// </summary>
    internal static class AllocationProbe
    {
        public static Recorder Begin()
        {
            var recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            return recorder;
        }

        /// <summary>
        /// Closes the window: number of allocations since <see cref="Begin"/>. Store the result before asserting on it: the
        /// other argument of <c>Assert.AreEqual</c> is boxed first and would count.
        /// </summary>
        public static int End(Recorder recorder)
        {
            recorder.enabled = false;
            int count = recorder.sampleBlockCount;
            recorder.CollectFromAllThreads();
            return count;
        }
    }

    public sealed class AllocationProbeTests
    {
        private static object kept;

        [NUnit.Framework.Test]
        public void TheProbeSeesAllocations()
        {
            var probe = AllocationProbe.Begin();
            for (int i = 0; i < 50; i++) kept = new float[3];
            NUnit.Framework.Assert.GreaterOrEqual(AllocationProbe.End(probe), 50);
            NUnit.Framework.Assert.NotNull(kept);
        }
    }
}
