using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PlanetHarvest.Core;

namespace PlanetHarvest.Tests
{
    /// <summary>Autosaves written in the background: one at a time, the newest waiting state wins, a flush leaves nothing open.</summary>
    public class SaveQueueTests
    {
        /// <summary>Jobs that run only when the test says so.</summary>
        private sealed class Manual
        {
            private readonly Queue<(Action work, TaskCompletionSource<bool> end)> started = new Queue<(Action, TaskCompletionSource<bool>)>();
            public int Started { get; private set; }

            public Task Start(Action work)
            {
                Started++;
                var end = new TaskCompletionSource<bool>();
                started.Enqueue((work, end));
                return end.Task;
            }

            public void Finish()
            {
                var (work, end) = started.Dequeue();
                try { work(); end.SetResult(true); }
                catch (Exception e) { end.SetException(e); }
            }
        }

        [Test]
        public void OneJobRunsAtATimeAndCompletesOnThePoll()
        {
            var manual = new Manual();
            var queue = new SaveQueue(manual.Start);
            var log = new List<string>();
            queue.Enqueue("a", () => log.Add("write a"), _ => log.Add("done a"));
            queue.Enqueue("b", () => log.Add("write b"), _ => log.Add("done b"));
            Assert.AreEqual(1, manual.Started, "the second file waits");
            queue.Poll();
            Assert.IsEmpty(log, "nothing is finished yet");
            manual.Finish();
            CollectionAssert.AreEqual(new[] { "write a" }, log, "the completion waits for the owner's thread");
            queue.Poll();
            Assert.AreEqual(2, manual.Started);
            manual.Finish();
            queue.Poll();
            CollectionAssert.AreEqual(new[] { "write a", "done a", "write b", "done b" }, log);
            Assert.IsFalse(queue.Busy);
        }

        [Test]
        public void ANewerStateReplacesTheWaitingOneOfTheSameFile()
        {
            var manual = new Manual();
            var queue = new SaveQueue(manual.Start);
            var log = new List<string>();
            foreach (int state in new[] { 1, 2, 3 }) queue.Enqueue("slot", () => log.Add("write " + state), _ => log.Add("done " + state));
            Assert.AreEqual(1, queue.Waiting, "the running one stays, only the newest waits");
            for (int i = 0; i < 2; i++) { manual.Finish(); queue.Poll(); }
            CollectionAssert.AreEqual(new[] { "write 1", "done 1", "write 3", "done 3" }, log);
            Assert.IsFalse(queue.Busy);
        }

        [Test]
        public void AFailedJobReportsItsErrorAndTheNextOneRuns()
        {
            var manual = new Manual();
            var queue = new SaveQueue(manual.Start);
            Exception first = null, second = new Exception("not called");
            queue.Enqueue("a", () => throw new IOException("disk full"), e => first = e);
            queue.Enqueue("b", () => { }, e => second = e);
            manual.Finish();
            queue.Poll();
            Assert.IsInstanceOf<IOException>(first, "the error itself, not its wrapper");
            manual.Finish();
            queue.Poll();
            Assert.IsNull(second);
        }

        [Test]
        public void AFlushWaitsForEverythingOnRealThreads()
        {
            var queue = new SaveQueue();
            int writing = 0, most = 0, written = 0, done = 0;
            for (int i = 0; i < 6; i++)
                queue.Enqueue("file " + i, () =>
                {
                    most = Math.Max(most, Interlocked.Increment(ref writing));
                    Thread.Sleep(5);
                    Interlocked.Decrement(ref writing);
                    Interlocked.Increment(ref written);
                }, e => { Assert.IsNull(e); done++; });
            queue.Flush();
            Assert.AreEqual(6, written);
            Assert.AreEqual(6, done);
            Assert.AreEqual(1, most, "never two at once");
            Assert.IsFalse(queue.Busy);
            queue.Flush();
        }
    }
}
