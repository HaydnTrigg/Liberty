namespace Liberty.Game.Content.Encounters;

public class LootPlayerMessage : LootStateMessage
{
    public LootPlayerMessage(uint type, uint objectId, uint value, uint target) : base(type, objectId, value)
    {
        this.Target = target;
    }

    public uint Target;

    public new LootPlayerMessage Clone()
    {
        LootPlayerMessage copy = new(MessageType, Object, Value, Target);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(LootPlayerMessage other)
    {
        base.CopyFrom(other);
        Target = other.Target;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
