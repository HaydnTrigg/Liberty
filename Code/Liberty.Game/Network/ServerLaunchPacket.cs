namespace Liberty.Game.Network;

public class ServerLaunchPacket : Packet
{
    public uint Ship = 0;
    public uint DockObject = 0;
    public uint DockIndex = 0;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();

    public ServerLaunchPacket()
    {
        SetType(ServerPacketType.Launch);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteUInt32(DockObject) ||
            !WriteUInt32(DockIndex) ||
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
            !ReadUInt32(ref DockObject) ||
            !ReadUInt32(ref DockIndex) ||
            !ReadVector(ref Position) ||
            !ReadQuaternion(ref Orientation))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
