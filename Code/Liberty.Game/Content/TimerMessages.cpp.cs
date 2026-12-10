
namespace Liberty.Game.Content;
using static Liberty.Game.Content.TimerMessages_cpp;

public partial class TimerMessageRouter
{
    public TimerMessageRouter()
    {
        timer_id = NextTimerId();
        last_handler = 0;
        g_message_router = this;
    }

    protected virtual void Destruct()
    {
        foreach (StateMachineMessage? message in messages)
        {
            message?.Delete();
        }
        g_message_router = null;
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
                message.set_delivered(true);
                handler.receive_message(message);
            }
            return;
        }

        float time = (float)(Globals.GetGameTime() + delay);
        StdList<StateMachineMessage?>.Iterator where = messages.begin();
        while (where != messages.end() && where.Value!.get_delivery_time() <= time)
        {
            ++where;
        }

        StateMachineMessage? copy = message!.clone();
        copy!.set_delivery_options(time, sender, receiver, state);
        messages.insert(where, copy);

        Pub.SetTimer(g_space_support_id, new Pub.Controller.TimerExpired(timer_id), delay);
    }

    public virtual void timer_expired(Pub.Controller.TimerExpired timer)
    {
        if (timer.id != timer_id)
        {
            return;
        }

        StdList<StateMachineMessage?>.Iterator it = messages.begin();
        StateMachineMessage? message = it.Value;
        MessageHandler? handler = find_handler(message!.get_receiver());
        if (handler != null)
        {
            message.set_delivered(true);
            handler.receive_message(message);
        }

        message.Delete();
        messages.erase(it);
    }

    public override uint register_handler(MessageHandler? handler)
    {
        handlers.push_back(handler);
        return ++last_handler;
    }

    public override void unregister_handler(MessageHandler? handler)
    {
        StdList<MessageHandler?>.Iterator it = Std.find(handlers.begin(), handlers.end(), handler);
        if (it != handlers.end())
        {
            handlers.erase(it);
        }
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

internal static partial class TimerMessages_cpp
{
}
