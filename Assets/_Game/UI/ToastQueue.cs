using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Order of the messages that wait for the toast area (pure, <see cref="Toaster"/> shows them). Celebrations come before
    /// notices and keep the order they arrived in, so "stage finished" is read before what it brought. A celebration is
    /// never dropped; of the notices only the newest <see cref="MaxNotices"/> wait, the oldest one goes first.
    /// </summary>
    public sealed class ToastQueue
    {
        /// <summary>Most notices that wait: build chatter of a minute ago tells nobody anything.</summary>
        public const int MaxNotices = 4;

        private readonly Queue<string> celebrations = new Queue<string>(), notices = new Queue<string>();
        private string lastNotice;

        public int Count => celebrations.Count + notices.Count;

        /// <summary>Queues a message. False when it is empty or repeats the notice queued just before it.</summary>
        public bool Add(string text, bool celebrate)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (celebrate)
            {
                celebrations.Enqueue(text);
                return true;
            }
            if (notices.Count > 0 && lastNotice == text) return false;
            notices.Enqueue(text);
            lastNotice = text;
            while (notices.Count > MaxNotices) notices.Dequeue();
            return true;
        }

        /// <summary>Takes the next message out: the oldest celebration, else the oldest notice.</summary>
        public bool TryNext(out string text, out bool celebrate)
        {
            celebrate = celebrations.Count > 0;
            var from = celebrate ? celebrations : notices;
            text = from.Count > 0 ? from.Dequeue() : null;
            return text != null;
        }

        /// <summary>Whether this text waits.</summary>
        public bool Holds(string text) => text != null && (celebrations.Contains(text) || notices.Contains(text));
    }
}
