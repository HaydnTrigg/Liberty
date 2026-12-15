namespace Liberty.Game.Network;

public class CommonActivateCruisePacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public bool Activate = false;
    public bool Disrupted = false;

    public CommonActivateCruisePacket()
    {
        SetType(PacketType.ActivateCruise);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteBool(Activate) ||
            !WriteBool(Disrupted))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Ship) ||
            !ReadBool(ref Activate) ||
            !ReadBool(ref Disrupted))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
