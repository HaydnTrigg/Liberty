namespace Liberty.Game.Common;

public class StateMachineMessage
{
    public int GetDeliveryState()
    {
        return DeliveryState;
    }

    public uint GetMessageType()
    {
        return MessageType;
    }

    public uint GetReceiver()
    {
        return Receiver;
    }

    public uint GetSender()
    {
        return Sender;
    }

    protected uint MessageType;
    protected uint Sender;
    protected uint Receiver;
    protected int DeliveryState;
    protected float DeliveryTime;

    public StateMachineMessage Clone()
    {
        StateMachineMessage copy = new StateMachineMessage();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(StateMachineMessage other)
    {
        MessageType = other.MessageType;
        Sender = other.Sender;
        Receiver = other.Receiver;
        DeliveryState = other.DeliveryState;
        DeliveryTime = other.DeliveryTime;
    }

    public StateMachineMessage()
    {
        MessageType = 0;
        Sender = 0;
        Receiver = 0;
        DeliveryState = -1;
        DeliveryTime = 0.0f;
    }

    public StateMachineMessage(uint type)
    {
        MessageType = type;
        Sender = 0;
        Receiver = 0;
        DeliveryState = -1;
        DeliveryTime = 0.0f;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public virtual StateMachineMessage? CloneMessage()
    {
        return Clone();
    }

    public float GetDeliveryTime()
    {
        return DeliveryTime;
    }

    public void SetDeliveryOptions(float deliveryTime, uint sender, uint receiver, int deliveryState)
    {
        this.DeliveryTime = deliveryTime;
        this.Sender = sender;
        this.Receiver = receiver;
        this.DeliveryState = deliveryState;
    }
}
