namespace Liberty.Game.Common.Ai;

public class FormationEvent : BehaviorEvent
{
    public ObjectType DockHostType;
    public ObjectId Leader;
    public bool Docking;
}
