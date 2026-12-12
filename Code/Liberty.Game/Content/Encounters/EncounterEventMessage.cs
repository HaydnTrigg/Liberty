namespace Liberty.Game.Content.Encounters;

public class EncounterEventMessage : StateMachineMessage
{
    public uint Value;

    public new EncounterEventMessage Clone()
    {
        EncounterEventMessage copy = new EncounterEventMessage(0);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterEventMessage other)
    {
        base.CopyFrom(other);
        Value = other.Value;
    }

    public EncounterEventMessage(uint value) : base(EncounterMessageId.EncounterEvent)
    {
        this.Value = value;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
