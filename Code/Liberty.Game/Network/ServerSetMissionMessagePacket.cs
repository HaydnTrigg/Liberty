namespace Liberty.Game.Network;

public class ServerSetMissionMessagePacket : Packet
{
    public FormattedText Text = new();
    public uint Kind = 0;

    public ServerSetMissionMessagePacket()
    {
        SetType(ServerPacketType.SetMissionMessage);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Kind) ||
            !WriteFormattedText(Text))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Kind) ||
            !ReadFormattedText(Text))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
