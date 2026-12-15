namespace Liberty.Game.Server;

public class SetMissionObjectiveStatePacket
{
    public uint MissionId;
    public byte Objective;
    public ObjectiveState State;
}
