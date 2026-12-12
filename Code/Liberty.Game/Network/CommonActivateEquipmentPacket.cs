namespace Liberty.Game.Network;

public class CommonActivateEquipmentPacket : Packet
{
    public uint Ship = 0;
    public bool Activate = false;
    public ushort Id = 0;

    public CommonActivateEquipmentPacket()
    {
        SetType(CommonPacketType.ActivateEquipment);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteUInt16(Id) ||
            !WriteBool(Activate))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadUInt16(ref Id) ||
            !ReadBool(ref Activate))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
