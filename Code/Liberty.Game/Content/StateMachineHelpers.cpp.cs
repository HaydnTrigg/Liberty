
namespace Liberty.Game.Content;
using static Liberty.Game.Content.StateMachineHelpers_cpp;

public partial class TriggerMessage
{
    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class StateTrigger
{
    public StateTrigger(uint id, uint receiver, bool once, float delay)
    {
        StateMachineMessageHandler.Construct(this, g_message_router);
        this.receiver = receiver;
        @object = 0;
        this.once = once;
        this.delay = delay;
        this.id = id;
    }

    public virtual void set_object(uint @object)
    {
        this.@object = @object;
    }

    public virtual bool handle_event(SMEventData? @event, int state)
    {
        switch (state)
        {
            case (int)TriggerState.TRIGGER_START:
                on_start(@event, state);
                break;
            case (int)TriggerState.TRIGGER_WAIT:
                on_wait(@event, state);
                break;
            case (int)TriggerState.TRIGGER_FIRE:
                on_fire(@event, state);
                break;
            case (int)TriggerState.TRIGGER_DELAY:
                on_delay(@event, state);
                break;
            case (int)TriggerState.TRIGGER_DONE:
                on_done(@event, state);
                break;
        }
        return false;
    }

    public virtual bool on_start(SMEventData? @event, int state)
    {
        if (state != (int)TriggerState.TRIGGER_START || !IsEnterEvent(@event))
        {
            return false;
        }
        set_state((int)TriggerState.TRIGGER_WAIT);
        return true;
    }

    public virtual bool on_fire(SMEventData? @event, int state)
    {
        if (state != (int)TriggerState.TRIGGER_FIRE || !IsEnterEvent(@event))
        {
            return false;
        }

        fire();
        if (once)
        {
            set_state((int)TriggerState.TRIGGER_DONE);
        }
        else if (delay > 0.0f)
        {
            set_state((int)TriggerState.TRIGGER_DELAY);
        }
        else
        {
            set_state((int)TriggerState.TRIGGER_WAIT);
        }
        return true;
    }

    public virtual bool on_delay(SMEventData? @event, int state)
    {
        if (state != (int)TriggerState.TRIGGER_DELAY || !IsHeartbeat(@event))
        {
            return false;
        }
        if (delay < GetTimeDifference(Globals.GetGameTime(), fire_time))
        {
            set_state((int)TriggerState.TRIGGER_WAIT);
        }
        return true;
    }

    public virtual bool on_done(SMEventData? @event, int state)
    {
        return false;
    }

    public virtual void fire()
    {
        fire_time = Globals.GetGameTime();

        TriggerMessage message = new(id, fire_time != NO_TIME && once, @object);
        send_delayed_message(message, 0.01f, receiver);
    }
}

public partial class PlayerNearTrigger
{
    public PlayerNearTrigger(uint id, uint receiver, uint system, in Vector position, float radius, StdVector<MPlayer?>? players) : base(id, receiver, true, 1.0f)
    {
        this.position = position;
        radius_sq = radius * radius;
        this.system = system;
        this.players = players;
    }

    public override bool on_wait(SMEventData? @event, int state)
    {
        if (state != (int)TriggerState.TRIGGER_WAIT || !IsHeartbeat(@event))
        {
            return false;
        }

        foreach (MPlayer? player in players!)
        {
            float distance_sq = 0.0f;
            if (GetPlayerDistance(player, system, position, ref distance_sq) && distance_sq <= radius_sq)
            {
                set_object(player!.get_ship_id());
                set_state((int)TriggerState.TRIGGER_FIRE);
                break;
            }
        }
        return true;
    }
}

public partial class TimerTrigger
{
    public TimerTrigger(uint id, uint receiver, float time) : base(id, receiver, true, 1.0f)
    {
        this.time = time;
    }

    public override bool on_wait(SMEventData? @event, int state)
    {
        if (state != (int)TriggerState.TRIGGER_WAIT)
        {
            return false;
        }

        if (IsEnterEvent(@event))
        {
            StateMachineMessage timeout = new(SMM_TIMEOUT);
            send_delayed_message_to_me(timeout, time, SM_SCOPE_CURRENT_STATE, 0);
            return true;
        }

        if (GetStateMessage(@event, get_state(), SMM_TIMEOUT) == null)
        {
            return false;
        }
        set_state((int)TriggerState.TRIGGER_FIRE);
        return true;
    }
}

public partial class PlayerFarTrigger
{
    public PlayerFarTrigger(uint id, uint receiver, uint system, in Vector position, float radius, StdVector<MPlayer?>? players) : base(id, receiver, true, 1.0f)
    {
        this.position = position;
        radius_sq = radius * radius;
        this.system = system;
        this.players = players;
    }

    public override bool on_wait(SMEventData? @event, int state)
    {
        if (state != (int)TriggerState.TRIGGER_WAIT || !IsHeartbeat(@event))
        {
            return false;
        }

        MPlayer? last = null;
        foreach (MPlayer? player in players!)
        {
            float distance_sq = 0.0f;
            if (!GetPlayerDistance(player, system, position, ref distance_sq))
            {
                continue;
            }
            if (distance_sq <= radius_sq)
            {
                return true;
            }
            if (distance_sq < 1.0e10f)
            {
                last = player;
            }
        }

        if (last != null)
        {
            set_object(last.get_ship_id());
        }
        set_state((int)TriggerState.TRIGGER_FIRE);
        return true;
    }
}

public partial class TriggerGroup
{
    public TriggerGroup(IMessageRouter? router)
    {
        StateMachineGroup.Construct(this, router);
    }

    protected virtual void Destruct()
    {
        remove_all(triggers);
        remove_all(state_triggers);
        StateMachineGroup.Destruct(this);
    }

    public void Delete() => Destruct();

    public virtual void handle_state_change()
    {
        while (is_state_change_pending())
        {
            SMEventData exit_event = new(SM_EVENT_EXIT);
            handle_event(exit_event, get_state());
            remove_all(state_triggers);

            complete_state_change();

            SMEventData enter_event = new(SM_EVENT_ENTER);
            handle_event(enter_event, get_state());
        }
    }

    public void remove_trigger(uint id)
    {
        remove_state_machine(id);

        StdVector<uint>.Iterator it = Std.remove(state_triggers.begin(), state_triggers.end(), id);
        if (it != state_triggers.end())
        {
            state_triggers.erase(it, state_triggers.end());
            return;
        }

        it = Std.remove(triggers.begin(), triggers.end(), id);
        triggers.erase(it, triggers.end());
    }

    public void add_state_trigger(StateMachineMessageHandler? machine)
    {
        add_state_machine(machine);
        state_triggers.push_back(machine!.get_id());
    }

    public void add_trigger(StateMachineMessageHandler? machine)
    {
        add_state_machine(machine);
        triggers.push_back(machine!.get_id());
    }
}

internal static partial class StateMachineHelpers_cpp
{
    public enum TriggerState
    {
        TRIGGER_START = 0,
        TRIGGER_WAIT = 1,
        TRIGGER_FIRE = 2,
        TRIGGER_DELAY = 3,
        TRIGGER_DONE = 4,
    }

    internal static bool IsHeartbeat(SMEventData? @event)
    {
        return @event!.get_event_type() == SM_EVENT_USER &&
            ((SMControllerEvent)@event).@event == (int)CONTROLLER_MSG_HEARTBEAT;
    }

    internal static bool GetPlayerDistance(MPlayer? player, uint system, in Vector position, ref float distance_sq)
    {
        if (player!.get_ship() == null || player.get_system()!.get_id() != system)
        {
            return false;
        }
        distance_sq = (player.get_ship()!.get_position() - position).MagnitudeSquared();
        return true;
    }
}
