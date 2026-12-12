namespace Liberty.Game.Network;

public class ServerFormationUpdatePacket : Packet
{
    public uint Ship = 0;
    public PacketVector Offset;

    public ServerFormationUpdatePacket()
    {
        SetType(ServerPacketType.FormationUpdate);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteVector(Offset))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadVector(ref Offset))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
