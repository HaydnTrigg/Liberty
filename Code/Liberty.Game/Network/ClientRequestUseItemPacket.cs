namespace Liberty.Game.Network;

public class ClientRequestUseItemPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ushort Id = 0;
    public ushort Count = 0;

    public ClientRequestUseItemPacket()
    {
        SetType(PacketType.RequestUseItem);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteUInt16(Id) ||
            !WriteUInt16(Count))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Ship) ||
            !ReadUInt16(ref Id) ||
            !ReadUInt16(ref Count))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
