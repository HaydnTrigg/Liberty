namespace Liberty.Game.Network;

public class ServerRequestCreateShipResponsePacket : Packet
{
    public bool Response = false;
    public ObjectId Ship = ObjectId.None;

    public ServerRequestCreateShipResponsePacket()
    {
        SetType(PacketType.RequestCreateShipResponse);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteBool(Response) ||
            !WriteId(Ship))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadBool(ref Response) ||
            !ReadId(ref Ship))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
