namespace Liberty.Game.Network;

public class ClientMineAsteroidPacket : Packet
{
    public SystemId SystemId = SystemId.None;
    public PacketVector Position;
    public ArchetypeId CrateId = ArchetypeId.None;
    public ArchetypeId LootId = ArchetypeId.None;
    public uint Count = 0;

    public ClientMineAsteroidPacket()
    {
        SetType(PacketType.MineAsteroid);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(SystemId) ||
            !WriteVector(Position) ||
            !WriteId(CrateId) ||
            !WriteId(LootId) ||
            !WriteUInt32(Count))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref SystemId) ||
            !ReadVector(ref Position) ||
            !ReadId(ref CrateId) ||
            !ReadId(ref LootId) ||
            !ReadUInt32(ref Count))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
