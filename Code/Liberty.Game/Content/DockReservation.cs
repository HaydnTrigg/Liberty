namespace Liberty.Game.Content;

public class DockReservation
{
    public DockReservation(SystemId system, ObjectId ship, ObjectId target, int index, bool scripted)
    {
        CreationTime = GameSupport.GetGameTime();
        this.System = system;
        this.Ship = ship;
        this.DockPointIndex = index;
        this.Target = target;
        AtPoint = false;
        this.Scripted = scripted;
    }

    public DockReservation(NpcDirectives npc, ObjectId target, int index)
    {
        CreationTime = GameSupport.GetGameTime();
        Scripted = false;
        System = npc.RequiredSystem.GetId();
        Ship = npc.Id;
        this.DockPointIndex = index;
        this.Target = target;
        AtPoint = false;
    }

    public SystemId System;
    public ObjectId Ship;
    public ObjectId Target;
    public int DockPointIndex;
    public bool AtPoint;
    public double CreationTime;
    public bool Scripted;

    public DockReservation Clone()
    {
        DockReservation copy = (DockReservation)MemberwiseClone();
        return copy;
    }

    public DockReservation()
    {
        System = SystemId.None;
        Ship = ObjectId.None;
        Target = ObjectId.None;
        DockPointIndex = -1;
        AtPoint = false;
        CreationTime = GameSupport.GetGameTime();
        Scripted = false;
    }
}
