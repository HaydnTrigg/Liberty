using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Platform;

namespace Liberty.Network;

internal sealed class Connection
{
    private readonly record struct Outgoing(byte[] Bytes, bool IsMessage);

    private readonly Socket socket;
    private readonly NetworkStream stream;
    private readonly Lock sync = new();
    private readonly List<Outgoing> queue = [];
    private readonly CancellationTokenSource stopping = new();
    private readonly long[] queueHistory = [1000, 1000, 1000];
    private Action<Connection, FrameKind, byte[]>? received;
    private Action<Connection>? closed;
    private bool writing;
    private bool closing;
    private int isClosed;
    private long queuedMessages;
    private long queuedBytes;
    private long bytesSent;
    private long bytesReceived;
    private long messagesSent;
    private long messagesReceived;
    private long lastSend = Environment.TickCount64;
    private long lastReceive = Environment.TickCount64;
    private long closeStart;
    private long lastHistory = Environment.TickCount64;
    private long bytesSentAtHistory;
    private long throughput;
    private double linkSaturation;

    public Connection(Socket socket)
    {
        this.socket = socket;
        stream = new NetworkStream(socket, ownsSocket: true);
    }

    public uint Id { get; set; }

    public long LastReceive => Interlocked.Read(ref lastReceive);

    public double LinkSaturation
    {
        get
        {
            lock (sync)
            {
                return linkSaturation;
            }
        }
    }

    public async Task WriteFrameAsync(byte[] frame, CancellationToken cancellation)
    {
        await stream.WriteAsync(frame, cancellation).ConfigureAwait(false);
        Interlocked.Add(ref bytesSent, frame.Length);
    }

    public async Task<(FrameKind Kind, byte[] Body)> ReadFrameAsync(CancellationToken cancellation)
    {
        (FrameKind Kind, byte[] Body) frame = await FrameCodec.ReadAsync(stream, cancellation).ConfigureAwait(false);
        Interlocked.Add(ref bytesReceived, Protocol.FrameHeaderSize + frame.Body.Length);
        Interlocked.Exchange(ref lastReceive, Environment.TickCount64);
        return frame;
    }

    public void Start(Action<Connection, FrameKind, byte[]> onReceived, Action<Connection> onClosed)
    {
        received = onReceived;
        closed = onClosed;
        _ = ReceiveLoopAsync();
        _ = KeepAliveLoopAsync();
    }

    public bool Send(byte[] message)
    {
        if (message.Length > Protocol.MaxMessageSize)
        {
            Log.Error($"A message of {message.Length} bytes is too big to send.");
            return false;
        }
        return Enqueue(new Outgoing(message, IsMessage: true), last: false);
    }

    public bool SendFrame(byte[] frame) => Enqueue(new Outgoing(frame, IsMessage: false), last: false);

    public void Close(GoodbyeReason reason) =>
        Enqueue(new Outgoing(FrameCodec.Frame(FrameKind.Goodbye, (byte)reason), IsMessage: false), last: true);

    public void Abort()
    {
        if (Interlocked.Exchange(ref isClosed, 1) != 0)
        {
            return;
        }
        stopping.Cancel();
        socket.Dispose();
        closed?.Invoke(this);
    }

    public ConnectionStats Stats()
    {
        lock (sync)
        {
            return new ConnectionStats(Interlocked.Read(ref bytesSent), Interlocked.Read(ref bytesReceived),
                Interlocked.Read(ref messagesSent), Interlocked.Read(ref messagesReceived), throughput,
                queuedMessages, queuedBytes);
        }
    }

    public bool UpdateQueueHistory(long now)
    {
        lock (sync)
        {
            long elapsed = now - lastHistory;
            if (elapsed <= 1000)
            {
                return false;
            }
            lastHistory = now;

            long total = queuedBytes + queueHistory[0] + queueHistory[1];
            queueHistory[2] = queueHistory[1];
            queueHistory[1] = queueHistory[0];
            queueHistory[0] = queuedBytes;
            linkSaturation = total / 3 * 0.0005;

            long sent = Interlocked.Read(ref bytesSent);
            throughput = (sent - bytesSentAtHistory) * 1000 / elapsed;
            bytesSentAtHistory = sent;
            return true;
        }
    }

    private bool Enqueue(Outgoing entry, bool last)
    {
        lock (sync)
        {
            if (closing || isClosed != 0)
            {
                return false;
            }
            if (last)
            {
                closing = true;
                closeStart = Environment.TickCount64;
            }
            queue.Add(entry);
            if (entry.IsMessage)
            {
                queuedMessages++;
                queuedBytes += entry.Bytes.Length;
            }
            if (writing)
            {
                return true;
            }
            writing = true;
        }
        ThreadPool.UnsafeQueueUserWorkItem(static connection => _ = connection.WriteLoopAsync(), this, preferLocal: false);
        return true;
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            while (true)
            {
                Outgoing[] entries;
                lock (sync)
                {
                    if (queue.Count == 0)
                    {
                        writing = false;
                        return;
                    }
                    entries = queue.ToArray();
                    queue.Clear();
                }

                List<byte[]> batch = [];
                int batchContent = 0;
                long messageBytes = 0;
                bool goodbye = false;
                foreach (Outgoing entry in entries)
                {
                    if (entry.IsMessage)
                    {
                        if (batch.Count != 0 && batchContent + sizeof(uint) + entry.Bytes.Length > Protocol.MaxBatchContent)
                        {
                            await WriteBatchAsync(batch).ConfigureAwait(false);
                            batchContent = 0;
                        }
                        batch.Add(entry.Bytes);
                        batchContent += sizeof(uint) + entry.Bytes.Length;
                        messageBytes += entry.Bytes.Length;
                        continue;
                    }
                    await WriteBatchAsync(batch).ConfigureAwait(false);
                    batchContent = 0;
                    await WriteAsync(entry.Bytes).ConfigureAwait(false);
                    goodbye = entry.Bytes[4] == (byte)FrameKind.Goodbye;
                }
                await WriteBatchAsync(batch).ConfigureAwait(false);

                lock (sync)
                {
                    foreach (Outgoing entry in entries)
                    {
                        if (entry.IsMessage)
                        {
                            queuedMessages--;
                        }
                    }
                    queuedBytes -= messageBytes;
                }
                if (goodbye)
                {
                    socket.Shutdown(SocketShutdown.Send);
                    return;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException)
        {
            Abort();
        }
    }

    private async Task WriteBatchAsync(List<byte[]> batch)
    {
        if (batch.Count == 0)
        {
            return;
        }
        await WriteAsync(FrameCodec.Batch(batch)).ConfigureAwait(false);
        Interlocked.Add(ref messagesSent, batch.Count);
        batch.Clear();
    }

    private async Task WriteAsync(byte[] frame)
    {
        await stream.WriteAsync(frame, stopping.Token).ConfigureAwait(false);
        Interlocked.Add(ref bytesSent, frame.Length);
        Interlocked.Exchange(ref lastSend, Environment.TickCount64);
    }

    private async Task ReceiveLoopAsync()
    {
        try
        {
            while (true)
            {
                (FrameKind kind, byte[] body) = await ReadFrameAsync(stopping.Token).ConfigureAwait(false);
                switch (kind)
                {
                    case FrameKind.Batch:
                        foreach (byte[] message in FrameCodec.ReadBatch(body))
                        {
                            Interlocked.Increment(ref messagesReceived);
                            received!(this, FrameKind.Batch, message);
                        }
                        break;
                    case FrameKind.KeepAlive:
                        break;
                    case FrameKind.Goodbye:
                        Abort();
                        return;
                    default:
                        received!(this, kind, body);
                        break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException
            or InvalidDataException or OperationCanceledException)
        {
            if (exception is InvalidDataException)
            {
                Log.Warning($"Connection {Id}: {exception.Message}; closed.");
            }
        }
        Abort();
    }

    private async Task KeepAliveLoopAsync()
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(250));
        try
        {
            while (await timer.WaitForNextTickAsync(stopping.Token).ConfigureAwait(false))
            {
                long now = Environment.TickCount64;
                bool idle;
                lock (sync)
                {
                    if (closing)
                    {
                        if (now - closeStart > Protocol.CloseTimeout)
                        {
                            break;
                        }
                        continue;
                    }
                    idle = !writing;
                }
                if (now - LastReceive > Protocol.DeadTimeout)
                {
                    Log.Warning($"Connection {Id}: nothing arrived for {Protocol.DeadTimeout / 1000} seconds; closed.");
                    break;
                }
                if (idle && now - Interlocked.Read(ref lastSend) >= Protocol.KeepAliveInterval)
                {
                    SendFrame(FrameCodec.Frame(FrameKind.KeepAlive));
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        Abort();
    }
}
