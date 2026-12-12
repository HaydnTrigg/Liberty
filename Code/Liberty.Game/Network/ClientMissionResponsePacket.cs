namespace Liberty.Game.Network;

public class ClientMissionResponsePacket : Packet
{
    public uint Id = 0;
    public uint Kind = 0;
    public bool Accepted = false;

    public ClientMissionResponsePacket()
    {
        SetType(ClientPacketType.MissionResponse);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Id) ||
            !WriteUInt32(Kind) ||
            !WriteBool(Accepted))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Id) ||
            !ReadUInt32(ref Kind) ||
            !ReadBool(ref Accepted))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
