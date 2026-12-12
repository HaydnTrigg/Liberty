namespace Liberty.Game.Network;

public class ServerSystemSwitchInPacket : Packet
{
    public uint Ship = 0;
    public uint GateType = 0;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();

    public ServerSystemSwitchInPacket()
    {
        SetType(ServerPacketType.SystemSwitchIn);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteUInt32(GateType) ||
            !WriteVector(Position) ||
            !WriteQuaternion(Orientation))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadUInt32(ref GateType) ||
            !ReadVector(ref Position) ||
            !ReadQuaternion(ref Orientation))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
