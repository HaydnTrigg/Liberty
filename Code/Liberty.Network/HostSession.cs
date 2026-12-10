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
    private readonly record struct Entry(NetworkEvent? Event, Connection? PingFrom, uint PingSequence);

    private readonly byte[] application;
    private readonly ConcurrentQueue<Entry> events = new();
    private readonly Lock sync = new();
    private readonly Dictionary<uint, Connection> connections = [];
    private Socket? listener;
    private DiscoveryResponder? responder;
    private uint nextConnection = 1;
    private string name = "";
    private string password = "";
    private uint maxPlayers = 16;
    private byte[] enumResponse = [];
    private bool disposed;

    public const int MaxEnumResponse = Protocol.MaxEnumResponse;

    public HostSession(byte[] application)
    {
        if (application.Length != Protocol.ApplicationSize)
        {
            throw new ArgumentException($"An application id has {Protocol.ApplicationSize} bytes.", nameof(application));
        }
        this.application = application;
    }

    public ushort Port { get; private set; }

    public string Name
    {
        get
        {
            lock (sync)
            {
                return name;
            }
        }
        set
        {
            lock (sync)
            {
                name = Cut(value);
            }
        }
    }

    public string Password
    {
        get
        {
            lock (sync)
            {
                return password;
            }
        }
        set
        {
            lock (sync)
            {
                password = Cut(value);
            }
        }
    }

    public uint MaxPlayers
    {
        get
        {
            lock (sync)
            {
                return maxPlayers;
            }
        }
        set
        {
            lock (sync)
            {
                maxPlayers = value;
            }
        }
    }

    public int Players
    {
        get
        {
            lock (sync)
            {
                return connections.Count;
            }
        }
    }

    public bool SetEnumResponse(byte[] response)
    {
        if (response.Length > Protocol.MaxEnumResponse)
        {
            return false;
        }
        lock (sync)
        {
            enumResponse = response;
        }
        return true;
    }

    public byte[] EnumResponse
    {
        get
        {
            lock (sync)
            {
                return enumResponse;
            }
        }
    }

    public bool Host(ushort port)
    {
        lock (sync)
        {
            if (listener != null || disposed)
            {
                return listener != null;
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
            listener = socket;
            Port = port;
            responder = DiscoveryResponder.Start(this, application, port);
        }
        Log.Notice($"Hosting on TCP port {Port}; enumerations on UDP ports {Port} and {Discovery.DiscoveryPort}.");
        _ = AcceptLoopAsync(listener);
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
        while (events.TryDequeue(out Entry entry))
        {
            if (entry.Event != null)
            {
                return entry.Event;
            }
            entry.PingFrom!.SendFrame(FrameCodec.Frame(FrameKind.Pong, entry.PingSequence));
        }
        return null;
    }

    public bool TryGetStats(uint connection, out ConnectionStats stats)
    {
        Connection? client = Find(connection);
        stats = client?.Stats() ?? default;
        return client != null;
    }

    public double LinkSaturation(uint connection) => Find(connection)?.LinkSaturation ?? 0.0;

    public void Dispose()
    {
        Connection[] open;
        lock (sync)
        {
            disposed = true;
            listener?.Dispose();
            listener = null;
            responder?.Dispose();
            responder = null;
            open = [.. connections.Values];
            connections.Clear();
        }
        foreach (Connection client in open)
        {
            client.Abort();
        }
        events.Clear();
    }

    private static string Cut(string text) => text.Length > Protocol.MaxText ? text[..Protocol.MaxText] : text;

    private Connection? Find(uint connection)
    {
        lock (sync)
        {
            return connections.GetValueOrDefault(connection);
        }
    }

    private void SampleQueues()
    {
        long now = Environment.TickCount64;
        lock (sync)
        {
            foreach (Connection client in connections.Values)
            {
                if (client.UpdateQueueHistory(now) && NetworkTrace.Enabled)
                {
                    ConnectionStats stats = client.Stats();
                    NetworkTrace.Queue(client.Id, stats.Throughput, stats.QueuedBytes, client.LinkSaturation);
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
            lock (sync)
            {
                if (version != Protocol.Version || !clientApplication.AsSpan().SequenceEqual(application))
                {
                    refusal = RejectReason.WrongProtocol;
                }
                else if (clientPassword != password)
                {
                    refusal = RejectReason.InvalidPassword;
                }
                else if (disposed || connections.Count >= maxPlayers)
                {
                    refusal = RejectReason.SessionFull;
                }
                else
                {
                    client = candidate;
                    client.Id = nextConnection++;
                    connections.Add(client.Id, client);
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

            await client!.WriteFrameAsync(FrameCodec.Frame(FrameKind.Welcome), timeout.Token).ConfigureAwait(false);
            events.Enqueue(new Entry(new NetworkEvent(NetworkEventType.Connected, client.Id), null, 0));
            client.Start(Received, Closed);
        }
        catch (Exception exception) when (exception is SocketException or IOException or OperationCanceledException
            or InvalidDataException or ObjectDisposedException)
        {
            if (client != null)
            {
                lock (sync)
                {
                    connections.Remove(client.Id);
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
                events.Enqueue(new Entry(new NetworkEvent(NetworkEventType.Receive, from.Id, data: body), null, 0));
                break;
            case FrameKind.Ping:
                events.Enqueue(new Entry(null, from, FrameCodec.ReadNumber(body)));
                break;
        }
    }

    private void Closed(Connection gone)
    {
        lock (sync)
        {
            if (!connections.Remove(gone.Id))
            {
                return;
            }
        }
        events.Enqueue(new Entry(new NetworkEvent(NetworkEventType.Disconnected, gone.Id), null, 0));
    }
}
