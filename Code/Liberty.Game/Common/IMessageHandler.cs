namespace Liberty.Game.Common;

public interface IMessageHandler
{
    MessageHandlerState MessageHandlerState { get; }

    ref MessageRouter? Router => ref MessageHandlerState._router;

    void ReceiveMessage(StateMachineMessage? message);

    uint GetId();

    static uint GetId(IMessageHandler self)
    {
        return self.MessageHandlerState._id;
    }

    static void Construct(IMessageHandler self, MessageRouter? router)
    {
        self.Router = router;
        self.MessageHandlerState._id = router!.RegisterHandler(self);
    }

    static void Destruct(IMessageHandler self)
    {
        self.Router!.UnregisterHandler(self);
    }

    static void SendImmediateMessage(IMessageHandler self, StateMachineMessage? message, uint receiver)
    {
        self.Router!.SendMessage(message, 0.0f, receiver, self.GetId(), -1);
    }

    static void SendDelayedMessage(IMessageHandler self, StateMachineMessage? message, float delay, uint receiver)
    {
        self.Router!.SendMessage(message, delay, receiver, self.GetId(), -1);
    }

    static void SendDelayedMessageToMe(IMessageHandler self, StateMachineMessage? message, float delay, int state)
    {
        self.Router!.SendMessage(message, delay, self.GetId(), self.GetId(), state);
    }
}
