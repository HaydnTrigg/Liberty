using Liberty.Game.Content.Comms;

namespace Liberty.Game.Content.Encounters;

public sealed class EncounterRuleMessage : StateMachineMessage
{
    public EncounterRuleMessage(GcsCopyableSequence sequence)
    {
        Rule = sequence.CloneSequence();
    }

    protected override void Destruct()
    {
        Rule.Delete();
        base.Destruct();
    }

    public GcsCopyableSequence Rule;

    protected override void CopyOwnedData()
    {
        Rule = Rule.CloneSequence();
    }
}
