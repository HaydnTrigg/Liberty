using Liberty.Game.Common;

namespace Liberty.Game.Network;

public class ServerSystemSwitchInPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ObjectType GateType = ObjectType.None;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();

    public ServerSystemSwitchInPacket()
    {
        SetType(PacketType.SystemSwitchIn);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteUInt32((uint)GateType) ||
            !WriteVector(Position) ||
            !WriteQuaternion(Orientation))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint gateType = 0;
        if (!ReadId(ref Ship) ||
            !ReadUInt32(ref gateType) ||
            !ReadVector(ref Position) ||
            !ReadQuaternion(ref Orientation))
        {
            return Cursor.Error;
        }
        GateType = (ObjectType)gateType;
        return EndRead(ref read);
    }
}
