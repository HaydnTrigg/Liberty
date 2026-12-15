namespace Liberty.Game.Content;

public class VisitedNpc
{
    public VisitedNpc(BaseId @base, uint npc, int count = 666, VisitedMissionState state = VisitedMissionState.Running)
    {
        this.MeetingCount = count;
        this.MissionState = state;
        Base = @base;
        Npc = npc;
    }

    public BaseId Base;
    public uint Npc;

    public int MeetingCount;
    public VisitedMissionState MissionState;
}
