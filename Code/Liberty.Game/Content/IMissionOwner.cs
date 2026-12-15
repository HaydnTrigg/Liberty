namespace Liberty.Game.Content;

public interface IMissionOwner
{
    void MissionEvent(MissionOwnerEvent @event, StoryState state, uint mission);
}
