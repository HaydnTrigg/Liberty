namespace Liberty.Game.Common;

public class ControllerEvent : StateMachineEvent
{
    public ControllerMessage Message;

    public ControllerEvent(ControllerMessage message) : base(StateMachineEventType.User)
    {
        this.Message = message;
    }
}
