namespace Liberty.Game.Network;

public class ClientMissionResponsePacket : Packet
{
    public uint Id = 0;
    public OfferResponseType Kind = OfferResponseType.None;
    public bool Accepted = false;

    public ClientMissionResponsePacket()
    {
        SetType(PacketType.MissionResponse);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Id) ||
            !WriteUInt32((uint)Kind) ||
            !WriteBool(Accepted))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Id) ||
            !ReadEnum(ref Kind) ||
            !ReadBool(ref Accepted))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
