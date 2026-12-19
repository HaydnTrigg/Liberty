using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Platform;

namespace Liberty.Network;

public sealed class Connection
{
    private readonly record struct Outgoing(byte[] Bytes, bool IsMessage);

    private const int SampleIntervalMilliseconds = 1000;
    private const int QueueSamples = 3;
    private const long InitialQueueSample = 1000;
    private const double SaturationPerQueuedByte = 0.0005;

    private readonly Socket _socket;
    private readonly NetworkStream _stream;
    private readonly Lock _sync = new();
    private readonly List<Outgoing> _queue = [];
    private readonly CancellationTokenSource _stopping = new();
    private readonly long[] _queueHistory = [InitialQueueSample, InitialQueueSample, InitialQueueSample];
    private Action<Connection>? _closed;
    private bool _writing;
    private bool _closing;
    private int _isClosed;
    private long _queuedBytes;
    private long _bytesSent;
    private long _bytesReceived;
    private long _messagesSent;
    private long _messagesReceived;
    private long _lastSendTime = Environment.TickCount64;
    private long _lastReceiveTime = Environment.TickCount64;
    private long _closeStartTime;
    private long _lastSampleTime = Environment.TickCount64;
    private long _bytesSentAtLastSample;
    private long _throughput;
    private double _linkSaturation;

    internal Connection(Socket socket)
    {
        socket.NoDelay = true;
        socket.SendBufferSize = Protocol.SendBufferSize;
        _socket = socket;
        _stream = new NetworkStream(socket, ownsSocket: true);
    }

    internal uint Id { get; set; }

    internal IConnectionHandler Handler { get; set; } = IConnectionHandler.None;

    public bool IsOpen => Volatile.Read(ref _isClosed) == 0;

    public double LinkSaturation
    {
        get
        {
            lock (_sync)
            {
                return IsOpen ? _linkSaturation : 0.0;
            }
        }
    }

    public ConnectionStatistics Statistics
    {
        get
        {
            lock (_sync)
            {
                return new ConnectionStatistics(Interlocked.Read(ref _bytesSent), Interlocked.Read(ref _bytesReceived),
                    Interlocked.Read(ref _messagesSent), Interlocked.Read(ref _messagesReceived), _throughput, _queuedBytes);
            }
        }
    }

    internal async Task WriteAsync(byte[] frame, CancellationToken cancellation)
    {
        await _stream.WriteAsync(frame, cancellation).ConfigureAwait(false);
        Interlocked.Add(ref _bytesSent, frame.Length);
        Interlocked.Exchange(ref _lastSendTime, Environment.TickCount64);
    }

    internal async Task<(FrameKind Kind, byte[] Body)> ReadFrameAsync(CancellationToken cancellation)
    {
        (FrameKind Kind, byte[] Body) frame = await FrameCodec.ReadAsync(_stream, cancellation).ConfigureAwait(false);
        Interlocked.Add(ref _bytesReceived, Protocol.FrameHeaderSize + frame.Body.Length);
        Interlocked.Exchange(ref _lastReceiveTime, Environment.TickCount64);
        return frame;
    }

    internal void Start(Action<Connection, FrameKind, Memory<byte>> onReceived, Action<Connection> onClosed)
    {
        _closed = onClosed;
        _ = ReceiveLoopAsync(onReceived);
        _ = KeepAliveLoopAsync();
    }

    public bool Send(byte[] message)
    {
        if (message.Length > Protocol.MaxMessageSize)
        {
            Log.Error($"A message of {message.Length} bytes is too big to send.");
            return false;
        }
        if (!Enqueue(new Outgoing(message, IsMessage: true), isLast: false))
        {
            return false;
        }
        if (NetworkTrace.Enabled)
        {
            NetworkTrace.Message("send", Id, message);
        }
        return true;
    }

    internal bool SendFrame(byte[] frame) => Enqueue(new Outgoing(frame, IsMessage: false), isLast: false);

    public void Disconnect() => Enqueue(new Outgoing(FrameCodec.Frame(FrameKind.Goodbye), IsMessage: false), isLast: true);

    internal void Abort()
    {
        if (Interlocked.Exchange(ref _isClosed, 1) != 0)
        {
            return;
        }
        _stopping.Cancel();
        _socket.Dispose();
        _closed?.Invoke(this);
    }

    internal bool UpdateQueueHistory(long now)
    {
        lock (_sync)
        {
            long elapsed = now - _lastSampleTime;
            if (elapsed <= SampleIntervalMilliseconds)
            {
                return false;
            }
            _lastSampleTime = now;

            long total = _queuedBytes + _queueHistory[0] + _queueHistory[1];
            _queueHistory[2] = _queueHistory[1];
            _queueHistory[1] = _queueHistory[0];
            _queueHistory[0] = _queuedBytes;
            _linkSaturation = total / QueueSamples * SaturationPerQueuedByte;

            long sent = Interlocked.Read(ref _bytesSent);
            _throughput = (sent - _bytesSentAtLastSample) * 1000 / elapsed;
            _bytesSentAtLastSample = sent;
            return true;
        }
    }

    private bool Enqueue(Outgoing entry, bool isLast)
    {
        lock (_sync)
        {
            if (_closing || _isClosed != 0)
            {
                return false;
            }
            if (isLast)
            {
                _closing = true;
                _closeStartTime = Environment.TickCount64;
            }
            _queue.Add(entry);
            if (entry.IsMessage)
            {
                _queuedBytes += entry.Bytes.Length;
            }
            if (_writing)
            {
                return true;
            }
            _writing = true;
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
                lock (_sync)
                {
                    if (_queue.Count == 0)
                    {
                        _writing = false;
                        return;
                    }
                    entries = _queue.ToArray();
                    _queue.Clear();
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
                    await WriteAsync(entry.Bytes, _stopping.Token).ConfigureAwait(false);
                    goodbye = entry.Bytes[Protocol.FrameKindOffset] == (byte)FrameKind.Goodbye;
                }
                await WriteBatchAsync(batch).ConfigureAwait(false);

                lock (_sync)
                {
                    _queuedBytes -= messageBytes;
                }
                if (goodbye)
                {
                    _socket.Shutdown(SocketShutdown.Send);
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
        await WriteAsync(FrameCodec.Batch(batch), _stopping.Token).ConfigureAwait(false);
        Interlocked.Add(ref _messagesSent, batch.Count);
        batch.Clear();
    }

    private async Task ReceiveLoopAsync(Action<Connection, FrameKind, Memory<byte>> onReceived)
    {
        try
        {
            while (true)
            {
                (FrameKind kind, byte[] body) = await ReadFrameAsync(_stopping.Token).ConfigureAwait(false);
                switch (kind)
                {
                    case FrameKind.Batch:
                        foreach (Memory<byte> message in FrameCodec.ReadBatch(body))
                        {
                            Interlocked.Increment(ref _messagesReceived);
                            if (NetworkTrace.Enabled)
                            {
                                NetworkTrace.Message("receive", Id, message.Span);
                            }
                            onReceived(this, FrameKind.Batch, message);
                        }
                        break;
                    case FrameKind.KeepAlive:
                        break;
                    case FrameKind.Goodbye:
                        Abort();
                        return;
                    default:
                        onReceived(this, kind, body);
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
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(Protocol.KeepAliveCheckInterval));
        try
        {
            while (await timer.WaitForNextTickAsync(_stopping.Token).ConfigureAwait(false))
            {
                long now = Environment.TickCount64;
                bool idle;
                lock (_sync)
                {
                    if (_closing)
                    {
                        if (now - _closeStartTime > Protocol.CloseTimeout)
                        {
                            break;
                        }
                        continue;
                    }
                    idle = !_writing;
                }
                if (now - Interlocked.Read(ref _lastReceiveTime) > Protocol.DeadTimeout)
                {
                    Log.Warning($"Connection {Id}: nothing arrived for {Protocol.DeadTimeout / 1000} seconds; closed.");
                    break;
                }
                if (idle && now - Interlocked.Read(ref _lastSendTime) >= Protocol.KeepAliveInterval)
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
