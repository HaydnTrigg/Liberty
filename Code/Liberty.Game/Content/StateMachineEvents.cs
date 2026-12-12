namespace Liberty.Game.Content;

public static class StateMachineEvents
{
    public static bool IsEnterEvent(StateMachineEvent? @event)
    {
        return @event!.IsMachineEvent() && @event.GetEventType() == StateMachineEventType.Enter;
    }

    public static bool IsExitEvent(StateMachineEvent? @event)
    {
        return @event!.IsMachineEvent() && @event.GetEventType() == StateMachineEventType.Exit;
    }

    public static StateMachineMessage? GetStateMessage(StateMachineEvent? @event, int state)
    {
        if (@event!.GetEventType() != StateMachineEventType.Message)
        {
            return null;
        }
        StateMachineMessage? message = ((MessageEvent)@event).Message;
        int deliveryState = message!.GetDeliveryState();
        return deliveryState == IStateMachine.AnyState || deliveryState == state ? message : null;
    }

    public static StateMachineMessage? GetStateMessage(StateMachineEvent? @event, int state, uint type)
    {
        StateMachineMessage? message = GetStateMessage(@event, state);
        return message != null && message.GetMessageType() == type ? message : null;
    }

    public static object? GetControllerData(StateMachineEvent? @event, int message)
    {
        if (@event!.GetEventType() != StateMachineEventType.User)
        {
            return null;
        }
        ControllerEvent controller = (ControllerEvent)@event;
        return controller.Event == message ? controller.Data : null;
    }
}
