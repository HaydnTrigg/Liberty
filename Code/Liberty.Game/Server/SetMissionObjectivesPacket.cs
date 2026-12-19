using Liberty.Game.Content;

namespace Liberty.Game.Server;

public class SetMissionObjectivesPacket() : Packet(PacketType.SetMissionObjectives)
{
    public uint MissionId;
    public MissionObjectiveText[] Objectives = [];
    public uint ObjectiveCount;
    public FormattedText Title = new();
    public FormattedText Text = new();
    public MissionKind MissionType;

    protected override void Transfer()
    {
        Transfer(ref MissionId);
        Transfer(ref ObjectiveCount);
        TransferEnum(ref MissionType);
        Transfer(Title);
        Transfer(Text);
        if (Reading)
        {
            if (!CanRead(ObjectiveCount))
            {
                return;
            }
            Objectives = Arrays.New<MissionObjectiveText>((int)ObjectiveCount);
        }
        for (uint objectiveIndex = 0; objectiveIndex < ObjectiveCount; objectiveIndex++)
        {
            MissionObjectiveText objective = Objectives[objectiveIndex];
            byte state = (byte)objective.State.ToNumber();
            Transfer(ref state);
            Transfer(objective.Text);
            if (Reading)
            {
                objective.State = ObjectiveState.FromNumber(state);
            }
        }
    }
}
