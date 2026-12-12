namespace Liberty.Game.Network;

public class ServerRemoteObjectCargoUpdatePacket : EquipmentListPacket
{
    public uint Ship = 0;

    public ServerRemoteObjectCargoUpdatePacket()
    {
        SetType(ServerPacketType.RemoteObjectCargoUpdate);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !SerializeList())
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !DeserializeList())
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
