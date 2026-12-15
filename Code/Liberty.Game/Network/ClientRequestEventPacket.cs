using Liberty.Game.Server.Space;

namespace Liberty.Game.Network;

public class ClientRequestEventPacket : Packet
{
    public ShipRequest RequestType = ShipRequest.Dock;
    public ObjectId Ship = ObjectId.None;
    public ObjectId Target = ObjectId.None;
    public ObjectId NextRing = ObjectId.None;
    public bool NoTimeout = false;

    public ClientRequestEventPacket()
    {
        SetType(PacketType.RequestEvent);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)RequestType) ||
            !WriteId(Ship) ||
            !WriteId(Target) ||
            !WriteId(NextRing) ||
            !WriteBool(NoTimeout))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte requestType = 0;
        if (!ReadByte(ref requestType) ||
            !ReadId(ref Ship) ||
            !ReadId(ref Target) ||
            !ReadId(ref NextRing) ||
            !ReadBool(ref NoTimeout))
        {
            return Cursor.Error;
        }
        RequestType = (ShipRequest)requestType;
        return EndRead(ref read);
    }
}
