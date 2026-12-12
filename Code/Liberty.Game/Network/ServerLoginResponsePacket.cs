namespace Liberty.Game.Network;

public class ServerLoginResponsePacket : Packet
{
    public byte Response = 0;

    public ServerLoginResponsePacket()
    {
        SetType(ServerPacketType.LoginResponse);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte(Response))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadByte(ref Response))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
