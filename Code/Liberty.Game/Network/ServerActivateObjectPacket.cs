namespace Liberty.Game.Network;

public class ServerActivateObjectPacket : Packet
{
    public uint Id = 0;
    public bool Active = false;
    public uint Index = 0;

    public ServerActivateObjectPacket()
    {
        SetType(ServerPacketType.ActivateObject);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Id) ||
            !WriteBool(Active) ||
            !WriteUInt32(Index))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Id) ||
            !ReadBool(ref Active) ||
            !ReadUInt32(ref Index))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
