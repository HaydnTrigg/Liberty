namespace Liberty.Game.Network;

public class ServerItemTractoredPacket : Packet
{
    public ObjectId Loot = ObjectId.None;
    public ObjectId Ship = ObjectId.None;
    public ushort Tractor = 0;
    public ushort Count = 0;

    public ServerItemTractoredPacket()
    {
        SetType(PacketType.ItemTractored);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Loot) ||
            !WriteId(Ship) ||
            !WriteUInt16(Tractor) ||
            !WriteUInt16(Count))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Loot) ||
            !ReadId(ref Ship) ||
            !ReadUInt16(ref Tractor) ||
            !ReadUInt16(ref Count))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
