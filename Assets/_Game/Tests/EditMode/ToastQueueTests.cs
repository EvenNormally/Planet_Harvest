using NUnit.Framework;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>Order of the waiting messages: a celebration is never lost and never overtaken by a later one.</summary>
    public class ToastQueueTests
    {
        private static string Next(ToastQueue queue) => queue.TryNext(out string text, out _) ? text : null;

        [Test]
        public void CelebrationsComeFirstInTheOrderTheyArrived()
        {
            var queue = new ToastQueue();
            queue.Add("built", false);
            queue.Add("stage", true);
            queue.Add("tier", true);
            queue.Add("sold", false);
            Assert.AreEqual(4, queue.Count);
            Assert.IsTrue(queue.TryNext(out string text, out bool celebrate));
            Assert.AreEqual("stage", text);
            Assert.IsTrue(celebrate);
            Assert.AreEqual("tier", Next(queue));
            Assert.IsTrue(queue.TryNext(out text, out celebrate));
            Assert.AreEqual("built", text);
            Assert.IsFalse(celebrate);
            Assert.AreEqual("sold", Next(queue));
            Assert.IsFalse(queue.TryNext(out text, out _));
            Assert.IsNull(text);
        }

        [Test]
        public void OnlyTheOldestNoticeFallsOut()
        {
            var queue = new ToastQueue();
            for (int i = 0; i < 6; i++) queue.Add("celebration " + i, true);
            for (int i = 0; i < ToastQueue.MaxNotices + 3; i++) queue.Add("notice " + i, false);
            Assert.AreEqual(6 + ToastQueue.MaxNotices, queue.Count);
            for (int i = 0; i < 6; i++) Assert.AreEqual("celebration " + i, Next(queue));
            for (int i = 3; i < ToastQueue.MaxNotices + 3; i++) Assert.AreEqual("notice " + i, Next(queue));
            Assert.AreEqual(0, queue.Count);
        }

        [Test]
        public void TheSameNoticeTwiceInARowWaitsOnce()
        {
            var queue = new ToastQueue();
            Assert.IsTrue(queue.Add("too far", false));
            Assert.IsFalse(queue.Add("too far", false));
            Assert.IsTrue(queue.Add("built", false));
            Assert.IsTrue(queue.Add("too far", false), "after another message it is news again");
            Assert.IsFalse(queue.Add(null, true));
            Assert.IsFalse(queue.Add(string.Empty, false));
            Assert.AreEqual(3, queue.Count);
            Assert.AreEqual("too far", Next(queue));
            Assert.AreEqual("built", Next(queue));
            Assert.AreEqual("too far", Next(queue));
            Assert.IsTrue(queue.Add("too far", false), "nothing waits any more");
        }

        [Test]
        public void HoldsFindsWhatWaits()
        {
            var queue = new ToastQueue();
            queue.Add("stage", true);
            queue.Add("built", false);
            Assert.IsTrue(queue.Holds("stage"));
            Assert.IsTrue(queue.Holds("built"));
            Assert.IsFalse(queue.Holds("sold"));
            Assert.IsFalse(queue.Holds(null));
            Next(queue);
            Assert.IsFalse(queue.Holds("stage"));
        }
    }
}
