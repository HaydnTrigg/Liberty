namespace Liberty.Game.Network;

public class ServerActivateObjectPacket : Packet
{
    public ObjectId Id = ObjectId.None;
    public bool Active = false;
    public uint DockPointOrShip = 0;

    public ServerActivateObjectPacket()
    {
        SetType(PacketType.ActivateObject);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Id) ||
            !WriteBool(Active) ||
            !WriteUInt32(DockPointOrShip))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Id) ||
            !ReadBool(ref Active) ||
            !ReadUInt32(ref DockPointOrShip))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
