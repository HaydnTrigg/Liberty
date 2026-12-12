namespace Liberty.Game.Content.Encounters;

public class SolarStateMessage : StateMachineMessage
{
    public SolarStateMessage(uint type, uint objectId) : base(type)
    {
        this.Object = objectId;
    }

    public uint Object;

    public new SolarStateMessage Clone()
    {
        SolarStateMessage copy = new(MessageType, Object);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SolarStateMessage other)
    {
        base.CopyFrom(other);
        Object = other.Object;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
