namespace Liberty.Game.Content.Encounters;

public class ShipStateMessage : StateMachineMessage
{
    public ShipStateMessage(uint type, uint objectId) : base(type)
    {
        this.Object = objectId;
    }

    public uint Object;

    public new ShipStateMessage Clone()
    {
        ShipStateMessage copy = new(MessageType, Object);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ShipStateMessage other)
    {
        base.CopyFrom(other);
        Object = other.Object;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
