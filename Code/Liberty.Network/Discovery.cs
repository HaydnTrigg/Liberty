using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Platform;

namespace Liberty.Network;

internal static class Discovery
{
    public const int DiscoveryPort = 14040;

    private const int HeaderSize = 4 + sizeof(ushort) + Protocol.ApplicationSize + 2 * sizeof(uint);
    private static readonly byte[] QueryMagic = "LBNQ"u8.ToArray();
    private static readonly byte[] AnswerMagic = "LBNR"u8.ToArray();

    public static byte[] Query(byte[] application, uint nonce, uint sent)
    {
        byte[] query = new byte[HeaderSize];
        WriteHeader(query, QueryMagic, application, nonce, sent);
        return query;
    }

    public static bool TryReadQuery(ReadOnlySpan<byte> datagram, byte[] application, out uint nonce, out uint sent) =>
        TryReadHeader(datagram, QueryMagic, application, out nonce, out sent) && datagram.Length == HeaderSize;

    public static byte[] Answer(byte[] application, uint nonce, uint sent, ushort port, bool password, int players,
        uint maxPlayers, string name, byte[] response)
    {
        byte[] answer = new byte[HeaderSize + sizeof(ushort) + 1 + 2 * sizeof(ushort) + sizeof(ushort) + name.Length * 2
            + sizeof(ushort) + response.Length];
        WriteHeader(answer, AnswerMagic, application, nonce, sent);
        Span<byte> rest = answer.AsSpan(HeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(rest, port);
        rest[2] = (byte)(password ? 1 : 0);
        BinaryPrimitives.WriteUInt16LittleEndian(rest[3..], (ushort)Math.Min(players, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(rest[5..], (ushort)Math.Min(maxPlayers, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(rest[7..], (ushort)name.Length);
        Encoding.Unicode.GetBytes(name, rest[9..]);
        rest = rest[(9 + name.Length * 2)..];
        BinaryPrimitives.WriteUInt16LittleEndian(rest, (ushort)response.Length);
        response.CopyTo(rest[sizeof(ushort)..]);
        return answer;
    }

    public static (uint Nonce, uint Sent, HostAnswerFields Fields)? ReadAnswer(ReadOnlySpan<byte> datagram, byte[] application)
    {
        if (!TryReadHeader(datagram, AnswerMagic, application, out uint nonce, out uint sent))
        {
            return null;
        }
        ReadOnlySpan<byte> rest = datagram[HeaderSize..];
        if (rest.Length < 9)
        {
            return null;
        }
        ushort port = BinaryPrimitives.ReadUInt16LittleEndian(rest);
        bool password = (rest[2] & 1) != 0;
        ushort players = BinaryPrimitives.ReadUInt16LittleEndian(rest[3..]);
        ushort maxPlayers = BinaryPrimitives.ReadUInt16LittleEndian(rest[5..]);
        int nameBytes = BinaryPrimitives.ReadUInt16LittleEndian(rest[7..]) * 2;
        rest = rest[9..];
        if (rest.Length < nameBytes + sizeof(ushort))
        {
            return null;
        }
        string name = Encoding.Unicode.GetString(rest[..nameBytes]);
        rest = rest[nameBytes..];
        int responseLength = BinaryPrimitives.ReadUInt16LittleEndian(rest);
        rest = rest[sizeof(ushort)..];
        if (rest.Length != responseLength)
        {
            return null;
        }
        return (nonce, sent, new HostAnswerFields(port, password, players, maxPlayers, name, rest.ToArray()));
    }

    public readonly record struct HostAnswerFields(ushort Port, bool Password, uint Players, uint MaxPlayers, string Name, byte[] Response);

    private static void WriteHeader(Span<byte> datagram, byte[] magic, byte[] application, uint nonce, uint sent)
    {
        magic.CopyTo(datagram);
        BinaryPrimitives.WriteUInt16LittleEndian(datagram[4..], Protocol.Version);
        application.CopyTo(datagram[6..]);
        BinaryPrimitives.WriteUInt32LittleEndian(datagram[(6 + Protocol.ApplicationSize)..], nonce);
        BinaryPrimitives.WriteUInt32LittleEndian(datagram[(10 + Protocol.ApplicationSize)..], sent);
    }

    private static bool TryReadHeader(ReadOnlySpan<byte> datagram, byte[] magic, byte[] application, out uint nonce, out uint sent)
    {
        nonce = 0;
        sent = 0;
        if (datagram.Length < HeaderSize || !datagram[..4].SequenceEqual(magic) ||
            BinaryPrimitives.ReadUInt16LittleEndian(datagram[4..]) != Protocol.Version ||
            !datagram.Slice(6, Protocol.ApplicationSize).SequenceEqual(application))
        {
            return false;
        }
        nonce = BinaryPrimitives.ReadUInt32LittleEndian(datagram[(6 + Protocol.ApplicationSize)..]);
        sent = BinaryPrimitives.ReadUInt32LittleEndian(datagram[(10 + Protocol.ApplicationSize)..]);
        return true;
    }

    public static Socket UdpSocket()
    {
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        const int SioUdpConnectionReset = -1744830452;
        socket.IOControl(SioUdpConnectionReset, [0, 0, 0, 0], null);
        return socket;
    }
}

internal sealed class DiscoveryResponder : IDisposable
{
    private readonly HostSession session;
    private readonly byte[] application;
    private readonly Socket gamePort;
    private readonly Socket? sharedPort;

    private DiscoveryResponder(HostSession session, byte[] application, Socket gamePort, Socket? sharedPort)
    {
        this.session = session;
        this.application = application;
        this.gamePort = gamePort;
        this.sharedPort = sharedPort;
        _ = ReceiveLoopAsync(gamePort);
        if (sharedPort != null)
        {
            _ = ReceiveLoopAsync(sharedPort);
        }
    }

    public static DiscoveryResponder? Start(HostSession session, byte[] application, ushort port)
    {
        Socket gamePort = Discovery.UdpSocket();
        try
        {
            gamePort.ExclusiveAddressUse = true;
            gamePort.Bind(new IPEndPoint(IPAddress.Any, port));
        }
        catch (SocketException exception)
        {
            gamePort.Dispose();
            Log.Warning($"Cannot answer enumerations on UDP port {port}: {exception.Message}");
            return null;
        }

        Socket? sharedPort = Discovery.UdpSocket();
        try
        {
            sharedPort.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            sharedPort.Bind(new IPEndPoint(IPAddress.Any, Discovery.DiscoveryPort));
        }
        catch (SocketException exception)
        {
            sharedPort.Dispose();
            sharedPort = null;
            Log.Warning($"Cannot answer the local network's enumerations on UDP port {Discovery.DiscoveryPort}: {exception.Message}");
        }
        return new DiscoveryResponder(session, application, gamePort, sharedPort);
    }

    public void Dispose()
    {
        gamePort.Dispose();
        sharedPort?.Dispose();
    }

    private async Task ReceiveLoopAsync(Socket socket)
    {
        byte[] buffer = new byte[1024];
        EndPoint anywhere = new IPEndPoint(IPAddress.Any, 0);
        while (true)
        {
            SocketReceiveFromResult received;
            try
            {
                received = await socket.ReceiveFromAsync(buffer, SocketFlags.None, anywhere).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException exception) when (exception.SocketErrorCode != SocketError.OperationAborted &&
                exception.SocketErrorCode != SocketError.NotSocket)
            {
                continue;
            }
            catch (SocketException)
            {
                return;
            }

            if (!Discovery.TryReadQuery(buffer.AsSpan(0, received.ReceivedBytes), application, out uint nonce, out uint sent))
            {
                continue;
            }
            byte[] answer = Discovery.Answer(application, nonce, sent, session.Port, session.Password.Length != 0,
                session.Players, session.MaxPlayers, session.Name, session.EnumResponse);
            try
            {
                await gamePort.SendToAsync(answer, SocketFlags.None, received.RemoteEndPoint).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
            {
            }
        }
    }
}

internal sealed class Enumerator : IDisposable
{
    private const int LanInterval = 1500;
    private const int HostInterval = 1000;
    private const int AnswerWait = 3000;

    private readonly byte[] application;
    private readonly Action<HostAnswer> found;
    private readonly Lock sync = new();
    private readonly Dictionary<uint, bool> active = [];
    private Socket? socket;
    private CancellationTokenSource cancellation = new();
    private uint nextNonce = 1;
    private bool lan;
    private bool disposed;

    public Enumerator(byte[] application, Action<HostAnswer> onFound)
    {
        this.application = application;
        found = onFound;
    }

    public bool IsEnumeratingLan
    {
        get
        {
            lock (sync)
            {
                return lan;
            }
        }
    }

    public bool EnumerateLan()
    {
        Socket? udp;
        uint nonce;
        CancellationToken token;
        lock (sync)
        {
            if (lan)
            {
                return true;
            }
            udp = Open();
            if (udp == null)
            {
                return false;
            }
            lan = true;
            nonce = nextNonce++;
            active[nonce] = true;
            token = cancellation.Token;
        }
        _ = BroadcastLoopAsync(udp, nonce, token);
        return true;
    }

    public bool EnumerateHost(string host, ushort port, uint count)
    {
        Socket? udp;
        uint nonce;
        CancellationToken token;
        lock (sync)
        {
            udp = Open();
            if (udp == null)
            {
                return false;
            }
            nonce = nextNonce++;
            active[nonce] = false;
            token = cancellation.Token;
        }
        _ = QueryLoopAsync(udp, host, port, Math.Max(count, 1), nonce, token);
        return true;
    }

    public void Cancel()
    {
        lock (sync)
        {
            cancellation.Cancel();
            cancellation = new CancellationTokenSource();
            active.Clear();
            lan = false;
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            disposed = true;
            cancellation.Cancel();
            active.Clear();
            lan = false;
            socket?.Dispose();
            socket = null;
        }
    }

    private static uint Now() => (uint)Environment.TickCount64;

    private Socket? Open()
    {
        if (socket != null || disposed)
        {
            return socket;
        }
        Socket udp = Discovery.UdpSocket();
        try
        {
            udp.EnableBroadcast = true;
            udp.Bind(new IPEndPoint(IPAddress.Any, 0));
        }
        catch (SocketException exception)
        {
            udp.Dispose();
            Log.Warning($"Cannot enumerate servers: {exception.Message}");
            return null;
        }
        socket = udp;
        _ = ReceiveLoopAsync(udp);
        return udp;
    }

    private async Task BroadcastLoopAsync(Socket udp, uint nonce, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                byte[] query = Discovery.Query(application, nonce, Now());
                foreach (IPAddress address in BroadcastAddresses())
                {
                    await SendAsync(udp, query, new IPEndPoint(address, Discovery.DiscoveryPort)).ConfigureAwait(false);
                }
                await Task.Delay(LanInterval, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task QueryLoopAsync(Socket udp, string host, ushort port, uint count, uint nonce, CancellationToken token)
    {
        try
        {
            IPAddress address = await ClientSession.ResolveAsync(host, token).ConfigureAwait(false);
            for (uint queryIndex = 0; queryIndex < count; queryIndex++)
            {
                if (queryIndex != 0)
                {
                    await Task.Delay(HostInterval, token).ConfigureAwait(false);
                }
                await SendAsync(udp, Discovery.Query(application, nonce, Now()), new IPEndPoint(address, port)).ConfigureAwait(false);
            }
            await Task.Delay(AnswerWait, token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException)
        {
        }
        lock (sync)
        {
            active.Remove(nonce);
        }
    }

    private static async Task SendAsync(Socket udp, byte[] datagram, IPEndPoint to)
    {
        try
        {
            await udp.SendToAsync(datagram, SocketFlags.None, to).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
        }
    }

    private static List<IPAddress> BroadcastAddresses()
    {
        List<IPAddress> addresses = [IPAddress.Broadcast];
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }
            foreach (UnicastIPAddressInformation unicast in adapter.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }
                uint address = BinaryPrimitives.ReadUInt32BigEndian(unicast.Address.GetAddressBytes());
                uint mask = BinaryPrimitives.ReadUInt32BigEndian(unicast.IPv4Mask.GetAddressBytes());
                byte[] broadcast = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(broadcast, address | ~mask);
                IPAddress subnet = new(broadcast);
                if (!addresses.Contains(subnet))
                {
                    addresses.Add(subnet);
                }
            }
        }
        return addresses;
    }

    private async Task ReceiveLoopAsync(Socket udp)
    {
        byte[] buffer = new byte[4096];
        EndPoint anywhere = new IPEndPoint(IPAddress.Any, 0);
        while (true)
        {
            SocketReceiveFromResult received;
            try
            {
                received = await udp.ReceiveFromAsync(buffer, SocketFlags.None, anywhere).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException exception) when (exception.SocketErrorCode != SocketError.OperationAborted &&
                exception.SocketErrorCode != SocketError.NotSocket)
            {
                continue;
            }
            catch (SocketException)
            {
                return;
            }

            if (Discovery.ReadAnswer(buffer.AsSpan(0, received.ReceivedBytes), application) is not { } answer)
            {
                continue;
            }
            bool fromLan;
            lock (sync)
            {
                if (!active.TryGetValue(answer.Nonce, out fromLan))
                {
                    continue;
                }
            }
            Discovery.HostAnswerFields fields = answer.Fields;
            IPEndPoint sender = (IPEndPoint)received.RemoteEndPoint;
            found(new HostAnswer(sender.Address.ToString(), fields.Port, Now() - answer.Sent, fields.Players,
                fields.MaxPlayers, fields.Password, fromLan, fields.Name, fields.Response));
        }
    }
}
