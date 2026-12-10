
namespace Liberty.Game.Common;
using static Liberty.Game.Common.StateMachine_cpp;

public partial class StateMachineMessage
{
    public StateMachineMessage()
    {
        message_type = 0;
        sender = 0;
        receiver = 0;
        delivery_state = -1;
        delivery_time = 0.0f;
        delivered = false;
    }

    public StateMachineMessage(uint type)
    {
        message_type = type;
        sender = 0;
        receiver = 0;
        delivery_state = -1;
        delivery_time = 0.0f;
        delivered = false;
    }

    public StateMachineMessage(float delivery_time, uint type, uint sender, uint receiver, int delivery_state)
    {
        message_type = type;
        this.sender = sender;
        this.receiver = receiver;
        this.delivery_state = delivery_state;
        this.delivery_time = delivery_time;
        delivered = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public virtual StateMachineMessage? clone()
    {
        return Clone();
    }

    public static uint GenerateUniqueMessageType()
    {
        return ++s_unique_message_type_generator;
    }

    public float get_delivery_time()
    {
        return delivery_time;
    }

    public void set_delivery_options(float delivery_time, uint sender, uint receiver, int delivery_state)
    {
        this.delivery_time = delivery_time;
        this.sender = sender;
        this.receiver = receiver;
        this.delivery_state = delivery_state;
        delivered = false;
    }

    public void set_delivery_state(int state)
    {
        delivery_state = state;
    }

    public void set_delivery_time(float time)
    {
        delivery_time = time;
    }

    public void set_receiver(uint id)
    {
        receiver = id;
    }

    public void set_sender(uint id)
    {
        sender = id;
    }
}

public partial class SMMChangeState
{
    public SMMChangeState(int state) : base(SMM_CHANGE_STATE)
    {
        new_state = state;
    }

    public override StateMachineMessage? clone()
    {
        return Clone();
    }
}

public partial class SMEventData
{
    public SMEventData(STATE_MACHINE_EVENT_TYPE type)
    {
        event_type = type;
    }

    public bool is_sm_event()
    {
        return get_event_type() < SM_EVENT_USER;
    }

    public bool is_user_event()
    {
        return get_event_type() >= SM_EVENT_USER;
    }
}

public partial class SMMessage
{
    public SMMessage(StateMachineMessage? message) : base(SM_EVENT_MESSAGE)
    {
        this.message = message;
    }
}

public partial class SMControllerEvent
{
    public SMControllerEvent(int @event, object? data) : base(SM_EVENT_USER)
    {
        this.@event = @event;
        this.data = data;
    }
}

public partial interface StateMachine
{
    static void Construct(StateMachine self)
    {
        self.current_state = 0;
        self.StateMachine_state.next_state = 0;
        self.state_change_pending = false;
        self.processing = false;
    }

    static void Destruct(StateMachine self)
    {
    }

    static void start(StateMachine self)
    {
        SMEventData @event = new(SM_EVENT_ENTER);
        self.process(@event);
    }

    static void reset(StateMachine self)
    {
        self.current_state = 0;
        self.StateMachine_state.next_state = 0;
    }

    static void set_state(StateMachine self, int state)
    {
        if (state != self.current_state)
        {
            self.StateMachine_state.next_state = state;
            self.state_change_pending = true;
        }
    }

    static void process(StateMachine self, SMEventData? @event)
    {
        self.processing = true;
        if (!self.handle_event(@event, self.current_state))
        {
            self.handle_event(@event, SM_ANY_STATE);
        }
        self.handle_state_change();
        self.processing = false;
    }

    static void handle_state_change(StateMachine self)
    {
        while (self.state_change_pending)
        {
            SMEventData exit_event = new(SM_EVENT_EXIT);
            self.handle_event(exit_event, self.current_state);
            self.current_state = self.StateMachine_state.next_state;
            self.state_change_pending = false;
            SMEventData enter_event = new(SM_EVENT_ENTER);
            self.handle_event(enter_event, self.current_state);
        }
    }
}

public partial interface MessageHandler
{
    static void Construct(MessageHandler self, IMessageRouter? router)
    {
        self.router = router;
        self.MessageHandler_state.id = router!.register_handler(self);
    }

    static void Destruct(MessageHandler self)
    {
        self.router!.unregister_handler(self);
    }

    static void send_immediate_message(MessageHandler self, StateMachineMessage? message, uint receiver)
    {
        self.router!.send_message(message, 0.0f, receiver, self.get_id(), -1);
    }

    static void send_delayed_message(MessageHandler self, StateMachineMessage? message, float delay, uint receiver)
    {
        self.router!.send_message(message, delay, receiver, self.get_id(), -1);
    }

    static void send_delayed_message_to_me(MessageHandler self, StateMachineMessage? message, float delay, int state)
    {
        self.router!.send_message(message, delay, self.get_id(), self.get_id(), state);
    }
}

public partial interface StateMachineMessageHandler
{
    static void Construct(StateMachineMessageHandler self, IMessageRouter? router)
    {
        StateMachine.Construct(self);
        MessageHandler.Construct(self, router);
    }

    static void Destruct(StateMachineMessageHandler self)
    {
        MessageHandler.Destruct(self);
        StateMachine.Destruct(self);
    }

    static void receive_message(StateMachineMessageHandler self, StateMachineMessage? message)
    {
        SMMessage @event = new(message);
        self.process(@event);
    }

    static void send_delayed_message_to_me(StateMachineMessageHandler self, StateMachineMessage? message, float delay,
        SM_MESSAGE_SCOPE scope, int state)
    {
        if (scope == SM_SCOPE_CURRENT_STATE)
        {
            MessageHandler.send_delayed_message_to_me(self, message, delay, self.get_state());
        }
        else if (scope == SM_SCOPE_ANY_STATE)
        {
            MessageHandler.send_delayed_message_to_me(self, message, delay, SM_ANY_STATE);
        }
        else if (scope == SM_SCOPE_GIVEN_STATE)
        {
            MessageHandler.send_delayed_message_to_me(self, message, delay, state);
        }
    }
}

public partial interface StateMachineGroup
{
    static void Construct(StateMachineGroup self, IMessageRouter? router)
    {
        StateMachineMessageHandler.Construct(self, router);
    }

    static void Destruct(StateMachineGroup self)
    {
        StdList<StateMachineMessageHandler?>.Iterator it = self.machines.begin();
        while (it != self.machines.end())
        {
            it.Value!.Delete();
            it = self.machines.erase(it);
        }
        StateMachineMessageHandler.Destruct(self);
    }

    static void add_state_machine(StateMachineGroup self, StateMachineMessageHandler? machine)
    {
        self.machines.push_back(machine);
        machine!.start();
    }

    static void remove_state_machine(StateMachineGroup self, StateMachineMessageHandler? machine)
    {
        for (StdList<StateMachineMessageHandler?>.Iterator it = self.machines.begin(); it != self.machines.end(); ++it)
        {
            if (it.Value == machine)
            {
                self.dying.push_back(it);
                return;
            }
        }
    }

    static void remove_state_machine(StateMachineGroup self, uint id)
    {
        self.remove_state_machine((StateMachineMessageHandler?)self.router!.find_handler(id));
    }

    static void process(StateMachineGroup self, SMEventData? @event)
    {
        StateMachine.process(self, @event);
        self.remove_dying_machines();
        if (@event!.get_event_type() != SM_EVENT_MESSAGE)
        {
            for (StdList<StateMachineMessageHandler?>.Iterator it = self.machines.begin(); it != self.machines.end(); ++it)
            {
                StateMachineMessageHandler? machine = it.Value;
                machine!.process(@event);
            }
            self.remove_dying_machines();
        }
    }

    static void remove_dying_machines(StateMachineGroup self)
    {
        StdList<StdList<StateMachineMessageHandler?>.Iterator>.Iterator it = self.dying.begin();
        while (it != self.dying.end())
        {
            it.Value.Value!.Delete();
            self.machines.erase(it.Value);
            it = self.dying.erase(it);
        }
    }
}

internal static partial class StateMachine_cpp
{
}
