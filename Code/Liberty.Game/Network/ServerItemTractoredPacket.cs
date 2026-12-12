namespace Liberty.Game.Network;

public class ServerItemTractoredPacket : Packet
{
    public uint Loot = 0;
    public uint Ship = 0;
    public ushort Tractor = 0;
    public ushort Count = 0;

    public ServerItemTractoredPacket()
    {
        SetType(ServerPacketType.ItemTractored);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Loot) ||
            !WriteUInt32(Ship) ||
            !WriteUInt16(Tractor) ||
            !WriteUInt16(Count))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Loot) ||
            !ReadUInt32(ref Ship) ||
            !ReadUInt16(ref Tractor) ||
            !ReadUInt16(ref Count))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
