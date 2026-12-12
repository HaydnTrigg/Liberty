namespace Liberty.Game.Network;

public class ServerSetAddItemPacket : Packet
{
    public uint ArchetypeId = 0;
    public uint Count = 0;
    public uint Combined = 0;
    public uint Id = 0;
    public float Status = 0.0f;
    public bool Equipped = false;
    public bool Temporary = false;
    public string? Hardpoint;

    public ServerSetAddItemPacket()
    {
        SetType(ServerPacketType.SetAddItem);
    }

    public void SetHardpoint(string hardpoint)
    {
        if (hardpoint.Length > 0)
        {
            Hardpoint = AnsiText(hardpoint);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(Hardpoint);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ArchetypeId) ||
            !WriteUInt32(Id) ||
            !WriteUInt32(Count) ||
            !WriteSingle(Status) ||
            !WriteBool(Equipped) ||
            !WriteBool(Temporary) ||
            !WriteUInt32(Combined) ||
            !WriteUInt32((uint)terminated.Length) ||
            !WriteBytes(terminated, (uint)terminated.Length))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint hardpointLength = 0;
        if (!ReadUInt32(ref ArchetypeId) ||
            !ReadUInt32(ref Id) ||
            !ReadUInt32(ref Count) ||
            !ReadSingle(ref Status) ||
            !ReadBool(ref Equipped) ||
            !ReadBool(ref Temporary) ||
            !ReadUInt32(ref Combined) ||
            !ReadUInt32(ref hardpointLength) ||
            !ReadTerminatedAnsi(ref Hardpoint, hardpointLength))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
