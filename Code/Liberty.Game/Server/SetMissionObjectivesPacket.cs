namespace Liberty.Game.Server;

public class SetMissionObjectivesPacket
{
    public uint MissionId;
    public MissionObjectiveText[]? Objectives;
    public uint ObjectiveCount;
    public FormattedText Title = new();
    public FormattedText Text = new();
    public byte MissionType;
}
