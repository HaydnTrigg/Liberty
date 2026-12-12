namespace Liberty.Game.Common;

public interface IStateMachineMessageHandler : IStateMachine, IMessageHandler
{
    static void Construct(IStateMachineMessageHandler self, MessageRouter? router)
    {
        IStateMachine.Construct(self);
        IMessageHandler.Construct(self, router);
    }

    static void Destruct(IStateMachineMessageHandler self)
    {
        IMessageHandler.Destruct(self);
    }

    static void ReceiveMessage(IStateMachineMessageHandler self, StateMachineMessage? message)
    {
        MessageEvent @event = new(message);
        self.Process(@event);
    }

    static void SendDelayedMessageToMe(IStateMachineMessageHandler self, StateMachineMessage? message, float delay,
        SmMessageScope scope, int state)
    {
        if (scope == SmMessageScope.CurrentState)
        {
            IMessageHandler.SendDelayedMessageToMe(self, message, delay, self.GetState());
        }
        else if (scope == SmMessageScope.AnyState)
        {
            IMessageHandler.SendDelayedMessageToMe(self, message, delay, IStateMachine.AnyState);
        }
        else if (scope == SmMessageScope.GivenState)
        {
            IMessageHandler.SendDelayedMessageToMe(self, message, delay, state);
        }
    }
}
