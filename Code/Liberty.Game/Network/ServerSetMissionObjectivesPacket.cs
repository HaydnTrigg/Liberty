using System.Collections.Generic;
using Liberty.Game.Content;
using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ServerSetMissionObjectivesPacket : Packet
{
    public class Objective
    {
        public ObjectiveState State;
        public FormattedText Text = new();
    }

    public uint Mission = 0;
    public MissionKind MissionType = MissionKind.KillShips;
    public FormattedText Title = new();
    public FormattedText Text = new();
    public List<ServerSetMissionObjectivesPacket.Objective> Objectives = new();

    public ServerSetMissionObjectivesPacket()
    {
        SetType(PacketType.SetMissionObjectives);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Mission) ||
            !WriteUInt32((uint)Objectives.Count) ||
            !WriteUInt32((uint)MissionType) ||
            !WriteFormattedText(Title) ||
            !WriteFormattedText(Text))
        {
            return PacketResult.WriteFailed;
        }

        foreach (ServerSetMissionObjectivesPacket.Objective objective in Objectives)
        {
            if (!WriteByte((byte)objective.State.ToNumber()) ||
                !WriteFormattedText(objective.Text))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint count = 0;
        uint missionType = 0;
        if (!ReadUInt32(ref Mission) ||
            !ReadUInt32(ref count) ||
            !ReadUInt32(ref missionType) ||
            !ReadFormattedText(Title) ||
            !ReadFormattedText(Text))
        {
            return Cursor.Error;
        }
        MissionType = (MissionKind)missionType;
        for (uint objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            ServerSetMissionObjectivesPacket.Objective objective = new ServerSetMissionObjectivesPacket.Objective();
            byte state = 0;
            if (!ReadByte(ref state) ||
                !ReadFormattedText(objective.Text))
            {
                return Cursor.Error;
            }
            objective.State = ObjectiveState.FromNumber(state);
            Objectives.Add(objective);
        }
        return EndRead(ref read);
    }
}
