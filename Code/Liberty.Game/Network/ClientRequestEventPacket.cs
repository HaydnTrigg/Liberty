namespace Liberty.Game.Network;

public class ClientRequestEventPacket : Packet
{
    public byte RequestType = 0;
    public uint Ship = 0;
    public uint Target = 0;
    public uint Parameter = 0;
    public bool NoTimeout = false;

    public ClientRequestEventPacket()
    {
        SetType(ClientPacketType.RequestEvent);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte(RequestType) ||
            !WriteUInt32(Ship) ||
            !WriteUInt32(Target) ||
            !WriteUInt32(Parameter) ||
            !WriteBool(NoTimeout))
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
            !ReadUInt32(ref Parameter) ||
            !ReadBool(ref NoTimeout))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
