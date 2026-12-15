namespace Liberty.Game.Network;

public class ServerRemoteObjectCargoUpdatePacket : EquipmentListPacket
{
    public ObjectId Ship = ObjectId.None;

    public ServerRemoteObjectCargoUpdatePacket()
    {
        SetType(PacketType.RemoteObjectCargoUpdate);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !SerializeList())
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Ship) ||
            !DeserializeList())
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
