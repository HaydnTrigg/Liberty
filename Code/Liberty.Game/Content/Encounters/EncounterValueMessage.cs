namespace Liberty.Game.Content.Encounters;

public class EncounterValueMessage : StateMachineMessage
{
    public uint Value;

    public new EncounterValueMessage Clone()
    {
        EncounterValueMessage copy = new(Value);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterValueMessage other)
    {
        base.CopyFrom(other);
        Value = other.Value;
    }

    public EncounterValueMessage(uint value) : base(EncounterMessageId.SpawnGroup)
    {
        this.Value = value;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
