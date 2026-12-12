namespace Liberty.Game.Network;

public class CommonPopUpDialogPacket : Packet
{
    public FormattedText Title = new();
    public FormattedText Text = new();
    public uint Button = 0;

    public CommonPopUpDialogPacket()
    {
        SetType(CommonPacketType.PopUpDialog);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteFormattedText(Title) ||
            !WriteFormattedText(Text) ||
            !WriteUInt32(Button))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadFormattedText(Title) ||
            !ReadFormattedText(Text) ||
            !ReadUInt32(ref Button))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
