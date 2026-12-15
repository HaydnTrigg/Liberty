using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ClientRequestInvincibilityPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public InvincibilityReason Reason = InvincibilityReason.None;
    public bool Enable = false;

    public ClientRequestInvincibilityPacket()
    {
        SetType(PacketType.RequestInvincibility);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteByte((byte)Reason) ||
            !WriteBool(Enable))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte reason = 0;
        if (!ReadId(ref Ship) ||
            !ReadByte(ref reason) ||
            !ReadBool(ref Enable))
        {
            return Cursor.Error;
        }
        Reason = (InvincibilityReason)reason;
        return EndRead(ref read);
    }
}
