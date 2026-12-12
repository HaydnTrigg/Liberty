using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public class VisitedNpc : IdPair
{
    public VisitedNpc(uint @base, uint npc, int count = 666, int state = MissionRunning)
    {
        this.MeetingCount = count;
        this.MissionState = state;
        First = @base;
        Second = npc;
    }

    public int MeetingCount;
    public int MissionState;

    public const int MissionRunning = 1;
    public const int MissionSucceeded = 2;
    public const int MissionFailed = 3;
    public const int MissionAborted = 4;
}
