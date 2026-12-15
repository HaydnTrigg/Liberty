namespace Liberty.Game.Common.Ai;

public class ObjectGoneEvent : BehaviorEvent
{
    public ObjectId Gate;
    public ObjectType GateType;
    public ObjectId Ship;
}
