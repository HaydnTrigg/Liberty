namespace Liberty.Game.Network;

public class ServerGameflowMissionVendorAcceptancePacket : Packet
{
    public MissionVendorAcceptance Acceptance = new();

    public ServerGameflowMissionVendorAcceptancePacket()
    {
        SetType(PacketType.GameflowMissionVendorAcceptance);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }

        int sizeAt = Cursor.Position;
        if (!WriteUInt32(0) ||
            !WriteUInt32(Acceptance.Mission) ||
            !WriteId(Acceptance.Base) ||
            !WriteBool(Acceptance.Accepted) ||
            !WriteFormattedText(Acceptance.Text))
        {
            return PacketResult.WriteFailed;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return Cursor.Error;
        }

        uint end = Cursor.Size + size;
        byte accepted = 0;
        if (!ReadUInt32(ref Acceptance.Mission) ||
            !ReadId(ref Acceptance.Base) ||
            !ReadByte(ref accepted) ||
            !ReadFormattedText(Acceptance.Text))
        {
            return Cursor.Error;
        }
        if (Cursor.Size != end)
        {
            return PacketResult.InvalidArgument;
        }
        Acceptance.Accepted = accepted == 1;
        return EndRead(ref read);
    }
}
