namespace Liberty.Game.Network;

public class ClientRequestInvincibilityPacket : Packet
{
    public uint Ship = 0;
    public byte Reason = 0;
    public bool Enable = false;

    public ClientRequestInvincibilityPacket()
    {
        SetType(ClientPacketType.RequestInvincibility);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteByte(Reason) ||
            !WriteBool(Enable))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadByte(ref Reason) ||
            !ReadBool(ref Enable))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
