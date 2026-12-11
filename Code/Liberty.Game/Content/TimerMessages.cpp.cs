
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class TimerMessageRouter
{
    public TimerMessageRouter()
    {
        timer_id = NextTimerId();
        last_handler = 0;
        ContentModule.Current.g_message_router = this;
    }

    protected virtual void Destruct()
    {
        foreach (StateMachineMessage? message in messages)
        {
            message?.Delete();
        }
        ContentModule.Current.g_message_router = null;
    }

    public void Delete() => Destruct();

    public override void send_message(StateMachineMessage? message, float delay, uint receiver, uint sender, int state)
    {
        if (delay <= 0.0f)
        {
            message!.set_delivery_options(0.0f, sender, receiver, state);

            MessageHandler? handler = find_handler(message.get_receiver());
            if (handler != null)
            {
                handler.receive_message(message);
            }
            return;
        }

        float time = (float)(Globals.GetGameTime() + delay);
        LinkedListNode<StateMachineMessage?>? where = messages.First;
        while (where != null && where.Value!.get_delivery_time() <= time)
        {
            where = where.Next;
        }

        StateMachineMessage? copy = message!.clone();
        copy!.set_delivery_options(time, sender, receiver, state);
        if (where != null)
        {
            messages.AddBefore(where, copy);
        }
        else
        {
            messages.AddLast(copy);
        }

        Pub.SetTimer(ContentModule.Current.g_space_support_id, new Pub.Controller.TimerExpired(timer_id), delay);
    }

    public virtual void timer_expired(Pub.Controller.TimerExpired timer)
    {
        if (timer.id != timer_id)
        {
            return;
        }

        LinkedListNode<StateMachineMessage?> node = messages.First!;
        StateMachineMessage? message = node.Value;
        MessageHandler? handler = find_handler(message!.get_receiver());
        if (handler != null)
        {
            handler.receive_message(message);
        }

        message.Delete();
        messages.Remove(node);
    }

    public override uint register_handler(MessageHandler? handler)
    {
        handlers.Add(handler);
        return ++last_handler;
    }

    public override void unregister_handler(MessageHandler? handler)
    {
        handlers.Remove(handler);
    }

    public override MessageHandler? find_handler(uint id)
    {
        foreach (MessageHandler? handler in handlers)
        {
            if (handler!.get_id() == id)
            {
                return handler;
            }
        }
        return null;
    }
}
