using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ServerLoginResponsePacket : Packet
{
    public LoginResponseCode Response = LoginResponseCode.Banned;

    public ServerLoginResponsePacket()
    {
        SetType(PacketType.LoginResponse);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)Response))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte response = 0;
        if (!ReadByte(ref response))
        {
            return Cursor.Error;
        }
        Response = (LoginResponseCode)response;
        return EndRead(ref read);
    }
}
