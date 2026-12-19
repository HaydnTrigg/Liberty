namespace Liberty.Game.Common;

public abstract class StateMachineMessage
{
    public uint Sender { get; protected set; }
    public uint Receiver { get; protected set; }
    public int DeliveryState { get; protected set; } = -1;
    public float DeliveryTime { get; protected set; }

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

    public void SetDeliveryOptions(float deliveryTime, uint sender, uint receiver, int deliveryState)
    {
        this.DeliveryTime = deliveryTime;
        this.Sender = sender;
        this.Receiver = receiver;
        this.DeliveryState = deliveryState;
    }
}
