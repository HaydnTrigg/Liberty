namespace Liberty.Game.Network;

public class ServerGameflowUpdateMissionComputerPacket : Packet
{
    public MissionVendorProperties Mission = new();

    public ServerGameflowUpdateMissionComputerPacket()
    {
        SetType(ServerPacketType.GameflowUpdateMissionComputer);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }

        int sizeAt = Cursor.Position;
        if (!WriteUInt32(0) ||
            !WriteUInt32(Mission.Id) ||
            !WriteUInt32(Mission.Base) ||
            !WriteUInt32(Mission.OfferId) ||
            !WriteUInt32(Mission.ResponseType) ||
            !WriteInt32(Mission.MissionType) ||
            !WriteFormattedText(Mission.Destination) ||
            !WriteFormattedText(Mission.Title) ||
            !WriteFormattedText(Mission.Text) ||
            !WriteUInt32(Mission.Reward))
        {
            return PacketResult.WriteFailed;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return Cursor.Error;
        }

        uint end = Cursor.Size + size;
        if (!ReadUInt32(ref Mission.Id) ||
            !ReadUInt32(ref Mission.Base) ||
            !ReadUInt32(ref Mission.OfferId) ||
            !ReadUInt32(ref Mission.ResponseType) ||
            !ReadInt32(ref Mission.MissionType) ||
            !ReadFormattedText(Mission.Destination) ||
            !ReadFormattedText(Mission.Title) ||
            !ReadFormattedText(Mission.Text) ||
            !ReadUInt32(ref Mission.Reward))
        {
            return Cursor.Error;
        }
        if (Cursor.Size != end)
        {
            return PacketResult.InvalidArgument;
        }
        return EndRead(ref read);
    }
}
