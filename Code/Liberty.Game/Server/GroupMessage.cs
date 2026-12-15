namespace Liberty.Game.Server;

public struct GroupMessage
{
    public const int Size = 8;

    public GroupMessageType Type;
    public ClientId Client;

    public readonly byte[] ToBytes()
    {
        byte[] bytes = new byte[Size];
        global::System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)Type);
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(global::System.MemoryExtensions.AsSpan(bytes, 4), Client.Value);
        return bytes;
    }

    public static GroupMessage FromBytes(global::System.ReadOnlySpan<byte> bytes)
    {
        return new GroupMessage
        {
            Type = (GroupMessageType)global::System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes),
            Client = new ClientId(global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..])),
        };
    }
}
