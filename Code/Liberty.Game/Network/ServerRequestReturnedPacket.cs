namespace Liberty.Game.Network;

public class ServerRequestReturnedPacket : Packet
{
    public uint Ship = 0;
    public byte RequestType = 0;
    public sbyte Response = 0;
    public sbyte Parameter = 0;

    public ServerRequestReturnedPacket()
    {
        SetType(ServerPacketType.RequestReturned);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteByte(RequestType) ||
            !WriteSByte(Response) ||
            !WriteSByte(Parameter))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadByte(ref RequestType) ||
            !ReadSByte(ref Response) ||
            !ReadSByte(ref Parameter))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
