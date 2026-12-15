using Liberty.Game.Content;

namespace Liberty.Game.Network;

public class ServerGameflowUpdateMissionComputerPacket : Packet
{
    public MissionVendorProperties Mission = new();

    public ServerGameflowUpdateMissionComputerPacket()
    {
        SetType(PacketType.GameflowUpdateMissionComputer);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }

        int sizeAt = Cursor.Position;
        if (!WriteUInt32(0) ||
            !WriteUInt32(Mission.Id) ||
            !WriteId(Mission.Base) ||
            !WriteUInt32(Mission.OfferId) ||
            !WriteUInt32((uint)Mission.ResponseType) ||
            !WriteUInt32((uint)Mission.MissionType + 1) ||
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

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return Cursor.Error;
        }

        uint end = Cursor.Size + size;
        uint kindPlusOne = 0;
        if (!ReadUInt32(ref Mission.Id) ||
            !ReadId(ref Mission.Base) ||
            !ReadUInt32(ref Mission.OfferId) ||
            !ReadEnum(ref Mission.ResponseType) ||
            !ReadUInt32(ref kindPlusOne) ||
            !ReadFormattedText(Mission.Destination) ||
            !ReadFormattedText(Mission.Title) ||
            !ReadFormattedText(Mission.Text) ||
            !ReadUInt32(ref Mission.Reward))
        {
            return Cursor.Error;
        }
        Mission.MissionType = (MissionKind)(kindPlusOne - 1);
        if (Cursor.Size != end)
        {
            return PacketResult.InvalidArgument;
        }
        return EndRead(ref read);
    }
}
