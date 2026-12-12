using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Platform;

namespace Liberty.Network;

public sealed class ClientSession : IDisposable
{
    private readonly byte[] _applicationId;
    private readonly ConcurrentQueue<NetworkEvent> _events = new();
    private readonly Lock _sync = new();
    private readonly Enumerator _enumerator;
    private Connection? _connection;
    private int _attemptNumber;
    private bool _connecting;
    private bool _disposed;

    private readonly Lock _pingSync = new();
    private long _pingSendTime;
    private long _pingReceiveTime;
    private uint _pingSendCount;
    private uint _pingReceiveCount;
    private long _lastPingDelay;

    public ClientSession(byte[] application)
    {
        if (application.Length != Protocol.ApplicationSize)
        {
            throw new ArgumentException($"An application id has {Protocol.ApplicationSize} bytes.", nameof(application));
        }
        _applicationId = application;
        _enumerator = new Enumerator(application, answer => _events.Enqueue(new NetworkEvent(NetworkEventType.HostFound, host: answer)));
    }

    public bool Connect(string host, ushort[] ports, string password, ushort sourcePort)
    {
        int thisAttempt;
        lock (_sync)
        {
            if (_disposed || _connecting || _connection != null || ports.Length == 0)
            {
                return false;
            }
            _connecting = true;
            thisAttempt = ++_attemptNumber;
        }
        ResetPing();
        _ = ConnectAsync(thisAttempt, host, ports, password, sourcePort);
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
        leaving?.Close(GoodbyeReason.Leaving);
        _events.Clear();
    }

    public bool Send(byte[] message)
    {
        Connection? server;
        lock (_sync)
        {
            server = _connection;
        }
        if (server == null || !server.Send(message))
        {
            return false;
        }
        if (NetworkTrace.Enabled)
        {
            NetworkTrace.Message("send", 0, message);
        }
        return true;
    }

    public bool EnumerateLan() => _enumerator.EnumerateLan();

    public bool IsEnumeratingLan => _enumerator.IsEnumeratingLan;

    public bool EnumerateHost(string host, ushort port, uint count) => _enumerator.EnumerateHost(host, port, count);

    public void CancelEnumerations() => _enumerator.Cancel();

    public NetworkEvent? Poll()
    {
        Ping();
        return _events.TryDequeue(out NetworkEvent? next) ? next : null;
    }

    public uint PingDelay
    {
        get
        {
            lock (_pingSync)
            {
                if (_pingSendCount == 0)
                {
                    return 0;
                }
                if (_pingSendCount == _pingReceiveCount)
                {
                    _lastPingDelay = _pingReceiveTime - _pingSendTime;
                    return (uint)_lastPingDelay;
                }
                long elapsed = Environment.TickCount64 - _pingSendTime;
                return (uint)Math.Max(elapsed, _lastPingDelay);
            }
        }
    }

    public void Dispose()
    {
        Close();
        _enumerator.Dispose();
        lock (_sync)
        {
            _disposed = true;
        }
    }

    private async Task ConnectAsync(int thisAttempt, string host, ushort[] ports, string password, ushort sourcePort)
    {
        ConnectResult result = ConnectResult.Failed;
        foreach (ushort port in ports)
        {
            (result, Connection? made) = await AttemptAsync(host, port, password, sourcePort).ConfigureAwait(false);
            if (made == null)
            {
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
                _events.Enqueue(new NetworkEvent(NetworkEventType.Connected, result: ConnectResult.Ok));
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
            _events.Enqueue(new NetworkEvent(NetworkEventType.Connected, result: result));
        }
    }

    private async Task<(ConnectResult Result, Connection? Made)> AttemptAsync(string host, ushort port, string password, ushort sourcePort)
    {
        using CancellationTokenSource timeout = new(Protocol.ConnectTimeout);
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
        {
            NoDelay = true,
            SendBufferSize = Protocol.SendBufferSize,
        };
        try
        {
            IPAddress address = await ResolveAsync(host, timeout.Token).ConfigureAwait(false);
            if (sourcePort != 0)
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.Bind(new IPEndPoint(IPAddress.Any, sourcePort));
            }
            await socket.ConnectAsync(new IPEndPoint(address, port), timeout.Token).ConfigureAwait(false);

            Connection made = new(socket);
            await made.WriteFrameAsync(FrameCodec.Hello(_applicationId, password), timeout.Token).ConfigureAwait(false);
            (FrameKind kind, byte[] body) = await made.ReadFrameAsync(timeout.Token).ConfigureAwait(false);
            if (kind == FrameKind.Welcome)
            {
                return (ConnectResult.Ok, made);
            }
            made.Abort();
            ConnectResult refused = kind != FrameKind.Reject || body.Length < 1 ? ConnectResult.Failed : (RejectReason)body[0] switch
            {
                RejectReason.SessionFull => ConnectResult.SessionFull,
                RejectReason.InvalidPassword => ConnectResult.InvalidPassword,
                RejectReason.WrongProtocol => ConnectResult.WrongProtocol,
                _ => ConnectResult.Failed,
            };
            Log.Notice($"{host}:{port} refused the connection ({refused}).");
            return (refused, null);
        }
        catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException
            or InvalidDataException)
        {
            socket.Dispose();
            Log.Notice($"Could not connect to {host}:{port}: {(exception is OperationCanceledException ? "timed out" : exception.Message)}");
            return (ConnectResult.Failed, null);
        }
    }

    internal static async Task<IPAddress> ResolveAsync(string host, CancellationToken cancellation)
    {
        if (IPAddress.TryParse(host, out IPAddress? address) && address.AddressFamily == AddressFamily.InterNetwork)
        {
            return address;
        }
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, cancellation).ConfigureAwait(false);
        return addresses.FirstOrDefault() ?? throw new SocketException((int)SocketError.HostNotFound);
    }

    private void Received(Connection from, FrameKind kind, byte[] body)
    {
        switch (kind)
        {
            case FrameKind.Batch:
                if (NetworkTrace.Enabled)
                {
                    NetworkTrace.Message("receive", 0, body);
                }
                _events.Enqueue(new NetworkEvent(NetworkEventType.Receive, data: body));
                break;
            case FrameKind.Pong:
                lock (_pingSync)
                {
                    _pingReceiveTime = Environment.TickCount64;
                    _pingReceiveCount++;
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
            _events.Enqueue(new NetworkEvent(NetworkEventType.Disconnected));
        }
        ResetPing();
    }

    private void Ping()
    {
        Connection? server;
        lock (_sync)
        {
            server = _connection;
        }
        if (server == null)
        {
            return;
        }
        uint sequence;
        lock (_pingSync)
        {
            long now = Environment.TickCount64;
            if (_pingSendCount != _pingReceiveCount || now - _pingSendTime < Protocol.PingInterval)
            {
                return;
            }
            _pingSendTime = now;
            sequence = ++_pingSendCount;
        }
        server.SendFrame(FrameCodec.Frame(FrameKind.Ping, sequence));
    }

    private void ResetPing()
    {
        lock (_pingSync)
        {
            _pingSendTime = Environment.TickCount64;
            _pingReceiveTime = 0;
            _pingSendCount = 0;
            _pingReceiveCount = 0;
            _lastPingDelay = 0;
        }
    }
}
