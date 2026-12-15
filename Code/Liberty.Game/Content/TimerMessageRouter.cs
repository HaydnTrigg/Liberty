using System.Collections.Generic;

namespace Liberty.Game.Content;

public class TimerMessageRouter : MessageRouter
{
    public LinkedList<StateMachineMessage> Messages = new();
    public uint TimerId;
    public uint LastHandlerId;
    public List<IMessageHandler> Handlers = new();

    public TimerMessageRouter()
    {
        TimerId = ContentModule.NextTimerId();
        LastHandlerId = 0;
        ContentModule.Current._messageRouter = this;
    }

    protected virtual void Destruct()
    {
        foreach (StateMachineMessage message in Messages)
        {
            message.Delete();
        }
        ContentModule.Current._messageRouter = null;
    }

    public void Delete() => Destruct();

    public override void SendMessage(StateMachineMessage message, float delay, uint receiver, uint sender, int state)
    {
        if (delay <= 0.0f)
        {
            message.SetDeliveryOptions(0.0f, sender, receiver, state);

            IMessageHandler? handler = FindHandler(message.GetReceiver());
            if (handler != null)
            {
                handler.ReceiveMessage(message);
            }
            return;
        }

        float time = (float)(GameSupport.GetGameTime() + delay);
        LinkedListNode<StateMachineMessage>? firstDueLater = Messages.First;
        while (firstDueLater != null && firstDueLater.Value.GetDeliveryTime() <= time)
        {
            firstDueLater = firstDueLater.Next;
        }

        StateMachineMessage copy = message.CloneMessage();
        copy.SetDeliveryOptions(time, sender, receiver, state);
        if (firstDueLater != null)
        {
            Messages.AddBefore(firstDueLater, copy);
        }
        else
        {
            Messages.AddLast(copy);
        }

        GameApi.SetTimer(ContentModule.Current._spaceSupportId, new TimerExpiredMessage { Id = TimerId }, delay);
    }

    public virtual void TimerExpired(TimerExpiredMessage timer)
    {
        if (timer.Id != TimerId)
        {
            return;
        }

        LinkedListNode<StateMachineMessage> node = Messages.First ?? throw new System.InvalidOperationException("No message waits.");
        StateMachineMessage message = node.Value;
        IMessageHandler? handler = FindHandler(message.GetReceiver());
        if (handler != null)
        {
            handler.ReceiveMessage(message);
        }

        message.Delete();
        Messages.Remove(node);
    }

    public override uint RegisterHandler(IMessageHandler handler)
    {
        Handlers.Add(handler);
        return ++LastHandlerId;
    }

    public override void UnregisterHandler(IMessageHandler handler)
    {
        Handlers.Remove(handler);
    }

    public override IMessageHandler? FindHandler(uint id)
    {
        foreach (IMessageHandler handler in Handlers)
        {
            if (handler.GetId() == id)
            {
                return handler;
            }
        }
        return null;
    }
}
