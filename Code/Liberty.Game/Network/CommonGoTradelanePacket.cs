namespace Liberty.Game.Network;

public class CommonGoTradelanePacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ObjectId FirstRing = ObjectId.None;
    public ObjectId SecondRing = ObjectId.None;
    public bool Instant = false;

    public CommonGoTradelanePacket()
    {
        SetType(PacketType.GoTradelane);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteId(FirstRing) ||
            !WriteId(SecondRing) ||
            !WriteBool(Instant))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Ship) ||
            !ReadId(ref FirstRing) ||
            !ReadId(ref SecondRing) ||
            !ReadBool(ref Instant))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
