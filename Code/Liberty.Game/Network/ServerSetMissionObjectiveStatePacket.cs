using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ServerSetMissionObjectiveStatePacket : Packet
{
    public uint Mission = 0;
    public uint Index = 0;
    public ObjectiveState State;

    public ServerSetMissionObjectiveStatePacket()
    {
        SetType(PacketType.SetMissionObjectiveState);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Mission) ||
            !WriteUInt32(Index) ||
            !WriteUInt16((ushort)State.ToNumber()))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort state = 0;
        if (!ReadUInt32(ref Mission) ||
            !ReadUInt32(ref Index) ||
            !ReadUInt16(ref state))
        {
            return Cursor.Error;
        }
        State = ObjectiveState.FromNumber(state);
        return EndRead(ref read);
    }
}
