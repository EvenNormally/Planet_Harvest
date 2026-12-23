using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Order of the save files written in the background (pure, no Unity objects). One job runs at a time, so two jobs never
    /// write the same file at once. A job that waits is replaced by a newer one for the same path (the newer state contains
    /// it). The work runs on a background thread, everything else (<see cref="Enqueue"/>, <see cref="Poll"/>,
    /// <see cref="Flush"/> and the completion of a job) on the thread that owns the queue.
    /// </summary>
    public sealed class SaveQueue
    {
        private sealed class Job
        {
            public string Path;
            public Action Work;
            public Action<Exception> Done;
        }

        private readonly Func<Action, Task> start;
        private readonly List<Job> waiting = new List<Job>(2);
        private Job running;
        private Task task;

        /// <param name="start">Starts the work of a job; null = the thread pool. Tests pass their own.</param>
        public SaveQueue(Func<Action, Task> start = null)
        {
            this.start = start ?? (work => Task.Run(work));
        }

        /// <summary>A job runs or waits (its completion has not been called yet).</summary>
        public bool Busy => running != null;
        public int Waiting => waiting.Count;

        /// <summary>
        /// Adds a job. <paramref name="done"/> is called once by <see cref="Poll"/> or <see cref="Flush"/> with the error of
        /// the work or null, before the next job starts; never for a job that a newer one replaced while it waited.
        /// </summary>
        public void Enqueue(string path, Action work, Action<Exception> done)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("path", nameof(path));
            var job = new Job { Path = path, Work = work ?? throw new ArgumentNullException(nameof(work)), Done = done };
            int same = waiting.FindIndex(other => string.Equals(other.Path, path, StringComparison.Ordinal));
            if (same >= 0) waiting[same] = job;
            else waiting.Add(job);
            StartNext();
        }

        /// <summary>Completes a finished job and starts the next one; cheap while nothing is finished (call it every frame).</summary>
        public void Poll()
        {
            if (running != null && task.IsCompleted) Complete();
        }

        /// <summary>Waits for every running and waiting job and completes them (quit, scene change, load, manual save).</summary>
        public void Flush()
        {
            while (running != null)
            {
                try { task.Wait(); }
                catch (AggregateException) { } // Complete hands the error to the job.
                Complete();
            }
        }

        private void Complete()
        {
            var job = running;
            Exception error = task.Exception?.GetBaseException();
            if (error == null && task.IsCanceled) error = new OperationCanceledException();
            running = null;
            task = null;
            try { job.Done?.Invoke(error); }
            finally { StartNext(); }
        }

        private void StartNext()
        {
            if (running != null || waiting.Count == 0) return;
            running = waiting[0];
            waiting.RemoveAt(0);
            task = start(running.Work);
        }
    }
}
