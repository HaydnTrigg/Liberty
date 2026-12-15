using Liberty.Game.Server.Space;

namespace Liberty.Game.Network;

public class ClientRequestCancelPacket : Packet
{
    public ShipRequest RequestType = ShipRequest.Dock;
    public ObjectId Ship = ObjectId.None;
    public ObjectId Target = ObjectId.None;

    public ClientRequestCancelPacket()
    {
        SetType(PacketType.RequestCancel);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)RequestType) ||
            !WriteId(Ship) ||
            !WriteId(Target) ||
            !WriteByte(0))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte requestType = 0;
        byte unused = 0;
        if (!ReadByte(ref requestType) ||
            !ReadId(ref Ship) ||
            !ReadId(ref Target) ||
            !ReadByte(ref unused))
        {
            return Cursor.Error;
        }
        RequestType = (ShipRequest)requestType;
        return EndRead(ref read);
    }
}
