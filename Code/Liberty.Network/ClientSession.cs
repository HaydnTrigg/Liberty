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
    private readonly byte[] application;
    private readonly ConcurrentQueue<NetworkEvent> events = new();
    private readonly Lock sync = new();
    private readonly Enumerator enumerator;
    private Connection? connection;
    private int attempt;
    private bool connecting;
    private bool disposed;

    private readonly Lock pingSync = new();
    private long pingSendTime;
    private long pingReceiveTime;
    private uint pingSendCount;
    private uint pingReceiveCount;
    private long pingLastTime;

    public ClientSession(byte[] application)
    {
        if (application.Length != Protocol.ApplicationSize)
        {
            throw new ArgumentException($"An application id has {Protocol.ApplicationSize} bytes.", nameof(application));
        }
        this.application = application;
        enumerator = new Enumerator(application, answer => events.Enqueue(new NetworkEvent(NetworkEventType.HostFound, host: answer)));
    }

    public bool Connect(string host, ushort[] ports, string password, ushort sourcePort)
    {
        int thisAttempt;
        lock (sync)
        {
            if (disposed || connecting || connection != null || ports.Length == 0)
            {
                return false;
            }
            connecting = true;
            thisAttempt = ++attempt;
        }
        ResetPing();
        _ = ConnectAsync(thisAttempt, host, ports, password, sourcePort);
        return true;
    }

    public void Close()
    {
        Connection? leaving;
        lock (sync)
        {
            attempt++;
            connecting = false;
            leaving = connection;
            connection = null;
        }
        leaving?.Close(GoodbyeReason.Leaving);
        events.Clear();
    }

    public bool Send(byte[] message)
    {
        Connection? server;
        lock (sync)
        {
            server = connection;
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

    public bool EnumerateLan() => enumerator.EnumerateLan();

    public bool IsEnumeratingLan => enumerator.IsEnumeratingLan;

    public bool EnumerateHost(string host, ushort port, uint count) => enumerator.EnumerateHost(host, port, count);

    public void CancelEnumerations() => enumerator.Cancel();

    public NetworkEvent? Poll()
    {
        Ping();
        return events.TryDequeue(out NetworkEvent? next) ? next : null;
    }

    public uint PingDelay
    {
        get
        {
            lock (pingSync)
            {
                if (pingSendCount == 0)
                {
                    return 0;
                }
                if (pingSendCount == pingReceiveCount)
                {
                    pingLastTime = pingReceiveTime - pingSendTime;
                    return (uint)pingLastTime;
                }
                long elapsed = Environment.TickCount64 - pingSendTime;
                return (uint)Math.Max(elapsed, pingLastTime);
            }
        }
    }

    public void Dispose()
    {
        Close();
        enumerator.Dispose();
        lock (sync)
        {
            disposed = true;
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
            lock (sync)
            {
                if (thisAttempt != attempt)
                {
                    made.Abort();
                    return;
                }
                connecting = false;
                connection = made;
                events.Enqueue(new NetworkEvent(NetworkEventType.Connected, result: ConnectResult.Ok));
            }
            made.Start(Received, Closed);
            return;
        }
        lock (sync)
        {
            if (thisAttempt != attempt)
            {
                return;
            }
            connecting = false;
            events.Enqueue(new NetworkEvent(NetworkEventType.Connected, result: result));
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
            await made.WriteFrameAsync(FrameCodec.Hello(application, password), timeout.Token).ConfigureAwait(false);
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
                events.Enqueue(new NetworkEvent(NetworkEventType.Receive, data: body));
                break;
            case FrameKind.Pong:
                lock (pingSync)
                {
                    pingReceiveTime = Environment.TickCount64;
                    pingReceiveCount++;
                }
                break;
        }
    }

    private void Closed(Connection gone)
    {
        lock (sync)
        {
            if (connection != gone)
            {
                return;
            }
            connection = null;
            events.Enqueue(new NetworkEvent(NetworkEventType.Disconnected));
        }
        ResetPing();
    }

    private void Ping()
    {
        Connection? server;
        lock (sync)
        {
            server = connection;
        }
        if (server == null)
        {
            return;
        }
        uint sequence;
        lock (pingSync)
        {
            long now = Environment.TickCount64;
            if (pingSendCount != pingReceiveCount || now - pingSendTime < Protocol.PingInterval)
            {
                return;
            }
            pingSendTime = now;
            sequence = ++pingSendCount;
        }
        server.SendFrame(FrameCodec.Frame(FrameKind.Ping, sequence));
    }

    private void ResetPing()
    {
        lock (pingSync)
        {
            pingSendTime = Environment.TickCount64;
            pingReceiveTime = 0;
            pingSendCount = 0;
            pingReceiveCount = 0;
            pingLastTime = 0;
        }
    }
}
