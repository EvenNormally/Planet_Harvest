using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// One TCP link (host side or guest side). TCP frames preserve the order of snapshots, edits and commands.
    /// <see cref="Host"/> accepts exactly one peer (tests, simple tools); <see cref="Net.TcpCrewTransport"/> keeps the
    /// listener itself and hands every accepted socket to its own link through <see cref="Adopt"/>.
    /// </summary>
    public sealed class CrewConnection : IDisposable
    {
        private const int MaxBytes = 48 * 1024 * 1024;
        /// <summary>
        /// B-03: limits by volume, not by count. A join snapshot of a heavily mined world is several hundred terrain
        /// packets; the sender queues up to <see cref="MaxQueuedBytes"/>, the reader stops reading (TCP slows the host
        /// down) while <see cref="ReadAhead"/> frames wait for the main thread, and writes bundle frames up to
        /// <see cref="WriteBatchBytes"/>.
        /// </summary>
        public const long MaxQueuedBytes = 512L * 1024 * 1024;
        public const int ReadAhead = 128, WriteBatchBytes = 1 << 20;
        private long queuedBytes;
        private TcpListener listener;
        private TcpClient socket;
        private Task connecting, writing;
        private float deadline;
        private readonly Queue<byte[]> outgoing = new Queue<byte[]>();
        private ConcurrentQueue<string> incoming;
        private Task reading;
        private NetworkStream stream;
        private long bytesReceived;
        /// <summary>Diagnostics: framed bytes queued for sending and bytes read, including 4-byte headers.</summary>
        public long BytesSent { get; private set; }
        public long BytesReceived => Interlocked.Read(ref bytesReceived);
        public bool Hosting => listener != null;
        public bool Joined => stream != null && !Hosting;
        public bool Connected => stream != null;
        public bool Busy => connecting != null;
        public event Action Opened, Closed;
        public event Action<string> Received;

        public void Host(int port)
        {
            Dispose();
            var server = new TcpListener(IPAddress.Any, port);
            server.Start(1);
            Net.SocketHandles.KeepPrivate(server.Server);
            listener = server;
        }

        public void Join(string address, int port, float now)
        {
            Dispose();
            socket = new TcpClient();
            Net.SocketHandles.KeepPrivate(socket.Client);
            connecting = socket.ConnectAsync(address, port);
            deadline = now + 8;
        }

        /// <summary>Opens this link on a socket a listener accepted elsewhere (raises <see cref="Opened"/>).</summary>
        public void Adopt(TcpClient accepted)
        {
            Dispose();
            socket = accepted ?? throw new ArgumentNullException(nameof(accepted));
            Open();
        }

        public void Tick(float now)
        {
            if (listener != null && listener.Pending())
            {
                var candidate = listener.AcceptTcpClient();
                if (Connected) candidate.Close();
                else { socket = candidate; Open(); }
            }
            if (connecting != null)
            {
                if (connecting.IsCompleted)
                {
                    connecting.GetAwaiter().GetResult();
                    connecting = null;
                    Open();
                }
                else if (now > deadline) throw new IOException("Zeitüberschreitung beim Beitritt.");
            }
            if (stream == null) return;
            for (int i = 0; i < 64 && incoming.TryDequeue(out var json); i++) Received?.Invoke(json);
            if (reading.IsCompleted && incoming.IsEmpty)
            {
                reading.GetAwaiter().GetResult();
                DropPeer();
                return;
            }
            if (writing != null && writing.IsCompleted)
            {
                writing.GetAwaiter().GetResult();
                writing = null;
            }
            if (writing == null && outgoing.Count > 0)
            {
                byte[] frame = outgoing.Dequeue();
                queuedBytes -= frame.Length;
                if (outgoing.Count > 0 && frame.Length < WriteBatchBytes)
                {
                    // Small frames go out together: one write per frame would cap the join at one packet per tick.
                    var batch = new MemoryStream(WriteBatchBytes);
                    batch.Write(frame, 0, frame.Length);
                    while (outgoing.Count > 0 && batch.Length + outgoing.Peek().Length <= WriteBatchBytes)
                    {
                        var more = outgoing.Dequeue();
                        queuedBytes -= more.Length;
                        batch.Write(more, 0, more.Length);
                    }
                    frame = batch.ToArray();
                }
                writing = stream.WriteAsync(frame, 0, frame.Length);
            }
        }

        private void Open()
        {
            Net.SocketHandles.KeepPrivate(socket.Client);
            socket.NoDelay = true;
            stream = socket.GetStream();
            incoming = new ConcurrentQueue<string>();
            reading = ReadFrames(stream, incoming, this);
            Opened?.Invoke();
        }

        private static async Task ReadFrames(NetworkStream source, ConcurrentQueue<string> queue, CrewConnection owner)
        {
            byte[] header = new byte[4];
            while (await ReadExactly(source, header).ConfigureAwait(false))
            {
                int length = BitConverter.ToInt32(header, 0);
                if (length < 1 || length > MaxBytes) throw new InvalidDataException("Ungültiges Crew-Paket.");
                byte[] bytes = new byte[length];
                if (!await ReadExactly(source, bytes).ConfigureAwait(false)) throw new EndOfStreamException();
                Interlocked.Add(ref owner.bytesReceived, length + header.Length);
                queue.Enqueue(Encoding.UTF8.GetString(bytes));
                // Back pressure instead of an error (B-03): wait until the main thread has taken frames.
                while (queue.Count >= ReadAhead)
                {
                    if (!source.CanRead) return;
                    await Task.Delay(2).ConfigureAwait(false);
                }
            }
        }

        private static async Task<bool> ReadExactly(NetworkStream source, byte[] bytes)
        {
            int offset = 0;
            while (offset < bytes.Length)
            {
                int count = await source.ReadAsync(bytes, offset, bytes.Length - offset).ConfigureAwait(false);
                if (count == 0)
                {
                    if (offset != 0) throw new EndOfStreamException();
                    return false;
                }
                offset += count;
            }
            return true;
        }

        public void Send(string json)
        {
            if (!Connected) return;
            int count = Encoding.UTF8.GetByteCount(json);
            if (count > MaxBytes || queuedBytes + count + 4 > MaxQueuedBytes) throw new IOException("Crew-Verbindung überlastet.");
            byte[] frame = new byte[count + 4];
            Buffer.BlockCopy(BitConverter.GetBytes(count), 0, frame, 0, 4);
            Encoding.UTF8.GetBytes(json, 0, json.Length, frame, 4);
            outgoing.Enqueue(frame);
            queuedBytes += frame.Length;
            BytesSent += frame.Length;
        }

        public void DropPeer()
        {
            bool existed = socket != null;
            socket?.Close();
            socket = null;
            stream = null;
            connecting = writing = reading = null;
            outgoing.Clear();
            queuedBytes = 0;
            if (existed) Closed?.Invoke();
        }

        public void Dispose()
        {
            listener?.Stop();
            listener = null;
            DropPeer();
        }
    }
}
