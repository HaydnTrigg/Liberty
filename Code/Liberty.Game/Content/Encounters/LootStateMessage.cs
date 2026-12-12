namespace Liberty.Game.Content.Encounters;

public class LootStateMessage : StateMachineMessage
{
    public LootStateMessage(uint type, uint objectId, uint value) : base(type)
    {
        this.Object = objectId;
        this.Value = value;
    }

    public uint Object;
    public uint Value;

    public new LootStateMessage Clone()
    {
        LootStateMessage copy = new(MessageType, Object, Value);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(LootStateMessage other)
    {
        base.CopyFrom(other);
        Object = other.Object;
        Value = other.Value;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
