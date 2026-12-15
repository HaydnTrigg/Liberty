namespace Liberty.Game.Network;

public class CommonActivateEquipmentPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public bool Activate = false;
    public ushort Id = 0;

    public CommonActivateEquipmentPacket()
    {
        SetType(PacketType.ActivateEquipment);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteUInt16(Id) ||
            !WriteBool(Activate))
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
            !ReadBool(ref Activate))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
