namespace Liberty.Game.Network;

public class ServerObjectCargoUpdatePacket : Packet
{
    public ObjectId Object = ObjectId.None;
    public ArchetypeId ArchetypeId = ArchetypeId.None;
    public ushort Id = 0;
    public ushort Count = 1;
    public float Status = 1.0f;
    public bool Temporary = false;

    public ServerObjectCargoUpdatePacket()
    {
        SetType(PacketType.ObjectCargoUpdate);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Object) ||
            !WriteId(ArchetypeId) ||
            !WriteUInt16(Id) ||
            !WriteUInt16(Count) ||
            !WriteSingle(Status) ||
            !WriteBool(Temporary))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Object) ||
            !ReadId(ref ArchetypeId) ||
            !ReadUInt16(ref Id) ||
            !ReadUInt16(ref Count) ||
            !ReadSingle(ref Status) ||
            !ReadBool(ref Temporary))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
