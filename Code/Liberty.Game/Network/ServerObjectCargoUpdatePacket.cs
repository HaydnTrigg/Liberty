namespace Liberty.Game.Network;

public class ServerObjectCargoUpdatePacket : Packet
{
    public uint Object = 0;
    public uint ArchetypeId = 0;
    public ushort Id = 0;
    public ushort Count = 1;
    public float Status = 1.0f;
    public bool Temporary = false;

    public ServerObjectCargoUpdatePacket()
    {
        SetType(ServerPacketType.ObjectCargoUpdate);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Object) ||
            !WriteUInt32(ArchetypeId) ||
            !WriteUInt16(Id) ||
            !WriteUInt16(Count) ||
            !WriteSingle(Status) ||
            !WriteBool(Temporary))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Object) ||
            !ReadUInt32(ref ArchetypeId) ||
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
