namespace Liberty.Game.Server;

public class ServerMissionObjectives : SetMissionObjectivesPacket
{
    public ServerMissionObjectives()
    {
        MissionId = 0;
        ObjectiveCount = 0;
    }
}
