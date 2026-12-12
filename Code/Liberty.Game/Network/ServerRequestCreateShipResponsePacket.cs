namespace Liberty.Game.Network;

public class ServerRequestCreateShipResponsePacket : Packet
{
    public bool Response = false;
    public uint Ship = 0;

    public ServerRequestCreateShipResponsePacket()
    {
        SetType(ServerPacketType.RequestCreateShipResponse);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteBool(Response) ||
            !WriteUInt32(Ship))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadBool(ref Response) ||
            !ReadUInt32(ref Ship))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
