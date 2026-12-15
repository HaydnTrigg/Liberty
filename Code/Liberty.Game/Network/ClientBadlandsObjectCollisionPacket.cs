namespace Liberty.Game.Network;

public class ClientBadlandsObjectCollisionPacket : Packet
{
    public ObjectId Object = ObjectId.None;
    public ObjectId Mine = ObjectId.None;

    public ClientBadlandsObjectCollisionPacket()
    {
        SetType(PacketType.BadlandsObjectCollision);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Object) ||
            !WriteId(Mine))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Object) ||
            !ReadId(ref Mine))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
