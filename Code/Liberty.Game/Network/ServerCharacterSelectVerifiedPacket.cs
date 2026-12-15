namespace Liberty.Game.Network;

public class ServerCharacterSelectVerifiedPacket : Packet
{
    public uint Reputation = 0;
    public bool Accepted = false;

    public ServerCharacterSelectVerifiedPacket()
    {
        SetType(PacketType.CharacterSelectVerified);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Reputation) ||
            !WriteBool(Accepted))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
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
