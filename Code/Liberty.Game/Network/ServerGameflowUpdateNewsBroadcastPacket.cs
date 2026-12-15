namespace Liberty.Game.Network;

public class ServerGameflowUpdateNewsBroadcastPacket : Packet
{
    public NewsBroadcastProperties News = new();

    public ServerGameflowUpdateNewsBroadcastPacket()
    {
        SetType(PacketType.GameflowUpdateNewsBroadcast);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }

        int sizeAt = Cursor.Position;
        if (!WriteUInt32(0) ||
            !WriteUInt32(News.Id) ||
            !WriteId(News.Base) ||
            !WriteBool(News.Breaking) ||
            !WriteBool(News.Autoselect) ||
            !WriteInt32((int)News.Icon) ||
            !WriteFormattedText(News.Category) ||
            !WriteFormattedText(News.Headline) ||
            !WriteFormattedText(News.Text) ||
            !WriteAnsiText(News.Logo) ||
            !WriteUInt32(News.Audio))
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
        byte breaking = 0;
        byte autoselect = 0;
        int icon = 0;
        if (!ReadUInt32(ref News.Id) ||
            !ReadId(ref News.Base) ||
            !ReadByte(ref breaking) ||
            !ReadByte(ref autoselect) ||
            !ReadInt32(ref icon) ||
            !ReadFormattedText(News.Category) ||
            !ReadFormattedText(News.Headline) ||
            !ReadFormattedText(News.Text) ||
            !ReadAnsiText(ref News.Logo) ||
            !ReadUInt32(ref News.Audio))
        {
            return Cursor.Error;
        }
        if (Cursor.Size != end)
        {
            return PacketResult.InvalidArgument;
        }
        News.Icon = (NewsIcon)icon;
        News.Breaking = breaking == 1;
        News.Autoselect = autoselect == 1;
        return EndRead(ref read);
    }
}
