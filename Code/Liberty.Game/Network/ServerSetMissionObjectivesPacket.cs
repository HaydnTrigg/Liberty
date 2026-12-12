using System.Collections.Generic;

namespace Liberty.Game.Network;

public class ServerSetMissionObjectivesPacket : Packet
{
    public class Objective
    {
        public byte State = 0;
        public FormattedText Text = new();
    }

    public uint Mission = 0;
    public uint MissionType = 0;
    public FormattedText Title = new();
    public FormattedText Text = new();
    public List<ServerSetMissionObjectivesPacket.Objective?> Objectives = new();

    public ServerSetMissionObjectivesPacket()
    {
        SetType(ServerPacketType.SetMissionObjectives);
    }

    public void AddObjective(ServerSetMissionObjectivesPacket.Objective? objective)
    {
        if (objective != null)
        {
            Objectives.Add(objective);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Mission) ||
            !WriteUInt32((uint)Objectives.Count) ||
            !WriteUInt32(MissionType) ||
            !WriteFormattedText(Title) ||
            !WriteFormattedText(Text))
        {
            return PacketResult.WriteFailed;
        }

        foreach (ServerSetMissionObjectivesPacket.Objective? objective in Objectives)
        {
            if (!WriteByte(objective!.State) ||
                !WriteFormattedText(objective.Text))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint count = 0;
        if (!ReadUInt32(ref Mission) ||
            !ReadUInt32(ref count) ||
            !ReadUInt32(ref MissionType) ||
            !ReadFormattedText(Title) ||
            !ReadFormattedText(Text))
        {
            return Cursor.Error;
        }
        for (uint objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            ServerSetMissionObjectivesPacket.Objective objective = new ServerSetMissionObjectivesPacket.Objective();
            if (!ReadByte(ref objective.State) ||
                !ReadFormattedText(objective.Text))
            {
                return Cursor.Error;
            }
            Objectives.Add(objective);
        }
        return EndRead(ref read);
    }
}
