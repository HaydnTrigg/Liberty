namespace Liberty.Game.Network;

public class CommonSetTargetPacket : Packet
{
    public uint Ship = 0;
    public uint Target = 0;
    public ushort Slot = 0;
    public ushort SubObjectId = 0;

    public CommonSetTargetPacket()
    {
        SetType(CommonPacketType.SetTarget);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteUInt32(Target) ||
            !WriteUInt16(Slot) ||
            !WriteUInt16(SubObjectId))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadUInt32(ref Target) ||
            !ReadUInt16(ref Slot) ||
            !ReadUInt16(ref SubObjectId))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
