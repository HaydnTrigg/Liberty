namespace Liberty.Game.Common;

public class StateMachineEvent
{
    public virtual StateMachineEventType GetEventType()
    {
        return EventType;
    }

    public StateMachineEventType EventType;

    public StateMachineEvent(StateMachineEventType type)
    {
        EventType = type;
    }

    public bool IsMachineEvent()
    {
        return GetEventType() < StateMachineEventType.User;
    }
}
