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

public sealed class ClientSession : IDisposable
{
    private readonly record struct Event(EventKind Kind, ConnectResult Result, Memory<byte> Data);

    private readonly record struct PingState(long SendTime, long ReceiveTime, uint SendCount, uint ReceiveCount, long LastDelay)
    {
        public static PingState Fresh => new(Environment.TickCount64, 0, 0, 0, 0);
    }

    private readonly Guid _applicationId;
    private readonly ConcurrentQueue<Event> _events = new();
    private readonly Lock _sync = new();
    private Connection? _connection;
    private int _attemptNumber;
    private bool _connecting;
    private bool _disposed;
    private PingState _ping;

    public ClientSession(Guid application) => _applicationId = application;

    public bool Connect(string[] hosts, ushort[] ports, string password, ushort sourcePort)
    {
        int thisAttempt;
        lock (_sync)
        {
            if (_disposed || _connecting || _connection != null || hosts.Length == 0 || ports.Length == 0)
            {
                return false;
            }
            _connecting = true;
            thisAttempt = ++_attemptNumber;
            _ping = PingState.Fresh;
        }
        _ = ConnectAsync(thisAttempt, hosts, ports, password, sourcePort);
        return true;
    }

    public void Close()
    {
        Connection? leaving;
        lock (_sync)
        {
            _attemptNumber++;
            _connecting = false;
            leaving = _connection;
            _connection = null;
        }
        leaving?.Disconnect();
        _events.Clear();
    }

    public bool Send(byte[] message)
    {
        Connection? server;
        lock (_sync)
        {
            server = _connection;
        }
        return server != null && server.Send(message);
    }

    public void Poll(IClientHandler handler)
    {
        Ping();
        while (_events.TryDequeue(out Event next))
        {
            switch (next.Kind)
            {
                case EventKind.Connected:
                    handler.Connected(next.Result);
                    break;
                case EventKind.Received:
                    handler.Received(next.Data);
                    break;
                case EventKind.Disconnected:
                    handler.Disconnected();
                    break;
            }
        }
    }

    public uint PingDelay
    {
        get
        {
            lock (_sync)
            {
                if (_ping.SendCount == 0)
                {
                    return 0;
                }
                if (_ping.SendCount == _ping.ReceiveCount)
                {
                    _ping = _ping with { LastDelay = _ping.ReceiveTime - _ping.SendTime };
                    return (uint)_ping.LastDelay;
                }
                return (uint)Math.Max(Environment.TickCount64 - _ping.SendTime, _ping.LastDelay);
            }
        }
    }

    public void Dispose()
    {
        Close();
        lock (_sync)
        {
            _disposed = true;
        }
    }

    private async Task ConnectAsync(int thisAttempt, string[] hosts, ushort[] ports, string password, ushort sourcePort)
    {
        ConnectResult result = ConnectResult.Failed;
        foreach ((string host, ushort port) in Attempts(hosts, ports))
        {
            (result, Connection? made) = await AttemptAsync(host, port, password, sourcePort).ConfigureAwait(false);
            if (made == null)
            {
                if (result != ConnectResult.Failed)
                {
                    break;
                }
                continue;
            }
            lock (_sync)
            {
                if (thisAttempt != _attemptNumber)
                {
                    made.Abort();
                    return;
                }
                _connecting = false;
                _connection = made;
                _events.Enqueue(new Event(EventKind.Connected, ConnectResult.Ok, Memory<byte>.Empty));
            }
            made.Start(Received, Closed);
            return;
        }
        lock (_sync)
        {
            if (thisAttempt != _attemptNumber)
            {
                return;
            }
            _connecting = false;
            _events.Enqueue(new Event(EventKind.Connected, result, Memory<byte>.Empty));
        }
    }

    private static IEnumerable<(string Host, ushort Port)> Attempts(string[] hosts, ushort[] ports)
    {
        foreach (string host in hosts)
        {
            foreach (ushort port in ports)
            {
                yield return (host, port);
            }
        }
    }

    private async Task<(ConnectResult Result, Connection? Made)> AttemptAsync(string host, ushort port, string password, ushort sourcePort)
    {
        using CancellationTokenSource timeout = new(Protocol.ConnectTimeout);
        Socket socket = NetworkAddress.CreateSocket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            IPAddress address = await Discovery.ResolveAsync(host, timeout.Token).ConfigureAwait(false);
            if (sourcePort != 0)
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.Bind(new IPEndPoint(NetworkAddress.Any(socket), sourcePort));
            }
            await socket.ConnectAsync(new IPEndPoint(NetworkAddress.For(socket, address), port), timeout.Token).ConfigureAwait(false);

            Connection made = new(socket);
            await made.WriteAsync(FrameCodec.WriteHello(new Hello(Protocol.Version, _applicationId, password)), timeout.Token).ConfigureAwait(false);
            (FrameKind kind, byte[] body) = await made.ReadFrameAsync(timeout.Token).ConfigureAwait(false);
            if (kind == FrameKind.Welcome)
            {
                return (ConnectResult.Ok, made);
            }
            made.Abort();
            ConnectResult refused = kind == FrameKind.Reject && body.Length >= 1 && (ConnectResult)body[0] is not ConnectResult.Ok and
                var reason && Enum.IsDefined(reason) ? reason : ConnectResult.Failed;
            Log.Notice($"{NetworkAddress.Join(host, port)} refused the connection ({refused}).");
            return (refused, null);
        }
        catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException
            or InvalidDataException)
        {
            socket.Dispose();
            Log.Notice($"Could not connect to {NetworkAddress.Join(host, port)}: {(exception is OperationCanceledException ? "timed out" : exception.Message)}");
            return (ConnectResult.Failed, null);
        }
    }

    private void Received(Connection from, FrameKind kind, Memory<byte> body)
    {
        switch (kind)
        {
            case FrameKind.Batch:
                _events.Enqueue(new Event(EventKind.Received, ConnectResult.Ok, body));
                break;
            case FrameKind.Pong:
                lock (_sync)
                {
                    _ping = _ping with { ReceiveTime = Environment.TickCount64, ReceiveCount = _ping.ReceiveCount + 1 };
                }
                break;
        }
    }

    private void Closed(Connection gone)
    {
        lock (_sync)
        {
            if (_connection != gone)
            {
                return;
            }
            _connection = null;
            _ping = PingState.Fresh;
            _events.Enqueue(new Event(EventKind.Disconnected, ConnectResult.Ok, Memory<byte>.Empty));
        }
    }

    private void Ping()
    {
        Connection? server;
        uint sequence;
        lock (_sync)
        {
            long now = Environment.TickCount64;
            server = _connection;
            if (server == null || _ping.SendCount != _ping.ReceiveCount || now - _ping.SendTime < Protocol.PingInterval)
            {
                return;
            }
            sequence = _ping.SendCount + 1;
            _ping = _ping with { SendTime = now, SendCount = sequence };
        }
        server.SendFrame(FrameCodec.Frame(FrameKind.Ping, sequence));
    }
}
