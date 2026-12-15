namespace Liberty.Game.Network;

public class ServerLaunchPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ObjectId DockObject = ObjectId.None;
    public uint DockIndex = 0;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();

    public ServerLaunchPacket()
    {
        SetType(PacketType.Launch);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteId(DockObject) ||
            !WriteUInt32(DockIndex) ||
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
        if (!ReadId(ref Ship) ||
            !ReadId(ref DockObject) ||
            !ReadUInt32(ref DockIndex) ||
            !ReadVector(ref Position) ||
            !ReadQuaternion(ref Orientation))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
