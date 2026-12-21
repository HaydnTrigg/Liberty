using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Liberty.Network;

internal readonly record struct Query(uint Nonce, uint Sent)
{
    public static Query None { get; } = new(0, 0);
}

internal static class Discovery
{
    private static readonly byte[] s_queryMagic = "LBNQ"u8.ToArray();
    private static readonly byte[] s_answerMagic = "LBNR"u8.ToArray();

    public static byte[] WriteQuery(Guid application, Query query) => Wire.Write(writer => WriteHeader(writer, s_queryMagic, application, query));

    public static Query ReadQuery(ReadOnlySpan<byte> datagram, Guid application) =>
        Wire.Read(datagram, Query.None, reader => ReadHeader(reader, s_queryMagic, application));

    public static byte[] WriteAnswer(Guid application, Query query, HostAnswer host) => Wire.Write(writer =>
    {
        WriteHeader(writer, s_answerMagic, application, query);
        writer.Write(host.Port);
        writer.Write(host.Players);
        writer.Write(host.MaxPlayers);
        writer.Write(host.HasPassword);
        writer.Write(host.Name);
        writer.Write(host.Response);
    });

    public static (Query Query, HostAnswer Host) ReadAnswer(ReadOnlySpan<byte> datagram, Guid application) =>
        Wire.Read(datagram, (Query.None, HostAnswer.None), reader => (ReadHeader(reader, s_answerMagic, application),
            new HostAnswer("", reader.ReadUInt16(), 0, reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadBoolean(), false,
                reader.ReadString(), reader.ReadRest())));

    private static void WriteHeader(BinaryWriter writer, byte[] magic, Guid application, Query query)
    {
        writer.Write(magic);
        writer.Write(Protocol.Version);
        writer.WriteGuid(application);
        writer.Write(query.Nonce);
        writer.Write(query.Sent);
    }

    private static Query ReadHeader(BinaryReader reader, byte[] magic, Guid application)
    {
        if (!reader.ReadBytes(magic.Length).AsSpan().SequenceEqual(magic) || reader.ReadUInt16() != Protocol.Version ||
            reader.ReadGuid() != application)
        {
            throw new InvalidDataException("a datagram of another application or version");
        }
        return new Query(reader.ReadUInt32(), reader.ReadUInt32());
    }

    public static async Task<IPAddress> ResolveAsync(string host, CancellationToken cancellation)
    {
        if (IPAddress.TryParse(host, out IPAddress? address))
        {
            return NetworkAddress.Normalize(address);
        }
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, cancellation).ConfigureAwait(false);
        return addresses.Select(NetworkAddress.Normalize).FirstOrDefault(found => found.AddressFamily == AddressFamily.InterNetwork || Socket.OSSupportsIPv6) ??
            throw new SocketException((int)SocketError.HostNotFound);
    }

    public static Socket CreateUdpSocket()
    {
        Socket socket = NetworkAddress.CreateSocket(SocketType.Dgram, ProtocolType.Udp);
        const int SioUdpConnectionReset = -1744830452;
        socket.IOControl(SioUdpConnectionReset, [0, 0, 0, 0], null);
        return socket;
    }

    public static async Task ReceiveAsync(Socket socket, int bufferSize, Action<ReadOnlySpan<byte>, EndPoint> received)
    {
        byte[] buffer = new byte[bufferSize];
        EndPoint anywhere = new IPEndPoint(NetworkAddress.Any(socket), 0);
        while (true)
        {
            SocketReceiveFromResult result;
            try
            {
                result = await socket.ReceiveFromAsync(buffer, SocketFlags.None, anywhere).ConfigureAwait(false);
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
            received(buffer.AsSpan(0, result.ReceivedBytes), result.RemoteEndPoint);
        }
    }

    public static async Task SendAsync(Socket socket, byte[] datagram, EndPoint recipient)
    {
        try
        {
            await socket.SendToAsync(datagram, SocketFlags.None, recipient).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
        }
    }
}
