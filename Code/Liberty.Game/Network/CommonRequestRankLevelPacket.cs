namespace Liberty.Game.Network;

public class CommonRequestRankLevelPacket : Packet
{
    public int Level = 0;

    public CommonRequestRankLevelPacket()
    {
        SetType(PacketType.RequestRankLevel);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int)) ||
            !WriteInt32(Level))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size))
        {
            return Cursor.Error;
        }
        if (size != sizeof(int))
        {
            return PacketResult.InvalidArgument;
        }
        if (!ReadInt32(ref Level))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
