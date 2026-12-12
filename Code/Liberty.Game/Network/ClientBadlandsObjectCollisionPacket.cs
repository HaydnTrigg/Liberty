namespace Liberty.Game.Network;

public class ClientBadlandsObjectCollisionPacket : Packet
{
    public uint Object = 0;
    public uint Mine = 0;

    public ClientBadlandsObjectCollisionPacket()
    {
        SetType(ClientPacketType.BadlandsObjectCollision);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Object) ||
            !WriteUInt32(Mine))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Object) ||
            !ReadUInt32(ref Mine))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
