using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ServerGameflowMissionVendorWhyEmptyPacket : Packet
{
    public MissionVendorEmptyReason Reason = MissionVendorEmptyReason.HasOffers;

    public ServerGameflowMissionVendorWhyEmptyPacket()
    {
        SetType(PacketType.GameflowMissionVendorWhyEmpty);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)Reason))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte reason = 0;
        if (!ReadByte(ref reason))
        {
            return Cursor.Error;
        }
        Reason = (MissionVendorEmptyReason)reason;
        return EndRead(ref read);
    }
}
