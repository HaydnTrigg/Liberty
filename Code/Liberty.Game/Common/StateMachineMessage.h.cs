
namespace Liberty.Game.Common;

public partial class StateMachineMessage : IClone<StateMachineMessage>
{
    public int get_delivery_state()
    {
        return delivery_state;
    }

    public uint get_message_type()
    {
        return message_type;
    }

    public uint get_receiver()
    {
        return receiver;
    }

    public uint get_sender()
    {
        return sender;
    }

    public bool is_delivered()
    {
        return delivered;
    }

    public void set_delivered(bool value)
    {
        delivered = value;
    }

    public void set_message_type(uint type)
    {
        message_type = type;
    }

    protected uint message_type;
    protected uint sender;
    protected uint receiver;
    protected int delivery_state;
    protected float delivery_time;
    protected bool delivered;
    private static uint s_unique_message_type_generator;

    public StateMachineMessage Clone()
    {
        StateMachineMessage copy = new StateMachineMessage();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(StateMachineMessage other)
    {
        message_type = other.message_type;
        sender = other.sender;
        receiver = other.receiver;
        delivery_state = other.delivery_state;
        delivery_time = other.delivery_time;
        delivered = other.delivered;
    }
}
