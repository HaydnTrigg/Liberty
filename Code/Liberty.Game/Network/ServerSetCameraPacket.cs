namespace Liberty.Game.Network;

public class ServerSetCameraPacket : Packet
{
    public PacketVector Position;
    public PacketQuaternion Orientation = new();

    public ServerSetCameraPacket()
    {
        SetType(ServerPacketType.SetCamera);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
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
        if (!ReadVector(ref Position) ||
            !ReadQuaternion(ref Orientation))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
