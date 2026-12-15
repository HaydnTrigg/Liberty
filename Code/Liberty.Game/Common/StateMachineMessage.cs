namespace Liberty.Game.Common;

public abstract class StateMachineMessage
{
    public int GetDeliveryState()
    {
        return DeliveryState;
    }

    public uint GetReceiver()
    {
        return Receiver;
    }

    public uint GetSender()
    {
        return Sender;
    }

    protected uint Sender;
    protected uint Receiver;
    protected int DeliveryState = -1;
    protected float DeliveryTime;

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public StateMachineMessage CloneMessage()
    {
        StateMachineMessage copy = (StateMachineMessage)MemberwiseClone();
        copy.CopyOwnedData();
        return copy;
    }

    protected virtual void CopyOwnedData()
    {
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
