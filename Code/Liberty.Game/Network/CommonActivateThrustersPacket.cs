namespace Liberty.Game.Network;

public class CommonActivateThrustersPacket : Packet
{
    public uint Ship = 0;
    public bool Activate = false;

    public CommonActivateThrustersPacket()
    {
        SetType(CommonPacketType.ActivateThrusters);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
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
            !ReadBool(ref Activate))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
