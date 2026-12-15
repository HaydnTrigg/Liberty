using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ServerDestroyObjectPacket : Packet
{
    public ObjectId Object = ObjectId.None;
    public DestroyType DestroyType = DestroyType.Vanish;

    public ServerDestroyObjectPacket()
    {
        SetType(PacketType.DestroyObject);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Object) ||
            !WriteByte((byte)DestroyType))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte destroyType = 0;
        if (!ReadId(ref Object) ||
            !ReadByte(ref destroyType))
        {
            return Cursor.Error;
        }
        DestroyType = (DestroyType)destroyType;
        return EndRead(ref read);
    }
}
