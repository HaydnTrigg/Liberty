namespace Liberty.Game.Network;

public class ClientMineAsteroidPacket : Packet
{
    public uint SystemId = 0;
    public PacketVector Position;
    public uint CrateId = 0;
    public uint LootId = 0;
    public uint Count = 0;

    public ClientMineAsteroidPacket()
    {
        SetType(ClientPacketType.MineAsteroid);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(SystemId) ||
            !WriteVector(Position) ||
            !WriteUInt32(CrateId) ||
            !WriteUInt32(LootId) ||
            !WriteUInt32(Count))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref SystemId) ||
            !ReadVector(ref Position) ||
            !ReadUInt32(ref CrateId) ||
            !ReadUInt32(ref LootId) ||
            !ReadUInt32(ref Count))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
