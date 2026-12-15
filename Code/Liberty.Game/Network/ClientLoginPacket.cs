namespace Liberty.Game.Network;

public class ClientLoginPacket : Packet
{
    public LoginRequest Data = new();

    public ClientLoginPacket()
    {
        SetType(PacketType.Login);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        char[] account = Data.Account.ToCharArray();
        for (int characterIndex = 0; characterIndex < account.Length; characterIndex++)
        {
            if (account[characterIndex] >= 'A' && account[characterIndex] <= 'Z')
            {
                account[characterIndex] = (char)(account[characterIndex] + ('a' - 'A'));
            }
        }

        byte accountLength = (byte)account.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteBool(Data.NewAccount) ||
            !WriteByte(accountLength) ||
            !WriteChars(account, accountLength))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        Data = new LoginRequest();

        byte accountLength = 0;
        if (!ReadBool(ref Data.NewAccount) ||
            !ReadByte(ref accountLength) ||
            !ReadChars(ref Data.Account, accountLength))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
