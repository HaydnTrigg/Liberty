namespace Liberty.Game.Common;

public class MessageEvent : StateMachineEvent
{
    public StateMachineMessage? Message;

    public MessageEvent(StateMachineMessage? message) : base(StateMachineEventType.Message)
    {
        this.Message = message;
    }
}
