namespace Liberty.Game.Network;

public class ServerSetAddItemPacket : Packet
{
    public ArchetypeId ArchetypeId = ArchetypeId.None;
    public uint Count = 0;
    public bool Combined = false;
    public uint Id = 0;
    public float Status = 0.0f;
    public bool Equipped = false;
    public bool Temporary = false;
    public string? Hardpoint;

    public ServerSetAddItemPacket()
    {
        SetType(PacketType.SetAddItem);
    }

    public void SetHardpoint(string hardpoint)
    {
        if (hardpoint.Length > 0)
        {
            Hardpoint = AnsiText(hardpoint);
        }
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(Hardpoint);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(ArchetypeId) ||
            !WriteUInt32(Id) ||
            !WriteUInt32(Count) ||
            !WriteSingle(Status) ||
            !WriteBool(Equipped) ||
            !WriteBool(Temporary) ||
            !WriteUInt32(Combined ? 1u : 0u) ||
            !WriteUInt32((uint)terminated.Length) ||
            !WriteBytes(terminated, (uint)terminated.Length))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint combined = 0;
        uint hardpointLength = 0;
        if (!ReadId(ref ArchetypeId) ||
            !ReadUInt32(ref Id) ||
            !ReadUInt32(ref Count) ||
            !ReadSingle(ref Status) ||
            !ReadBool(ref Equipped) ||
            !ReadBool(ref Temporary) ||
            !ReadUInt32(ref combined) ||
            !ReadUInt32(ref hardpointLength) ||
            !ReadTerminatedAnsi(ref Hardpoint, hardpointLength))
        {
            return Cursor.Error;
        }
        Combined = combined != 0;
        return EndRead(ref read);
    }
}
