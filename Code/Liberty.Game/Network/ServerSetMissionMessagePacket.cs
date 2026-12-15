using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ServerSetMissionMessagePacket : Packet
{
    public FormattedText Text = new();
    public MissionMessageType Kind = MissionMessageType.Failed;

    public ServerSetMissionMessagePacket()
    {
        SetType(PacketType.SetMissionMessage);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32((uint)Kind) ||
            !WriteFormattedText(Text))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint kind = 0;
        if (!ReadUInt32(ref kind) ||
            !ReadFormattedText(Text))
        {
            return Cursor.Error;
        }
        Kind = (MissionMessageType)kind;
        return EndRead(ref read);
    }
}
