namespace Liberty.Game.Network;

public class ServerPlayerListPacket : Packet
{
    public PlayerListAction Action = PlayerListAction.None;
    public string? Name;
    public ClientId Player;
    public bool Quiet = false;

    public ServerPlayerListPacket()
    {
        SetType(PacketType.PlayerList);
    }

    public void SetName(string? name, ClientId player)
    {
        this.Player = player;
        Name = name != null ? Text.BeforeNul(name) : null;
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        string terminated = Name != null ? Name + '\0' : "";
        byte length = (byte)terminated.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32((uint)Action) ||
            !WriteId(Player) ||
            !WriteBool(Quiet) ||
            !WriteByte(length) ||
            !WriteChars(terminated, length))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte length = 0;
        uint action = 0;
        if (!ReadUInt32(ref action) ||
            !ReadId(ref Player) ||
            !ReadBool(ref Quiet) ||
            !ReadByte(ref length))
        {
            return Cursor.Error;
        }
        Action = (PlayerListAction)action;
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
