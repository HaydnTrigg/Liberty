using Liberty.Game.Content;

namespace Liberty.Game.Server;

public class SetMissionObjectivesPacket
{
    public uint MissionId;
    public MissionObjectiveText[] Objectives = [];
    public uint ObjectiveCount;
    public FormattedText Title = new();
    public FormattedText Text = new();
    public MissionKind MissionType;
}
