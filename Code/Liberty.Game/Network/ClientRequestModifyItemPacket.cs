namespace Liberty.Game.Network;

public class ClientRequestModifyItemPacket : Packet
{
    public int Count = 0;
    public uint SlotId = 0;
    public float Status = 0.0f;
    public bool Mounted = false;
    public string? Hardpoint;

    public ClientRequestModifyItemPacket()
    {
        SetType(PacketType.RequestModifyItem);
    }

    public void SetHardpoint(string hardpoint)
    {
        Hardpoint = AnsiText(hardpoint);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(Hardpoint);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(SlotId) ||
            !WriteInt32(Count) ||
            !WriteSingle(Status) ||
            !WriteBool(Mounted) ||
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
        uint hardpointLength = 0;
        if (!ReadUInt32(ref SlotId) ||
            !ReadInt32(ref Count) ||
            !ReadSingle(ref Status) ||
            !ReadBool(ref Mounted) ||
            !ReadUInt32(ref hardpointLength) ||
            !ReadTerminatedAnsi(ref Hardpoint, hardpointLength))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
