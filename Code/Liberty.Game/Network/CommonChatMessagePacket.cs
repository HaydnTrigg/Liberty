namespace Liberty.Game.Network;

public class CommonChatMessagePacket : Packet
{
    public ChatId To;
    public ChatId From;
    public uint MessageSize = 0;
    public byte[]? Message;

    public CommonChatMessagePacket()
    {
        SetType(CommonPacketType.ChatMessage);
    }

    public void SetMessage(byte[]? bytes, uint size)
    {
        if (bytes != null && size != 0)
        {
            MessageSize = size;
            Message = new byte[size];
            new global::System.Span<byte>(bytes, 0, (int)size).CopyTo(Message);
        }
        else
        {
            MessageSize = 0;
            Message = null;
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(MessageSize) ||
            !WriteBytes(Message, MessageSize) ||
            !WriteUInt32(To.Value()) ||
            !WriteUInt32(From.Value()))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        Message = null;
        uint toValue = 0, fromValue = 0;
        if (!ReadUInt32(ref MessageSize) ||
            !ReadByteArray(ref Message, MessageSize) ||
            !ReadUInt32(ref toValue) ||
            !ReadUInt32(ref fromValue))
        {
            return Cursor.Error;
        }
        To = ChatIdFromValue(toValue);
        From = ChatIdFromValue(fromValue);
        return EndRead(ref read);
    }

    internal static ChatId ChatIdFromValue(uint value)
    {
        return new ChatId((ushort)value, ((value >> 16) & 0xFF) != 0);
    }
}
