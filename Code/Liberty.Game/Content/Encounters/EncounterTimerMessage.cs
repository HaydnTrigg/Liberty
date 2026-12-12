namespace Liberty.Game.Content.Encounters;

public class EncounterTimerMessage : StateMachineMessage
{
    public uint Value;

    public new EncounterTimerMessage Clone()
    {
        EncounterTimerMessage copy = new EncounterTimerMessage(0);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterTimerMessage other)
    {
        base.CopyFrom(other);
        Value = other.Value;
    }

    public EncounterTimerMessage(uint value) : base(EncounterMessageId.EncounterTimer)
    {
        this.Value = value;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
