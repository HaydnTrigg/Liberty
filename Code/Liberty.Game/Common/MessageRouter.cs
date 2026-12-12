namespace Liberty.Game.Common;

public abstract class MessageRouter
{
    public abstract void SendMessage(StateMachineMessage? message, float delay, uint receiver, uint sender, int state);

    public abstract uint RegisterHandler(IMessageHandler? handler);

    public abstract void UnregisterHandler(IMessageHandler? handler);

    public abstract IMessageHandler? FindHandler(uint id);
}
