using System;
using System.Buffers.Binary;

namespace Liberty.Game.Server;

public struct GroupMessage
{
    public const int Size = 8;

    public GroupMessageType Type;
    public ClientId Client;

    public readonly byte[] ToBytes()
    {
        byte[] bytes = new byte[Size];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Type);
        BinaryPrimitives.WriteUInt32LittleEndian(MemoryExtensions.AsSpan(bytes, 4), Client.Value);
        return bytes;
    }

    public static GroupMessage FromBytes(ReadOnlySpan<byte> bytes)
    {
        return new GroupMessage
        {
            Type = (GroupMessageType)BinaryPrimitives.ReadInt32LittleEndian(bytes),
            Client = new ClientId(BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..])),
        };
    }
}
