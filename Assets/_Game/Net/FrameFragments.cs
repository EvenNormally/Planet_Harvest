using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PlanetHarvest.Net
{
    /// <summary>
    /// Splits crew frames into message parts and joins them again. Steam limits one message to 512 KB, while a join
    /// snapshot frame can be several megabytes. Every part starts with one marker byte (<see cref="More"/> or
    /// <see cref="Last"/>) followed by at most <see cref="MaxPayload"/> bytes of the UTF-8 frame. Parts of one link
    /// arrive reliably and in order, so a frame is simply the concatenation up to its last part.
    /// No Unity objects: EditMode tests cover it.
    /// </summary>
    public static class FrameFragments
    {
        public const byte More = 0, Last = 1;
        /// <summary>Frame bytes per part (256 KB, half of Steam's message limit).</summary>
        public const int MaxPayload = 256 * 1024;
        public const int MaxPart = MaxPayload + 1;
        /// <summary>Same limits as a TCP link (<see cref="Core.CrewConnection"/>, B-03).</summary>
        public const int MaxFrameBytes = 48 * 1024 * 1024;
        public const long MaxQueuedBytes = 512L * 1024 * 1024;

        /// <summary>Appends the parts of <paramref name="json"/> to <paramref name="parts"/>; returns the bytes added.</summary>
        public static int Split(string json, Queue<byte[]> parts)
        {
            if (string.IsNullOrEmpty(json)) throw new ArgumentException("Empty crew frame.", nameof(json));
            byte[] frame = Encoding.UTF8.GetBytes(json);
            if (frame.Length > MaxFrameBytes) throw new IOException("Crew-Paket zu groß.");
            int added = 0;
            for (int offset = 0; offset < frame.Length; offset += MaxPayload)
            {
                int count = Math.Min(MaxPayload, frame.Length - offset);
                var part = new byte[count + 1];
                part[0] = offset + count >= frame.Length ? Last : More;
                Buffer.BlockCopy(frame, offset, part, 1, count);
                parts.Enqueue(part);
                added += part.Length;
            }
            return added;
        }

        /// <summary>Joins the parts of one link; one instance per link.</summary>
        public sealed class Assembler
        {
            private readonly MemoryStream pending = new MemoryStream();

            /// <summary>Bytes of an unfinished frame.</summary>
            public long Pending => pending.Length;

            /// <summary>
            /// Adds one received part. Returns true and the whole frame once its last part arrived. Throws
            /// <see cref="InvalidDataException"/> on an unknown marker, an empty or oversized part or an oversized frame.
            /// </summary>
            public bool Add(byte[] data, int count, out string json)
            {
                json = null;
                if (count < 2 || count > MaxPart) throw new InvalidDataException("Ungültiges Crew-Paket.");
                byte marker = data[0];
                if (marker != More && marker != Last) throw new InvalidDataException("Ungültiges Crew-Paket.");
                if (pending.Length + count - 1 > MaxFrameBytes) throw new InvalidDataException("Ungültiges Crew-Paket.");
                pending.Write(data, 1, count - 1);
                if (marker == More) return false;
                json = Encoding.UTF8.GetString(pending.GetBuffer(), 0, (int)pending.Length);
                pending.SetLength(0);
                return true;
            }

            public void Clear() => pending.SetLength(0);
        }

        /// <summary>
        /// Parts waiting to be sent on one link, limited by volume like a TCP link (B-03): beyond
        /// <see cref="MaxQueuedBytes"/> the link counts as overloaded.
        /// </summary>
        public sealed class Outbox
        {
            private readonly Queue<byte[]> parts = new Queue<byte[]>();
            public long QueuedBytes { get; private set; }
            public int Count => parts.Count;

            /// <summary>Queues a frame; returns its size in parts' bytes. Throws <see cref="IOException"/> when overloaded.</summary>
            public int Enqueue(string json)
            {
                int size = Encoding.UTF8.GetByteCount(json ?? string.Empty);
                int partCount = Math.Max(1, (size + MaxPayload - 1) / MaxPayload);
                if (QueuedBytes + size + partCount > MaxQueuedBytes) throw new IOException("Crew-Verbindung überlastet.");
                int added = Split(json, parts);
                QueuedBytes += added;
                return added;
            }

            public byte[] Peek() => parts.Peek();

            public void Dequeue() => QueuedBytes -= parts.Dequeue().Length;

            public void Clear()
            {
                parts.Clear();
                QueuedBytes = 0;
            }
        }
    }
}
