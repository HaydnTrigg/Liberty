namespace Liberty.Game.Content;

public static class StateMachineEvents
{
    public static bool IsEnterEvent(StateMachineEvent @event)
    {
        return @event.IsMachineEvent() && @event.GetEventType() == StateMachineEventType.Enter;
    }

    public static bool IsExitEvent(StateMachineEvent @event)
    {
        return @event.IsMachineEvent() && @event.GetEventType() == StateMachineEventType.Exit;
    }

    public static T? GetStateMessage<T>(StateMachineEvent @event, int state) where T : StateMachineMessage
    {
        if (@event is not MessageEvent { Message: T message })
        {
            return null;
        }
        int deliveryState = message.GetDeliveryState();
        return deliveryState == IStateMachine.AnyState || deliveryState == state ? message : null;
    }

    public static T? GetControllerMessage<T>(StateMachineEvent @event) where T : ControllerMessage
    {
        return @event.GetEventType() == StateMachineEventType.User ? ((ControllerEvent)@event).Message as T : null;
    }
}
