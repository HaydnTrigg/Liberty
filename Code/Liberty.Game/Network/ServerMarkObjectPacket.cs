namespace Liberty.Game.Network;

public class ServerMarkObjectPacket : Packet
{
    public ObjectId Object = ObjectId.None;
    public bool Marked = false;

    public ServerMarkObjectPacket()
    {
        SetType(PacketType.MarkObject);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Object) ||
            !WriteBool(Marked))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Object) ||
            !ReadBool(ref Marked))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
