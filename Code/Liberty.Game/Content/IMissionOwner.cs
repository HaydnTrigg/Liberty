namespace Liberty.Game.Content;

public interface IMissionOwner
{
    void MissionEvent(int @event, int state, uint mission);
}
