namespace Liberty.Game.Network;

public class ServerSetMissionObjectiveStatePacket : Packet
{
    public uint Mission = 0;
    public uint Index = 0;
    public ushort State = 0;

    public ServerSetMissionObjectiveStatePacket()
    {
        SetType(ServerPacketType.SetMissionObjectiveState);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Mission) ||
            !WriteUInt32(Index) ||
            !WriteUInt16(State))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Mission) ||
            !ReadUInt32(ref Index) ||
            !ReadUInt16(ref State))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
