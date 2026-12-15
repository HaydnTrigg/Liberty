using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Platform;

namespace Liberty.Network;

public sealed class HostSession : IDisposable
{
    private readonly record struct QueueEntry(NetworkEvent? Event, Connection? PingFrom, uint PingSequence);

    private readonly byte[] _applicationId;
    private readonly ConcurrentQueue<QueueEntry> _events = new();
    private readonly Lock _sync = new();
    private readonly Dictionary<uint, Connection> _connections = [];
    private Socket? _listener;
    private DiscoveryResponder? _responder;
    private uint _nextConnectionId = 1;
    private string _name = "";
    private string _password = "";
    private uint _maxPlayers = DefaultMaxPlayers;
    private byte[] _enumerationResponse = [];
    private bool _disposed;

    public const int MaxEnumerationResponse = Protocol.MaxEnumerationResponse;

    public const int DefaultMaxPlayers = 16;

    public const int DefaultServerPort = 14041;

    public HostSession(byte[] application)
    {
        if (application.Length != Protocol.ApplicationSize)
        {
            throw new ArgumentException($"An application id has {Protocol.ApplicationSize} bytes.", nameof(application));
        }
        _applicationId = application;
    }

    public ushort Port { get; private set; }

    public string Name
    {
        get
        {
            lock (_sync)
            {
                return _name;
            }
        }
        set
        {
            lock (_sync)
            {
                _name = Truncate(value);
            }
        }
    }

    public string Password
    {
        get
        {
            lock (_sync)
            {
                return _password;
            }
        }
        set
        {
            lock (_sync)
            {
                _password = Truncate(value);
            }
        }
    }

    public uint MaxPlayers
    {
        get
        {
            lock (_sync)
            {
                return _maxPlayers;
            }
        }
        set
        {
            lock (_sync)
            {
                _maxPlayers = value;
            }
        }
    }

    public int Players
    {
        get
        {
            lock (_sync)
            {
                return _connections.Count;
            }
        }
    }

    public bool SetEnumerationResponse(byte[] response)
    {
        if (response.Length > Protocol.MaxEnumerationResponse)
        {
            return false;
        }
        lock (_sync)
        {
            _enumerationResponse = response;
        }
        return true;
    }

    public byte[] EnumerationResponse
    {
        get
        {
            lock (_sync)
            {
                return _enumerationResponse;
            }
        }
    }

    public bool Host(ushort port)
    {
        lock (_sync)
        {
            if (_listener != null || _disposed)
            {
                return _listener != null;
            }
            if (port == 0)
            {
                port = Protocol.DefaultPort;
            }
            Socket socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = true };
            try
            {
                socket.Bind(new IPEndPoint(IPAddress.Any, port));
                socket.Listen();
            }
            catch (SocketException exception)
            {
                socket.Dispose();
                Log.Error($"Cannot host on TCP port {port}: {exception.Message}");
                return false;
            }
            _listener = socket;
            Port = port;
            _responder = DiscoveryResponder.Start(this, _applicationId, port);
        }
        Log.Notice($"Hosting on TCP port {Port}; enumerations on UDP ports {Port} and {Discovery.DiscoveryPort}.");
        _ = AcceptLoopAsync(_listener);
        return true;
    }

    public bool Send(uint connection, byte[] message)
    {
        Connection? client = Find(connection);
        if (client == null || !client.Send(message))
        {
            return false;
        }
        if (NetworkTrace.Enabled)
        {
            NetworkTrace.Message("send", connection, message);
        }
        return true;
    }

    public void Disconnect(uint connection) => Find(connection)?.Close(GoodbyeReason.Kicked);

    public NetworkEvent? Poll()
    {
        SampleQueues();
        while (_events.TryDequeue(out QueueEntry entry))
        {
            if (entry.PingFrom is not Connection pinger)
            {
                return entry.Event;
            }
            pinger.SendFrame(FrameCodec.Frame(FrameKind.Pong, entry.PingSequence));
        }
        return null;
    }

    public bool TryGetStatistics(uint connection, out ConnectionStatistics statistics)
    {
        Connection? client = Find(connection);
        statistics = client?.GetStatistics() ?? default;
        return client != null;
    }

    public double LinkSaturation(uint connection) => Find(connection)?.LinkSaturation ?? 0.0;

    public void Dispose()
    {
        Connection[] open;
        lock (_sync)
        {
            _disposed = true;
            _listener?.Dispose();
            _listener = null;
            _responder?.Dispose();
            _responder = null;
            open = [.. _connections.Values];
            _connections.Clear();
        }
        foreach (Connection client in open)
        {
            client.Abort();
        }
        _events.Clear();
    }

    private static string Truncate(string text) => text.Length > Protocol.MaxTextLength ? text[..Protocol.MaxTextLength] : text;

    private Connection? Find(uint connection)
    {
        lock (_sync)
        {
            return _connections.GetValueOrDefault(connection);
        }
    }

    private void SampleQueues()
    {
        long now = Environment.TickCount64;
        lock (_sync)
        {
            foreach (Connection client in _connections.Values)
            {
                if (client.UpdateQueueHistory(now) && NetworkTrace.Enabled)
                {
                    ConnectionStatistics statistics = client.GetStatistics();
                    NetworkTrace.Queue(client.Id, statistics.Throughput, statistics.QueuedBytes, client.LinkSaturation);
                }
            }
        }
    }

    private async Task AcceptLoopAsync(Socket socket)
    {
        while (true)
        {
            Socket accepted;
            try
            {
                accepted = await socket.AcceptAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
            {
                return;
            }
            _ = HandshakeAsync(accepted);
        }
    }

    private async Task HandshakeAsync(Socket socket)
    {
        socket.NoDelay = true;
        socket.SendBufferSize = Protocol.SendBufferSize;
        using CancellationTokenSource timeout = new(Protocol.HandshakeTimeout);
        Connection? client = null;
        try
        {
            Connection candidate = new(socket);
            (FrameKind kind, byte[] body) = await candidate.ReadFrameAsync(timeout.Token).ConfigureAwait(false);
            if (kind != FrameKind.Hello || !FrameCodec.TryReadHello(body, out ushort version, out byte[] clientApplication, out string clientPassword))
            {
                candidate.Abort();
                return;
            }

            RejectReason? refusal = null;
            lock (_sync)
            {
                if (version != Protocol.Version || !clientApplication.AsSpan().SequenceEqual(_applicationId))
                {
                    refusal = RejectReason.WrongProtocol;
                }
                else if (clientPassword != _password)
                {
                    refusal = RejectReason.InvalidPassword;
                }
                else if (_disposed || _connections.Count >= _maxPlayers)
                {
                    refusal = RejectReason.SessionFull;
                }
                else
                {
                    client = candidate;
                    client.Id = _nextConnectionId++;
                    _connections.Add(client.Id, client);
                }
            }
            if (refusal != null)
            {
                await candidate.WriteFrameAsync(FrameCodec.Frame(FrameKind.Reject, (byte)refusal.Value), timeout.Token).ConfigureAwait(false);
                socket.Shutdown(SocketShutdown.Send);
                candidate.Abort();
                Log.Notice($"Refused a connection from {socket.RemoteEndPoint}: {refusal}.");
                return;
            }

            await candidate.WriteFrameAsync(FrameCodec.Frame(FrameKind.Welcome), timeout.Token).ConfigureAwait(false);
            _events.Enqueue(new QueueEntry(new NetworkEvent(NetworkEventType.Connected, candidate.Id), null, 0));
            candidate.Start(Received, Closed);
        }
        catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException
            or InvalidDataException or ObjectDisposedException)
        {
            if (client != null)
            {
                lock (_sync)
                {
                    _connections.Remove(client.Id);
                }
            }
            socket.Dispose();
        }
    }

    private void Received(Connection from, FrameKind kind, byte[] body)
    {
        switch (kind)
        {
            case FrameKind.Batch:
                if (NetworkTrace.Enabled)
                {
                    NetworkTrace.Message("receive", from.Id, body);
                }
                _events.Enqueue(new QueueEntry(new NetworkEvent(NetworkEventType.Receive, from.Id, data: body), null, 0));
                break;
            case FrameKind.Ping:
                _events.Enqueue(new QueueEntry(null, from, FrameCodec.ReadNumber(body)));
                break;
        }
    }

    private void Closed(Connection gone)
    {
        lock (_sync)
        {
            if (!_connections.Remove(gone.Id))
            {
                return;
            }
        }
        _events.Enqueue(new QueueEntry(new NetworkEvent(NetworkEventType.Disconnected, gone.Id), null, 0));
    }
}
