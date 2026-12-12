namespace Liberty.Game.Network;

public class ServerPlayerListPacket : Packet
{
    public uint Action = 3;
    public string? Name;
    public uint Player = 0;
    public bool Quiet = false;

    public ServerPlayerListPacket()
    {
        SetType(ServerPacketType.PlayerList);
    }

    public void SetName(string? name, uint player)
    {
        this.Player = player;
        Name = name != null ? Text.BeforeNul(name) : null;
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        string terminated = Name != null ? Name + '\0' : "";
        byte length = (byte)terminated.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Action) ||
            !WriteUInt32(Player) ||
            !WriteBool(Quiet) ||
            !WriteByte(length) ||
            !WriteChars(terminated, length))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte length = 0;
        if (!ReadUInt32(ref Action) ||
            !ReadUInt32(ref Player) ||
            !ReadBool(ref Quiet) ||
            !ReadByte(ref length))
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
            Name = Text.BeforeNul(text);
        }
        return EndRead(ref read);
    }
}
