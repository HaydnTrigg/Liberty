namespace Liberty.Game.Network;

public class CommonSetTargetPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ObjectId Target = ObjectId.None;
    public ushort Slot = 0;
    public ushort SubObjectId = 0;

    public CommonSetTargetPacket()
    {
        SetType(PacketType.SetTarget);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteId(Target) ||
            !WriteUInt16(Slot) ||
            !WriteUInt16(SubObjectId))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Ship) ||
            !ReadId(ref Target) ||
            !ReadUInt16(ref Slot) ||
            !ReadUInt16(ref SubObjectId))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
