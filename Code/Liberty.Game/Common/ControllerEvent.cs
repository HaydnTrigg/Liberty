namespace Liberty.Game.Common;

public class ControllerEvent : StateMachineEvent
{
    public int Event;
    public object? Data;

    public ControllerEvent(int @event, object? data) : base(StateMachineEventType.User)
    {
        this.Event = @event;
        this.Data = data;
    }
}
