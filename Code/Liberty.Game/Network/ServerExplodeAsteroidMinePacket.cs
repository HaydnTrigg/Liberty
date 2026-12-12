namespace Liberty.Game.Network;

public class ServerExplodeAsteroidMinePacket : Packet
{
    public uint Asteroid = 0;
    public PacketVector Position;

    public ServerExplodeAsteroidMinePacket()
    {
        SetType(ServerPacketType.ExplodeAsteroidMine);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Asteroid) ||
            !WriteVector(Position))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Asteroid) ||
            !ReadVector(ref Position))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
