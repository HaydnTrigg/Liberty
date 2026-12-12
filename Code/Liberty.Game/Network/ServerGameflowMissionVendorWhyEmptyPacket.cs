namespace Liberty.Game.Network;

public class ServerGameflowMissionVendorWhyEmptyPacket : Packet
{
    public byte Reason = 0;

    public ServerGameflowMissionVendorWhyEmptyPacket()
    {
        SetType(ServerPacketType.GameflowMissionVendorWhyEmpty);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte(Reason))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadByte(ref Reason))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
