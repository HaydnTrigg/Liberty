using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content;

public class TriggerMessage : StateMachineMessage
{
    public TriggerMessage(uint trigger, bool last, uint @object) : base(EncounterMessageId.Trigger)
    {
        this.Trigger = trigger;
        this.Last = last;
        this.Object = @object;
    }

    public uint Trigger;
    public bool Last;
    public uint Object;

    public new TriggerMessage Clone()
    {
        TriggerMessage copy = new TriggerMessage(0, false, 0);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(TriggerMessage other)
    {
        base.CopyFrom(other);
        Trigger = other.Trigger;
        Last = other.Last;
        Object = other.Object;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
