namespace Liberty.Game.Common.Ai;

public class TradelaneEvent : BehaviorEvent
{
    public bool Enter;
    public bool ExitLane;
    public bool Instant;
    public ObjectId Ship;
    public ObjectId EntryRing;
    public ObjectId NextRing;
}
