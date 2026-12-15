namespace Liberty.Game.Network;

public class ServerExplodeAsteroidMinePacket : Packet
{
    public ObjectId Asteroid = ObjectId.None;
    public PacketVector Position;

    public ServerExplodeAsteroidMinePacket()
    {
        SetType(PacketType.ExplodeAsteroidMine);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Asteroid) ||
            !WriteVector(Position))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Asteroid) ||
            !ReadVector(ref Position))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
