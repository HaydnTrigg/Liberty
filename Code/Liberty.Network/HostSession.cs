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
    private readonly record struct Event(EventKind Kind, Connection Connection, Memory<byte> Data);

    private readonly Guid _applicationId;
    private readonly Func<Connection, IConnectionHandler> _accept;
    private readonly ConcurrentQueue<Event> _events = new();
    private readonly Lock _sync = new();
    private readonly List<Connection> _connections = [];
    private Socket? _listener;
    private DiscoveryResponder? _responder;
    private uint _nextConnectionId = 1;
    private bool _disposed;

    public HostSession(Guid application, Func<Connection, IConnectionHandler> accept)
    {
        _applicationId = application;
        _accept = accept;
    }

    public ushort Port { get; private set; }

    public string Name { get; set => field = Truncate(value); } = "";

    public string Password { get; set => field = Truncate(value); } = "";

    public uint MaxPlayers { get; set; } = Protocol.DefaultMaxPlayers;

    public byte[] EnumerationResponse { get; set => field = value.Length <= Protocol.MaxEnumerationResponse ? value : field; } = [];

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
            Socket socket = NetworkAddress.CreateSocket(SocketType.Stream, ProtocolType.Tcp);
            socket.ExclusiveAddressUse = true;
            try
            {
                socket.Bind(new IPEndPoint(NetworkAddress.Any(socket), port));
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
        Log.Notice($"Hosting on TCP port {Port}; enumerations on UDP ports {Port} and {Protocol.DiscoveryPort}.");
        _ = AcceptLoopAsync(_listener);
        return true;
    }

    public void Poll()
    {
        SampleQueues();
        while (_events.TryDequeue(out Event next))
        {
            Connection connection = next.Connection;
            switch (next.Kind)
            {
                case EventKind.Connected:
                    connection.Handler = _accept(connection);
                    break;
                case EventKind.Received:
                    connection.Handler.Received(next.Data);
                    break;
                case EventKind.Disconnected:
                    connection.Handler.Disconnected();
                    break;
                case EventKind.Pinged:
                    connection.SendFrame(FrameCodec.Frame(FrameKind.Pong, FrameCodec.ReadNumber(next.Data.Span)));
                    break;
            }
        }
    }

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
            open = [.. _connections];
            _connections.Clear();
        }
        foreach (Connection client in open)
        {
            client.Abort();
        }
        _events.Clear();
    }

    private static string Truncate(string text) => text.Length > Protocol.MaxTextLength ? text[..Protocol.MaxTextLength] : text;

    private void SampleQueues()
    {
        long now = Environment.TickCount64;
        lock (_sync)
        {
            foreach (Connection client in _connections)
            {
                if (client.UpdateQueueHistory(now) && NetworkTrace.Enabled)
                {
                    ConnectionStatistics statistics = client.Statistics;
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
        using CancellationTokenSource timeout = new(Protocol.HandshakeTimeout);
        Connection candidate = new(socket);
        try
        {
            (FrameKind kind, byte[] body) = await candidate.ReadFrameAsync(timeout.Token).ConfigureAwait(false);
            Hello hello = kind == FrameKind.Hello ? FrameCodec.ReadHello(body) : Hello.None;
            if (hello == Hello.None)
            {
                candidate.Abort();
                return;
            }

            ConnectResult refusal = ConnectResult.Ok;
            lock (_sync)
            {
                if (hello.Version != Protocol.Version || hello.Application != _applicationId)
                {
                    refusal = ConnectResult.WrongProtocol;
                }
                else if (hello.Password != Password)
                {
                    refusal = ConnectResult.InvalidPassword;
                }
                else if (_disposed || _connections.Count >= MaxPlayers)
                {
                    refusal = ConnectResult.SessionFull;
                }
                else
                {
                    candidate.Id = _nextConnectionId++;
                    _connections.Add(candidate);
                }
            }
            if (refusal != ConnectResult.Ok)
            {
                await candidate.WriteAsync(FrameCodec.Frame(FrameKind.Reject, (byte)refusal), timeout.Token).ConfigureAwait(false);
                socket.Shutdown(SocketShutdown.Send);
                candidate.Abort();
                Log.Notice($"Refused a connection from {socket.RemoteEndPoint}: {refusal}.");
                return;
            }

            await candidate.WriteAsync(FrameCodec.Frame(FrameKind.Welcome), timeout.Token).ConfigureAwait(false);
            _events.Enqueue(new Event(EventKind.Connected, candidate, Memory<byte>.Empty));
            candidate.Start(Received, Closed);
        }
        catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException
            or InvalidDataException or ObjectDisposedException)
        {
            lock (_sync)
            {
                _connections.Remove(candidate);
            }
            socket.Dispose();
        }
    }

    private void Received(Connection from, FrameKind kind, Memory<byte> body)
    {
        switch (kind)
        {
            case FrameKind.Batch:
                _events.Enqueue(new Event(EventKind.Received, from, body));
                break;
            case FrameKind.Ping:
                _events.Enqueue(new Event(EventKind.Pinged, from, body));
                break;
        }
    }

    private void Closed(Connection gone)
    {
        lock (_sync)
        {
            if (!_connections.Remove(gone))
            {
                return;
            }
        }
        _events.Enqueue(new Event(EventKind.Disconnected, gone, Memory<byte>.Empty));
    }
}
