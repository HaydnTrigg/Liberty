using Liberty.Game.Server.Space;

namespace Liberty.Game.Network;

public class ServerRequestReturnedPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ShipRequest RequestType = ShipRequest.Dock;
    public sbyte Response = 0;
    public sbyte Port = 0;

    public ServerRequestReturnedPacket()
    {
        SetType(PacketType.RequestReturned);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteByte((byte)RequestType) ||
            !WriteSByte(Response) ||
            !WriteSByte(Port))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte requestType = 0;
        if (!ReadId(ref Ship) ||
            !ReadByte(ref requestType) ||
            !ReadSByte(ref Response) ||
            !ReadSByte(ref Port))
        {
            return Cursor.Error;
        }
        RequestType = (ShipRequest)requestType;
        return EndRead(ref read);
    }
}
