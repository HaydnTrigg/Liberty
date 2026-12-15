namespace Liberty.Game.Network;

public class ClientSaveGamePacket : Packet
{
    public CharacterId Id;
    public string? Description;

    public ClientSaveGamePacket()
    {
        SetType(PacketType.SaveGame);
    }

    public void SetDescription(string? text)
    {
        if (text != null)
        {
            Description = Text.BeforeNul(text);
        }
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        string terminated = Description != null ? Description + '\0' : "";
        uint length = (uint)terminated.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(length) ||
            !WriteChars(terminated, length))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint length = 0;
        if (!ReadUInt32(ref length))
        {
            return Cursor.Error;
        }
        if (length > 0)
        {
            string text = "";
            if (!ReadChars(ref text, length))
            {
                return Cursor.Error;
            }
            Description = Text.BeforeNul(text);
        }
        return EndRead(ref read);
    }
}
