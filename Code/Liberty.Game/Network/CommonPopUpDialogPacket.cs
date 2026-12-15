namespace Liberty.Game.Network;

public class CommonPopUpDialogPacket : Packet
{
    public FormattedText Title = new();
    public FormattedText Text = new();
    private uint _buttons = 0;

    public DialogButtons Buttons
    {
        get => new()
        {
            Yes = Offers(DialogButton.Yes),
            No = Offers(DialogButton.No),
            Later = Offers(DialogButton.Later),
            Close = Offers(DialogButton.Close),
        };
        set => _buttons = Bit(value.Yes, DialogButton.Yes) | Bit(value.No, DialogButton.No) |
            Bit(value.Later, DialogButton.Later) | Bit(value.Close, DialogButton.Close);
    }

    public DialogButton Button
    {
        get => (DialogButton)_buttons;
        set => _buttons = (uint)value;
    }

    public CommonPopUpDialogPacket()
    {
        SetType(PacketType.PopUpDialog);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteFormattedText(Title) ||
            !WriteFormattedText(Text) ||
            !WriteUInt32(_buttons))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadFormattedText(Title) ||
            !ReadFormattedText(Text) ||
            !ReadUInt32(ref _buttons))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }

    private bool Offers(DialogButton button) => (_buttons & (uint)button) != 0;

    private static uint Bit(bool offered, DialogButton button) => offered ? (uint)button : 0;
}
