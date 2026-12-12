namespace Liberty.Game.Network;

public class ServerCharacterSelectVerifiedPacket : Packet
{
    public uint Reputation = 0;
    public bool Accepted = false;

    public ServerCharacterSelectVerifiedPacket()
    {
        SetType(ServerPacketType.CharacterSelectVerified);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Reputation) ||
            !WriteBool(Accepted))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Reputation) ||
            !ReadBool(ref Accepted))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
