using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content;

public sealed class TriggerMessage : StateMachineMessage
{
    public TriggerMessage(BattleTrigger trigger, bool last, ObjectId ship, int group)
    {
        this.Trigger = trigger;
        this.Last = last;
        this.Ship = ship;
        this.Group = group;
    }

    public BattleTrigger Trigger;
    public bool Last;
    public ObjectId Ship;
    public int Group;
}
