namespace Liberty.Game.Network;

public class CommonActivateThrustersPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public bool Activate = false;

    public CommonActivateThrustersPacket()
    {
        SetType(PacketType.ActivateThrusters);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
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
            !ReadBool(ref Activate))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
