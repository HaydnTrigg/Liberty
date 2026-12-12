namespace Liberty.Game.Network;

public class ClientRequestCancelPacket : Packet
{
    public byte RequestType = 0;
    public uint Ship = 0;
    public uint Target = 0;
    public sbyte Parameter = 0;

    public ClientRequestCancelPacket()
    {
        SetType(ClientPacketType.RequestCancel);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte(RequestType) ||
            !WriteUInt32(Ship) ||
            !WriteUInt32(Target) ||
            !WriteSByte(Parameter))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadByte(ref RequestType) ||
            !ReadUInt32(ref Ship) ||
            !ReadUInt32(ref Target) ||
            !ReadSByte(ref Parameter))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
