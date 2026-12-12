using Liberty.Game.Content.Comms;

namespace Liberty.Game.Content.Encounters;

public class EncounterRuleMessage : StateMachineMessage
{
    public EncounterRuleMessage(uint type, GcsCopyableSequence? sequence) : base(type)
    {
        Rule = sequence!.CloneSequence();
    }

    protected override void Destruct()
    {
        Rule!.Delete();
        base.Destruct();
    }

    public GcsCopyableSequence? Rule;

    public new EncounterRuleMessage Clone()
    {
        EncounterRuleMessage copy = new(MessageType, Rule);
        copy.CopyFrom(this);
        return copy;
    }

    public override StateMachineMessage? CloneMessage()
    {
        return Clone();
    }
}
