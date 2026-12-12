namespace Liberty.Game.Network;

public class CommonActivateCruisePacket : Packet
{
    public uint Ship = 0;
    public bool Activate = false;
    public bool Disrupted = false;

    public CommonActivateCruisePacket()
    {
        SetType(CommonPacketType.ActivateCruise);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteBool(Activate) ||
            !WriteBool(Disrupted))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadBool(ref Activate) ||
            !ReadBool(ref Disrupted))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
