using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace Liberty.Network;

internal static class Discovery
{
    public const int DiscoveryPort = 14040;

    private const int HeaderSize = 4 + sizeof(ushort) + Protocol.ApplicationSize + 2 * sizeof(uint);
    private static readonly byte[] s_queryMagic = "LBNQ"u8.ToArray();
    private static readonly byte[] s_answerMagic = "LBNR"u8.ToArray();

    public static byte[] Query(byte[] application, uint nonce, uint sent)
    {
        byte[] query = new byte[HeaderSize];
        WriteHeader(query, s_queryMagic, application, nonce, sent);
        return query;
    }

    public static bool TryReadQuery(ReadOnlySpan<byte> datagram, byte[] application, out uint nonce, out uint sent) =>
        TryReadHeader(datagram, s_queryMagic, application, out nonce, out sent) && datagram.Length == HeaderSize;

    public static byte[] Answer(byte[] application, uint nonce, uint sent, ushort port, bool hasPassword, int players,
        uint maxPlayers, string name, byte[] response)
    {
        byte[] answer = new byte[HeaderSize + sizeof(ushort) + 1 + 2 * sizeof(ushort) + sizeof(ushort) + name.Length * 2
            + sizeof(ushort) + response.Length];
        WriteHeader(answer, s_answerMagic, application, nonce, sent);
        Span<byte> rest = answer.AsSpan(HeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(rest, port);
        rest[2] = (byte)(hasPassword ? 1 : 0);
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
        if (!TryReadHeader(datagram, s_answerMagic, application, out uint nonce, out uint sent))
        {
            return null;
        }
        ReadOnlySpan<byte> rest = datagram[HeaderSize..];
        if (rest.Length < 9)
        {
            return null;
        }
        ushort port = BinaryPrimitives.ReadUInt16LittleEndian(rest);
        bool hasPassword = (rest[2] & 1) != 0;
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
        return (nonce, sent, new HostAnswerFields(port, hasPassword, players, maxPlayers, name, rest.ToArray()));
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

    public static Socket CreateUdpSocket()
    {
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        const int SioUdpConnectionReset = -1744830452;
        socket.IOControl(SioUdpConnectionReset, [0, 0, 0, 0], null);
        return socket;
    }
}
